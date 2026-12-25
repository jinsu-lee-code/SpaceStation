using System.Collections.Generic;
using System.Text;
using SpaceStation.Audio;
using SpaceStation.Building;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Settings;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// Phase 9 튜토리얼 화면: 왼쪽 위 목표 카드(단계·설명·진행 체크·상태) + 눌러야 할 HUD 위치에 깜빡이는 테두리.
    /// 진행 판정은 <see cref="TutorialRunner"/>(시뮬레이션), 여기서는 카메라 조작·배속을 알리고 보여 주기만 한다.
    /// 튜토리얼을 끝내거나 건너뛰면 설정 "다음 새 게임에서 튜토리얼"을 끈다.
    /// 내용은 코드로 만든다 (씬에는 참조만 연결된 빈 오브젝트).
    /// </summary>
    public sealed class TutorialView : MonoBehaviour
    {
        [SerializeField] private StationController _station;
        [SerializeField] private BuildController _build;
        [SerializeField] private BuildMenu _buildMenu;
        [SerializeField] private SelectionActionsPanel _selectionPanel;
        [SerializeField] private SimulationClock _clock;
        [SerializeField] private OrbitCameraController _camera;
        [SerializeField] private RectTransform _resourcePanel;
        [SerializeField] private RectTransform _timePanel;
        [SerializeField] private TMP_FontAsset _font;
        [SerializeField] private Sprite _fillSprite;
        [SerializeField] private Sprite _frameSprite;
        [SerializeField] private Sprite _buttonSprite;
        [Tooltip("11-15 테크 홀로그램 (없으면 5-8 기본 모양)")]
        [SerializeField] private HoloArt _holoArt;
        [SerializeField] private float _cardWidth = 380f;
        [SerializeField] private float _cardTop = -72f;
        [SerializeField] private float _completedFlashSeconds = 1.6f;
        [SerializeField] private float _supplyMessageSeconds = 5f;
        [SerializeField] private float _skipConfirmSeconds = 3f;
        [Tooltip("11-18 내부에 있을 때 카드를 이만큼 내림 (왼쪽 위 방 이름 · 사고/부탁 표시 줄 아래로)")]
        [SerializeField] private float _insideDrop = 60f;
        [Tooltip("11-18 연구 진행 표시(왼쪽 위, 카드와 같은 자리) 아래로 비켜 설 때 띄울 간격")]
        [SerializeField] private float _researchGap = 12f;
        [Tooltip("11-18 내부에서 튜토리얼을 끝내면 완료 카드를 이 시간 뒤 닫음 (마우스가 잠겨 [닫기]를 못 누름)")]
        [SerializeField] private float _insideFinishedSeconds = 12f;
        [Tooltip("13-6a 카드를 오른쪽 자원 패널 바로 아래에 붙임 (왼쪽 위 [관리] 메뉴와 겹치지 않게, 타이쿤판 씬이 켬). 끄면 왼쪽 위")]
        [SerializeField] private bool _dockUnderResources;
        [Tooltip("자원 패널 아래 간격")]
        [SerializeField] private float _dockGap = 10f;

        /// <summary>합본: 모드마다 카드 자리 (캠페인 = 왼쪽 위 · 엔드리스 = 자원 패널 아래, <see cref="CombinedModeScene"/>가 Start 전에 정함).</summary>
        public bool UnderResources { get => _dockUnderResources; set => _dockUnderResources = value; }

        private HoloUi _ui;
        private ResearchPanel _research;
        private StationSimulation _sim;
        private TutorialRunner _runner;
        private TutorialRunner _watched;

        private RectTransform _card;
        private CanvasGroup _group;
        private UiTween _tween;
        private Image _cardFrame;
        private TMP_Text _header;
        private TMP_Text _title;
        private TMP_Text _body;
        private TMP_Text _checklist;
        private TMP_Text _status;
        private Button _skipButton;
        private TMP_Text _skipLabel;
        private Button _stepButton;
        private const string SkipLabel = "튜토리얼 끝내기";
        private Button _closeButton;
        private RectTransform _frameA;
        private RectTransform _frameB;

        private bool _finished;
        private float _finishedAt;
        private float _flashUntil = -1f;
        private string _flashText;
        private float _supplyUntil = -1f;
        private string _supplyText;
        private float _skipConfirmUntil = -1f;

        // 카메라 누적량
        private bool _cameraSampled;
        private float _lastYaw, _lastPitch, _lastDistance;
        private Vector3 _lastFocus;
        private float _rotated, _zoomed, _moved;

        private readonly StringBuilder _sb = new StringBuilder();
        private readonly List<string> _lines = new List<string>();
        private readonly HashSet<ModuleData> _seen = new HashSet<ModuleData>();

        private void Start()
        {
            _sim = _station != null ? _station.Simulation : null;
            if (_sim == null)
            {
                gameObject.SetActive(false);
                return;
            }
            _ui = HoloUi.For(_holoArt, _font, _fillSprite, _frameSprite, _buttonSprite);
            _research = FindFirstObjectByType<ResearchPanel>(); // 11-18 연구 진행 표시와 겹치지 않게 (한 번만 찾음)
            BuildCard();
            HudNotices.RegisterAbove(_card); // 2026-12-06 4번 검증 (사용자 고른 B1): 알림 카드 · 1인칭 작은 지도가 튜토리얼 카드 아래로 비킴 (카드 글을 가렸음)
            _frameA = CreateHighlight("HighlightA");
            _frameB = CreateHighlight("HighlightB");
            _tween.HideNow();
            Bind(_sim.Tutorial);
        }

        /// <summary>
        /// 진행 중인 튜토리얼에 카드를 붙임. 13-4: 처음에 없었거나 끝난 뒤 새 튜토리얼(서사판 내부 안내 등)이 시작되면 그것에 다시 붙는다
        /// (<see cref="_watched"/>로 매 프레임 확인). 진행 중이 아니면 이전 카드(완료 카드)를 그대로 둔다.
        /// </summary>
        private void Bind(TutorialRunner runner)
        {
            _watched = runner;
            if (runner == null || !runner.Active)
                return;
            Unbind();
            _runner = runner;
            _runner.StepCompleted += HandleStepCompleted;
            _runner.StepChanged += HandleStepChanged;
            _runner.Supplied += HandleSupplied;
            _runner.Finished += HandleFinished;
            _finished = false;
            _flashUntil = _supplyUntil = _skipConfirmUntil = -1f;
            _skipLabel.SetText(SkipLabel);
            _cameraSampled = false;
            _rotated = _zoomed = _moved = 0f;
            _checklist.gameObject.SetActive(true);
            _skipButton.gameObject.SetActive(true);
            _stepButton.gameObject.SetActive(true);
            _closeButton.gameObject.SetActive(false);
            _tween.Play(restart: true);
            Refresh();
        }

        private void Unbind()
        {
            if (_runner == null)
                return;
            _runner.StepCompleted -= HandleStepCompleted;
            _runner.StepChanged -= HandleStepChanged;
            _runner.Supplied -= HandleSupplied;
            _runner.Finished -= HandleFinished;
            _runner = null;
        }

        private void OnDestroy()
        {
            Unbind();
            if (_card != null)
                HudNotices.UnregisterAbove(_card);
        }

        // ---------------- 만들기 ----------------

        private void BuildCard()
        {
            _card = HoloUi.Rect("TutorialCard", transform);
            var corner = _dockUnderResources ? new Vector2(1f, 1f) : new Vector2(0f, 1f); // 기본 왼쪽 (오른쪽은 자원 패널) · 13-6a 자원 패널 아래
            _card.anchorMin = _card.anchorMax = _card.pivot = corner;
            _card.anchoredPosition = _dockUnderResources ? new Vector2(-16f, _cardTop) : new Vector2(16f, _cardTop);
            _ui.Panel(_card.gameObject, HudTheme.PanelFill, HudTheme.Accent);
            _cardFrame = _card.Find("Frame").GetComponent<Image>();
            HoloUi.Decorative((RectTransform)_cardFrame.transform); // 테두리는 세로 배치에서 빼고 카드 전체를 덮음
            _group = _card.gameObject.AddComponent<CanvasGroup>();
            var layout = _card.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(18, 18, 14, 14);
            layout.spacing = 8f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = _card.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _card.sizeDelta = new Vector2(_cardWidth, 0f);

            _header = _ui.Label(_card, "", HudTheme.SmallSize, TextAlignmentOptions.Left);
            _title = _ui.Label(_card, "", HudTheme.TitleSize, TextAlignmentOptions.Left, wrap: true);
            _title.fontStyle = FontStyles.Bold;
            _body = _ui.Label(_card, "", 17f, TextAlignmentOptions.TopLeft, wrap: true);
            _checklist = _ui.Label(_card, "", 17f, TextAlignmentOptions.TopLeft, wrap: true);
            _status = _ui.Label(_card, "", HudTheme.SmallSize, TextAlignmentOptions.TopLeft, wrap: true);

            var buttons = HoloUi.Rect("Buttons", _card);
            buttons.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            // 2026-12-06 4번 검증 (사용자 고른 A1): [이 단계 넘기기] [튜토리얼 끝내기] 단추 둘 — 하나뿐이던 [건너뛰기]는 남은 단계를 통째로 껐음
            _skipButton = _ui.Button(buttons, SkipLabel, HudTheme.SmallSize, HandleSkipClicked);
            var srt = (RectTransform)_skipButton.transform;
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(1f, 0.5f);
            srt.anchoredPosition = Vector2.zero;
            srt.sizeDelta = new Vector2(168f, 32f);
            _skipLabel = _skipButton.GetComponentInChildren<TMP_Text>();
            _stepButton = _ui.Button(buttons, "이 단계 넘기기", HudTheme.SmallSize, HandleStepSkipClicked);
            var prt = (RectTransform)_stepButton.transform;
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(1f, 0.5f);
            prt.anchoredPosition = new Vector2(-176f, 0f);
            prt.sizeDelta = new Vector2(150f, 32f);
            _closeButton = _ui.Button(buttons, "닫기", HudTheme.BodySize, HandleCloseClicked);
            var crt = (RectTransform)_closeButton.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1f, 0.5f);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = new Vector2(120f, 32f);
            _closeButton.gameObject.SetActive(false);

            HoloGlitch.Add(_card, _holoArt);
            _tween = new UiTween(_card, _group, new Vector2(_dockUnderResources ? 30f : -30f, 0f), 0.25f, 0.2f, glitch: true);
        }

        private RectTransform CreateHighlight(string name)
        {
            var rt = HoloUi.Rect(name, transform);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = _frameSprite;
            img.type = Image.Type.Sliced;
            img.color = HudTheme.ButtonWarning;
            img.raycastTarget = false;
            rt.gameObject.SetActive(false);
            return rt;
        }

        // ---------------- 매 프레임 ----------------

        private void Update()
        {
            if (_tween == null)
                return;
            if (_sim.Tutorial != _watched)
                Bind(_sim.Tutorial);
            _tween.Update();
            if (_runner == null)
                return;
            if (_sim.Session.IsGameOver)
            {
                HideHighlights();
                if (_tween.Visible)
                    _tween.Hide();
                return;
            }
            var self = (RectTransform)transform;
            if (_dockUnderResources)
                DockUnderResources(self);
            else
            {
                // 내부: 방 이름 · 사고/부탁 표시 줄 아래로 / 바깥: 연구 진행 표시(카드와 같은 왼쪽 위, 줄 수만큼 늘어남) 아래로
                float researchHeight = _research != null ? _research.TrackerHeight : 0f;
                float down = _runner.InsideInterior ? _insideDrop : researchHeight > 0f ? researchHeight + _researchGap : 0f;
                var drop = new Vector2(0f, -Mathf.Round(down));
                if (self.anchoredPosition != drop)
                    self.anchoredPosition = drop;
            }
            if (_finished)
            {
                if (_runner.InsideInterior && _tween.Visible && Time.unscaledTime > _finishedAt + _insideFinishedSeconds)
                    _tween.Hide();
                return;
            }
            TrackCamera();
            if (_clock != null && !_clock.Clock.IsPaused)
                _runner.ReportSpeed(_clock.Clock.Speed);
            if (_skipConfirmUntil > 0f && Time.unscaledTime > _skipConfirmUntil)
            {
                _skipConfirmUntil = -1f;
                _skipLabel.SetText(SkipLabel);
            }
            Refresh();
        }

        private readonly Vector3[] _corners = new Vector3[4];

        /// <summary>
        /// 13-6a: 카드 오른쪽 위를 자원 패널 오른쪽 아래 모서리 바로 아래에 (패널 높이가 바뀌면 따라감).
        /// 자원 패널이 안 보이면(내부 일시정지로 숨김 등) 오른쪽 위에서 내부 표시 줄만큼 내림.
        /// 내부에서도 패널이 보이면(시간이 흐르는 기본 설정) 패널 아래에 붙인다 — 2026-10-19 내부에서 카드가 패널을 덮던 문제.
        /// 카드 자리는 등장 효과(UiTween)가 쓰므로 왼쪽 위 방식처럼 이 뷰 전체를 옮긴다.
        /// </summary>
        private void DockUnderResources(RectTransform self)
        {
            var home = new Vector2(-16f, _cardTop); // BuildCard의 카드 자리 (오른쪽 위 기준)
            Vector2 target;
            if (_resourcePanel != null && _resourcePanel.gameObject.activeInHierarchy)
            {
                _resourcePanel.GetWorldCorners(_corners);
                var p = (Vector2)self.InverseTransformPoint(_corners[3]) + self.anchoredPosition; // 자원 패널 오른쪽 아래 (이 뷰를 옮기기 전 좌표)
                var r = self.rect;
                target = new Vector2(p.x - r.xMax, p.y - r.yMax - _dockGap);
                float width = Mathf.Round(Mathf.Max(_cardWidth, self.InverseTransformPoint(_corners[3]).x - self.InverseTransformPoint(_corners[0]).x));
                if (!Mathf.Approximately(_card.sizeDelta.x, width))
                    _card.sizeDelta = new Vector2(width, _card.sizeDelta.y); // 폭도 자원 패널에 맞춤 (높이는 내용대로)
            }
            else
                target = new Vector2(home.x, home.y - (_runner.InsideInterior ? _insideDrop : 0f));
            // 합본 (사용자 확인 2026-12-06): 1인칭 작은 X-레이 지도도 자원 창 바로 아래 오른쪽이라 카드와 겹쳤음 → 지도가 보이면 지도 (방 이름 줄까지) 아래로
            var map = SpaceStation.Interior.InteriorXRayMap.VisibleSmallBottom;
            if (map != null)
            {
                map.GetWorldCorners(_corners);
                float below = ((Vector2)self.InverseTransformPoint(_corners[0]) + self.anchoredPosition).y - self.rect.yMax - _dockGap;
                if (below < target.y)
                    target.y = below;
            }
            var offset = new Vector2(Mathf.Round(target.x - home.x), Mathf.Round(target.y - home.y));
            if (self.anchoredPosition != offset)
                self.anchoredPosition = offset;
        }

        private void LateUpdate()
        {
            if (_finished || _runner == null || !_runner.Active)
            {
                HideHighlights();
                return;
            }
            var step = _runner.Current;
            RectTransform a = null, b = null;
            if (step != null)
            {
                a = BuildTarget(step);
                switch (step.Highlight)
                {
                    case TutorialHighlight.Resources: b = _resourcePanel; break;
                    case TutorialHighlight.TimeControl: b = _timePanel; break;
                    case TutorialHighlight.Repair: b = _selectionPanel != null ? _selectionPanel.RepairButtonIfShown : null; break;
                    case TutorialHighlight.Maintain: b = _selectionPanel != null ? _selectionPanel.MaintainButtonIfShown : null; break;
                    case TutorialHighlight.Enter: b = _selectionPanel != null ? _selectionPanel.EnterButtonIfShown : null; break;
                }
                if (TutorialRunner.NeedsInside(step.Goal) && !_runner.InsideInterior && _selectionPanel != null)
                    b = _selectionPanel.EnterButtonIfShown; // 내부 단계 중 밖으로 나왔으면 다시 들어가기
            }
            float pulse = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.5f));
            Follow(_frameA, a, pulse);
            Follow(_frameB, b, pulse);
            var c = HudTheme.Accent;
            _cardFrame.color = new Color(c.r, c.g, c.b, _runner.HoldsTime ? pulse : 1f);
        }

        /// <summary>건설 단계: 다음 모듈의 탭(다른 분류를 보고 있으면) → 버튼. 이미 고른 상태면 강조 없음.</summary>
        private RectTransform BuildTarget(TutorialStep step)
        {
            var next = _runner.NextModule(step);
            if (next == null || _buildMenu == null || _build == null || _build.Selected == next)
                return null;
            return _build.Category != next.Category ? _buildMenu.FindTab(next.Category) : _buildMenu.FindButton(next);
        }

        private void Follow(RectTransform frame, RectTransform target, float alpha)
        {
            bool on = target != null && target.gameObject.activeInHierarchy;
            if (frame.gameObject.activeSelf != on)
                frame.gameObject.SetActive(on);
            if (!on)
                return;
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            var parent = (RectTransform)frame.parent;
            Vector2 min = parent.InverseTransformPoint(corners[0]);
            Vector2 max = parent.InverseTransformPoint(corners[2]);
            const float pad = 6f;
            frame.localPosition = (min + max) * 0.5f;
            frame.sizeDelta = new Vector2(max.x - min.x + pad * 2f, max.y - min.y + pad * 2f);
            frame.SetAsLastSibling();
            var img = frame.GetComponent<Image>();
            var c = HudTheme.ButtonWarning;
            img.color = new Color(c.r, c.g, c.b, alpha);
        }

        private void HideHighlights()
        {
            if (_frameA != null && _frameA.gameObject.activeSelf)
                _frameA.gameObject.SetActive(false);
            if (_frameB != null && _frameB.gameObject.activeSelf)
                _frameB.gameObject.SetActive(false);
        }

        private void TrackCamera()
        {
            var rig = _camera != null ? _camera.Rig : null;
            if (rig == null)
                return;
            if (!_cameraSampled)
            {
                _cameraSampled = true;
                Sample(rig);
                return;
            }
            _rotated += Mathf.Abs(Mathf.DeltaAngle(_lastYaw, rig.Yaw)) + Mathf.Abs(rig.Pitch - _lastPitch);
            _zoomed += Mathf.Abs(rig.Distance - _lastDistance);
            _moved += (rig.Focus - _lastFocus).magnitude;
            Sample(rig);
            var data = _runner.Data;
            var use = TutorialRunner.CameraUse.None;
            if (_rotated >= data.CameraRotateDegrees) use |= TutorialRunner.CameraUse.Rotate;
            if (_zoomed >= data.CameraZoomDistance) use |= TutorialRunner.CameraUse.Zoom;
            if (_moved >= data.CameraMoveDistance) use |= TutorialRunner.CameraUse.Move;
            if (use != TutorialRunner.CameraUse.None)
                _runner.ReportCamera(use);
        }

        private void Sample(OrbitCameraRig rig)
        {
            _lastYaw = rig.Yaw;
            _lastPitch = rig.Pitch;
            _lastDistance = rig.Distance;
            _lastFocus = rig.Focus;
        }

        // ---------------- 내용 ----------------

        private void Refresh()
        {
            if (_finished)
                return;
            var step = _runner.Current;
            if (step == null)
                return;
            _header.SetText($"<color={HudTheme.AccentHex}>{_runner.Data.HeaderLabel} {_runner.StepIndex + 1}/{_runner.StepCount}</color>");
            _title.SetText(step.Title);
            _body.SetText(step.Body);
            _checklist.SetText(Checklist(step));
            _status.SetText(Status(step));
        }

        private static string Check(bool done, string text) =>
            done ? $"<color={HudTheme.GreenHex}>■ {text}</color>" : $"<color={HudText.Muted}>□</color> {text}";

        private string Checklist(TutorialStep step)
        {
            _lines.Clear();
            switch (step.Goal)
            {
                case TutorialGoal.Camera:
                    var done = _runner.CameraDone;
                    _lines.Add(Check((done & TutorialRunner.CameraUse.Rotate) != 0, $"회전: {KeyBindings.Label(GameAction.CameraYawLeft)} {KeyBindings.Label(GameAction.CameraYawRight)} 또는 마우스 가운데 버튼 드래그")); // 2026-12-06 4번 검증 판 0: 가운데 버튼이 없으면 막힘
                    _lines.Add(Check((done & TutorialRunner.CameraUse.Zoom) != 0, "확대/축소: 마우스 휠"));
                    _lines.Add(Check((done & TutorialRunner.CameraUse.Move) != 0, $"이동: {KeyBindings.Label(GameAction.CameraForward)} {KeyBindings.Label(GameAction.CameraLeft)} " +
                                                                                     $"{KeyBindings.Label(GameAction.CameraBack)} {KeyBindings.Label(GameAction.CameraRight)} 또는 Shift+가운데 드래그"));
                    break;
                case TutorialGoal.Build:
                    _seen.Clear();
                    foreach (var m in step.Modules)
                    {
                        if (m == null || _seen.Contains(m))
                            continue;
                        _seen.Add(m);
                        int need = TutorialRunner.Required(step, m); // 11-18: 같은 모듈 여러 개 (태양광 2)
                        int n = _runner.CountActive(m);
                        _lines.Add(Check(n >= need, $"{m.DisplayName} 건설 ({Mathf.Min(n, need)}/{need})"));
                    }
                    break;
                case TutorialGoal.Maintain:
                    var target = _runner.MaintainTarget;
                    string name = target != null && target.Data != null ? target.Data.DisplayName : "낡은 모듈";
                    bool maintained = _runner.IsComplete(step);
                    _lines.Add(Check(maintained, $"{name} 정비: 클릭 후 [정비] 또는 {KeyBindings.Label(GameAction.Maintain)}"));
                    break;
                case TutorialGoal.SurviveNight:
                    _lines.Add(Check(_runner.SpeedUsed, $"배속 {_runner.Data.RequiredSpeed:0}x 이상: " +
                                                         $"{KeyBindings.Label(GameAction.Speed2)} 또는 오른쪽 위 버튼"));
                    var day = _sim.DayNight;
                    float t = _sim.ElapsedSeconds;
                    int left = Mathf.CeilToInt(day.TimeUntilPhaseChange(t));
                    string clock = $"{left / 60}:{left % 60:00}";
                    _lines.Add(Check(_runner.NightsPassed > 0, day.IsDay(t) ? $"밤 한 번 넘기기 (밤까지 {clock})" : $"밤 한 번 넘기기 (아침까지 {clock})"));
                    break;
                case TutorialGoal.Repair:
                    if (!_runner.MeteorFired)
                    {
                        int eta = Mathf.Max(0, Mathf.CeilToInt(_runner.Data.MeteorDelay - _runner.StepElapsed));
                        _lines.Add($"{HudTheme.Icon("warning")} <color={HudText.Orange}>운석 접근 중 · {SpaceStation.Core.TimeText.Clock(eta)}</color>");
                    }
                    else
                    {
                        int damaged = 0, repairing = 0;
                        foreach (var info in _sim.Damage.DamagedModules)
                        {
                            damaged++;
                            if (info.IsRepairing || info.IsQueued)
                                repairing++;
                        }
                        _lines.Add(Check(damaged == repairing, $"파손 모듈 수리 시작 ({repairing}/{damaged}): 클릭 후 [수리] 또는 {KeyBindings.Label(GameAction.Repair)}"));
                        _lines.Add(Check(damaged == 0, "수리 완료까지 기다리기"));
                    }
                    break;
                case TutorialGoal.EnterInterior:
                    _lines.Add(Check(_runner.InsideInterior, $"모듈 클릭 후 [들어가기] 또는 {KeyBindings.Label(GameAction.EnterInterior)}"));
                    break;
                case TutorialGoal.InteriorPad:
                    _lines.Add(Check(false, $"{KeyBindings.Label(GameAction.Pad)}: 패드 들기"));
                    break;
                case TutorialGoal.InteriorRequest:
                    _lines.Add(Check(false, "부탁한 주민 찾아가기 (방 이름 아래 표시 · 패드 지도)"));
                    _lines.Add(Check(false, $"말풍선의 부탁 들어주기 ({KeyBindings.Label(GameAction.Interact)})"));
                    break;
                case TutorialGoal.InteriorIncident:
                    _lines.Add(Check(false, $"말풍선 안내대로 사고 처리하기 ({KeyBindings.Label(GameAction.Interact)} 길게)"));
                    break;
                case TutorialGoal.OpenEnvironmentMap: // M-121
                    _lines.Add(Check(false, $"열 · 방사선 지도 열기: {KeyBindings.Label(GameAction.HeatMap)}"));
                    break;
                // M-51 합성 안내
                case TutorialGoal.OpenRecipes:
                    _lines.Add(Check(false, $"합성 창 열기: {KeyBindings.Label(GameAction.Recipes)} 또는 왼쪽 위 [관리] → [합성]"));
                    break;
                case TutorialGoal.PlaceSynthesis:
                    _lines.Add(Check(false, "레시피 고르기 · 재료와 규격 모양 확인"));
                    _lines.Add(Check(false, "[위치 지정] 누르기"));
                    break;
                case TutorialGoal.StartSynthesis:
                    _lines.Add(Check(false, "재료 모듈이 규격 칸을 빈틈없이 채운 자리 클릭"));
                    _lines.Add($"<color={HudText.Muted}>{KeyBindings.Label(GameAction.Rotate)} 회전 · 우클릭 취소 · 비용과 합성 시간은 창에 표시</color>");
                    break;
            }
            return string.Join("\n", _lines);
        }

        private string Status(TutorialStep step)
        {
            _sb.Clear();
            if (_flashUntil > Time.unscaledTime)
                _sb.Append($"<color={HudTheme.GreenHex}><b>{_flashText}</b></color>\n");
            if (_runner.HoldsTime)
                _sb.Append($"<color={HudText.Orange}><b>밤이 오기 전에 배터리까지 지어야 합니다 · 그때까지 시간이 멈춰 있습니다</b></color>\n");
            if (TutorialRunner.NeedsInside(step.Goal) && !_runner.InsideInterior)
                _sb.Append($"<color={HudText.Orange}><b>밖으로 나왔습니다 · 모듈을 클릭하고 {KeyBindings.Label(GameAction.EnterInterior)}로 다시 들어가세요</b></color>\n");
            if (_supplyUntil > Time.unscaledTime)
                _sb.Append($"<color={HudTheme.GreenHex}>{_supplyText}</color>\n");
            else
            {
                var cost = _runner.NextCost(step);
                if (cost != null && !_sim.Resources.CanAfford(cost))
                {
                    int eta = Mathf.Max(0, Mathf.CeilToInt(_runner.Data.SupplyDelay - _runner.ShortageElapsed));
                    _sb.Append($"<color={HudText.Yellow}>자원이 모자랍니다 · {SpaceStation.Core.TimeText.Clock(eta)} 뒤 보급선이 부족분을 가져옵니다</color>\n");
                }
            }
            if (step.Goal == TutorialGoal.Build && _build != null)
            {
                var next = _runner.NextModule(step);
                if (next != null && _build.Selected == next)
                    _sb.Append($"<color={HudText.Muted}>정거장에 붙여 놓으세요 · {KeyBindings.Label(GameAction.Rotate)} 회전 · 우클릭 취소</color>\n");
            }
            if (_sb.Length > 0 && _sb[_sb.Length - 1] == '\n')
                _sb.Length--;
            _status.gameObject.SetActive(_sb.Length > 0);
            return _sb.ToString();
        }

        // ---------------- 이벤트 ----------------

        private void HandleStepCompleted(int index)
        {
            bool skipped = _runner.LastStepSkipped;
            _flashText = skipped ? $"넘김: {_runner.Data.Steps[index].Title}" : $"★ 완료: {_runner.Data.Steps[index].Title}";
            _flashUntil = Time.unscaledTime + _completedFlashSeconds;
            if (!skipped)
                AudioService.TryPlay(l => l.EventPositive);
            _tween.Play(restart: true);
        }

        /// <summary>11-18: 운석 단계가 시작되면 1배속으로 (바로 앞 단계에서 4배속을 배워 실제 15초 만에 번지기 시작했었음).</summary>
        private void HandleStepChanged(int index)
        {
            if (_selectionPanel != null)
                _selectionPanel.MarkDirty(); // 11-18 단계마다 허용 조작이 바뀜 (이미 고른 모듈의 [들어가기] 등)
            var step = _runner.Current;
            if (step != null && step.Goal == TutorialGoal.Repair && _clock != null)
                _clock.SetSpeedPreset(0);
        }

        private void HandleSupplied(IReadOnlyList<ResourceAmount> amounts)
        {
            _sb.Clear();
            _sb.Append("보급선 도착 ·");
            foreach (var a in amounts)
                _sb.Append($" {HudTheme.Icon(a.Type)}{HudText.ResourceName(a.Type)} +{a.Amount:0}");
            _supplyText = _sb.ToString();
            _supplyUntil = Time.unscaledTime + _supplyMessageSeconds;
        }

        private void HandleSkipClicked()
        {
            if (_skipConfirmUntil < 0f)
            {
                _skipConfirmUntil = Time.unscaledTime + _skipConfirmSeconds;
                int left = Mathf.Max(0, _runner.StepCount - _runner.StepIndex);
                _skipLabel.SetText($"남은 {left}단계 끄기 · 한 번 더");
                return;
            }
            _runner.Skip();
        }

        /// <summary>[이 단계 넘기기]: 지금 단계만 넘김 (확인 없이 — 되돌릴 일이 작음).</summary>
        private void HandleStepSkipClicked()
        {
            _skipConfirmUntil = -1f;
            _skipLabel.SetText(SkipLabel);
            _runner.SkipStep();
        }

        private void HandleFinished(bool skipped)
        {
            if (!_runner.Data.Free) // M-51 막지 않는 안내(서사판 4장 합성)는 "다음 새 게임에서 튜토리얼" 설정과 무관
                GameSettings.TutorialPending = false;
            _finished = true;
            _finishedAt = Time.unscaledTime;
            HideHighlights();
            if (_selectionPanel != null)
                _selectionPanel.MarkDirty();
            if (skipped)
            {
                _tween.Hide();
                return;
            }
            AudioService.TryPlay(l => l.EventPositive);
            var data = _runner.Data;
            _header.SetText($"<color={HudTheme.AccentHex}>{data.HeaderLabel} 완료</color>");
            if (!string.IsNullOrEmpty(data.FinishTitle)) // 13-4 판별 완료 문구
            {
                _title.SetText(data.FinishTitle);
                _body.SetText(data.FinishBody ?? "");
            }
            else
            {
                _title.SetText("이제 정거장은 당신의 것입니다");
                _body.SetText("지금부터 운석·태양 폭풍 같은 무작위 이벤트가 찾아오고, 모듈도 시간이 지나며 낡습니다 (노란 표시가 뜨면 정비).\n" +
                              "자원 표시가 빨갛게 줄면 생명 유지 모듈을 더 지으세요. 거주자를 늘려 정거장 등급을 올리고, 연구(" + KeyBindings.Label(GameAction.Research) + ")로 새 기술을 여세요.\n" +
                              $"내부에서는 주민 부탁을 들어주면 만족도가 오르고, 사고를 제때 막지 못하면 손실이 생깁니다 ({KeyBindings.Label(GameAction.EnterInterior)} 들어가기).\n" +
                              $"<color={HudText.Muted}>목표: 대형 정거장 (오른쪽 위 등급 표시)</color>");
            }
            _checklist.gameObject.SetActive(false);
            _status.gameObject.SetActive(false);
            _skipButton.gameObject.SetActive(false);
            _stepButton.gameObject.SetActive(false);
            _closeButton.gameObject.SetActive(true);
            _tween.Play(restart: true);
        }

        private void HandleCloseClicked()
        {
            _tween.Hide();
        }
    }
}
