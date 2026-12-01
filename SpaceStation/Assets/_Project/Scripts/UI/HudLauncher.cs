using System;
using System.Collections.Generic;
using SpaceStation.Audio;
using SpaceStation.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 13-6a 왼쪽 위 [관리] 메뉴 (사용자 결정 2026-10-16). 창 버튼(연구 · 주민 · 합성 · 정책 · 외부 접촉 · 타이쿤판 시스템)을 버튼 하나로 묶는다.
    /// - [관리]를 누르면 아래로 칸이 펼쳐짐: 파트마다 아이콘 + 이름 + 단축키 키캡. 단축키는 그대로 (펼치지 않아도 바로 열림)
    /// - 열린 시스템만 순서대로 보임 (각 창이 <see cref="Entry.Visible"/>로 알림). 새로 열리면 '새로' 표시 + [관리]가 깜박임 (색이 아니라 글자 · 밝기)
    /// - 고를 것이 있는 칸(<see cref="Entry.Attention"/>)은 '!' 표시 + [관리] 깜박임
    /// - 숫자가 있는 칸(<see cref="Entry.Count"/>, 예 연구 = 지금 시작할 수 있는 연구 수)은 키캡 아래 작은 숫자 배지 (0이면 없음)
    /// - 칸을 누르거나 바깥을 누르거나 Esc · 다른 창이 열리면 접힘 (커서가 잠기면 = 1인칭으로 돌아가면 접힘)
    /// 각 창은 Start에서 <see cref="For"/>로 얻어 <see cref="Add"/>한다 (씬 연결 없음 — 첫 창이 만들면 나머지는 같은 것을 씀).
    /// 패드 바로가기 (사용자 결정 2026-12-01 "패드에서 [관리] 각 파트에 바로 접속"): 1인칭 휴대 패드 (<see cref="SpaceStation.Interior.InteriorPad"/>)가
    /// 이 메뉴의 칸 목록 (<see cref="Entries"/>, 판마다 등록된 그대로)을 바로가기 줄로 그리고, 누르면 이 메뉴와 같은 <see cref="Open(Entry)"/>로 바깥 창을 그대로 엶.
    /// 열기 직전 <see cref="Opening"/> (1인칭 내부 = 숨겨 둔 창을 잠깐 켬), 열린 창이 화면을 덮었는지 = <see cref="AnyOpen"/> (1인칭 입력 · 커서 · Esc가 이것 하나를 봄).
    /// </summary>
    public sealed class HudLauncher : MonoBehaviour
    {
        /// <summary>칸 순서 (작을수록 왼쪽).</summary>
        public static class Order
        {
            public const int Research = 10, Roster = 20, Recipes = 30, Policies = 40, Contact = 50, Systems = 60;
            /// <summary>판 전용 창 칸 = 맨 끝 같은 자리 (타이쿤판 시스템 · 서사판 코어 기록).</summary>
            public const int Edition = Systems;
            /// <summary>판 전용 칸 앞 (서사판 탐사 등 판마다 더 붙는 창).</summary>
            public const int EditionExtra = Contact + 5;
        }

        public sealed class Entry
        {
            /// <summary>아이콘 키 (HoloArt.LauncherIcon) · 정렬이 같을 때 구분.</summary>
            public string Key;
            public int Order;
            public string Name;
            /// <summary>단축키 글자 (없으면 키캡 없음).</summary>
            public Func<string> KeyLabel;
            /// <summary>시스템이 열렸는지 (null = 늘 열림).</summary>
            public Func<bool> Visible;
            /// <summary>고를 것 · 볼 것이 있음 ('!').</summary>
            public Func<bool> Attention;
            /// <summary>그 창이 열려 있음 (칸 강조).</summary>
            public Func<bool> IsOpen;
            public Action Click;
            /// <summary>
            /// 칸 오른쪽 (키캡 아래) 숫자 배지 (연구 화면 ② 후속 2026-11-29: 연구 칸 = 지금 시작할 수 있는 연구 수). 0 이하 · null = 배지 없음.
            /// 메뉴가 펼쳐져 있는 동안 <see cref="CountSeconds"/>마다 (+ 펼칠 때) 읽음 — 매 프레임 부르지 않음. 색이 아니라 숫자로 (밝은 바탕 + 어두운 굵은 숫자, 색약).
            /// </summary>
            public Func<int> Count;
            /// <summary>
            /// 이 칸의 창을 가진 패널 (패드 바로가기 2026-12-01: 1인칭 내부에서 숨겨 둔 창을 잠깐 켜고, 꺼진 패널의 창은 열렸어도 덮지 않은 것으로 봄).
            /// 비우면 <see cref="Click"/>의 대상 (창의 메서드면 그 창)을 씀.
            /// </summary>
            public Component Owner;
            /// <summary>창 단축키 (패드 바로가기: 패드를 확대한 동안 이 키로 엶 — 바깥은 창이 스스로 받음). 없으면 null.</summary>
            public GameAction? Shortcut;

            /// <summary>창을 가진 패널 오브젝트 (<see cref="Owner"/> → <see cref="Click"/>의 대상, 없거나 없어졌으면 null).</summary>
            public GameObject OwnerObject
            {
                get
                {
                    var owner = Owner != null ? Owner : Click != null ? Click.Target as Component : null;
                    return owner != null ? owner.gameObject : null;
                }
            }

            internal Button Button;
            internal RectTransform Rect;
            internal Image Icon;
            internal TMP_Text KeyText, Badge, CountText;
            internal GameObject KeyCap, CountBadge;
            internal bool Shown, New;
            internal int ShownCount = -1;
        }

        private const float TileW = 100f, TileH = 104f, Gap = 8f, Pad = 10f;
        private const float BlinkSeconds = 0.45f;
        /// <summary>숫자 배지를 다시 읽는 간격 (초).</summary>
        public const float CountSeconds = 0.5f;

        private static HudLauncher _instance;

        private HoloUi _ui;
        private readonly List<Entry> _entries = new List<Entry>();
        private RectTransform _button, _drawer;
        private TMP_Text _buttonLabel;
        private CanvasGroup _group;
        private UiTween _tween;
        private bool _open, _baseline;
        private float _nextRefresh, _nextCount;
        private string _shownLabel;

        public bool IsOpen => _open;

        // ---------------- 패드 바로가기 (2026-12-01) ----------------

        private static readonly List<Entry> NoEntries = new List<Entry>();

        /// <summary>등록된 칸 전부 (순서대로, 판마다 다름 — 보이는지는 <see cref="IsShown"/>). 메뉴가 없으면 빈 목록.</summary>
        public static IReadOnlyList<Entry> Entries => _instance != null ? _instance._entries : NoEntries;

        /// <summary>칸을 열기 직전 (1인칭 내부: 숨겨 둔 창 패널을 잠깐 켬 — <see cref="SpaceStation.Interior.InteriorMode"/>).</summary>
        public static event Action<Entry> Opening;

        /// <summary>이 칸이 지금 보이는지 (<see cref="Entry.Visible"/>, null = 늘).</summary>
        public static bool IsShown(Entry e) => e != null && (e.Visible == null || e.Visible());

        /// <summary>
        /// 칸의 창을 엶 · 닫음 (메뉴 칸 · 1인칭 패드 바로가기가 같이 씀 — 바깥과 같은 창 그대로): 메뉴를 접고 → <see cref="Opening"/> → <see cref="Entry.Click"/>.
        /// </summary>
        public static void Open(Entry e)
        {
            if (e == null)
                return;
            e.New = false;
            if (_instance != null)
                _instance.Close(sound: false);
            Opening?.Invoke(e);
            e.Click?.Invoke();
        }

        /// <summary>관리 창 하나라도 열려 화면을 덮음 (<see cref="AnyOpenIn"/>(<see cref="Entries"/>)) — 1인칭 내부가 걷기 · 시점 · 패드 · Esc 나가기를 쉬는 판정.</summary>
        public static bool AnyOpen => AnyOpenIn(Entries);

        /// <summary>
        /// 목록 가운데 열린 창이 있는지: <see cref="Entry.IsOpen"/>이 참이고 그 창 패널 (<see cref="Entry.OwnerObject"/>)이 켜져 있음
        /// (패널이 꺼진 채 열린 창 = 보이지 않으므로 덮지 않음 · 패널을 모르면 IsOpen만). 순수 (시험: PadShortcutTests).
        /// </summary>
        public static bool AnyOpenIn(IReadOnlyList<Entry> entries)
        {
            if (entries == null)
                return false;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e == null || e.IsOpen == null || !e.IsOpen())
                    continue;
                var owner = e.OwnerObject;
                if (owner == null || owner.activeInHierarchy)
                    return true;
            }
            return false;
        }

        /// <summary>창 루트(전체 화면 RectTransform)와 같은 부모 아래의 관리 메뉴 (없으면 만듦).</summary>
        public static HudLauncher For(HoloUi ui, Transform panelRoot)
        {
            if (_instance != null)
                return _instance;
            var rt = HoloUi.Rect("HudLauncher", panelRoot.parent != null ? panelRoot.parent : panelRoot);
            HoloUi.Stretch(rt);
            _instance = rt.gameObject.AddComponent<HudLauncher>();
            _instance.Build(ui);
            return _instance;
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
            HudWindows.Opened -= HandleWindowOpened;
            KeyBindings.Changed -= RefreshKeys;
        }

        public void Add(Entry entry)
        {
            if (entry == null || _entries.Contains(entry))
                return;
            BuildTile(entry);
            _entries.Add(entry);
            _entries.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Key, b.Key));
            _nextRefresh = 0f;
        }

        // ---------------- 구성 ----------------

        private void Build(HoloUi ui)
        {
            _ui = ui;
            var root = (RectTransform)transform;
            var button = _ui.TechButton(root, "관리", 19f, Toggle);
            _button = (RectTransform)button.transform;
            HoloUi.Place(_button, new Vector2(24f, -24f), new Vector2(150f, 44f));
            _buttonLabel = button.GetComponentInChildren<TMP_Text>();

            _drawer = HoloUi.Rect("LauncherDrawer", root);
            HoloUi.Place(_drawer, new Vector2(24f, -74f), new Vector2(TileW + Pad * 2f, TileH + Pad * 2f));
            _ui.Panel(_drawer.gameObject, new Color(HudTheme.PanelFill.r, HudTheme.PanelFill.g, HudTheme.PanelFill.b, 0.92f), HudTheme.AccentDim);
            _group = _drawer.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _tween = new UiTween(_drawer, _group, new Vector2(0f, 12f));
            HudWindows.Opened += HandleWindowOpened;
            KeyBindings.Changed += RefreshKeys;
        }

        private void BuildTile(Entry e)
        {
            var button = _ui.TechButton(_drawer, "", 15f, () => Pick(e));
            e.Button = button;
            e.Rect = (RectTransform)button.transform;
            HoloUi.Place(e.Rect, new Vector2(Pad, -Pad), new Vector2(TileW, TileH));
            foreach (var t in button.GetComponentsInChildren<TMP_Text>())
                if (t.text == "")
                    t.gameObject.SetActive(false); // 테크 버튼 기본 글자 칸은 안 씀

            var icon = HoloUi.Rect("Icon", e.Rect);
            HoloUi.Place(icon, new Vector2((TileW - 54f) / 2f, -12f), new Vector2(54f, 54f));
            e.Icon = icon.gameObject.AddComponent<Image>();
            e.Icon.sprite = _ui.Art != null ? _ui.Art.LauncherIcon(e.Key) : null;
            e.Icon.preserveAspect = true;
            e.Icon.raycastTarget = false;
            e.Icon.color = HudTheme.HoloBright;
            e.Icon.enabled = e.Icon.sprite != null;

            var name = _ui.Label(e.Rect, e.Name, 16f, TextAlignmentOptions.Center);
            HoloUi.Place(name.rectTransform, new Vector2(2f, -70f), new Vector2(TileW - 4f, 26f));
            HoloUi.Glow(name, 0.3f);
            if (!e.Icon.enabled)
                name.rectTransform.anchoredPosition = new Vector2(2f, -40f); // 아이콘이 없으면 가운데로

            // 오른쪽 위 키캡
            var cap = HoloUi.Rect("KeyCap", e.Rect);
            HoloUi.Place(cap, new Vector2(TileW - 32f, -6f), new Vector2(26f, 24f));
            var capImg = cap.gameObject.AddComponent<Image>();
            capImg.sprite = _ui.Art != null && _ui.Art.Button != null ? _ui.Art.Button : null;
            capImg.type = Image.Type.Sliced;
            capImg.color = HudTheme.HoloLow;
            capImg.raycastTarget = false;
            e.KeyText = _ui.Label(cap, "", 14f, TextAlignmentOptions.Center);
            HoloUi.Stretch(e.KeyText.rectTransform);
            e.KeyCap = cap.gameObject;

            // 왼쪽 위 표시 ('새로' · '!')
            e.Badge = _ui.Label(e.Rect, "", 13f, TextAlignmentOptions.TopLeft);
            HoloUi.Place(e.Badge.rectTransform, new Vector2(7f, -5f), new Vector2(60f, 20f));
            e.Badge.color = HudTheme.Warning;

            // 오른쪽 키캡 아래 숫자 배지 (Count가 있는 칸만)
            if (e.Count != null)
            {
                var count = HoloUi.Rect("Count", e.Rect);
                HoloUi.Place(count, new Vector2(TileW - 36f, -34f), new Vector2(30f, 22f));
                var countImg = count.gameObject.AddComponent<Image>();
                countImg.sprite = _ui.Art != null && _ui.Art.Button != null ? _ui.Art.Button : null;
                countImg.type = Image.Type.Sliced;
                countImg.color = HudTheme.HoloBright;
                countImg.raycastTarget = false;
                e.CountText = _ui.Label(count, "", 15f, TextAlignmentOptions.Center);
                HoloUi.Stretch(e.CountText.rectTransform);
                e.CountText.color = HudTheme.HoloDeep;
                e.CountText.fontStyle = FontStyles.Bold;
                e.CountBadge = count.gameObject;
                e.CountBadge.SetActive(false);
            }
            RefreshKey(e);
            e.Rect.gameObject.SetActive(false);
        }

        private void RefreshKeys()
        {
            foreach (var e in _entries)
                RefreshKey(e);
        }

        private static void RefreshKey(Entry e)
        {
            string key = e.KeyLabel?.Invoke();
            e.KeyCap.SetActive(!string.IsNullOrEmpty(key));
            e.KeyText.SetText(key ?? "");
        }

        // ---------------- 동작 ----------------

        private void Update()
        {
            if (_ui == null)
                return;
            _tween.Update();
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.25f;
                Refresh();
            }
            Blink();
            if (!_open)
                return;
            if (Cursor.lockState == CursorLockMode.Locked) // 1인칭으로 돌아감 (패드를 줄이거나 내림): 누를 수 없으니 접음
            {
                Close(sound: false);
                return;
            }
            if (Time.unscaledTime >= _nextCount)
                RefreshCounts();
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !InputGate.EscapeConsumedThisFrame)
            {
                InputGate.ConsumeEscape();
                Close(sound: true);
                return;
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !Over(mouse.position.ReadValue()))
                Close(sound: false); // 바깥을 누르면 접힘 (그 클릭은 그대로 감)
        }

        private bool Over(Vector2 screen)
        {
            var canvas = GetComponentInParent<Canvas>();
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(_button, screen, cam) || RectTransformUtility.RectangleContainsScreenPoint(_drawer, screen, cam);
        }

        /// <summary>열린 칸 · 순서 · 표시를 다시 맞춤.</summary>
        private void Refresh()
        {
            int shown = 0;
            foreach (var e in _entries)
            {
                bool visible = e.Visible == null || e.Visible();
                if (visible && !e.Shown && _baseline)
                    e.New = true; // 판 도중에 새로 열림 (처음부터 열려 있던 것은 아님)
                e.Shown = visible;
                e.Rect.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                e.Rect.anchoredPosition = new Vector2(Pad + shown * (TileW + Gap), -Pad);
                shown++;
                bool selected = e.IsOpen != null && e.IsOpen();
                if (e.Button.targetGraphic != null)
                    e.Button.targetGraphic.color = selected ? HudTheme.ButtonSelected : HudTheme.ButtonNormal;
            }
            if (_entries.Count > 0)
                _baseline = true;
            _drawer.sizeDelta = new Vector2(Pad * 2f + Mathf.Max(1, shown) * TileW + Mathf.Max(0, shown - 1) * Gap, TileH + Pad * 2f);
        }

        /// <summary>숫자 배지 (보이는 칸만, 펼쳐져 있을 때 <see cref="CountSeconds"/>마다): 0 이하 = 숨김, 10 이상 = "9+".</summary>
        private void RefreshCounts()
        {
            _nextCount = Time.unscaledTime + CountSeconds;
            foreach (var e in _entries)
            {
                if (e.Count == null || e.CountBadge == null)
                    continue;
                int n = e.Shown ? Mathf.Max(0, e.Count()) : 0;
                if (n == e.ShownCount)
                    continue;
                e.ShownCount = n;
                e.CountBadge.SetActive(n > 0);
                if (n > 0)
                    e.CountText.SetText(n > 9 ? "9+" : n.ToString());
            }
        }

        /// <summary>'!' · '새로' 표시와 [관리] 글자 (깜박임 = 밝기 · 굵기, 색에 기대지 않음).</summary>
        private void Blink()
        {
            bool on = Mathf.Repeat(Time.unscaledTime, BlinkSeconds * 2f) < BlinkSeconds;
            int attention = 0, fresh = 0;
            foreach (var e in _entries)
            {
                if (!e.Shown)
                    continue;
                bool alert = e.Attention != null && e.Attention();
                if (alert)
                    attention++;
                else if (e.New)
                    fresh++;
                string badge = alert ? "<b>! 확인</b>" : e.New ? "<b>새로</b>" : "";
                if (e.Badge.text != badge)
                    e.Badge.SetText(badge);
                e.Badge.alpha = alert && !on ? 0.35f : 1f;
            }
            string label;
            if (attention > 0)
                label = on ? "<b>관리  ! 확인</b>" : "관리  ! 확인";
            else if (fresh > 0)
                label = on ? $"<b>관리  새로 {fresh}</b>" : $"관리  새로 {fresh}";
            else
                label = _open ? "관리  ▲" : "관리  ▼";
            if (label != _shownLabel)
            {
                _shownLabel = label;
                _buttonLabel.SetText(label);
                _button.sizeDelta = new Vector2(attention > 0 || fresh > 0 ? 190f : 150f, 44f);
            }
        }

        public void Toggle()
        {
            if (_open)
                Close(sound: true);
            else
                Open();
        }

        private void Open()
        {
            _open = true;
            transform.SetAsLastSibling(); // 연구 · 합성 추적기 위로
            Refresh();
            RefreshCounts(); // 펼치는 순간의 숫자 (그 뒤 0.5초마다)
            _group.blocksRaycasts = true;
            _group.interactable = true;
            _tween.Play();
            _shownLabel = null;
            AudioService.TryPlay(l => l.UiOpen);
        }

        private void Close(bool sound)
        {
            if (!_open)
                return;
            _open = false;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _tween.Hide();
            _shownLabel = null;
            foreach (var e in _entries)
                e.New = false; // 펼쳐서 봤으면 '새로'는 끝
            if (sound)
                AudioService.TryPlay(l => l.UiClose);
        }

        private static void Pick(Entry e) => Open(e); // 패드 바로가기와 같은 길

        private void HandleWindowOpened(object window) => Close(sound: false);
    }
}
