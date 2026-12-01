using System;
using System.Collections.Generic;
using SpaceStation.Building;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Settings;
using SpaceStation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceStation.Interior
{
    /// <summary>11-12 휴대 패드 연출 수치 (InteriorMode 인스펙터).</summary>
    [Serializable]
    public sealed class InteriorPadTuning
    {
        [Tooltip("패드 모델 (Blender BlenderWork/Pad/pad_builder.py → SM_InteriorPad.fbx, 화면이 −z = 눈 쪽)")]
        public GameObject Model;
        [Tooltip("모델 화면 크기 (m) · 화면 앞면의 z (pad_builder.py SCREEN_W · SCREEN_H · −SCREEN_Y)")]
        public Vector2 ScreenSize = new Vector2(0.214f, 0.134f);
        public float ScreenZ = -0.0095f;
        [Tooltip("눈 기준 위치 · 회전: 든 자세 (화면 아래 오른쪽, 위쪽이 눈 쪽으로 기울어짐)")]
        public Vector3 HeldPosition = new Vector3(0.075f, -0.09f, 0.25f);   // 위 가장자리까지 0.3m 안 — 벽(몸 충돌 반지름 0.3m)에 묻히지 않음
        public Vector3 HeldEuler = new Vector3(24f, -8f, 3f);
        [Tooltip("내린 자세 (화면 밖 아래)")]
        public Vector3 LoweredPosition = new Vector3(0.1f, -0.45f, 0.22f);
        public Vector3 LoweredEuler = new Vector3(60f, -10f, 5f);
        [Tooltip("확대 자세 (화면 아래쪽에 눕혀 들고, 위 빈 곳에 홀로그램 모형)")]
        public Vector3 ZoomPosition = new Vector3(0f, -0.052f, 0.27f); // 패드 화면 전체가 시야(세로 60°) 안 — 0.2m 앞이면 아래쪽(쪽 넘김 · 알림)이 잘렸음
        public Vector3 ZoomEuler = new Vector3(28f, 0f, 0f);
        [Tooltip("들기 · 확대 걸리는 시간 (초)")]
        public float RaiseSeconds = 0.28f;
        public float ZoomSeconds = 0.22f;

        [Header("11-13 홀로그램 모형")]
        [Tooltip("모듈 모형 메시 묶음 (메뉴 SpaceStation/Interior/Wire Pad가 구움)")]
        public PadHoloSet Holo;
        [Tooltip("홀로그램 면 · 선 재질 (URP Particles/Unlit 가산)")]
        public Material HoloFill;
        public Material HoloLine;
        [Tooltip("투사기 위치 (패드 기준 — 위 가장자리 센서 바)")]
        public Vector3 HoloAnchor = new Vector3(0f, 0.094f, -0.002f);
        [Tooltip("모형 가로 · 세로 최대 크기 (m, 확대 상태)")]
        public float HoloFootprint = 0.12f;
        [Tooltip("투사기에서 모형 바닥까지 높이 (m, 확대 상태) — 패드 화면을 가리지 않게")]
        public float HoloLift = 0.08f;
        [Tooltip("모형을 보는 사람 쪽으로 기울이는 각 (도)")]
        public float HoloTilt = 55f;
        [Tooltip("발광 세기 (Bloom과 함께)")]
        public float HoloGlow = 1.4f;

        [Header("모듈 색 (분류 = 차가운 색만 — 노랑 · 주황 · 빨강 · 초록은 바깥처럼 효율 · 파손 · 인접 효과 뜻으로만)")]
        public Color Core = new Color(0.86f, 0.97f, 1f);
        public Color Power = new Color(0.36f, 0.62f, 1f);
        public Color Life = new Color(0.3f, 0.95f, 0.88f);
        public Color Industry = new Color(0.74f, 0.6f, 1f);
        public Color Defense = new Color(0.64f, 0.74f, 0.88f);
        public Color Inactive = new Color(0.38f, 0.4f, 0.44f);
        public Color Damaged = new Color(1f, 0.28f, 0.24f);
        [Tooltip("지금 내부에 없는 방 (갈 수 없음)의 밝기")]
        [Range(0f, 1f)] public float Unreachable = 0.45f;
    }

    /// <summary>
    /// 11-12 휴대 패드: M으로 손에 든 패드를 올리고 내림 (든 채 걷기 · 둘러보기 자유), 든 상태에서 배속 순환 키(기본 Tab)로 화면을 확대해 조작
    /// (커서 풀림 · 걷기 멈춤), 다시 Tab · Esc로 축소. 고른 모듈 정보 · 수리 · 정비 · 재건축(<see cref="SelectionActionsPanel.Describe"/> 공용)
    /// + 빠른 이동 + 건설 탭.
    /// 2026-12-01 사용자 결정 (패드 바로가기): 연구 · 주민 탭 (패드 안 목록)을 지우고, 아래 바로가기 줄 = 바깥 [관리] 메뉴 칸 그대로 (<see cref="PadShortcuts"/>,
    /// 판마다 등록된 것) → 누르면 · 확대 중 창 키 (연구 T · 주민 Y · 합성 K · 정책 O · 외부 접촉 U …)를 누르면 바깥과 같은 창을 엶 (연구 = 새 연구 화면 화면 가득).
    /// 창이 열린 동안 (<see cref="HudLauncher.AnyOpen"/>): 패드는 창 뒤로 치우고 패드 키 · 걷기 · 시점을 쉼, 커서 풀림, 창 키 (Esc 포함)는 창 몫 (<see cref="InputGate.WindowFocus"/>),
    /// 닫히면 그 전 상태 (들림 · 확대 · 탭) 그대로.
    /// 11-13: 패드 위 3D 홀로그램 모형(<see cref="PadHologram"/>)이 지도 — 지금 층 모듈을 실제 모양으로, 확대 중 모형을 클릭해 고름.
    /// 화면은 홀로그램 테마(<see cref="HoloUi"/> · <see cref="HoloFx"/> 진하게): 고른 모듈 썸네일 카드 · 분류 · 상태 꼬리표.
    /// 패드는 본 카메라로 그림 — URP 겹침 카메라는 월드 캔버스 UI를 그리지 않았음. 든 자세는 눈에서 0.3m 안(몸 충돌 반지름)이라 벽에 묻히지 않음. Esc는 내부 나가기(<see cref="InteriorMode"/>)보다 먼저.
    /// </summary>
    [DefaultExecutionOrder(-310)]
    public sealed class InteriorPad : MonoBehaviour
    {
        private const float CanvasWidth = 856f;
        /// <summary>바로가기 줄 아래 끝 (화면 아래 끝에서 — 알림 줄 위 구분선 58 + 틈) · 높이 (2026-12-01).</summary>
        private const float ShortcutBottom = 72f, ShortcutHeight = 46f;

        public sealed class Context
        {
            public StationController Station;
            public ModuleSelectionController Selection;
            public SelectionActionsPanel Actions;
            public Camera Main;
            public FirstPersonController Player;
            public InteriorBuilder Builder;
            public Vector3 Origin;
            public Func<InteriorLayout> Layout;
            public Func<ModuleInstance> CurrentRoom;
            public Action<ModuleInstance> Travel;
            public TMP_FontAsset Font;
            public Sprite Fill;
            /// <summary>11-13 홀로그램 테마 아트 (없으면 Font · Fill만으로 단순하게).</summary>
            public HoloArt Art;
            public InteriorPadTuning Tuning;
            /// <summary>11-14 건설 탭 모듈 목록 (바깥 건설 메뉴와 같은 목록 — BuildController.BuildableModules).</summary>
            public IReadOnlyList<ModuleData> Buildable;
            /// <summary>11-17 ③ 이 방에 걸린 주민 요청 수 (홀로그램 표시).</summary>
            public Func<ModuleInstance, int> RequestCount;
            /// <summary>11-17 ④ 이 방의 진행 중 내부 사고 수 (홀로그램 표시).</summary>
            public Func<ModuleInstance, int> IncidentCount;
        }

        private Context _c;
        private InteriorPadTuning _t;
        private Transform _pad;
        private float _raise;    // 0 내림 · 1 듦
        private float _zoom;     // 0 든 자세 · 1 확대
        private bool _wantRaise;
        private bool _wantZoom;

        // 홀로그램 모형
        private PadHologram _holo;
        private Transform _holoAnchor;
        private readonly List<PadMapCell> _cells = new List<PadMapCell>();
        private readonly HashSet<ModuleInstance> _floorModules = new HashSet<ModuleInstance>();
        private List<int> _floors = new List<int>();
        private int _floor = int.MinValue;
        private bool _followFloor = true;

        // UI
        private HoloFx _fx;
        private CanvasGroup _group;
        private TMP_Text _header;
        private TMP_Text _floorLabel;
        private Image _thumb;
        private TMP_Text _thumbEmpty;
        private TMP_Text _name;
        private TMP_Text _category;
        private TMP_Text _status;
        private Image _categoryBack, _statusBack;
        private TMP_Text _info;
        private TMP_Text _message;
        private TMP_Text _hint;
        private Button _repair, _maintain, _rebuild, _travel, _floorUp, _floorDown;
        private TMP_Text _repairLabel, _maintainLabel, _rebuildLabel, _travelLabel;
        // 탭: 관리 · 건설(11-14). 연구 · 주민 (옛 패드 안 화면)은 2026-12-01부터 아래 바로가기 줄 = 바깥 창 그대로
        private enum PadTab { Manage, Build }
        private PadTab _tab = PadTab.Manage;
        private HoloUi _ui;
        private RectTransform _manageRoot, _buildRoot;
        private Button _tabManage, _tabBuild, _demolish;
        private TMP_Text _demolishLabel;
        private PadBuild _build;
        private bool BuildMode => _tab == PadTab.Build;
        // 2026-12-01 바로가기 줄 (바깥 [관리] 메뉴 칸 그대로 — PadShortcuts) · 바깥 창이 덮은 동안 (PadCover)
        private RectTransform _shortcutRow;
        private TMP_Text _shortcutCaption;
        private readonly List<HudLauncher.Entry> _shortcuts = new List<HudLauncher.Entry>();
        private readonly List<(Button Button, TMP_Text Label, string Shown)> _shortcutButtons = new List<(Button, TMP_Text, string)>();
        private readonly PadCover _cover = new PadCover();
        private float _nextRefresh;
        private bool _dirty = true;
        private float _messageUntil;
        private ModuleInstance _shown;

        public bool IsRaised => _wantRaise;
        public bool IsZoomed => _wantZoom;

        /// <summary>바깥 관리 창 (연구 화면 · 주민 · 정책 …)이 1인칭 화면을 덮은 동안 (이번 프레임 패드가 먼저 봄 — 내부 모드가 F · Esc 나가기 · 화면 글을 쉼).</summary>
        public bool Covered => _cover.Covered;

        public static InteriorPad Create(Transform parent, Context context)
        {
            var go = new GameObject("InteriorPad");
            go.transform.SetParent(parent, false);
            var pad = go.AddComponent<InteriorPad>();
            pad._c = context;
            pad._t = context.Tuning ?? new InteriorPadTuning();
            pad.Build();
            return pad;
        }

        private void Build()
        {
            _pad = new GameObject("Pad").transform;
            _pad.SetParent(_c.Player.Eye, false);
            if (_t.Model != null)
            {
                var model = Instantiate(_t.Model, _pad, false);
                model.name = "PadModel";
            }
            BuildCanvas();
            _holoAnchor = new GameObject("HoloAnchor").transform;
            _holoAnchor.SetParent(_pad, false);
            _holoAnchor.localPosition = _t.HoloAnchor;
            if (_t.Holo != null && _t.HoloFill != null && _t.HoloLine != null)
            {
                _holo = PadHologram.Create(_holoAnchor, new PadHologram.Settings
                {
                    Set = _t.Holo,
                    Fill = _t.HoloFill,
                    Line = _t.HoloLine,
                    Font = _c.Art != null && _c.Art.Font != null ? _c.Art.Font : _c.Font,
                    Art = _c.Art,
                    Footprint = _t.HoloFootprint,
                    Glow = _t.HoloGlow,
                    Tilt = _t.HoloTilt,
                    Lift = _t.HoloLift,
                });
                _holo.transform.SetParent(transform, true);
                _holo.ColorOf = ModuleColor;
                _holo.Describe = m =>
                {
                    var (status, color) = Status(m);
                    string category = m == _c.Station.Simulation.Core ? "코어" : m.Data != null ? m.Data.Category.DisplayName() : "";
                    int crates = InteriorSupply.CountIn(_c.Station.Simulation, m);
                    string crateText = crates > 0 ? $"  ·  <color=#FFC752>보급 상자 {crates}</color>" : "";
                    int requests = _c.RequestCount != null ? _c.RequestCount(m) : 0;
                    string requestText = requests > 0 ? $"  ·  <color=#FF9CC8>주민 요청 {requests}</color>" : "";
                    bool incident = _c.IncidentCount != null && _c.IncidentCount(m) > 0;
                    string incidentText = incident ? "  ·  <color=#FF6A3D>사고 발생</color>" : "";
                    return $"{category}  ·  <color=#{ColorUtility.ToHtmlStringRGB(color)}>{status}</color>{incidentText}{crateText}{requestText}";
                };
                _holo.CrateCount = m => InteriorSupply.CountIn(_c.Station.Simulation, m); // 11-17 ②
                _holo.RequestCount = _c.RequestCount; // 11-17 ③
                _holo.IncidentCount = _c.IncidentCount; // 11-17 ④
                _holo.gameObject.SetActive(false);
                _build = new PadBuild(_ui, _buildRoot, CanvasWidth, _c.Station, _c.Buildable, _holo, _c.Main,
                    (text, failed) => { if (failed) ShowFailure(text); else ShowMessage(text); });
            }
            else
                _tabBuild.gameObject.SetActive(false); // 모형이 없으면 지을 자리를 고를 수 없음
            // 2026-12-01: 연구 · 주민은 패드 안에 따로 만들지 않음 — 아래 바로가기 줄이 바깥 창을 그대로 엶 (RefreshShortcuts)
            SetTab(PadTab.Manage);
            RefreshShortcuts();
            ApplyPose();
            _pad.gameObject.SetActive(false);
            if (_c.Actions != null)
            {
                _c.Actions.ActionDone += ShowMessage;
                _c.Actions.ActionFailed += ShowFailure;
            }
        }

        private void OnDestroy()
        {
            if (_c == null)
                return;
            if (_c.Actions != null)
            {
                _c.Actions.ActionDone -= ShowMessage;
                _c.Actions.ActionFailed -= ShowFailure;
            }

            if (_c.Player != null)
                _c.Player.Frozen = false;
            InputGate.WindowFocus = false; // 창이 덮은 채 나감 (사라진 방 · 결과 화면) — 창은 바깥에서 그대로 열려 있음
            if (_pad != null)
                Destroy(_pad.gameObject);
        }


        // ---------------- 입력 · 상태 ----------------

        private void Update()
        {
            // 2026-12-01 패드 바로가기: 바깥 관리 창 (연구 화면 · 주민 · 정책 …)이 덮은 동안 = 패드 키 · 걷기 · 시점 쉼 (Esc · 창 키는 창 몫), 닫히면 그 전 상태로
            if (_cover.Update(HudLauncher.AnyOpen))
                ApplyCover();
            if (!PadShortcuts.FirstPersonKeys(_cover.Covered))
                return;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (_wantZoom && keyboard.escapeKey.wasPressedThisFrame)
                {
                    InputGate.ConsumeEscape(); // 내부 나가기보다 먼저
                    if (_build != null && _build.Cancel())
                    {
                        // 건설 탭의 고른 모듈 먼저 취소
                    }
                    else if (GameSettings.PadDirectZoom)
                        Lower(); // 바로 확대 설정: 축소 단계 없이 내림
                    else
                        SetZoom(false);
                }
                else if (KeyBindings.WasPressed(GameAction.Pad))
                {
                    if (_wantRaise)
                        Lower();
                    else
                    {
                        Raise();
                        if (GameSettings.PadDirectZoom)
                            SetZoom(true);
                    }
                }
                else if (_wantRaise && KeyBindings.WasPressed(GameAction.SpeedCycle))
                {
                    if (_wantZoom && GameSettings.PadDirectZoom)
                        Lower();
                    else
                        SetZoom(!_wantZoom);
                }
                else if (_wantZoom)
                    HandleShortcuts(); // 바깥과 같은 키 (확대 중만 — 들고 걸을 때 F는 해치). 내부에선 InputGate.Blocked가 늘 켜져 있어 그 조건은 보지 않음
            }

            // 11-16 피드백 (사용자 결정): 마우스 휠 = 홀로그램 확대(위) · 축소(아래), 층 바꾸기 = E(위층) · Q(아래층). 확대 중에만 (모형은 그때만 보임)
            var wheel = Mouse.current;
            if (_wantZoom && wheel != null && _holo != null)
            {
                float scroll = wheel.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    _holo.ZoomBy(scroll > 0f ? 1.15f : 1f / 1.15f);
            }
            if (_wantZoom && keyboard != null)
            {
                if (keyboard.eKey.wasPressedThisFrame)
                    ChangeFloor(1);
                else if (keyboard.qKey.wasPressedThisFrame)
                    ChangeFloor(-1);
            }

            float dt = Time.unscaledDeltaTime;
            _raise =Mathf.MoveTowards(_raise, _wantRaise ? 1f : 0f, dt / Mathf.Max(0.01f, _t.RaiseSeconds));
            _zoom = Mathf.MoveTowards(_zoom, _wantZoom ? 1f : 0f, dt / Mathf.Max(0.01f, _t.ZoomSeconds));
            if (!_wantRaise && _raise <= 0f && _pad.gameObject.activeSelf)
            {
                _pad.gameObject.SetActive(false);
                if (_holo != null)
                    _holo.gameObject.SetActive(false);
                SpaceStation.Audio.AudioService.SetRideLoop(l => l.PadHoloLoop, 0f);
            }
            if (!_pad.gameObject.activeSelf)
                return;
            ApplyPose();

            bool refresh = _dirty || Time.unscaledTime >= _nextRefresh;
            if (refresh)
            {
                _nextRefresh = Time.unscaledTime + 0.4f;
                _dirty = false;
                RefreshFloor();
                RefreshInfo();
                RefreshShortcuts(); // 바로가기 줄 (칸이 새로 열림 · '!' · 숫자)
            }
            UpdateHologram();
            if (BuildMode && _wantZoom && _zoom > 0.95f)
                _build.Tick(EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(), refresh);
            if (_message != null && _messageUntil > 0f && Time.unscaledTime > _messageUntil)
            {
                _messageUntil = 0f;
                _message.SetText(string.Empty);
            }
        }

        public void Raise()
        {
            if (_wantRaise)
                return;
            _wantRaise = true;
            _pad.gameObject.SetActive(true);
            _followFloor = true;
            var current = _c.CurrentRoom();
            _c.Selection.Select(current); // 처음엔 지금 있는 방
            _dirty = true;
            // 2026-11-26 홀로그램 패드 켜짐 (창 열기 0.6을 빌려 쓰던 자리, SOUND_LIST_NEW 4-2) — 한 동작 = 소리 하나: 위 Select가 부른 모듈 고르기 소리 (창 열기 0.7, GameAudio)는 멈춤
            var audio = SpaceStation.Audio.AudioService.Instance;
            if (audio != null && audio.Library != null)
                audio.StopStartedThisFrame(audio.Library.UiOpen);
            SpaceStation.Audio.AudioService.TryPlay(l => l.PadRaise);
        }

        public void Lower()
        {
            if (!_wantRaise)
                return;
            SetZoom(false);
            _wantRaise = false;
            _c.Selection.Select(null);
            SpaceStation.Audio.AudioService.TryPlay(l => l.PadLower);   // 2026-11-26 꺼짐 (창 닫기 0.6 대신)
        }

        /// <summary>화면 확대 / 축소 (든 상태에서만).</summary>
        public void SetZoom(bool on)
        {
            if (on && !_wantRaise)
                return;
            if (_wantZoom == on)
                return;
            _wantZoom = on;
            _c.Player.Frozen = on;
            Cursor.lockState = on ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = on;
            _group.interactable = on;
            _group.blocksRaycasts = on;
            if (_holo != null)
                _holo.Hover = null;
            _dirty = true;
            RefreshHint();
        }

        /// <summary>
        /// 2026-12-01 바깥 관리 창이 덮음 · 걷힘 (<see cref="PadShortcuts"/> 규칙): 덮은 동안 = 패드 · 모형을 창 뒤로 치우고 걷기 · 시점 멈춤 · 커서 풀림 ·
        /// 창 키 허용 (<see cref="InputGate.WindowFocus"/>). 걷히면 들림 · 확대 · 탭은 건드리지 않았으므로 그 상태의 커서 · 멈춤 · 모습으로 돌아감.
        /// </summary>
        private void ApplyCover()
        {
            bool covered = _cover.Covered;
            InputGate.WindowFocus = covered;
            _c.Player.Frozen = PadShortcuts.PlayerFrozen(covered, _wantZoom);
            bool free = PadShortcuts.CursorFree(covered, _wantZoom);
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
            _group.interactable = !covered && _wantZoom;
            _group.blocksRaycasts = !covered && _wantZoom;
            _pad.gameObject.SetActive(PadShortcuts.PadShown(covered, _wantRaise, _raise));
            if (_holo != null)
            {
                _holo.Hover = null;
                _holo.gameObject.SetActive(!covered && _zoom > 0.001f);
            }
            if (covered)
            {
                SpaceStation.Audio.AudioService.SetRideLoop(l => l.PadHoloLoop, 0f); // 모형 웅 (걷히면 UpdateHologram이 다시 켬)
                return;
            }
            _dirty = true;
            RefreshHint();
            if (_fx != null && _pad.gameObject.activeSelf)
                _fx.Replay();
        }

        private void ApplyPose()
        {
            float r = Smooth(_raise), z = Smooth(_zoom);
            var held = Vector3.Lerp(_t.LoweredPosition, _t.HeldPosition, r);
            var heldRot = Quaternion.Slerp(Quaternion.Euler(_t.LoweredEuler), Quaternion.Euler(_t.HeldEuler), r);
            _pad.localPosition = Vector3.Lerp(held, _t.ZoomPosition, z);
            _pad.localRotation = Quaternion.Slerp(heldRot, Quaternion.Euler(_t.ZoomEuler), z);
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        // ---------------- 이동 ----------------

        private void TravelSelected()
        {
            var module = _c.Selection.Selected;
            if (module == null || !CanTravel(module))
                return;
            SetZoom(false);
            _followFloor = true;
            _c.Travel(module);
        }

        private bool CanTravel(ModuleInstance module)
        {
            var layout = _c.Layout();
            return module != null && layout != null && layout.Contains(module) && module != _c.CurrentRoom();
        }

        private void ShowMessage(string text)
        {
            if (_message == null)
                return;
            _message.SetText(HudText.BigIcons(text));
            _message.color = HoloUi.TextColor;
            _messageUntil = Time.unscaledTime + 4f;
            _dirty = true;
        }

        private void ShowFailure(string text)
        {
            ShowMessage(text);
            if (_message != null)
                _message.color = HudTheme.Negative;
        }

        // ---------------- 화면 만들기 ----------------

        private void BuildCanvas()
        {
            float scale = _t.ScreenSize.x / CanvasWidth;
            float height = _t.ScreenSize.y / scale;
            var canvasGo = new GameObject("PadScreen", typeof(RectTransform));
            canvasGo.transform.SetParent(_pad, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = _c.Main;
            canvasGo.AddComponent<GraphicRaycaster>();
            var rt = (RectTransform)canvasGo.transform;
            rt.sizeDelta = new Vector2(CanvasWidth, height);
            rt.localScale = Vector3.one * scale;
            rt.localPosition = new Vector3(0f, 0f, _t.ScreenZ - 0.0008f);
            rt.localRotation = Quaternion.identity;
            _group = canvasGo.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;

            var ui = _c.Art != null ? new HoloUi(_c.Art) : new HoloUi(_c.Font, _c.Fill, _c.Fill, _c.Fill);
            ui.PanelLine = false; // 패널 안을 지나가는 빛줄기도 글자 뒤를 지나며 일렁여 보여서 뺌 (11-16 피드백)
            ui.InlineKeys = true; // 키 표시 = 글 끝 작은 글자 (오른쪽 위 배지 상자는 작은 버튼에서 지저분했음, 11-16 피드백)
            _fx = ui.Screen(rt, 1f, HudTheme.HoloDeep); // 패드 = 진하게
            // 11-16 피드백: 작은 글자 뒤로 주사선이 흐르면 가로줄이 글자를 지나가며 일렁여 보였음 → 주사선은 멈추고 깜박임은 약하게
            // (스캔 띠는 부드러운 그러데이션이라 그대로)
            _fx.ScanSpeed = 0f;
            // 11-16 피드백 2: 그래도 일렁임 재발 — 프레임 비교로 확인한 원인은 3.4초마다 글자 뒤를 지나는 스캔 띠(띠만 옮겨도 글자 테두리가 바뀜)와
            // 촘촘한 주사선 바탕의 깜박임 → 패드는 띠를 내용이 바뀔 때만 한 번, 깜박임 없음 (HoloFx를 끄면 두 프레임 차이 0)
            _fx.Flicker = 0f;
            _fx.IdleSweep = false;
            var accent = HudTheme.Accent;
            var low = new Color(accent.r, accent.g, accent.b, 0.35f);

            // 위: 위치 · 층
            var tag = ui.Label(rt, $"<color={HudTheme.AccentHex}><b>//</b> STATION PAD</color>  <color={HudTheme.MutedHex}>현재 위치</color>", 13f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(tag.rectTransform, new Vector2(18f, -8f), new Vector2(420f, 20f));
            _header = ui.Label(rt, "", 26f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(_header.rectTransform, new Vector2(18f, -26f), new Vector2(270f, 34f));
            _header.overflowMode = TextOverflowModes.Ellipsis;
            HoloUi.Glow(tag, 0.4f);
            HoloUi.Glow(_header, 0.6f);
            HoloChroma.Add(_header);
            // 탭: 관리 · 건설(11-14) — 연구 · 주민 등 바깥 창은 아래 바로가기 줄 (2026-12-01)
            _tabManage = Tab(ui, rt, "관리", 0, PadTab.Manage);
            _tabBuild = Tab(ui, rt, "건설", 1, PadTab.Build);
            _floorDown = ui.TechButton(rt, "▼ (Q)", 16f, () => ChangeFloor(-1)); // 키는 화살표 옆 작은 글자로
            HoloUi.Place((RectTransform)_floorDown.transform, new Vector2(CanvasWidth - 228f, -14f), new Vector2(42f, 38f));
            _floorLabel = ui.Label(rt, "", 19f, TextAlignmentOptions.Center);
            HoloUi.Place(_floorLabel.rectTransform, new Vector2(CanvasWidth - 182f, -10f), new Vector2(116f, 46f));
            HoloUi.Glow(_floorLabel, 0.5f);
            _floorUp = ui.TechButton(rt, "▲ (E)", 16f, () => ChangeFloor(1));
            HoloUi.Place((RectTransform)_floorUp.transform, new Vector2(CanvasWidth - 62f, -14f), new Vector2(42f, 38f));
            HoloUi.Divider(rt, new Vector2(16f, -64f), CanvasWidth - 32f, low);

            // 탭 내용: 관리(아래 요소들) · 건설(PadBuild가 채움)
            _ui = ui;
            var m = HoloUi.Rect("Manage", rt);
            HoloUi.Stretch(m);
            _manageRoot = m;
            _buildRoot = HoloUi.Rect("Build", rt);
            HoloUi.Stretch(_buildRoot);

            // 왼쪽: 고른 모듈 카드 (썸네일 · 이름 · 분류 · 상태)
            const float cx = 16f, cw = 280f;
            var thumbBox = HoloUi.Rect("ThumbBox", m);
            HoloUi.Place(thumbBox, new Vector2(cx, -76f), new Vector2(cw, 168f));
            ui.TechPanel(thumbBox.gameObject, new Color(0.03f, 0.12f, 0.17f, 0.95f), new Color(accent.r, accent.g, accent.b, 0.9f), "MODULE", 0.45f);
            var thumbRt = HoloUi.Rect("Thumb", thumbBox);
            HoloUi.Stretch(thumbRt, new Vector2(14f, 10f), new Vector2(-14f, -24f));
            _thumb = thumbRt.gameObject.AddComponent<Image>();
            _thumb.preserveAspect = true;
            _thumb.raycastTarget = false;
            _thumbEmpty = ui.Label(thumbBox, "", 15f, TextAlignmentOptions.Center, wrap: true);
            HoloUi.Stretch(_thumbEmpty.rectTransform, new Vector2(16f, 10f), new Vector2(-16f, -10f));
            _thumbEmpty.color = HoloUi.MutedColor;
            _name = ui.Label(m, "", 23f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(_name.rectTransform, new Vector2(cx, -252f), new Vector2(cw, 34f));
            HoloUi.Glow(_name, 0.6f);
            HoloChroma.Add(_name);
            _category = ui.Chip(m, "", accent, 14f);
            HoloUi.Place((RectTransform)_category.transform.parent, new Vector2(cx, -292f), new Vector2(84f, 28f));
            _categoryBack = _category.transform.parent.GetComponent<Image>();
            _status = ui.Chip(m, "", HudTheme.Positive, 14f);
            HoloUi.Place((RectTransform)_status.transform.parent, new Vector2(cx + 92f, -292f), new Vector2(cw - 92f, 28f));
            _statusBack = _status.transform.parent.GetComponent<Image>();

            // 오른쪽: 정보 · 조작
            float x = cx + cw + 18f, w = CanvasWidth - x - 16f;
            var infoBg = HoloUi.Rect("InfoBack", m);
            HoloUi.Place(infoBg, new Vector2(x, -76f), new Vector2(w, 168f));
            ui.TechPanel(infoBg.gameObject, new Color(0.03f, 0.1f, 0.15f, 0.85f), new Color(accent.r, accent.g, accent.b, 0.7f), "STATUS", 0.2f);
            _info = ui.Label(infoBg, "", 16f, TextAlignmentOptions.TopLeft, wrap: true);
            HoloUi.Stretch(_info.rectTransform, new Vector2(16f, 8f), new Vector2(-16f, -26f));
            _info.overflowMode = TextOverflowModes.Ellipsis;

            float bw = (w - 18f) / 4f, by = -256f;
            _repair = ui.TechButton(m, "수리", 14f, () => Act(a => a.RepairSelected()));
            HoloUi.Place((RectTransform)_repair.transform, new Vector2(x, by), new Vector2(bw, 54f));
            _maintain = ui.TechButton(m, "정비", 14f, () => Act(a => a.MaintainSelected()));
            HoloUi.Place((RectTransform)_maintain.transform, new Vector2(x + bw + 6f, by), new Vector2(bw, 54f));
            _rebuild = ui.TechButton(m, "재건축", 14f, () => Act(a => a.RebuildSelected()));
            HoloUi.Place((RectTransform)_rebuild.transform, new Vector2(x + (bw + 6f) * 2f, by), new Vector2(bw, 54f));
            _demolish = ui.TechButton(m, "철거", 14f, DemolishSelected); // 11-14
            HoloUi.Place((RectTransform)_demolish.transform, new Vector2(x + (bw + 6f) * 3f, by), new Vector2(bw, 54f));
            _repairLabel = _repair.GetComponentInChildren<TMP_Text>();
            _maintainLabel = _maintain.GetComponentInChildren<TMP_Text>();
            _rebuildLabel = _rebuild.GetComponentInChildren<TMP_Text>();
            _demolishLabel = _demolish.GetComponentInChildren<TMP_Text>();
            _travel = ui.TechButton(m, "이 방으로 이동", 17f, TravelSelected);
            HoloUi.Place((RectTransform)_travel.transform, new Vector2(x, by - 62f), new Vector2(w, 44f));
            _travelLabel = _travel.GetComponentInChildren<TMP_Text>();

            // 2026-12-01 바로가기 줄 (모든 탭 아래 · 알림 줄 위): 바깥 [관리] 메뉴 칸 그대로 → 바깥과 같은 창
            float rowTop = -height + ShortcutBottom + ShortcutHeight;
            _shortcutCaption = ui.Label(rt, $"<color={HudTheme.AccentHex}><b>//</b> 관리 메뉴</color>  <color={HudTheme.MutedHex}>바깥과 같은 창이 화면에 뜸</color>", 13f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(_shortcutCaption.rectTransform, new Vector2(18f, rowTop + 22f), new Vector2(CanvasWidth - 36f, 20f));
            _shortcutRow = HoloUi.Rect("Shortcuts", rt);
            HoloUi.Place(_shortcutRow, new Vector2(16f, rowTop), new Vector2(CanvasWidth - 32f, ShortcutHeight));

            // 아래: 알림 · 키 안내
            HoloUi.Divider(rt, new Vector2(16f, -height + 58f), CanvasWidth - 32f, low);
            _message = ui.Label(rt, "", 15f, TextAlignmentOptions.MidlineLeft, wrap: true);
            HoloUi.Place(_message.rectTransform, new Vector2(18f, -height + 52f), new Vector2(CanvasWidth * 0.55f, 40f));
            _hint = ui.Label(rt, "", 14f, TextAlignmentOptions.MidlineRight);
            HoloUi.Place(_hint.rectTransform, new Vector2(CanvasWidth * 0.5f, -height + 46f), new Vector2(CanvasWidth * 0.5f - 34f, 26f)); // 오른쪽 끝 둥근 모서리에 잘리지 않게
            _hint.color = HoloUi.MutedColor;
            KeyBindings.Changed += RefreshHint;
            RefreshHint();
        }

        private void OnDisable()
        {
            KeyBindings.Changed -= RefreshHint;
            SpaceStation.Audio.AudioService.SetRideLoop(l => l.PadHoloLoop, 0f);   // 내부를 나가며 꺼짐 (모형 웅)
        }

        private void RefreshHint()
        {
            if (_hint == null)
                return;
            string zoomKey = KeyBindings.Label(GameAction.SpeedCycle);
            string lead = _tab == PadTab.Build ? $"클릭 건설   {KeyBindings.Label(GameAction.Rotate)} 회전   Q/E 층   휠 확대·축소   "
                : _tab == PadTab.Manage ? "클릭 고르기   Q/E 층   휠 확대·축소   " : "";
            _hint.SetText(_wantZoom
                ? lead +
                  (GameSettings.PadDirectZoom
                    ? $"{zoomKey} · Esc · {KeyBindings.Label(GameAction.Pad)} 닫기"
                    : $"{zoomKey} · Esc 축소   {KeyBindings.Label(GameAction.Pad)} 내리기")
                : $"{zoomKey} 확대 (홀로그램 지도)   {KeyBindings.Label(GameAction.Pad)} 내리기");
        }

        /// <summary>
        /// 확대 중 단축키: 바로가기 줄 칸의 창 키 (연구 T · 주민 Y · 합성 K · 정책 O · 외부 접촉 U … 판마다 메뉴에 등록된 것) = 바깥과 같은 창을 엶 (2026-12-01),
        /// 관리 탭에서 수리 · 정비 · 재건축 · 수리 대기 취소 · 철거(고른 모듈). 바깥 선택 패널 · 창과 같은 키.
        /// </summary>
        private void HandleShortcuts()
        {
            var window = PadShortcuts.ByShortcut(_shortcuts, KeyBindings.WasPressed);
            if (window != null)
                HudLauncher.Open(window); // 창이 덮는 것은 다음 프레임 처음에 봄 (이번 프레임 창 Update는 같은 키로 다시 닫지 않음 — 아직 WindowFocus 아님)
            else if (_tab != PadTab.Manage)
                return; // 건설 탭에선 R = 회전 (PadBuild)
            else if (KeyBindings.WasPressed(GameAction.Demolish) || KeyBindings.WasPressed(GameAction.DemolishAlt))
                DemolishSelected();
            else if (KeyBindings.WasPressed(GameAction.Repair))
                Act(a => a.RepairSelected());
            else if (KeyBindings.WasPressed(GameAction.Maintain))
                Act(a => a.MaintainSelected());
            else if (KeyBindings.WasPressed(GameAction.Rebuild))
                Act(a => a.RebuildSelected());
            else if (KeyBindings.WasPressed(GameAction.CancelRepair))
                Act(a => a.CancelRepairSelected());
        }

        private Button Tab(HoloUi ui, RectTransform parent, string label, int index, PadTab tab)
        {
            var b = ui.TechButton(parent, label, 15f, () => SetTab(tab));
            HoloUi.Place((RectTransform)b.transform, new Vector2(296f + index * 82f, -14f), new Vector2(78f, 38f));
            return b;
        }

        /// <summary>
        /// 2026-12-01 바로가기 줄: 바깥 [관리] 메뉴에 지금 보이는 칸마다 단추 하나 (같은 순서 · 같은 이름 · 고를 것 "!" · 숫자 · 창 키).
        /// 칸이 새로 열리면 단추가 늘고 줄 너비를 나눠 씀. 글은 바뀔 때만 다시 씀 (단추가 " (T)"를 글 끝 작은 키 글자로 옮김).
        /// </summary>
        private void RefreshShortcuts()
        {
            if (_shortcutRow == null)
                return;
            PadShortcuts.Shown(HudLauncher.Entries, _shortcuts);
            int n = _shortcuts.Count;
            while (_shortcutButtons.Count < n)
            {
                int index = _shortcutButtons.Count;
                var b = _ui.TechButton(_shortcutRow, "", 16f, () => OpenShortcut(index)); // 키 글자 = 16 × 84 % (최소 13 px)
                var label = b.GetComponentInChildren<TMP_Text>();
                label.overflowMode = TextOverflowModes.Ellipsis; // 좁으면 끝을 "…" (저절로 작아지지 않음)
                _shortcutButtons.Add((b, label, null));
            }
            float width = PadShortcuts.Width(_shortcutRow.rect.width > 0f ? _shortcutRow.rect.width : CanvasWidth - 32f, n);
            for (int i = 0; i < _shortcutButtons.Count; i++)
            {
                var (button, label, shown) = _shortcutButtons[i];
                bool on = i < n;
                if (button.gameObject.activeSelf != on)
                    button.gameObject.SetActive(on);
                if (!on)
                    continue;
                HoloUi.Place((RectTransform)button.transform, new Vector2(i * (width + PadShortcuts.Gap), 0f), new Vector2(width, ShortcutHeight));
                var e = _shortcuts[i];
                string text = PadShortcuts.Label(e, e.Shortcut.HasValue ? KeyBindings.Label(e.Shortcut.Value) : e.KeyLabel?.Invoke());
                if (text != shown)
                {
                    label.SetText(text);
                    _shortcutButtons[i] = (button, label, text);
                }
            }
            if (_shortcutCaption.gameObject.activeSelf != n > 0)
                _shortcutCaption.gameObject.SetActive(n > 0);
        }

        /// <summary>바로가기 단추: 바깥 [관리] 메뉴 칸과 같은 <see cref="HudLauncher.Open(HudLauncher.Entry)"/> (연구 = 새 연구 화면 화면 가득).</summary>
        private void OpenShortcut(int index)
        {
            if (_cover.Covered || !_wantZoom || index < 0 || index >= _shortcuts.Count)
                return;
            HudLauncher.Open(_shortcuts[index]);
        }

        /// <summary>탭 전환: 관리 · 건설(11-14).</summary>
        private void SetTab(PadTab tab)
        {
            if (tab == PadTab.Build && _build == null)
                return;
            bool changed = tab != _tab;
            _tab = tab;
            _manageRoot.gameObject.SetActive(tab == PadTab.Manage);
            _build?.SetActive(tab == PadTab.Build);
            ((Image)_tabManage.targetGraphic).color = tab == PadTab.Manage ? HudTheme.ButtonSelected : HudTheme.ButtonNormal;
            ((Image)_tabBuild.targetGraphic).color = tab == PadTab.Build ? HudTheme.ButtonSelected : HudTheme.ButtonNormal;
            if (_holo != null)
                _holo.Hover = null;
            if (tab != PadTab.Build && !PadMap.Floors(_c.Station.Grid).Contains(_floor))
                _followFloor = true; // 빈 층(건설용)에서 다른 탭으로 오면 지금 층으로
            if (changed)
                SpaceStation.Audio.AudioService.TryPlay(l => l.UiTab);
            _dirty = true;
            RefreshHint();
            if (_fx != null)
                _fx.Replay();
        }

        /// <summary>11-14 고른 모듈 철거 (바깥 선택과 같은 <see cref="ModuleSelectionController.RemoveSelected"/> — 환급 · 소리 · 알림 공용). 지금 서 있는 방은 불가.</summary>
        private void DemolishSelected()
        {
            var module = _c.Selection.Selected;
            if (module == null)
                return;
            if (module == _c.CurrentRoom())
            {
                ShowFailure("지금 있는 방은 철거할 수 없습니다");
                return;
            }
            if (!_c.Station.CanRemove(module))
            {
                ShowFailure(_c.Station.IsSupportingOthers(module) ? "다른 모듈을 받치고 있어 철거할 수 없습니다" : "철거할 수 없는 모듈입니다");
                return;
            }
            string name = module.Data != null ? module.Data.DisplayName : "";
            var refund = _c.Station.GetRefund(module);
            _c.Selection.RemoveSelected();
            if (!(_c.Station.Grid.TryGetModule(module.Origin, out var still) && still == module))
            {
                ShowMessage($"{name} 철거 · 환급 {HudText.Cost(refund)}");
                _c.Selection.Select(null);
            }
            _dirty = true;
            RefreshInfo();
        }

        private void Act(Action<SelectionActionsPanel> action)
        {
            if (_c.Actions == null || _c.Selection.Selected == null)
                return;
            action(_c.Actions);
            _dirty = true;
            RefreshInfo();
        }

        private void ChangeFloor(int direction)
        {
            int next = PadMap.Step(_floors, _floor, direction);
            if (next == _floor)
                return;
            _followFloor = false;
            ShowFloor(next, Math.Sign(next - _floor));
            RefreshFloorLabel();
        }

        // ---------------- 홀로그램 모형 ----------------

        private int PlayerFloor() => _c.Builder.WorldToCell(_c.Player.Eye.position).y;

        private void RefreshFloor()
        {
            _floors = BuildMode ? PadMap.BuildFloors(_c.Station.Grid) : PadMap.Floors(_c.Station.Grid); // 건설 중엔 위아래 빈 층도
            int player = PlayerFloor();
            if (_floor == player)
                _followFloor = true;
            int floor = _followFloor ? player : _floor;
            if (floor != _floor)
                ShowFloor(floor, _floor == int.MinValue ? 0 : Math.Sign(floor - _floor));
            else if (FloorChanged())
                ShowFloor(floor, 0); // 지금 층에 모듈이 생기거나 없어짐
            RefreshFloorLabel();
        }

        private void ShowFloor(int floor, int direction)
        {
            _floor = floor;
            var layout = _c.Layout();
            PadMap.Build(_c.Station.Grid, floor, m => layout != null && layout.Contains(m), null, _cells);
            _floorModules.Clear();
            foreach (var c in _cells)
                _floorModules.Add(c.Module);
            if (_holo != null)
                _holo.ShowFloor(floor, _cells, direction);
            if (direction != 0 && _fx != null)
                _fx.Replay();
        }

        /// <summary>지금 층의 모듈 구성이 바뀌었는지 (건설 · 파괴).</summary>
        private bool FloorChanged()
        {
            int count = 0;
            foreach (var module in _c.Station.Grid.Modules)
            {
                bool on = false;
                foreach (var cell in module.Cells)
                {
                    if (cell.y == _floor)
                    {
                        on = true;
                        break;
                    }
                }
                if (!on)
                    continue;
                if (!_floorModules.Contains(module))
                    return true;
                count++;
            }
            return count != _floorModules.Count;
        }

        private void RefreshFloorLabel()
        {
            bool here = _floor == PlayerFloor();
            _floorLabel.SetText($"<b>{FloorName(_floor)}</b>\n<size=62%>{(here ? $"<color={HudTheme.AccentHex}>지금 층</color>" : $"<color={HudTheme.MutedHex}>다른 층 보는 중</color>")}</size>");
            _floorUp.interactable = PadMap.Step(_floors, _floor, 1) != _floor;
            _floorDown.interactable = PadMap.Step(_floors, _floor, -1) != _floor;
        }

        private static string FloorName(int y) => y >= 0 ? $"{y + 1}층" : $"지하 {-y}층";

        private void UpdateHologram()
        {
            if (_holo == null)
                return;
            // 들고 걸을 때는 숨기고, 확대(패드 조작)할 때만 빛기둥이 올라오며 펼쳐짐
            bool show = _zoom > 0.001f;
            if (_holo.gameObject.activeSelf != show)
                _holo.gameObject.SetActive(show);
            // 2026-11-26 모형이 펼쳐진 만큼 작은 전자 웅 (2D, SOUND_LIST_NEW 4-2 pad_holo_loop)
            SpaceStation.Audio.AudioService.SetRideLoop(l => l.PadHoloLoop, show ? Smooth(_zoom) : 0f);
            if (!show)
                return;
            _holo.SetPresentation(Smooth(_zoom));
            var p = PadMap.ToMap(_c.Player.transform.position, _c.Origin, InteriorGeometry.CellSize);
            _holo.SetPlayer(p, _floor == PlayerFloor());
            _holo.Selected = BuildMode ? null : _c.Selection.Selected;
            // 확대할 때 가운데: 이 층의 고른 모듈 → 이 층에 내가 있으면 내 위치 → 층 가운데
            var focusModule = _holo.Selected;
            if (focusModule != null && _holo.Shows(focusModule))
                _holo.Focus = new Vector2(focusModule.Origin.x, focusModule.Origin.z);
            else if (_floor == PlayerFloor())
                _holo.Focus = p;
            else
                _holo.Focus = null;
            if (!_wantZoom || _zoom < 0.95f || _tab != PadTab.Manage) // 모형 클릭으로 고르기는 관리 탭만 (건설 탭 = 지을 자리)
            {
                _holo.Hover = null;
                return;
            }
            var mouse = Mouse.current;
            if (mouse == null)
                return;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            var hit = overUi ? null : _holo.Pick(_c.Main.ScreenPointToRay(mouse.position.ReadValue()));
            if (hit != null && hit != _holo.Hover)
                SpaceStation.Audio.AudioService.TryPlay(l => l.UiHover, 1f);
            _holo.Hover = hit;
            if (hit != null && mouse.leftButton.wasPressedThisFrame)
                SelectModule(hit); // 고르는 소리는 GameAudio(선택 바뀜)가 냄
        }

        private Color ModuleColor(ModuleInstance m)
        {
            var color = BaseColor(m);
            bool reachable = _c.Layout() is InteriorLayout layout && layout.Contains(m);
            if (!reachable)
                color = Color.Lerp(new Color(0.1f, 0.2f, 0.26f), color, _t.Unreachable);
            return color;
        }

        private Color BaseColor(ModuleInstance m)
        {
            if (_c.Station.Simulation.Damage.TryGetInfo(m, out _))
                return _t.Damaged;
            if (!_c.Station.Simulation.IsRunning(m))
                return _t.Inactive;
            // 연구 화면 ⑧ 비상 연결 유예 중: 가동 색 그대로 밝기만 깜빡임 (바깥 3D 모습과 같은 뜻, 색약 — 색만으로 가르지 않음)
            if (_c.Station.Simulation.InDisconnectGrace(m) && !EfficiencyBands.BlinkOn(Time.unscaledTime))
                return GraceDim(RunningColor(m));
            return RunningColor(m);
        }

        /// <summary>비상 연결 깜빡임의 어두운 쪽 (바깥 <see cref="ModuleView.EmergencyDimBrightness"/>와 같은 밝기, 투명도 그대로).</summary>
        private static Color GraceDim(Color c)
        {
            float k = ModuleView.EmergencyDimBrightness;
            return new Color(c.r * k, c.g * k, c.b * k, c.a);
        }

        /// <summary>가동 중인 모듈 색 (효율 구간 · 코어 · 분류).</summary>
        private Color RunningColor(ModuleInstance m)
        {
            // 효율이 떨어지면 바깥 선택 테두리와 같은 색 (노랑 50~90% · 빨강 50% 미만, 25% 미만 깜빡임)
            var band = EfficiencyBands.Classify(_c.Station.Simulation.GetModuleEfficiency(m));
            if (band == EfficiencyBand.Critical && !EfficiencyBands.BlinkOn(Time.unscaledTime))
                return EfficiencyBands.Tint(band) * 0.35f;
            if (band != EfficiencyBand.Normal)
                return EfficiencyBands.Tint(band);
            if (m == _c.Station.Simulation.Core)
                return _t.Core;
            return CategoryColor(m.Data != null ? m.Data.Category : ModuleCategory.Life);
        }

        private Color CategoryColor(ModuleCategory category)
        {
            switch (category)
            {
                case ModuleCategory.Power: return _t.Power;
                case ModuleCategory.Industry: return _t.Industry;
                case ModuleCategory.Defense: return _t.Defense;
                default: return _t.Life;
            }
        }

        private void SelectModule(ModuleInstance module)
        {
            _c.Selection.Select(module);
            RefreshInfo();
        }

        /// <summary>
        /// 12-5 상단 사고 · 부탁 줄을 눌렀을 때 (사용자 요청 2026-10-20 — 바깥에서 파손 창을 누르면 그 모듈로 가는 것처럼):
        /// 관리 탭으로 바꾸고 그 모듈이 있는 층을 보여 주며 고름 → [이 방으로 이동]만 누르면 감. 패드를 확대한 상태(마우스가 풀린 때)에서만.
        /// </summary>
        public void FocusModule(ModuleInstance module)
        {
            if (module == null || !_wantZoom)
                return;
            if (_tab != PadTab.Manage)
                SetTab(PadTab.Manage);
            bool onFloor = false;
            int first = int.MinValue;
            foreach (var cell in module.Cells)
            {
                if (cell.y == _floor)
                    onFloor = true;
                if (first == int.MinValue)
                    first = cell.y;
            }
            if (!onFloor && first != int.MinValue)
            {
                _followFloor = false;
                ShowFloor(first, _floor == int.MinValue ? 0 : Math.Sign(first - _floor));
                RefreshFloorLabel();
            }
            SelectModule(module);
        }

        // ---------------- 정보 ----------------

        private void RefreshInfo()
        {
            var module = _c.Selection.Selected;
            var current = _c.CurrentRoom();
            string room = current != null && current.Data != null ? current.Data.DisplayName : "";
            _header.SetText($"<b>{room}</b>");
            bool has = module != null && _c.Actions != null;
            _repair.gameObject.SetActive(has);
            _maintain.gameObject.SetActive(has);
            _rebuild.gameObject.SetActive(has);
            _travel.gameObject.SetActive(has);
            _demolish.gameObject.SetActive(has);
            _category.transform.parent.gameObject.SetActive(has);
            _status.transform.parent.gameObject.SetActive(has);
            if (module != _shown && _fx != null && has)
                _fx.Replay(); // 다른 모듈을 고르면 화면이 다시 그려지는 효과
            _shown = module;
            if (!has)
            {
                _thumb.enabled = false;
                _name.SetText("");
                _thumbEmpty.SetText(_wantZoom ? "위 홀로그램 모형에서\n모듈을 고르세요" : $"{KeyBindings.Label(GameAction.SpeedCycle)}로 화면을 확대해\n모듈을 고르세요");
                _info.SetText($"<color={HudText.Muted}>고른 모듈의 정보가 여기에 나와요</color>");
                return;
            }
            var data = module.Data;
            _thumb.sprite = data != null ? data.Icon : null;
            _thumb.enabled = _thumb.sprite != null;
            _thumbEmpty.SetText(_thumb.enabled ? "" : data != null ? data.DisplayName : "");
            _name.SetText($"<b>{(data != null ? data.DisplayName : module.ToString())}</b>");

            var categoryColor = module == _c.Station.Simulation.Core ? _t.Core : CategoryColor(data != null ? data.Category : ModuleCategory.Life);
            SetChip(_category, _categoryBack, module == _c.Station.Simulation.Core ? "코어" : (data != null ? data.Category.DisplayName() : ""), categoryColor);
            var (statusText, statusColor) = Status(module);
            SetChip(_status, _statusBack, statusText, statusColor);

            var view = _c.Actions.Describe(module);
            // 비용 · 환급의 자원 아이콘은 패드에서 키움 (작은 글자에서 점처럼 보였음)
            _info.SetText(HudText.BigIcons(WithoutName(view.Info)));
            _repair.interactable = view.CanRepair;
            _repairLabel.SetText(HudText.BigIcons(view.RepairLabel)); // 키 표시 "(R)" 그대로 — 확대 중 단축키가 같음
            _maintain.interactable = view.CanMaintain;
            _maintainLabel.SetText(HudText.BigIcons(NoTarget(view.MaintainLabel)));
            _rebuild.interactable = view.CanRebuild;
            _rebuildLabel.SetText(HudText.BigIcons(NoTarget(view.RebuildLabel)));
            bool canTravel = CanTravel(module);
            _travel.interactable = canTravel;
            _travelLabel.SetText(module == current ? "지금 있는 방" : canTravel ? "이 방으로 이동" : "갈 수 없음 (연결되지 않은 방)");
            // 11-14 철거 (지금 서 있는 방은 불가)
            bool removable = module != current && _c.Station.CanRemove(module);
            _demolish.interactable = removable;
            string demolishKey = KeyBindings.Label(GameAction.Demolish);
            _demolishLabel.SetText(removable ? $"철거 ({demolishKey})\n<size=80%>환급 {HudText.BigIcons(HudText.Cost(_c.Station.GetRefund(module)))}</size>"
                : module == current ? $"철거 ({demolishKey})\n<size=80%>지금 있는 방</size>"
                : _c.Station.IsSupportingOthers(module) ? "철거 불가\n<size=80%>다른 모듈의 받침</size>" : "철거 불가");
        }

        private (string, Color) Status(ModuleInstance module)
        {
            var sim = _c.Station.Simulation;
            if (sim.Damage.TryGetInfo(module, out var dmg))
                return dmg.IsRepairing ? ("수리 중", HudTheme.Accent) : ("파손", HudTheme.Negative);
            if (sim.InDisconnectGrace(module)) // 연구 화면 ⑧ 비상 연결 (사용자 결정 2026-11-30): 끊겼지만 남은 시간 동안 가동
                return ($"비상 연결: {SpaceStation.Core.TimeText.Clock(sim.DisconnectGraceLeft(module))} 뒤 멈춤", EfficiencyBands.WarningTint);
            if (!sim.IsRunning(module))
                return ("비활성", _t.Inactive);
            // 바깥과 같은 효율 색 (모형 색과 같은 규칙)
            float efficiency = _c.Station.Simulation.GetModuleEfficiency(module);
            var band = EfficiencyBands.Classify(efficiency);
            if (band != EfficiencyBand.Normal)
                return ($"효율 {efficiency * 100f:0}%", EfficiencyBands.Tint(band));
            if (sim.Durability.TryGetInfo(module, out var dur) && sim.Durability.EfficiencyFor(dur.Current) < 1f)
                return ("노후", EfficiencyBands.WarningTint);
            return ("정상 가동", HudTheme.Accent);
        }

        private static readonly System.Text.RegularExpressions.Regex TargetValue = new System.Text.RegularExpressions.Regex(@"\s*→\s*[\d.]+");

        /// <summary>패드 버튼은 좁아서 정비 · 재건축 뒤 내구도 목표 "→85" · "→ 100"은 뺌 (키 배지와 겹침, 사용자 요청). 비용 줄은 둠.</summary>
        private static string NoTarget(string label) => TargetValue.Replace(label, "");

        private static void SetChip(TMP_Text text, Image back, string label, Color color)
        {
            text.SetText(label);
            text.color = Color.Lerp(color, Color.white, 0.35f);
            if (back != null)
                back.color = new Color(color.r, color.g, color.b, 0.28f);
        }

        /// <summary>정보 글 맨 앞의 "&lt;b&gt;이름&lt;/b&gt;"은 카드에 이미 있으므로 뺌 (효율 표시는 남김).</summary>
        private static string WithoutName(string info)
        {
            if (!info.StartsWith("<b>", StringComparison.Ordinal))
                return info;
            int close = info.IndexOf("</b>", StringComparison.Ordinal);
            return close > 0 ? info.Substring(close + 4).TrimStart() : info;
        }
    }
}
