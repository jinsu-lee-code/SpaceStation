using System.Collections.Generic;
using SpaceStation.Audio;
using SpaceStation.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 항성 프리즘 미니게임 "프리즘 빛길 퍼즐" (사용자 결정 2026-12-05, 판 = <see cref="PrismPathPuzzle"/>, 값 = <see cref="StellarPrism"/>):
    /// 씨방 속 둥근 방의 기운 짙은 판을 보고 F = 판 앞에 서서 내려다봄 → 판 = 모듈 지도 (아래 = 앞 정원 · 위 = 뒤 정원), 가운데 큰 프리즘이 네 쪽으로 빛을 냄 →
    /// 수정을 보고 클릭 (또는 스페이스 — 방향키 · WASD로 수정 고르기) = 시계 방향 90° 돌림 → 빛줄기가 판 둘레 정원 받침 넷에 다 닿으면 단계 완료 → 세 단계 →
    /// 돌린 횟수 합 · 최고 기록 (적을수록 좋음 — 단계마다 최소 수도 보임). 다 풀면 꼭대기 해가 반짝 (<see cref="InteriorPrismSunrise.Celebrate"/>).
    /// 그림은 판 위 선 (빛 = 굵고 밝게 · 수정 = 세모 몸 + 굵은 빗면 · 바위 = 팔각 · 받침 = 동그라미 + 글자, 켜지면 겹동그라미 + "닿음") — 색이 아니라 모양 · 굵기 · 글 (색약).
    /// 클릭 = 다시 (끝난 뒤), F · Esc = 내려옴. 평소엔 1단계 처음 판 + 제목 · 최고 기록 (모듈이 꺼지면 꺼짐). 실제 시간.
    /// </summary>
    [DefaultExecutionOrder(-320)] // InteriorMode(-300)보다 먼저: 선 채 누른 F · Esc를 여기서 먼저 씀
    public sealed class InteriorPrismPuzzle : InteriorRoomDisplay
    {
        /// <summary>칸 크기 (판 0.7 m 높이에 받침 줄 포함 9칸).</summary>
        public const float Cell = 0.072f;
        private const float SolvedPause = 2.2f, TurnAnim = 0.16f;
        private static readonly string[] SideLetters = { "앞", "오", "뒤", "왼" };
        private static readonly string[] SideNames = { "별꽃", "미로", "숲", "물길" };
        private static int _best = -1;

        [Tooltip("시작 상자 (판을 덮음 — 보고 F)")]
        [SerializeField] private Collider _start;
        [SerializeField] private Material _lineMaterial;
        [SerializeField] private TMP_FontAsset _font;
        [SerializeField] private InteriorPrismSunrise _sunrise;

        private readonly PrismPathPuzzle _puzzle = new PrismPathPuzzle();
        private readonly List<LineRenderer> _pool = new List<LineRenderer>();
        private readonly Dictionary<Vector2Int, float> _shownAngle = new Dictionary<Vector2Int, float>();
        private int _used;
        private Transform _board;
        private TextMeshPro _leftText, _rightText;
        private TextMeshPro[] _sideText;
        private FirstPersonController _player;
        private bool _standing;
        private int _mountFrame, _standFrame = -1;
        private Vector3 _standPoint;
        private Vector2Int _cursor;
        private Vector2Int _lastAim = new Vector2Int(-99, -99);
        private float _pause;
        private bool _recorded, _lastRecord;
        private int _litBefore;
        private InteriorHintLine _hint;

        public PrismPathPuzzle Puzzle => _puzzle;
        public bool Standing => _standing;
        public static int Best => _best;
        public Vector2Int Cursor => _cursor;

        public void Configure(Collider start, Material line, TMP_FontAsset font, InteriorPrismSunrise sunrise)
        {
            _start = start;
            _lineMaterial = line;
            _font = font;
            _sunrise = sunrise;
        }

        protected override void Refresh()
        {
        }

        private bool Idle => !_standing && (!Polled || Active);

        private void Awake()
        {
            if (_start != null)
            {
                var use = _start.gameObject.AddComponent<InteriorInteractable>();
                use.Tap = true;
                use.Prompt = () => "프리즘 빛길 퍼즐" + (_best < 0 ? "" : $"  <size=80%>(최고 기록 {_best}번 돌림)</size>");
                use.Completed = Mount;
            }
            var b = new GameObject("PrismPuzzleBoard");
            b.transform.SetParent(transform, false);
            b.transform.localPosition = StellarPrism.PuzzleSurface + StellarPrism.PuzzleNormal * 0.002f;
            b.transform.localRotation = Quaternion.LookRotation(-StellarPrism.PuzzleNormal, StellarPrism.PuzzleUp);   // x = 오른쪽 · y = 판 위쪽 · −z = 보는 사람 쪽
            _board = b.transform;
            float margin = (StellarPrism.PuzzleWidth - 9f * Cell) * 0.5f;
            float mid = (StellarPrism.PuzzleWidth - margin) * 0.5f;
            _leftText = BoardText("PrismPuzzleLeft", new Vector2(-mid, 0f), new Vector2(margin - 0.04f, StellarPrism.PuzzleHeight - 0.08f), TextAlignmentOptions.Left);
            _rightText = BoardText("PrismPuzzleRight", new Vector2(mid, 0f), new Vector2(margin - 0.04f, StellarPrism.PuzzleHeight - 0.08f), TextAlignmentOptions.Right);
            _sideText = new TextMeshPro[4];
            for (int k = 0; k < 4; k++)
            {
                _sideText[k] = BoardText("PrismPuzzleSide" + k, Vector2.zero, new Vector2(Cell, Cell), TextAlignmentOptions.Center);
                _sideText[k].enableAutoSizing = false;
                _sideText[k].fontSize = 0.32f;
            }
            _hint = new InteriorHintLine(transform, "PrismPuzzleHint", _font);
            _puzzle.Stop();
            ResetCursor();
        }

        private void OnDisable()
        {
            Release();
            _puzzle.Stop();
            ShowBoard(false);
            _hint?.Show(null);
        }

        private void OnDestroy() => _hint?.Destroy();

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (_player == null)
                _player = FindFirstObjectByType<FirstPersonController>();
            if (_standing && _player != null && !_player.Riding)
                ClearStand();
            if (_standing)
                Controls(dt);
            if (_pause > 0f)
            {
                _pause -= dt;
                if (_pause <= 0f && _puzzle.Running && _puzzle.Solved)
                    NextStage();
            }
            Draw(dt);
            UpdateHint();
        }

        // ---------------- 서기 ----------------

        private void Mount()
        {
            if (_standing || _player == null || Time.frameCount == _standFrame)
                return;
            _standPoint = _player.transform.position;
            _player.RideAt(transform, transform.TransformPoint(StellarPrism.PuzzleStand), FirstPersonController.EyeHeight, transform.eulerAngles.y, StellarPrism.PuzzlePitch);
            _standing = true;
            _mountFrame = Time.frameCount;
            if (_start != null)
                _start.enabled = false;
            Begin();
        }

        private void Begin()
        {
            _puzzle.Begin();
            _recorded = false;
            _pause = 0f;
            _litBefore = _puzzle.LitCount;
            _shownAngle.Clear();
            ResetCursor();
            _lastAim = AimedCell() ?? new Vector2Int(-99, -99);   // 서자마자 보던 칸 (판 가운데 프리즘)으로 고른 수정이 바뀌지 않게 — 시선을 옮길 때만 따라감
            AudioService.TryPlay(l => l.GameStart);
        }

        private void StepDown()
        {
            _standFrame = Time.frameCount;
            Release();
            AudioService.TryPlay(l => l.RideLeave);
        }

        private void Release()
        {
            if (!_standing)
                return;
            ClearStand();
            if (_player != null)
            {
                _player.RideAt(transform, _standPoint, FirstPersonController.EyeHeight, null, 0f);
                _player.Dismount();
            }
        }

        private void ClearStand()
        {
            _standing = false;
            if (_start != null)
                _start.enabled = true;
            _puzzle.Stop();
            _pause = 0f;
            _shownAngle.Clear();
        }

        // ---------------- 조작 ----------------

        private void Controls(float dt)
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !InputGate.EscapeConsumedThisFrame)
            {
                InputGate.ConsumeEscape();
                StepDown();
                return;
            }
            if (Time.frameCount != _mountFrame && KeyBindings.WasPressed(GameAction.Interact))
            {
                StepDown();
                return;
            }
            bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
            if (_puzzle.Finished)
            {
                if (click)
                    Begin();
                return;
            }
            if (!_puzzle.Running || _pause > 0f)
                return;
            // 겨눔: 화면 가운데 시선이 닿는 칸 (시선이 다른 칸으로 옮겨 가면 그 칸을 고름)
            var aim = AimedCell();
            if (aim.HasValue && aim.Value != _lastAim)
                _cursor = aim.Value;
            _lastAim = aim ?? new Vector2Int(-99, -99);
            if (keyboard != null)
            {
                if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
                    MoveCursor(new Vector2Int(-1, 0));
                if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
                    MoveCursor(new Vector2Int(1, 0));
                if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame)
                    MoveCursor(new Vector2Int(0, 1));
                if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)
                    MoveCursor(new Vector2Int(0, -1));
            }
            if (click || (keyboard != null && keyboard.spaceKey.wasPressedThisFrame))
                RotateCursor();
        }

        /// <summary>시선 (화면 가운데)이 닿는 판 칸 (판 밖이면 null).</summary>
        private Vector2Int? AimedCell()
        {
            var cam = Camera.main;
            if (cam == null || _board == null)
                return null;
            var o = _board.InverseTransformPoint(cam.transform.position);
            var d = _board.InverseTransformDirection(cam.transform.forward);
            if (d.z <= 1e-4f)
                return null;
            var hit = o + d * (-o.z / d.z);
            int x = Mathf.FloorToInt(hit.x / Cell + PrismPathPuzzle.Size * 0.5f);
            int y = Mathf.FloorToInt(hit.y / Cell + PrismPathPuzzle.Size * 0.5f);
            if (x < 0 || y < 0 || x >= PrismPathPuzzle.Size || y >= PrismPathPuzzle.Size)
                return null;
            return new Vector2Int(x, y);
        }

        /// <summary>방향키: 그쪽으로 가장 가까운 수정 (곧은 줄 쪽을 먼저).</summary>
        private void MoveCursor(Vector2Int dir)
        {
            Vector2Int? best = null;
            float bestScore = float.MaxValue;
            foreach (var c in _puzzle.Crystals)
            {
                var d = c - _cursor;
                float along = d.x * dir.x + d.y * dir.y;
                if (along <= 0)
                    continue;
                float across = Mathf.Abs(d.x * dir.y - d.y * dir.x);
                float score = along + 2.5f * across;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }
            if (best.HasValue)
            {
                _cursor = best.Value;
                AudioService.TryPlay(l => l.UiClick);
            }
        }

        private void ResetCursor()
        {
            _cursor = _puzzle.Crystals.Count > 0 ? _puzzle.Crystals[0] : new Vector2Int(PrismPathPuzzle.Center, PrismPathPuzzle.Center);
        }

        private void RotateCursor()
        {
            if (!_puzzle.Rotate(_cursor.x, _cursor.y))
                return;
            AudioService.TryPlay(l => l.BuildRotate);
            int lit = _puzzle.LitCount;
            if (lit > _litBefore)
                AudioService.TryPlayNote(l => l.AicoreSynapseNote, lit - 1);   // 받침이 켜질수록 위로 (도 · 레 · 파 · 솔)
            _litBefore = lit;
            if (_puzzle.Solved)
            {
                _pause = SolvedPause;
                AudioService.TryPlay(l => l.GameClear);
            }
        }

        private void NextStage()
        {
            if (_puzzle.Advance())
            {
                Record();
                return;
            }
            _litBefore = _puzzle.LitCount;
            _shownAngle.Clear();
            ResetCursor();
            AudioService.TryPlay(l => l.GameStart);
        }

        private void Record()
        {
            _recorded = true;
            InteriorExperienceMarks.Game("prism-path"); // 연구 화면 ⑧ 체험 기록
            _lastRecord = _best < 0 || _puzzle.TotalTurns < _best;
            if (_lastRecord)
                _best = _puzzle.TotalTurns;
            AudioService.TryPlay(l => _lastRecord ? l.GameRecord : l.GameClear);
            if (_sunrise != null)
                _sunrise.Celebrate();
        }

        // ---------------- 그림 ----------------

        private TextMeshPro BoardText(string name, Vector2 at, Vector2 size, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_board, false);
            go.transform.localPosition = new Vector3(at.x, at.y, -0.003f);
            var text = go.AddComponent<TextMeshPro>();
            if (_font != null)
                text.font = _font;
            text.rectTransform.sizeDelta = size;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.05f;
            text.fontSizeMax = 0.34f;
            text.alignment = align;
            text.color = new Color(0.92f, 0.96f, 1f);
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }

        private void ShowBoard(bool on)
        {
            if (_board != null && _board.gameObject.activeSelf != on)
                _board.gameObject.SetActive(on);
        }

        /// <summary>칸 좌표 (칸 (i, j) 가운데 = (i + 0.5, j + 0.5)) → 판 위 점.</summary>
        private static Vector3 P(Vector2 cell, float lift) => new Vector3((cell.x - PrismPathPuzzle.Size * 0.5f) * Cell, (cell.y - PrismPathPuzzle.Size * 0.5f) * Cell, -lift);

        private LineRenderer Line(float width, Color color, bool loop, float lift, params Vector3[] points)
        {
            LineRenderer line;
            if (_used < _pool.Count)
                line = _pool[_used];
            else
            {
                line = new GameObject("PrismPuzzleLine").AddComponent<LineRenderer>();
                line.transform.SetParent(_board, false);
                line.useWorldSpace = false;
                line.alignment = LineAlignment.TransformZ;
                line.sharedMaterial = _lineMaterial;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.numCapVertices = 2;
                line.numCornerVertices = 2;
                _pool.Add(line);
            }
            _used++;
            line.enabled = true;
            line.loop = loop;
            line.widthMultiplier = width;
            line.startColor = line.endColor = color;
            line.positionCount = points.Length;
            for (int i = 0; i < points.Length; i++)
                line.SetPosition(i, points[i] + Vector3.back * lift);
            return line;
        }

        private static Vector3[] Ring(Vector2 center, float radius, int n, float phase = 0f)
        {
            var pts = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = phase + 2f * Mathf.PI * i / n;
                pts[i] = P(center, 0f) + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
            }
            return pts;
        }

        private void Draw(float dt)
        {
            if (_board == null)
                return;
            bool show = _standing || Idle;
            ShowBoard(show);
            if (!show)
                return;
            _used = 0;
            float t = Time.unscaledTime;
            bool blink = Mathf.Repeat(t, 0.8f) < 0.5f;
            var dim = new Color(0.55f, 0.65f, 0.85f, 0.35f);
            var shape = new Color(0.85f, 0.92f, 1f, 0.85f);
            var bright = new Color(1f, 0.96f, 0.82f, 1f);
            int size = PrismPathPuzzle.Size;
            // 칸 금 (옅게)
            for (int i = 0; i <= size; i++)
            {
                Line(0.0012f, dim, false, 0.0005f, P(new Vector2(i, 0f), 0f), P(new Vector2(i, size), 0f));
                Line(0.0012f, dim, false, 0.0005f, P(new Vector2(0f, i), 0f), P(new Vector2(size, i), 0f));
            }
            for (int x = 0; x < size; x++)
            {
                for (int y = 0; y < size; y++)
                {
                    var c = new Vector2(x + 0.5f, y + 0.5f);
                    switch (_puzzle.At(x, y))
                    {
                        case PrismPathPuzzle.Cell.Rock:
                            Line(0.003f, shape, true, 0.001f, Ring(c, Cell * 0.36f, 8, Mathf.PI / 8f));
                            Line(0.002f, dim, true, 0.001f, Ring(c, Cell * 0.2f, 8, Mathf.PI / 8f));
                            break;
                        case PrismPathPuzzle.Cell.Source:
                            Line(0.004f, bright, true, 0.001f, Ring(c, Cell * 0.42f, 6, Mathf.PI / 6f));
                            Line(0.003f, bright, true, 0.001f, Ring(c, Cell * 0.22f, 6, 0f));
                            break;
                        case PrismPathPuzzle.Cell.Crystal:
                            DrawCrystal(new Vector2Int(x, y), c, dt, shape, bright);
                            break;
                    }
                }
            }
            // 받침 넷 (판 밖 둘레) — 켜지면 겹동그라미 + "닿음"
            for (int k = 0; k < 4; k++)
            {
                var side = (PrismPathPuzzle.Side)k;
                int idx = _puzzle.ReceiverIndex(side);
                var c = side == PrismPathPuzzle.Side.Front ? new Vector2(idx + 0.5f, -0.5f)
                    : side == PrismPathPuzzle.Side.Right ? new Vector2(size + 0.5f, idx + 0.5f)
                    : side == PrismPathPuzzle.Side.Back ? new Vector2(idx + 0.5f, size + 0.5f)
                    : new Vector2(-0.5f, idx + 0.5f);
                bool lit = _puzzle.Lit(side);
                Line(lit ? 0.004f : 0.0025f, lit ? bright : shape, true, 0.001f, Ring(c, Cell * 0.4f, 16));
                if (lit)
                    Line(0.003f, bright, true, 0.001f, Ring(c, Cell * 0.26f, 12));
                var tx = _sideText[k];
                tx.transform.localPosition = P(c, 0.003f);
                if (tx.text != SideLetters[k])
                    tx.SetText(SideLetters[k]);
                tx.color = lit ? bright : shape;
            }
            // 빛줄기 (닿은 줄기 = 굵게, 막힌 줄기 = 가늘게)
            foreach (var beam in _puzzle.Beams)
            {
                if (beam.Points.Count < 2)
                    continue;
                bool reached = beam.Exit.HasValue && _puzzle.ReceiverIndex(beam.Exit.Value) == beam.ExitIndex;
                var pts = new Vector3[beam.Points.Count];
                for (int i = 0; i < pts.Length; i++)
                {
                    var p = beam.Points[i];
                    if (i == pts.Length - 1 && beam.Exit.HasValue && !reached)
                        p = beam.Points[i - 1] + (p - beam.Points[i - 1]).normalized * Mathf.Max(0f, (p - beam.Points[i - 1]).magnitude - 0.5f);   // 받침 없는 변 = 판 끝에서 멈춤
                    pts[i] = P(p, 0f);
                }
                float pulse = 1f + 0.12f * Mathf.Sin(t * 5f);
                Line((reached ? 0.009f : 0.0055f) * pulse, reached ? bright : new Color(1f, 0.92f, 0.7f, 0.8f), false, 0.002f, pts);
            }
            // 고른 칸 (깜빡이는 네모 — 판 중에만)
            if (_standing && _puzzle.Running && _pause <= 0f)
            {
                var c = new Vector2(_cursor.x + 0.5f, _cursor.y + 0.5f);
                float h = Cell * 0.5f;
                var o = P(c, 0f);
                Line(blink ? 0.004f : 0.0025f, bright, true, 0.003f,
                    o + new Vector3(-h, -h, 0f), o + new Vector3(h, -h, 0f), o + new Vector3(h, h, 0f), o + new Vector3(-h, h, 0f));
            }
            for (int i = _used; i < _pool.Count; i++)
                _pool[i].enabled = false;
            DrawTexts();
        }

        /// <summary>수정 = 세모 몸 (빗면 반대쪽 모서리 반 칸) + 굵은 빗면 (빛이 꺾이는 면), 돌릴 때 0.16초 동안 돌아감.</summary>
        private void DrawCrystal(Vector2Int cell, Vector2 c, float dt, Color shape, Color bright)
        {
            float target = -90f * _puzzle.Turn(cell.x, cell.y);
            if (!_shownAngle.TryGetValue(cell, out float shown))
                shown = target;
            float diff = Mathf.DeltaAngle(shown, target);
            shown = Mathf.Abs(diff) < 0.5f ? target : shown + diff * Mathf.Min(1f, dt / TurnAnim * 2.2f);
            _shownAngle[cell] = shown;
            var rot = Quaternion.Euler(0f, 0f, shown);
            float h = Cell * 0.38f;
            var o = P(c, 0f);
            // 방향 0 (빗면이 오른쪽 위) 모양: 몸 모서리 = 왼쪽 아래, 빗면 = 왼쪽 위 → 오른쪽 아래
            var body = o + rot * new Vector3(-h, -h, 0f);
            var a = o + rot * new Vector3(-h, h, 0f);
            var b = o + rot * new Vector3(h, -h, 0f);
            Line(0.0022f, shape, true, 0.0015f, body, a, b);
            Line(0.0055f, bright, false, 0.0018f, a, b);
        }

        private string _leftShown, _rightShown;

        private static void SetText(TextMeshPro text, ref string shown, string value)
        {
            if (value == shown)
                return;
            shown = value;
            text.SetText(value);
        }

        private void DrawTexts()
        {
            if (_leftText == null)
                return;
            if (!_standing)
            {
                SetText(_leftText, ref _leftShown, "프리즘\n빛길 퍼즐\n\n<size=70%>판을 보고 F</size>");
                SetText(_rightText, ref _rightShown, _best < 0 ? "<size=70%>수정을 돌려\n빛을 네 정원\n받침에</size>" : $"<size=70%>최고 기록</size>\n{_best}번");
                return;
            }
            var left = new System.Text.StringBuilder();
            left.Append(_puzzle.Finished ? "다 풀었어요!" : $"단계 {_puzzle.Stage + 1} / {PrismPathPuzzle.Stages}");
            left.Append("\n<size=80%>");
            for (int k = 0; k < 4; k++)
                left.Append('\n').Append(SideLetters[k]).Append(' ').Append(SideNames[k]).Append(_puzzle.Lit((PrismPathPuzzle.Side)k) ? " 닿음" : "");
            left.Append("</size>");
            SetText(_leftText, ref _leftShown, left.ToString());
            if (_puzzle.Finished)
                SetText(_rightText, ref _rightShown, $"<size=70%>합계</size>\n{_puzzle.TotalTurns}번\n<size=70%>" + (_lastRecord ? "최고 기록!" : $"최고 {_best}번") + "</size>");
            else
                SetText(_rightText, ref _rightShown, $"<size=70%>돌린 횟수</size>\n{_puzzle.Turns}\n<size=62%>최소 {PrismPathPuzzle.Par[_puzzle.Stage]}\n합계 {_puzzle.TotalTurns}</size>");
        }

        // ---------------- 안내 ----------------

        private void UpdateHint()
        {
            if (!_standing)
            {
                _hint.Show(null);
                return;
            }
            string f = KeyBindings.Label(GameAction.Interact);
            if (_puzzle.Finished)
            {
                _hint.Show($"세 단계 합계 {_puzzle.TotalTurns}번 돌림  ·  " + (_lastRecord ? "최고 기록!" : $"최고 {_best}번") + "\n<size=80%>"
                    + SpaceStation.UI.ExperienceHints.Keys(("클릭", "다시"), (f + " · Esc", "체험 종료")) + "</size>");
                return;
            }
            if (_pause > 0f)
            {
                _hint.Show($"단계 {_puzzle.Stage + 1} 완료!  ·  {_puzzle.Turns}번 돌림 (최소 {PrismPathPuzzle.Par[_puzzle.Stage]})");
                return;
            }
            _hint.Show($"빛줄기를 네 정원 받침에  ·  닿음 {_puzzle.LitCount} / 4  ·  돌린 횟수 {_puzzle.Turns}\n<size=80%>"
                + SpaceStation.UI.ExperienceHints.Keys(("클릭 · 스페이스", "수정 돌리기"), ("방향키", "고르기"), (f + " · Esc", "체험 종료")) + "</size>");
        }
    }
}
