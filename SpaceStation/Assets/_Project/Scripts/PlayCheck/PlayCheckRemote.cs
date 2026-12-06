using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SpaceStation.PlayCheck
{
    /// <summary>
    /// 검증용 빌드의 "뒤에서 조작" (사용자 2026-12-07): 플레이 세션이 진짜 마우스 · 키보드를 빼앗지 않고, 게임 창이 뒤에 있어도
    /// 조작 · 화면 찍기를 하도록 한다. 검증용 빌드(<see cref="PlayCheckLog.Enabled"/>)를 실행 인자 <c>-remoteinput</c>로 켤 때만 생긴다.
    /// <para>
    /// 진짜 마우스 · 키보드는 끄고 가상 장치를 "현재 장치"로 둔다 (게임 코드 · UI는 Mouse.current · Keyboard.current를 읽음,
    /// 영상 녹화용 Teaser.VirtualInput과 같은 방식). 창이 비활성이어도 입력이 가도록 Input System의 background 동작을 IgnoreFocus로.
    /// </para>
    /// <para>
    /// 명령은 <see cref="Folder"/>에 놓인 <c>*.cmd</c> 파일 (이름 순서대로 하나씩, 한 줄에 명령 하나). 다 하면 같은 이름의
    /// <c>.done</c>에 결과를 쓴다 — 도우미 <c>tools/playcheck/gameinput.ps1</c>이 파일을 놓고 .done을 기다린다.
    /// 좌표는 <c>shot</c>으로 찍은 그림의 픽셀 (왼쪽 위 = 0,0) 그대로.
    /// </para>
    /// 명령: <c>hover x y</c> · <c>click x y [left|right|middle] [횟수] [shift ctrl alt]</c> · <c>wheel x y 칸</c> (+ = 위로) ·
    /// <c>key 이름 [ms] [shift ctrl alt]</c> · <c>look dx dy</c> (상대 이동, + = 오른쪽 · 아래) · <c>drag left|right|middle x y dx dy [shift ctrl alt]</c> ·
    /// <c>text 글자</c> (선택된 입력 칸에) · <c>shot 경로.png</c> · <c>wait ms</c>
    /// </summary>
    public sealed class PlayCheckRemote : MonoBehaviour
    {
        public const string Argument = "-remoteinput";
        private const float PollSeconds = 0.05f;
        /// <summary>휠 한 칸 (Windows 실제 마우스와 같은 크기 — OrbitCameraController 주석).</summary>
        private const float WheelPerNotch = 120f;
        private const int LookSteps = 10;
        private const int DragSteps = 12;
        private const float ShotTimeoutSeconds = 5f;

        public static bool Enabled =>
            PlayCheckLog.Enabled && Array.IndexOf(Environment.GetCommandLineArgs(), Argument) >= 0;

        public static string Folder => Path.Combine(Application.persistentDataPath, "PlayCheck", "remote");

        private Mouse _mouse;
        private Keyboard _keyboard;
        private Vector2 _position;
        private Vector2 _delta;
        private float _scroll;
        private bool _left;
        private bool _right;
        private bool _middle;
        private readonly HashSet<Key> _keys = new HashSet<Key>();
        private readonly StringBuilder _result = new StringBuilder();
        private float _nextPoll;
        private bool _busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!Enabled || FindFirstObjectByType<PlayCheckRemote>() != null)
                return;
            var go = new GameObject("PlayCheckRemote");
            DontDestroyOnLoad(go);
            go.AddComponent<PlayCheckRemote>();
        }

        private void Awake()
        {
            Directory.CreateDirectory(Folder);
            foreach (var file in Directory.GetFiles(Folder))
                TryDelete(file); // 지난 실행에 남은 명령 · 결과

            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var devices = new List<InputDevice>(InputSystem.devices);
            foreach (var device in devices)
                Claim(device);
            _mouse = InputSystem.AddDevice<Mouse>("PlayCheckMouse");
            _keyboard = InputSystem.AddDevice<Keyboard>("PlayCheckKeyboard");
            _mouse.MakeCurrent();
            _keyboard.MakeCurrent();
            InputSystem.onDeviceChange += OnDeviceChange;
            _position = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            File.WriteAllText(Path.Combine(Folder, "ready"), $"{Screen.width}x{Screen.height}");
            Debug.Log($"[PlayCheck] 뒤에서 조작 켜짐 → {Folder}");
        }

        private void OnDestroy()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
        }

        /// <summary>진짜 마우스 · 키보드는 끈다 (사람 손이 판에 섞이지 않게 · 다시 꽂혀도).</summary>
        private void Claim(InputDevice device)
        {
            if ((device is Mouse || device is Keyboard) && device != _mouse && device != _keyboard && device.enabled)
                InputSystem.DisableDevice(device);
        }

        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected || change == InputDeviceChange.Enabled)
                Claim(device);
        }

        private void Update()
        {
            if (_mouse == null || _busy || Time.unscaledTime < _nextPoll)
                return;
            _nextPoll = Time.unscaledTime + PollSeconds;
            string next = NextCommandFile();
            if (next != null)
                StartCoroutine(Run(next));
        }

        /// <summary>이번 프레임 상태를 보낸다 (코루틴이 바꾼 것까지 — 다음 프레임 입력 갱신 때 게임이 읽음).</summary>
        private void LateUpdate()
        {
            if (_mouse == null)
                return;
            var mouseState = new MouseState { position = _position, delta = _delta, scroll = new Vector2(0f, _scroll) }
                .WithButton(MouseButton.Left, _left)
                .WithButton(MouseButton.Right, _right)
                .WithButton(MouseButton.Middle, _middle);
            InputSystem.QueueStateEvent(_mouse, mouseState);
            var keys = new Key[_keys.Count];
            _keys.CopyTo(keys);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
            _delta = Vector2.zero;
            _scroll = 0f;
        }

        private static string NextCommandFile()
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(Folder, "*.cmd");
            }
            catch (IOException)
            {
                return null;
            }
            if (files.Length == 0)
                return null;
            Array.Sort(files, StringComparer.Ordinal);
            return files[0];
        }

        private IEnumerator Run(string path)
        {
            _busy = true;
            string name = Path.GetFileNameWithoutExtension(path);
            string text;
            try
            {
                text = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (IOException)
            {
                _busy = false; // 아직 쓰는 중 — 다음에 다시
                yield break;
            }
            TryDelete(path);
            _result.Clear();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0)
                    continue;
                yield return Execute(line);
            }
            _mouse.MakeCurrent();
            _keyboard.MakeCurrent();
            string done = Path.Combine(Folder, name + ".done");
            try
            {
                File.WriteAllText(done + ".tmp", _result.ToString(), Encoding.UTF8);
                TryDelete(done);
                File.Move(done + ".tmp", done);
            }
            catch (IOException e)
            {
                Debug.LogWarning($"[PlayCheck] 결과를 못 씀: {e.Message}");
            }
            _busy = false;
        }

        private IEnumerator Execute(string line)
        {
            string[] t = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string verb = t[0].ToLowerInvariant();
            switch (verb)
            {
                case "hover":
                    if (!Point(t, 1, out var hover))
                        break;
                    _position = hover;
                    yield return Frames(2);
                    _result.AppendLine($"hover {t[1]},{t[2]}");
                    yield break;
                case "click":
                {
                    if (!Point(t, 1, out var at))
                        break;
                    string button = t.Length > 3 ? t[3].ToLowerInvariant() : "left";
                    int count = t.Length > 4 && int.TryParse(t[4], out int c) ? Mathf.Clamp(c, 1, 3) : 1;
                    var mods = Modifiers(t, 5);
                    _position = at;
                    yield return Frames(2);
                    yield return Hold(mods, true);
                    for (int i = 0; i < count; i++)
                    {
                        SetButton(button, true);
                        yield return Frames(2);
                        SetButton(button, false);
                        yield return Frames(2);
                    }
                    yield return Hold(mods, false);
                    _result.AppendLine($"click {t[1]},{t[2]} {button}{(count > 1 ? " x" + count : "")}{ModText(mods)}");
                    yield break;
                }
                case "wheel":
                {
                    if (!Point(t, 1, out var at) || t.Length < 4 || !int.TryParse(t[3], out int notches))
                        break;
                    _position = at;
                    yield return Frames(2);
                    for (int i = 0; i < Mathf.Abs(notches); i++)
                    {
                        _scroll = Mathf.Sign(notches) * WheelPerNotch;
                        yield return Frames(2);
                    }
                    _result.AppendLine($"wheel {t[1]},{t[2]} {notches}");
                    yield break;
                }
                case "key":
                {
                    if (t.Length < 2 || !TryParseKey(t[1], out var key))
                    {
                        _result.AppendLine($"모르는 키: {(t.Length > 1 ? t[1] : "")}");
                        yield break;
                    }
                    int ms = t.Length > 2 && int.TryParse(t[2], out int m) ? Mathf.Clamp(m, 0, 30000) : 80;
                    var mods = Modifiers(t, 3);
                    yield return Hold(mods, true);
                    _keys.Add(key);
                    yield return Frames(3);
                    if (ms > 0)
                        yield return new WaitForSecondsRealtime(ms / 1000f);
                    _keys.Remove(key);
                    yield return Frames(2);
                    yield return Hold(mods, false);
                    _result.AppendLine($"key {t[1]} {ms}ms{ModText(mods)}");
                    yield break;
                }
                case "look":
                {
                    if (!Numbers(t, 1, out float dx, out float dy))
                        break;
                    var step = new Vector2(dx, -dy) / LookSteps; // 그림 좌표 (아래 +) → Input System (위 +)
                    for (int i = 0; i < LookSteps; i++)
                    {
                        _delta += step;
                        yield return null;
                    }
                    _result.AppendLine($"look {t[1]},{t[2]}");
                    yield break;
                }
                case "drag":
                {
                    if (t.Length < 6 || !Point(t, 2, out var from) || !Numbers(t, 4, out float dx, out float dy))
                        break;
                    string button = t[1].ToLowerInvariant();
                    var mods = Modifiers(t, 6);
                    _position = from;
                    yield return Frames(2);
                    yield return Hold(mods, true);
                    SetButton(button, true);
                    yield return Frames(2);
                    var step = new Vector2(dx, -dy) / DragSteps;
                    for (int i = 0; i < DragSteps; i++)
                    {
                        _position += step;
                        _delta += step;
                        yield return null;
                    }
                    yield return Frames(2);
                    SetButton(button, false);
                    yield return Frames(2);
                    yield return Hold(mods, false);
                    _result.AppendLine($"drag {button} {t[2]},{t[3]} → {t[4]},{t[5]}{ModText(mods)}");
                    yield break;
                }
                case "text":
                {
                    string value = line.Length > 5 ? line.Substring(5) : "";
                    var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                    var input = selected != null ? selected.GetComponentInParent<TMP_InputField>() : null;
                    if (input == null)
                    {
                        _result.AppendLine("입력 칸이 선택되지 않음 (입력 칸을 먼저 클릭)");
                        yield break;
                    }
                    input.text += value;
                    input.caretPosition = input.text.Length;
                    yield return Frames(1);
                    _result.AppendLine($"text {value.Length}자");
                    yield break;
                }
                case "shot":
                {
                    string target = line.Length > 5 ? line.Substring(5).Trim() : "";
                    if (target.Length == 0 || !Path.IsPathRooted(target))
                    {
                        _result.AppendLine("shot: 전체 경로가 필요함");
                        yield break;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    TryDelete(target);
                    yield return Frames(1);
                    ScreenCapture.CaptureScreenshot(target);
                    float until = Time.realtimeSinceStartup + ShotTimeoutSeconds;
                    while (!File.Exists(target) && Time.realtimeSinceStartup < until)
                        yield return null;
                    yield return Frames(1);
                    _result.AppendLine(File.Exists(target) ? $"shot {target} ({Screen.width}x{Screen.height})" : "shot 실패");
                    yield break;
                }
                case "wait":
                {
                    int ms = t.Length > 1 && int.TryParse(t[1], out int m) ? Mathf.Clamp(m, 0, 60000) : 0;
                    yield return new WaitForSecondsRealtime(ms / 1000f);
                    _result.AppendLine($"wait {ms}ms");
                    yield break;
                }
            }
            _result.AppendLine($"모르는 명령: {line}");
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }

        private IEnumerator Hold(List<Key> mods, bool down)
        {
            if (mods.Count == 0)
                yield break;
            foreach (var key in mods)
            {
                if (down)
                    _keys.Add(key);
                else
                    _keys.Remove(key);
            }
            yield return Frames(2);
        }

        private void SetButton(string button, bool down)
        {
            switch (button)
            {
                case "right": _right = down; break;
                case "middle": _middle = down; break;
                default: _left = down; break;
            }
        }

        /// <summary>그림 좌표 (왼쪽 위 = 0,0) → 화면 좌표 (왼쪽 아래 = 0,0).</summary>
        private static bool Point(string[] t, int index, out Vector2 point)
        {
            point = default;
            if (!Numbers(t, index, out float x, out float y))
                return false;
            point = new Vector2(x, Screen.height - y);
            return true;
        }

        private static bool Numbers(string[] t, int index, out float a, out float b)
        {
            a = b = 0f;
            return t.Length > index + 1
                && float.TryParse(t[index], NumberStyles.Float, CultureInfo.InvariantCulture, out a)
                && float.TryParse(t[index + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out b);
        }

        private static List<Key> Modifiers(string[] t, int from)
        {
            var list = new List<Key>();
            for (int i = from; i < t.Length; i++)
            {
                switch (t[i].ToLowerInvariant())
                {
                    case "shift": list.Add(Key.LeftShift); break;
                    case "ctrl": list.Add(Key.LeftCtrl); break;
                    case "alt": list.Add(Key.LeftAlt); break;
                }
            }
            return list;
        }

        private static string ModText(List<Key> mods)
        {
            if (mods.Count == 0)
                return "";
            var sb = new StringBuilder(" +");
            foreach (var key in mods)
                sb.Append(' ').Append(key == Key.LeftShift ? "shift" : key == Key.LeftCtrl ? "ctrl" : "alt");
            return sb.ToString();
        }

        /// <summary>도우미가 쓰는 키 이름 (gamekeys.ps1과 같은 이름 + Input System Key 이름).</summary>
        public static bool TryParseKey(string name, out Key key)
        {
            key = Key.None;
            if (string.IsNullOrEmpty(name))
                return false;
            string n = name.ToLowerInvariant();
            switch (n)
            {
                case "esc": case "escape": key = Key.Escape; return true;
                case "enter": case "return": key = Key.Enter; return true;
                case "space": key = Key.Space; return true;
                case "tab": key = Key.Tab; return true;
                case "shift": key = Key.LeftShift; return true;
                case "ctrl": key = Key.LeftCtrl; return true;
                case "alt": key = Key.LeftAlt; return true;
                case "left": key = Key.LeftArrow; return true;
                case "right": key = Key.RightArrow; return true;
                case "up": key = Key.UpArrow; return true;
                case "down": key = Key.DownArrow; return true;
                case "backspace": key = Key.Backspace; return true;
                case "delete": case "del": key = Key.Delete; return true;
                case "`": key = Key.Backquote; return true;
                case "-": key = Key.Minus; return true;
                case "=": key = Key.Equals; return true;
                case "[": key = Key.LeftBracket; return true;
                case "]": key = Key.RightBracket; return true;
                case ";": key = Key.Semicolon; return true;
                case "'": key = Key.Quote; return true;
                case ",": key = Key.Comma; return true;
                case ".": key = Key.Period; return true;
                case "/": key = Key.Slash; return true;
                case "\\": key = Key.Backslash; return true;
            }
            if (n.Length == 1 && n[0] >= 'a' && n[0] <= 'z')
            {
                key = Key.A + (n[0] - 'a');
                return true;
            }
            if (n.Length == 1 && n[0] >= '0' && n[0] <= '9')
            {
                key = n[0] == '0' ? Key.Digit0 : Key.Digit1 + (n[0] - '1'); // Key 열거 순서 = Digit1 ~ Digit9, Digit0
                return true;
            }
            if (n.Length >= 2 && n[0] == 'f' && int.TryParse(n.Substring(1), out int f) && f >= 1 && f <= 12)
            {
                key = Key.F1 + (f - 1);
                return true;
            }
            return Enum.TryParse(name, true, out key) && key != Key.None;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
