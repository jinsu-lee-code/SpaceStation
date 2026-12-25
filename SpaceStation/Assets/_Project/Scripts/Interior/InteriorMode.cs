using System;
using System.Collections;
using System.Collections.Generic;
using SpaceStation.Audio;
using SpaceStation.Building;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Settings;
using SpaceStation.Simulation;
using SpaceStation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace SpaceStation.Interior
{
    /// <summary>
    /// Phase 11-1 내부 방문 모드: 선택 모듈에서 [들어가기] → 정거장 배치대로 내부를 별도 공간에 만들고 1인칭으로 걷는다. Esc로 복귀.
    /// 들어가 있는 동안: 궤도 카메라·건설·선택·창 단축키 정지(InputGate), 세계 좌표 HUD 숨김, 태양광 끔(방마다 점광원).
    /// 시간: 설정 "내부 방문 중 일시정지"가 켜져 있으면 멈춤(P·배속 키 잠금), 꺼져 있으면 계속 흐르고 자원·시간 HUD는 보인다.
    /// 시간이 흐르는 중 모듈이 바뀌면 지금 있는 방 기준으로 다시 만들고, 있던 방이 사라지면 밖으로 나온다.
    /// Esc 처리는 일시정지 메뉴(-200)보다 먼저.
    /// </summary>
    [DefaultExecutionOrder(-300)]
    public sealed class InteriorMode : MonoBehaviour
    {
        [SerializeField] private StationController _station;
        [SerializeField] private ModuleSelectionController _selection;
        [SerializeField] private BuildController _build;
        [SerializeField] private SimulationClock _clock;
        [SerializeField] private Camera _camera;
        [Tooltip("들어가 있는 동안 끄는 태양 조명")]
        [SerializeField] private Light _sun;
        [Tooltip("내부를 만드는 위치 (외부 정거장이 내부 카메라 시야 거리 InteriorFarClip 밖에 있도록). 너무 멀면 float 정밀도가 떨어짐 — " +
                 "y -5000에서는 정점 위치가 0.5mm 단위로 끊겨 패드 글자(높이 4mm) 크기 · 기준선이 들쭉날쭉했음 (11-16 피드백) → -400 (0.03mm)")]
        [SerializeField] private Vector3 _origin = new Vector3(0f, -400f, 0f);
        /// <summary>내부에 있는 동안 카메라 시야 거리 — 내부(원점 근처 ±수십 m)는 다 보이고, 바깥 정거장(y 0 근처, 원점에서 350m 이상)은 안 보이게.</summary>
        private const float InteriorFarClip = 250f;
        /// <summary>바깥 창 카메라 시야 거리 — 정거장 · 소행성(±100m)은 보이고 아래 내부 공간은 안 보이게.</summary>
        private const float ExteriorViewFarClip = 300f;
        [Tooltip("11-2a 벽 키트. 비어 있거나 불완전하면 그레이박스 큐브")]
        [SerializeField] private Data.InteriorKit _kit;
        [Tooltip("키트가 없을 때 쓰는 그레이박스 재질")]
        [SerializeField] private Material _material;
        [Tooltip("들어가 있는 동안 카메라가 쓰는 렌더러 번호 (파이프라인 에셋 목록, SSAO 강한 내부 전용). -1이면 바꾸지 않음")]
        [SerializeField] private int _interiorRenderer = -1;
        [Tooltip("11-3 모듈별 내부 템플릿 (없는 모듈은 벽 키트 대체 방)")]
        [SerializeField] private List<Data.InteriorTemplate> _templates = new List<Data.InteriorTemplate>();
        [SerializeField] private float _interactDistance = 2.6f;
        [Tooltip("해치에 닿는 거리 (m) — 천장 높은 방(창고 · 융합로 · 정비소 · 회전 링 가운데)의 천장 해치는 눈에서 3.2~3.4m")]
        [SerializeField] private float _hatchReach = 4f;

        [Header("11-10 상태 연출")]
        [SerializeField] private InteriorMoodTuning _mood = new InteriorMoodTuning();

        /// <summary>합본: 모드마다 상태 연출 값 (캠페인 = 정전의 밤 0.4 · 엔드리스 = 0, SpaceStation.UI.CombinedModeScene이 정함).</summary>
        public InteriorMoodTuning MoodTuning => _mood;
        [Tooltip("파손 방 연기 (URP 파티클, 알파 블렌드)")]
        [SerializeField] private Material _smokeMaterial;
        [Tooltip("파손 방 스파크 (URP 파티클, 가산)")]
        [SerializeField] private Material _sparkMaterial;
        [Tooltip("경광등 몸체 (발광 Lit, 색은 MaterialPropertyBlock)")]
        [SerializeField] private Material _beaconMaterial;

        [Header("11-11 주민")]
        [SerializeField] private InteriorResidentTuning _residentTuning = new InteriorResidentTuning();
        [Tooltip("동물 주민 모델 묶음 (11-11d — 메뉴 SpaceStation/Interior/Wire Animal Residents)")]
        [SerializeField] private AnimalModelSet _animalSet;

        [Header("11-12 휴대 패드")]
        [SerializeField] private InteriorPadTuning _padTuning = new InteriorPadTuning();

        [Header("11-17 현장 긴급 수리")]
        [SerializeField] private InteriorFieldRepair.Settings _fieldRepairSettings = new InteriorFieldRepair.Settings();
        [Header("11-17 보급품 줍기")]
        [SerializeField] private InteriorSupply.Settings _supplySettings = new InteriorSupply.Settings();
        [Header("11-17 식물 (주민 요청)")]
        [SerializeField] private InteriorPlants.Settings _plantSettings = new InteriorPlants.Settings();
        [Header("11-17 주민 요청")]
        [SerializeField] private InteriorRequests.Settings _requestSettings = new InteriorRequests.Settings();
        [Header("11-17 내부 사고")]
        [SerializeField] private InteriorIncidents.Settings _incidentSettings = new InteriorIncidents.Settings();

        [Header("HUD")]
        [SerializeField] private RectTransform _hud;
        private InteriorXRayMap _xray;
        [SerializeField] private TMP_FontAsset _font;
        [SerializeField] private Sprite _fillSprite;
        [Tooltip("11-13 홀로그램 테마 아트 (메뉴 SpaceStation/Interior/Wire Pad가 연결)")]
        [SerializeField] private HoloArt _holoArt;
        [Tooltip("들어가 있는 동안 항상 숨김 (조작·세계 좌표 표시)")]
        [SerializeField] private string[] _hiddenPanels =
            { "BuildMenu", "BuildTabs", "SelectionActions", "Tooltip", "Tutorial", "ResearchPanel", "RosterPanel", "DamageMarkers", "AdjacencyMarkers", "EarlyWarning",
              "StatusBar" }; // 11-16 피드백: 바깥 건설 · 선택 안내(상태 표시줄)는 내부에서 숨김 (패드를 들면 패드 안 안내만)
        /// <summary>12-3 합성 · 12-3c 정책 창 (나중에 생긴 HUD — 씬에 저장된 _hiddenPanels에 없어 내부에서도 보였음).</summary>
        private static readonly string[] AlwaysHidden = { "RecipePanel", "PolicyPanel", "ContactPanel" }; // 침입 드론은 내부 추적 줄에 표시
        [Tooltip("일시정지로 들어갔을 때만 숨김 (시간이 흐르면 보임)")]
        [SerializeField] private string[] _pausedHiddenPanels = { "TimeControls", "ResourcePanel" };

        private InteriorBuilder _builder;
        private InteriorLayout _layout;
        private Transform _root;
        private FirstPersonController _player;
        private ModuleInstance _currentModule;
        private bool _inside;
        private bool _pausedByUs;
        private bool _wasPaused;
        private bool _rebuildPending;
        private bool _busy;

        // 복원용
        private Transform _cameraParent;
        private Vector3 _cameraPosition;
        private Quaternion _cameraRotation;
        private float _cameraNear;
        private float _cameraFar;
        private bool _sunEnabled;
        private OrbitCameraController _orbit;
        private InteriorExteriorView _exteriorView;
        private InteriorAtmosphere _atmosphere;
        private InteriorResidents _residents;
        private InteriorPad _pad;
        private InteriorFieldRepair _fieldRepair;
        private InteriorSupply _supply;
        private InteriorPlants _plants;
        private InteriorRequests _requests;
        private InteriorIncidents _incidents;
        private InteriorEmergencyKit _emergencyKit;   // CONNECT A8 완충: 구조 프레임 통로 비상 공구함 (3번 ④ V4)
        private InteriorBoarding _boarding;

        /// <summary>패드 지도 표시용: 이 방에 남은 침입 드론 수.</summary>
        private int BoardingCountIn(ModuleInstance m)
        {
            var c = _station != null && _station.Simulation != null ? _station.Simulation.Contact : null;
            return c != null && c.Boarding && c.BoardingTarget == m ? c.DronesLeft : 0;
        }
        // 11-17 길게 누르는 상호작용
        private InteriorInteractable _holdTarget;
        private float _holdTime;
        private bool _holdNeedsRelease;
        private RectTransform _holdBar;
        private Image _holdFill;
        // 사운드 개편 4-3 (2026-11-25): F 길게 누르기 공용 소리 — 이 시간 넘게 누르는 것만 (차단기 스위치 0.15 · 함 문 0.3 · 소화기 들기 0.4초는 자기 소리만)
        private const float HoldSoundMin = 0.5f;
        private AudioService.Loop _holdLoop;
        private int _holdToneFrame = -10;
        private TMP_Text _notice;
        private float _noticeUntil;
        private readonly InteriorAudio _audio = new InteriorAudio(); // 11-9 방 환경음·발소리
        private readonly List<GameObject> _hiddenNow = new List<GameObject>();
        // 2026-12-01 패드 바로가기: 바깥 관리 창을 열 때 잠깐 켠 창 패널 (숨겨 둔 _hiddenNow 가운데) · 창이 모두 닫힌 때 (닫힘 효과 뒤 다시 숨김)
        private readonly List<GameObject> _lent = new List<GameObject>();
        private float _lentClosedAt = -1f;
        private const float LendReturnDelay = 0.35f;
        private CanvasGroup _overlayGroup;   // 바깥 창이 덮은 동안 1인칭 화면 글 (조준점 · 방 이름 · 안내 줄 …)을 숨김 (페이드는 따로)
        private bool _coveredShown;
        private GameObject _windowDim;       // 바깥 창이 덮은 동안 3D 방 (주민 이름표 · 말풍선 = 3D 글자)을 어둡게 — HUD 맨 아래 층 (자원 · 시간 패널은 그대로 밝게)
        private const float WindowDimAlpha = 0.72f;

        // 오버레이
        private RectTransform _overlay;
        private TMP_Text _title;
        private TMP_Text _tracker;
        /// <summary>CONNECT_1121 3번 ③ 위치 표시: 지금 손댈 것 둘레 테두리 · 화면 끝 화살표 (상황 → 부탁 순).</summary>
        private InteriorFocusMarker _focus;
        private readonly InteriorFocusGuide _guide = new InteriorFocusGuide();
        private readonly List<Bounds> _focusTargets = new List<Bounds>();
        private readonly List<(Vector3 Point, Vector3 Out)> _focusDoors = new List<(Vector3, Vector3)>();
        private const float DoorstepNear = 1.5f, DoorstepSide = 1.2f, DoorstepAhead = 2f;   // 문 앞 이 안이면 문 너머 이만큼 안쪽을 가리킴 (m)
        private static readonly Color IncidentFocusColor = new Color(1f, 0.63f, 0.25f);
        private float _trackerNext;
        private float _tutorialRetry;
        private TMP_Text _prompt;
        private TMP_Text _hint;
        private int _hintVersion = -1;

        // 8번 HUD H10 (사용자 2026-11-29): 체험하는 동안 자원 창 · 작은 지도 · 걷기 안내 숨김 (경고 카드는 남음)
        private bool _experienceHud;
        private GameObject _hiddenResourcePanel;

        private void SyncExperienceHud(bool experience)
        {
            if (experience == _experienceHud)
                return;
            _experienceHud = experience;
            if (_hint != null)
                _hint.gameObject.SetActive(!experience);
            if (_xray != null)
                _xray.SetHidden(experience || _coveredShown); // 2026-12-01 바깥 창이 덮은 동안도 숨김
            if (experience)
            {
                var rp = FindFirstObjectByType<SpaceStation.UI.ResourcePanel>();
                if (rp != null && rp.gameObject.activeSelf)
                {
                    rp.gameObject.SetActive(false);
                    _hiddenResourcePanel = rp.gameObject; // 우리가 숨긴 것만 되돌림 (일시정지 숨김과 안 섞임)
                }
            }
            else if (_hiddenResourcePanel != null)
            {
                _hiddenResourcePanel.SetActive(true);
                _hiddenResourcePanel = null;
            }
        }
        private float _lookHintCooldown;

        /// <summary>8번 HUD H8: 내부 조작을 써 본 횟수 (안내에서 익숙해진 것을 뺌) — 누른 순간만 셈.</summary>
        private void NoteControlsUsed()
        {
            if (KeyBindings.WasPressed(GameAction.CameraForward) || KeyBindings.WasPressed(GameAction.CameraBack)
                || KeyBindings.WasPressed(GameAction.CameraLeft) || KeyBindings.WasPressed(GameAction.CameraRight))
                ControlHints.Used("in.move");
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.leftShiftKey.wasPressedThisFrame)
                ControlHints.Used("in.run");
            if (KeyBindings.WasPressed(GameAction.Interact))
                ControlHints.Used("in.use");
            if (KeyBindings.WasPressed(GameAction.Pad))
                ControlHints.Used("in.pad");
            if (KeyBindings.WasPressed(GameAction.XRayMap))
                ControlHints.Used("in.map");
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && Time.unscaledTime >= _lookHintCooldown && mouse.delta.ReadValue().sqrMagnitude > 400f)
            {
                _lookHintCooldown = Time.unscaledTime + 1.5f; // 크게 둘러본 것을 1.5초에 한 번만
                ControlHints.Used("in.look");
            }
            if (_hintVersion != ControlHints.Version)
                RefreshHint();
        }
        private CanvasGroup _fade;
        private InteriorEnterScreen _enterScreen;

        public bool IsInside => _inside;

        /// <summary>마지막으로 들어간 방 (바깥 모듈). 나온 뒤에도 남음 — 플레이 기록(CONNECT_1121 V3)이 들어간 방 이름을 적을 때.</summary>
        public ModuleInstance EnteredModule { get; private set; }

        /// <summary>내부 방 빌더 (확인용 — 소품 자리 검사 등. 들어가기 전엔 null일 수 있음).</summary>
        public InteriorBuilder Builder => _builder;

        /// <summary>휴대 패드 연출 값 (읽기만 — 연구 화면 ③-나 정팔면체 모형이 패드 홀로그램과 같은 면 · 선 재질을 씀).</summary>
        public InteriorPadTuning PadTuning => _padTuning;

        /// <summary>들어가기 실패 사유·강제로 나온 이유 (상태 표시줄 알림용).</summary>
        public event Action<string> Notice;
        public event Action<bool> InsideChanged;
        /// <summary>11-18: 들어가기 · 나오기 페이드가 끝나 다시 조작할 수 있음 (선택 패널의 [들어가기] 갱신용).</summary>
        public event Action Settled;

        private void Awake()
        {
            if (_camera == null)
                _camera = Camera.main;
            var rootGo = new GameObject("InteriorRoot");
            _root = rootGo.transform;
            _root.position = _origin;
            InteriorRoomDisplay.Font = _font; // 12-5 방 안 표지판 · 화면 글자
            _builder = new InteriorBuilder(_root, _kit, _material, _templates);
            _builder.RoomBuilt += m =>
            {
                if (_exteriorView != null)
                    _exteriorView.AddWindows(_builder.RoomParent(m)); // 나중에 지은 방의 바깥 창
            };
        }

        private void Start()
        {
            BuildOverlay();
            _station.Grid.ModulePlaced += HandleGridChanged;
            _station.Grid.ModuleRemoved += HandleGridChanged;
            _station.Grid.ModuleMoved += HandleModuleMoved;
            _station.Connectivity.ActiveStateChanged += HandleActiveChanged;
            _station.Simulation.Damage.Damaged += HandleDamage;
            _station.Simulation.Damage.Repaired += HandleRepaired;
            _station.Simulation.DisconnectGraceEnded += HandleGraceEnded; // 연구 화면 ⑧ 비상 연결이 끝나 멈춤 → 방이 어두워짐
            InteriorExperienceMarks.Happened += HandleExperience; // 연구 화면 ⑧ 해 봄 기록 (탑승 체험 · 미니게임)
            HudLauncher.Opening += HandleWindowOpening; // 2026-12-01 패드 바로가기 · 관리 메뉴로 바깥 창을 엶 → 숨겨 둔 창 패널을 잠깐 켬
        }

        /// <summary>
        /// 2026-12-01 패드 바로가기: 안에 있는 동안 바깥 관리 창을 열기 직전, 들어올 때 숨긴 창 패널 (연구 · 주민 · 합성 · 정책 · 외부 접촉 …, 메뉴에 등록된 패널만)을 잠깐 켬
        /// (합성 칸 = 연구 화면 [합성] 탭처럼 창끼리 이어 여는 것도 바깥과 같게 모두). 창이 모두 닫히면 다시 숨김 (<see cref="ReturnLentPanels"/>).
        /// </summary>
        private void HandleWindowOpening(HudLauncher.Entry entry)
        {
            if (!_inside)
                return;
            var entries = HudLauncher.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                var owner = entries[i].OwnerObject;
                if (owner == null || owner.activeSelf || !_hiddenNow.Contains(owner) || _lent.Contains(owner))
                    continue;
                owner.SetActive(true);
                _lent.Add(owner);
            }
            _lentClosedAt = -1f;
        }

        /// <summary>잠깐 켠 창 패널을 다시 숨김: 열린 관리 창이 없고 닫힌 지 <see cref="LendReturnDelay"/>초 (닫힘 효과가 끝나게, 열지 못한 경우 = 튜토리얼이 막음도 여기서).</summary>
        private void ReturnLentPanels(bool covered)
        {
            if (_lent.Count == 0)
                return;
            bool open = covered || HudLauncher.AnyOpen;
            if (open)
            {
                _lentClosedAt = -1f;
                return;
            }
            if (_lentClosedAt < 0f)
                _lentClosedAt = Time.unscaledTime;
            if (!PadShortcuts.ReturnPanels(false, _lent.Count, Time.unscaledTime - _lentClosedAt, LendReturnDelay))
                return;
            foreach (var go in _lent)
            {
                if (go != null && _hiddenNow.Contains(go))
                    go.SetActive(false);
            }
            _lent.Clear();
            _lentClosedAt = -1f;
        }

        /// <summary>
        /// 2026-12-01 바깥 관리 창이 1인칭 화면을 덮음 · 걷힘 (<see cref="InteriorPad.Covered"/>): 덮은 동안 1인칭 화면 글 (조준점 · 방 이름 · 사고 줄 · 작업 안내 ·
        /// 걷기 안내 · 알림 · 방 입장 표시)과 작은 X-레이 지도를 숨김 (연구 화면 위로 비치지 않게). 들어가기 · 나가기 페이드는 따로 (영향 없음).
        /// </summary>
        private void SyncCovered(bool covered)
        {
            if (covered == _coveredShown)
                return;
            _coveredShown = covered;
            if (_overlayGroup != null)
            {
                bool shown = PadShortcuts.OverlayShown(covered);
                _overlayGroup.alpha = shown ? 1f : 0f;
                _overlayGroup.blocksRaycasts = shown;
            }
            if (_xray != null)
                _xray.SetHidden(covered || _experienceHud);
            SetWindowDim(covered);
            if (covered)
            {
                ResetHold();
                if (_prompt != null)
                    _prompt.SetText(string.Empty);
            }
        }

        /// <summary>
        /// 2026-12-01 화면 확인: 주민 · 정책처럼 화면 일부만 덮는 창은 반투명이라 뒤의 3D 주민 이름표 · 말풍선이 비쳐 읽기 어려웠음 →
        /// 덮은 동안 HUD 맨 아래 층에 어두운 판 (3D만 가림, 창 · 자원 · 시간 패널은 그 위). 연구 화면은 원래 검은 바탕이라 차이 없음.
        /// </summary>
        private void SetWindowDim(bool on)
        {
            if (_hud == null)
                return;
            if (_windowDim == null)
            {
                if (!on)
                    return;
                var rect = HoloUi.Rect("InteriorWindowDim", _hud);
                HoloUi.Stretch(rect);
                var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
                image.color = new Color(0f, 0f, 0f, WindowDimAlpha);
                image.raycastTarget = false;
                _windowDim = rect.gameObject;
            }
            if (on)
                _windowDim.transform.SetAsFirstSibling();
            _windowDim.SetActive(on);
        }

        /// <summary>연구 화면 ⑧: 방 안 체험이 알린 해 봄 키를 지금 정거장의 기록에 (불러오기로 시뮬레이션이 바뀌어도 그때의 것).</summary>
        private void HandleExperience(string key)
        {
            var sim = _station != null ? _station.Simulation : null;
            if (sim == null)
                return;
            sim.Experience.Mark(key);
            if (key == SpaceStation.Simulation.ExperienceKeys.Ride2 && sim.LandmarkEvents != null) // 연구 화면 ⑩-8 명소 등록: 어느 탈것 모듈을 탔는지 (탈것 승객 연구가 있는 판만 남김)
            {
                var room = RoomAtPlayer() ?? _currentModule;
                sim.LandmarkEvents.MarkRide(room != null ? room.Data : null);
            }
        }

        private void OnDestroy()
        {
            InteriorExperienceMarks.Happened -= HandleExperience;
            HudLauncher.Opening -= HandleWindowOpening;
            KeyBindings.Changed -= RefreshHint;
            if (_inside)
            {
                InputGate.Blocked = false;
                InputGate.WindowFocus = false;
                InputGate.SpeedCycleTaken = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            if (_station != null && _station.Simulation != null)
            {
                _station.Grid.ModulePlaced -= HandleGridChanged;
                _station.Grid.ModuleRemoved -= HandleGridChanged;
                _station.Grid.ModuleMoved -= HandleModuleMoved;
                _station.Connectivity.ActiveStateChanged -= HandleActiveChanged;
                _station.Simulation.Damage.Damaged -= HandleDamage;
                _station.Simulation.Damage.Repaired -= HandleRepaired;
                _station.Simulation.DisconnectGraceEnded -= HandleGraceEnded;
            }
        }

        /// <summary>들어갈 수 있는지 (실패 사유 없으면 null).</summary>
        public string CheckEnter(ModuleInstance module)
        {
            if (module == null)
                return "모듈을 선택하세요";
            if (_inside || _busy || SceneFader.Busy)
                return "지금은 들어갈 수 없습니다";
            if (_clock.InputLocked)
                return "지금은 들어갈 수 없습니다";
            return null;
        }

        public void Enter(ModuleInstance module)
        {
            string reason = CheckEnter(module);
            if (reason != null)
            {
                Notice?.Invoke(reason);
                return;
            }
            StartCoroutine(EnterRoutine(module));
        }

        private IEnumerator EnterRoutine(ModuleInstance module)
        {
            _busy = true;
            InputGate.Blocked = true; // 페이드 중에도 조작 막음
            AudioService.TryPlay(l => l.InteriorEnter);   // 2026-11-25 들어가기 "우웅" + 해치 (창 열기를 빌려 쓰던 자리, SOUND_LIST_NEW 4-1)
            // 들어가기 화면: 바깥 → 검정(0.25초) → 화면 내용이 서서히(0.25초) → 짓기 → 최소 0.8초 보인 뒤 "해치 여는 중" → 내용 사라짐 → 내부가 밝아짐
            var enterScreen = _touring ? null : _enterScreen; // 둘러보기 연출은 들어가기 화면 없이 검게 → 밝게만
            if (enterScreen != null)
                enterScreen.Show(module.Data != null ? module.Data.DisplayName : module.ToString(), EnterState(module));
            yield return Fade(0f, 1f, 0.25f);
            float shownAt = Time.unscaledTime;
            if (enterScreen != null)
                yield return FadeEnterScreen(0f, 1f, 0.25f);
            yield return null; // 화면이 그려진 뒤 내부 짓기

            _inside = true;
            EnteredModule = module;
            if (!_touring)
                AnyEntered?.Invoke(module); // 12-13 도전 과제 (둘러보기 연출은 세지 않음)
            _selection.Select(null);
            if (GameSettings.InteriorPause)
            {
                _pausedByUs = true;
                _wasPaused = _clock.Clock.IsPaused;
                _clock.Clock.SetPaused(true);
                _clock.InputLocked = true;
            }

            var playerGo = new GameObject("InteriorPlayer", typeof(CharacterController));
            playerGo.transform.SetParent(transform, true); // 내부 루트 밖 (다시 만들 때 지워지지 않게)
            playerGo.layer = 2; // Ignore Raycast: 내려다볼 때 시선 광선이 자기 몸에 맞지 않게
            _player = playerGo.AddComponent<FirstPersonController>();
            _audio.Attach(_player);

            _layout = InteriorLayout.Build(_station.Grid, _station.Connectivity.IsActive, module);
            _builder.Build(_layout, _player.transform); // 틀만 (방 안은 UpdateNearbyRooms · 다가갈 때)
            RefreshAllDim();
            _atmosphere = InteriorAtmosphere.Create(transform, _station, _builder, _mood, _smokeMaterial, _sparkMaterial, _beaconMaterial);
            _atmosphere.Rebuild(_layout);
            _residents = InteriorResidents.Create(transform, _station, _builder, _residentTuning, _animalSet, _font, _player.Eye);
            _residents.Rebuild(_layout);
            _fieldRepair = InteriorFieldRepair.Create(transform, _station, _builder, _fieldRepairSettings, _smokeMaterial, _sparkMaterial);
            _fieldRepair.Message += ShowNotice;
            _fieldRepair.Rebuild(_layout);
            _atmosphere.HasDamagePoints = _fieldRepair.HasPoints;
            _supply = InteriorSupply.Create(transform, _station, _builder, _supplySettings);
            _supply.Message += ShowNotice;
            _supply.Rebuild(_layout);
            _plants = InteriorPlants.Create(transform, _builder, _plantSettings);
            _plants.Rebuild(_layout);
            _requests = InteriorRequests.Create(transform, _station, _builder, _residents, _plants, _requestSettings, _font, _player.Eye);
            _requests.Message += ShowNotice;
            _requests.Completed += HandleRequestCompleted;
            _requests.Rebuild(_layout);
            _incidents = InteriorIncidents.Create(transform, _station, _builder, _incidentSettings, _font, _player.Eye, _smokeMaterial, _sparkMaterial);
            _incidents.Message += ShowNotice;
            _incidents.Resolved += HandleIncidentResolved;
            _incidents.DimRoom = (m, f) =>
            {
                if (_atmosphere != null)
                    _atmosphere.SetIncidentDim(m, f);   // CONNECT A6 장식 조명 꺼짐 = 방 조명도 같은 길로
            };
            _incidents.Rebuild(_layout);
            _emergencyKit = InteriorEmergencyKit.Create(transform, _station, _builder, _requestSettings.Toolbox);
            _emergencyKit.Message += ShowNotice;
            _emergencyKit.Rebuild(_layout);
            _boarding = InteriorBoarding.Create(transform, _station, _builder, _beaconMaterial); // 12-3c 지구급 침입 드론
            _boarding.Rebuild();
            _requests.TutorialHold = _incidents.TutorialHold = Tutorial != null;
            UpdateNearbyRooms(module, force: true); // 가까운 방만 여기서 지음 → 연출이 RoomBuilt로 채움
            var spawn = _builder.SpawnPoint(module, out float spawnYaw);
            _player.Teleport(spawn + Vector3.up * 0.05f, spawnYaw);

            _orbit = _camera.GetComponent<OrbitCameraController>();
            if (_orbit != null)
                _orbit.enabled = false;
            var cam = _camera.transform;
            _cameraParent = cam.parent;
            _cameraPosition = cam.position;
            _cameraRotation = cam.rotation;
            _cameraNear = _camera.nearClipPlane;
            _cameraFar = _camera.farClipPlane;
            cam.SetParent(_player.Eye, false);
            cam.localPosition = Vector3.zero;
            cam.localRotation = Quaternion.identity;
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = InteriorFarClip;
            if (_interiorRenderer >= 0)
                _camera.GetUniversalAdditionalCameraData().SetRenderer(_interiorRenderer);

            if (_sun != null)
            {
                _sunEnabled = _sun.enabled;
                _sun.enabled = false;
            }
            _exteriorView = InteriorExteriorView.Create(_camera, _root, _station, _sun, ExteriorViewFarClip,
                p => _layout != null && _layout.TryGetRoom(_builder.WorldToCell(p), out var r) ? r.Module : null,
                _builder.CollectLinkedRooms,
                m => _builder.TemplateFor(m) is { ShowOwnExterior: true },
                _builder.RoomOf,
                m => _builder.TryGetTemplateRoom(m, out var t, out var room) && t.ShowOwnInterior ? room : null);
            _exteriorView.transform.SetParent(transform, false);
            _exteriorView.CollectWindows();
            HidePanels(true);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            _currentModule = null;
            _bannerRoom = null;
            InputGate.SpeedCycleTaken = true; // 배속 순환 키 = 패드 화면 확대
            _pad = InteriorPad.Create(transform, new InteriorPad.Context
            {
                Station = _station,
                Selection = _selection,
                Actions = _hud != null ? _hud.GetComponentInChildren<SelectionActionsPanel>(true) : null,
                Main = _camera,
                Player = _player,
                Builder = _builder,
                Origin = _root.position,
                Layout = () => _layout,
                CurrentRoom = RoomAtPlayer,
                Travel = TravelTo,
                Font = _font,
                Fill = _fillSprite,
                Art = _holoArt,
                Tuning = _padTuning,
                Buildable = _build != null ? _build.BuildableModules : null,
                RequestCount = m => _requests != null ? _requests.CountIn(m) : 0,
                IncidentCount = m => (_incidents != null ? _incidents.CountIn(m) : 0) + BoardingCountIn(m),
            });
            // 8번 X-레이 지도 (작게 늘 · M 크게, 패드 홀로그램 메시 재사용)
            _xray = InteriorXRayMap.Create(transform, new InteriorXRayMap.Context
            {
                Station = _station,
                Builder = _builder,
                Player = _player != null ? _player.transform : null,
                CurrentRoom = RoomAtPlayer,
                RequestCount = m => _requests != null ? _requests.CountIn(m) : 0,
                IncidentCount = m => (_incidents != null ? _incidents.CountIn(m) : 0) + BoardingCountIn(m),
                ToolSpots = list => _incidents != null && _incidents.TryGetToolSpots(list, out var k) ? InteriorIncidentRules.IconName(k) : null, // 8번 HUD H7
                Set = _padTuning.Holo,
                Fill = _padTuning.HoloFill,
                Line = _padTuning.HoloLine,
                Font = _font,
                Hud = _hud,
            });
            SpaceStation.UI.WarningCards.Interior = true; // 8번 HUD H2: 내부에서는 접힌 경고 칩만 (시야 가운데를 막지 않음)
            InsideChanged?.Invoke(true);
            _tutorialRetry = 0f;
            _station.Simulation.Tutorial?.ReportInside(true); // 11-18 들어가기 단계 완료 (끝난 튜토리얼도 위치는 알림 — 완료 카드 표시용)

            if (enterScreen != null)
            {
                while (Time.unscaledTime - shownAt < EnterScreenMinSeconds)
                    yield return null;
                enterScreen.Complete();
                yield return new WaitForSecondsRealtime(0.3f);
                yield return FadeEnterScreen(1f, 0f, 0.25f);
                enterScreen.Hide();
            }
            yield return Fade(1f, 0f, 0.4f);
            _busy = false;
        }

        /// <summary>11-18 진행 중인 튜토리얼 (없거나 끝났으면 null).</summary>
        private TutorialRunner Tutorial
        {
            get
            {
                var t = _station != null && _station.Simulation != null ? _station.Simulation.Tutorial : null;
                return t != null && t.Active ? t : null;
            }
        }

        private void HandleRequestCompleted()
        {
            Tutorial?.ReportInterior(TutorialGoal.InteriorRequest);
            AnyRequestCompleted?.Invoke(); // 12-13 도전 과제
        }

        /// <summary>12-13 도전 과제 공통 고리: 주민 부탁 하나를 들어줌.</summary>
        public static event Action AnyRequestCompleted;

        /// <summary>12-13 도전 과제 공통 고리: 정거장 안으로 들어감 (내부가 지어진 뒤).</summary>
        public static event Action<ModuleInstance> AnyEntered;

        private void HandleIncidentResolved() => Tutorial?.ReportInterior(TutorialGoal.InteriorIncident);

        /// <summary>
        /// 11-18 내부 튜토리얼: 저절로 생기는 부탁 · 사고는 쉬고, 단계에 맞춰 하나씩 만든다 (못 만들면 잠시 뒤 다시).
        /// 패드 단계는 패드를 들면 완료.
        /// </summary>
        private void DriveTutorial()
        {
            var tutorial = Tutorial;
            bool hold = tutorial != null;
            if (_requests != null)
                _requests.TutorialHold = hold;
            if (_incidents != null)
                _incidents.TutorialHold = hold;
            // 13-4: 들어간 뒤 새로 시작된 튜토리얼(서사판 내부 안내)은 들어갈 때 숨긴 카드를 다시 켬 (나올 때 숨김 목록에서 되살리지 않게 뺌)
            if (hold && _tutorialPanel != null && !_tutorialPanel.activeSelf)
            {
                _tutorialPanel.SetActive(true);
                _hiddenNow.Remove(_tutorialPanel);
            }
            var step = tutorial?.Current;
            if (step == null)
                return;
            switch (step.Goal)
            {
                case TutorialGoal.InteriorPad:
                    if (_pad != null && _pad.IsRaised)
                        tutorial.ReportInterior(TutorialGoal.InteriorPad);
                    break;
                case TutorialGoal.InteriorRequest:
                    if (_requests != null && _requests.ActiveCount == 0 && Time.unscaledTime >= _tutorialRetry)
                        _tutorialRetry = Time.unscaledTime + (_requests.ForceTutorialRequest() ? 0f : 2f);
                    break;
                case TutorialGoal.InteriorIncident:
                    if (_incidents != null && !_incidents.Active && Time.unscaledTime >= _tutorialRetry)
                        _tutorialRetry = Time.unscaledTime + (_incidents.ForceTutorialIncident() ? 0f : 2f);
                    break;
            }
        }

        // ---------------- 둘러보기 연출 (공통 고리, 서사판 14-7 '홀로 남은 코어') ----------------

        private bool _touring;

        /// <summary>둘러보기 연출 중 (조작 없이 정한 방들을 지나감).</summary>
        public bool Touring => _touring;

        /// <summary>
        /// 연출용 둘러보기 (공통 고리 — 서사판 14-7 '홀로 남은 코어' 엔딩 컷이 씀): 정한 방들을 차례로 1인칭 시점으로 지나감.
        /// 방마다 그 방 입구에서 <paramref name="secondsPerRoom"/>초 동안 천천히 고개를 돌리고, 방 사이는 검게 끊음. 조작 · 안내 · 방 제목 · 지도 없음.
        /// 다른 연출이 시간 · 입력을 잠근 동안 불러도 됨 (들어가기 제한을 건너뛰고, 끝나면 잠금 · 시점을 부르기 전 그대로).
        /// <paramref name="stop"/>이 true를 돌려주면 (건너뛰기) 바로 나옴. 이미 안에 있거나 바쁘면 아무것도 안 함.
        /// </summary>
        public IEnumerator Tour(IReadOnlyList<ModuleInstance> rooms, float secondsPerRoom, Func<bool> stop)
        {
            if (_inside || _busy || rooms == null || rooms.Count == 0)
                yield break;
            bool wasBlocked = InputGate.Blocked, wasLocked = _clock.InputLocked;
            bool wasOrbit = _camera != null && _camera.GetComponent<OrbitCameraController>() is { enabled: true };
            _touring = true;
            yield return EnterRoutine(rooms[0]);
            if (_player != null)
                _player.enabled = false; // 마우스로 시선이 움직이지 않게 (시선은 여기서)
            SyncExperienceHud(true);
            _title?.SetText(string.Empty);
            _tracker?.SetText(string.Empty);
            _prompt?.SetText(string.Empty);
            for (int i = 0; i < rooms.Count && _inside && !(stop != null && stop()); i++)
            {
                var room = rooms[i];
                if (room == null || !_station.Grid.TryGetModule(room.Origin, out var still) || still != room)
                    continue;
                if (i > 0)
                    yield return Fade(0f, 1f, 0.35f);
                UpdateNearbyRooms(room, force: true);
                var spawn = _builder.SpawnPoint(room, out float yaw);
                _player.Teleport(spawn + Vector3.up * 0.05f, yaw, 6f);
                if (i > 0)
                    yield return Fade(1f, 0f, 0.45f);
                for (float t = 0f; t < secondsPerRoom && _inside && !(stop != null && stop()); t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
                {
                    float k = t / Mathf.Max(0.01f, secondsPerRoom);
                    _player.transform.rotation = Quaternion.Euler(0f, yaw + Mathf.Lerp(-28f, 28f, k), 0f); // 방을 천천히 훑음
                    yield return null;
                }
            }
            if (_inside)
            {
                SyncExperienceHud(false);
                StartCoroutine(ExitRoutine(null));
            }
            while (_inside || _busy)
                yield return null;
            _touring = false;
            InputGate.Blocked = wasBlocked;
            _clock.InputLocked = wasLocked;
            if (_orbit != null)
                _orbit.enabled = wasOrbit;
        }

        public void Exit(string notice = null)
        {
            if (!_inside || _busy)
                return;
            ControlHints.Used("in.exit");
            SyncExperienceHud(false);
            StartCoroutine(ExitRoutine(notice));
        }

        private IEnumerator ExitRoutine(string notice)
        {
            _busy = true;
            AudioService.TryPlay(l => l.InteriorExit);   // 2026-11-25 나가기 "우웅" (창 닫기를 빌려 쓰던 자리)
            yield return Fade(0f, 1f, 0.15f);

            var lastModule = _currentModule;
            if (_incidents != null)
            {
                string missed = _incidents.LeaveInterior(); // 처리하지 않은 사고는 놓친 것으로 (손실 알림은 밖 상태 표시줄로)
                if (notice == null)
                    notice = missed;
            }
            if (_pad != null)
                Destroy(_pad.gameObject); // 카메라 쌓기 · 컬링 마스크 · 열어 둔 창을 되돌림
            _pad = null;
            SyncCovered(false); // 바깥 창이 덮은 채 나감 (사라진 방 · 결과 화면) = 화면 글 되돌림 (창은 바깥에서 그대로)
            if (_xray != null)
                Destroy(_xray.gameObject);
            _xray = null;
            InputGate.SpeedCycleTaken = false;
            var cam = _camera.transform;
            cam.SetParent(_cameraParent, false);
            cam.SetPositionAndRotation(_cameraPosition, _cameraRotation);
            _camera.nearClipPlane = _cameraNear;
            _camera.farClipPlane = _cameraFar;
            if (_interiorRenderer >= 0)
                _camera.GetUniversalAdditionalCameraData().SetRenderer(-1); // 기본 렌더러로
            if (_orbit != null)
                _orbit.enabled = true;
            if (_exteriorView != null)
                Destroy(_exteriorView.gameObject);
            _exteriorView = null;
            if (_sun != null)
                _sun.enabled = _sunEnabled;

            _audio.Stop();
            if (_atmosphere != null)
                Destroy(_atmosphere.gameObject);
            _atmosphere = null;
            if (_residents != null)
                Destroy(_residents.gameObject);
            _residents = null;
            if (_fieldRepair != null)
                Destroy(_fieldRepair.gameObject);
            _fieldRepair = null;
            if (_supply != null)
                Destroy(_supply.gameObject);
            _supply = null;
            if (_plants != null)
                Destroy(_plants.gameObject);
            _plants = null;
            if (_requests != null)
                Destroy(_requests.gameObject);
            _requests = null;
            if (_incidents != null)
                Destroy(_incidents.gameObject);
            _incidents = null;
            if (_emergencyKit != null)
            {
                _emergencyKit.Rebuild(null); // 든 공구함 내려놓음
                Destroy(_emergencyKit.gameObject);
            }
            _emergencyKit = null;
            InteriorSituations.Clear();
            if (_boarding != null)
                Destroy(_boarding.gameObject);
            _boarding = null;
            ResetHold();
            _transitPanel?.Close();
            _roomBanner?.Hide();
            if (_player != null)
                Destroy(_player.gameObject);
            _player = null;
            _builder.Clear();
            _layout = null;
            _currentModule = null;
            _rebuildPending = false;

            HidePanels(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            InputGate.Blocked = false;
            if (_pausedByUs)
            {
                _pausedByUs = false;
                _clock.InputLocked = false;
                _clock.Clock.SetPaused(_wasPaused);
            }
            _inside = false;
            SpaceStation.UI.WarningCards.Interior = false;
            InsideChanged?.Invoke(false);
            _station.Simulation.Tutorial?.ReportInside(false);
            // 마지막에 있던 방을 선택해 둔다 (밖에서 위치 확인 — 둘러보기 연출은 빼고)
            if (!_touring && lastModule != null && _station.Grid.TryGetModule(lastModule.Origin, out var still) && still == lastModule)
                _selection.Select(lastModule);
            if (notice != null)
                Notice?.Invoke(notice);

            yield return Fade(1f, 0f, 0.25f);
            _busy = false;
            Settled?.Invoke();
        }

        private const float FallRescueSeconds = 3f;

        private bool IsDay()
        {
            var sim = _station != null ? _station.Simulation : null;
            return sim == null || !sim.DayNight.Enabled || sim.DayNight.IsDay(sim.ElapsedSeconds);
        }

        private void Update()
        {
            _roomBanner?.Tick();
            _audio.Tick(Time.unscaledDeltaTime, IsDay()); // 소리 풍경 — 나온 뒤에도 내려갈 때까지
            HoldToneDecay();
            if (!_inside || _busy)
                return;
            if (_touring)
            {
                // 둘러보기 연출: 방만 지음 (조작 · 안내 · 방 제목 · Esc 나가기 없음 — 건너뛰기는 연출 쪽이 정함)
                UpdateNearbyRooms(RoomAtPlayer(), force: _builder.NeedsReshow);
                PrefetchRoom();
                return;
            }
            NoteControlsUsed();
            SyncExperienceHud(InteriorExperienceOverlay.Active > 0);
            // 2026-12-01 패드 바로가기: 바깥 관리 창 (연구 화면 · 주민 …)이 덮은 동안 = 화면 글 숨김 · F 작업 · Esc 나가기 쉼 (Esc는 그 창이 받음)
            bool covered = _pad != null && _pad.Covered;
            SyncCovered(covered);
            ReturnLentPanels(covered);
            // 방 밖 빈 공간으로 떨어짐 (가장 긴 층 사이 낙하도 2초 안쪽): 있던 방 입구로 되돌림 — 개방형 방은 둘레 벽이 막으므로 마지막 안전장치
            if (_player.FallSeconds > FallRescueSeconds && _currentModule != null)
            {
                StartCoroutine(TravelRoutine(_currentModule));
                return;
            }
            // 위아래 이동 장치 목적지 판 (열린 동안 다른 입력 · Esc 나가기 대신)
            if (_transitPanel != null && _transitPanel.IsOpen)
            {
                if (!_rebuildPending)
                {
                    UpdateTransitPanel();
                    return;
                }
                CloseTransitPanel();
            }
            // 11-16 피드백: 가이드는 필요한 곳에만 — 패드를 들면 화면 아래 내부 이동 안내 대신 패드 안 안내만
            bool showWalkHint = (_pad == null || !_pad.IsRaised) && !_experienceHud; // 8번 HUD H10: 체험 중엔 숨김 (여기서 매 프레임 다시 켜 체험 숨김이 안 먹던 것)
            if (_hint != null && _hint.gameObject.activeSelf != showWalkHint)
                _hint.gameObject.SetActive(showWalkHint);
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !InputGate.EscapeConsumedThisFrame && PadShortcuts.FirstPersonKeys(covered)) // 패드 확대 중 Esc = 축소 (패드가 먼저), 바깥 창이 덮은 동안 = 그 창 닫기 (창 몫)
            {
                InputGate.ConsumeEscape();
                Exit();
                return;
            }
            // 시간이 흐르는 중 결과 화면(게임 오버 등)이 뜨면 밖으로
            if (!_pausedByUs && _clock.InputLocked)
            {
                Exit();
                return;
            }
            if (_rebuildPending)
            {
                _rebuildPending = false;
                Rebuild();
                if (!_inside || _busy)
                    return;
            }
            UpdateRoomTitle();
            UpdateNearbyRooms(RoomAtPlayer(), force: _builder.NeedsReshow);
            PrefetchRoom();
            // 2층 높이 옆문으로 들어옴 (문 승강판 떠오른 자리) — 판까지 내려앉음 (모든 면 연결 ②-4)
            var doorLift = _builder.DoorLiftAt(_player.transform.position);
            if (doorLift != null)
            {
                StartCoroutine(RideDoorLiftDown(doorLift));
                return;
            }
            UpdateInteraction();
            if (_atmosphere != null)
            {
                _atmosphere.CurrentRoom = _currentModule;
                _audio.SetAlarm(_atmosphere.IsAlarm(_currentModule));
                _audio.SetRoomState(_station, _currentModule); // ⑥ 상태 층 (2026-11-25)
            }
            if (_fieldRepair != null)
                _fieldRepair.CurrentRoom = _currentModule;
            if (_requests != null)
            {
                _requests.CurrentRoom = _currentModule;
                _requests.Suspended = _incidents != null && _incidents.Active;
            }
            if (_incidents != null)
                _incidents.CurrentRoom = _currentModule;
            DriveTutorial();
            UpdateTracker();
            UpdateTrackerClick();
            PlaceTop();
            if (_notice != null && _noticeUntil > 0f && Time.unscaledTime > _noticeUntil)
            {
                _noticeUntil = 0f;
                _notice.SetText(string.Empty);
            }
        }

        // ---------------- 방·해치 ----------------

        private string _titleFloorLine;
        private object _floorSpanLayout;
        private bool _multiFloor;
        private int _titleGraceSecond = -1; // 연구 화면 ⑧ 제목에 적은 비상 연결 남은 초 (-1 = 유예 아님) — 초가 바뀌면 제목을 다시

        /// <summary>
        /// 방 제목 옆 상태 글 (색만이 아니라 글자로 — 사용자 색약): 멈춤 = "비활성", 연구 화면 ⑧ 비상 연결 유예 중 = "비상 연결: 0:25 뒤 멈춤" (사용자 결정 2026-11-30),
        /// 파손 = "파손", 정상 = 빈 글. 비상 연결이 없으면 지금과 같음 (끊김 = 비활성).
        /// </summary>
        public static string RoomStateTag(StationSimulation sim, ModuleInstance module)
        {
            if (sim == null || module == null)
                return "";
            if (sim.InDisconnectGrace(module))
                return $"  <color={HudText.Yellow}>비상 연결: {TimeText.Clock(sim.DisconnectGraceLeft(module))} 뒤 멈춤</color>";
            if (!sim.IsRunning(module))
                return $"  <color={HudText.Orange}>비활성</color>";
            return sim.Damage.TryGetInfo(module, out _) ? $"  <color={HudText.Red}>파손</color>" : "";
        }

        /// <summary>제목에 적을 비상 연결 남은 초 (올림, 유예가 아니면 -1) — <see cref="TimeText.Clock"/>과 같은 올림.</summary>
        private static int GraceSecond(StationSimulation sim, ModuleInstance module)
            => sim != null && sim.InDisconnectGrace(module) ? Mathf.CeilToInt(sim.DisconnectGraceLeft(module)) : -1;

        /// <summary>방 제목 = 이름 (+ 비활성 · 비상 연결 · 파손) + 둘째 줄 지금 층 ('방 N개 연결' 대신, 사용자 2026-11-29). 정거장이 한 층뿐이면 한 줄.</summary>
        private void SetRoomTitle(ModuleInstance module, Vector3Int cell)
        {
            string name = module.Data != null ? module.Data.DisplayName : module.ToString();
            string state = RoomStateTag(_station.Simulation, module);
            _titleGraceSecond = GraceSecond(_station.Simulation, module);
            _titleFloorLine = FloorLine(cell);
            _title.SetText(string.IsNullOrEmpty(_titleFloorLine) ? $"<b>{name}</b>{state}"
                : $"<b>{name}</b>{state}\n<size=75%><color={HudText.Muted}>{_titleFloorLine}</color></size>");
        }

        /// <summary>지금 층 (위아래 장치 · X-레이 지도와 같은 정거장 층 — 1F · 2F · B1). 정거장 방이 모두 한 층이면 빈 글.</summary>
        private string FloorLine(Vector3Int cell)
        {
            if (!ReferenceEquals(_floorSpanLayout, _layout))
            {
                _floorSpanLayout = _layout;
                int minY = int.MaxValue, maxY = int.MinValue;
                foreach (var r in _layout.Rooms)
                    if (r.Module != null)
                        foreach (var c in r.Module.Cells)
                        {
                            minY = Mathf.Min(minY, c.y);
                            maxY = Mathf.Max(maxY, c.y);
                        }
                _multiFloor = maxY > minY;
            }
            return _multiFloor ? InteriorTransitRoutes.FloorLabel(cell.y) : string.Empty;
        }

        private void UpdateRoomTitle()
        {
            var cell = _builder.WorldToCell(_player.transform.position + Vector3.up * FirstPersonController.EyeHeight);
            if (!_layout.TryGetRoom(cell, out var room))
                return;
            if (room.Module == _currentModule)
            {
                if (FloorLine(cell) != _titleFloorLine // 사용자 2026-11-29: 둘째 줄 = 지금 층 — 층을 오르내리면 바로
                    || GraceSecond(_station.Simulation, room.Module) != _titleGraceSecond) // 연구 화면 ⑧ 비상 연결 남은 초 · 시작 · 끝
                    SetRoomTitle(room.Module, cell);
                return;
            }
            _currentModule = room.Module;
            var lib = AudioService.Instance != null ? AudioService.Instance.Library : null;
            _builder.TryGetTemplateRoom(room.Module, out var roomTemplate, out var roomRoot);
            _audio.SetRoom(_builder.AmbienceFor(room.Module), lib != null ? lib.SoundscapeFor(room.Module.Data) : null, roomRoot,
                roomTemplate != null && roomTemplate.Prefab != null ? roomTemplate.Prefab.transform : null,
                _builder.StageFor(room.Module), RoomAnchors(room.Module)); // ⑥ 1단계 판 바탕 · 가끔 소리 자리 (2026-11-25)
            _audio.SetMusicStage(_builder.StageFor(room.Module));
            string name =room.Module.Data != null ? room.Module.Data.DisplayName : room.Module.ToString();
            SetRoomTitle(room.Module, cell); // 상태 글은 SetRoomTitle (RoomStateTag) — 여기서 따로 만들던 쓰이지 않는 글은 뺌 (연구 화면 ⑧, 2026-11-30)
            if (room.Module != _bannerRoom)
            {
                _bannerRoom = room.Module;
                _roomBanner?.Show(name);
            }
        }

        /// <summary>⑥ 2026-11-25 가끔 소리 꾸러미 · 상태 층 삐걱 자리 — 그 방 칸마다 바닥 가운데 (SOUND_LIST_NEW 4-4).</summary>
        private List<Vector3> RoomAnchors(ModuleInstance module)
        {
            var list = new List<Vector3>(module.Cells.Count);
            foreach (var c in module.Cells)
                list.Add(_builder.FloorPoint(c));
            return list;
        }

        private void LateUpdate()
        {
            UpdateFocusMarker();   // 카메라가 움직인 뒤 (화면 자리 = 이번 프레임 시선)
            UpdateSituations();
        }

        /// <summary>CONNECT A8 (3번 ④ V4): 방 안 화면(허브 표지판 · 관제소 지도)이 읽는 지금 상황 · 부탁.</summary>
        private void UpdateSituations()
        {
            if (!_inside)
                return;
            ModuleInstance incidentRoom = null, requestRoom = null;
            string incident = null, request = null;
            if (_incidents != null && _incidents.TryGetActive(out var t, out var r, out _))
            {
                incident = t;
                incidentRoom = r;
            }
            if (_requests != null && _requests.TryGetPending(out var rt, out var rr))
            {
                request = rt;
                requestRoom = rr;
            }
            InteriorSituations.Set(_builder, _station.Simulation, incidentRoom, incident, requestRoom, request);
        }

        /// <summary>
        /// CONNECT_1121 3번 ③ 위치 표시 (사용자 결정 2026-11-28 — 테두리 + 화면 끝 화살표 · 상황 동안 늘 · 상황 + 주민 부탁):
        /// 상황이 있으면 상황, 없으면 첫 부탁의 지금 손댈 것 (<see cref="InteriorIncidents.TryGetFocus"/> · <see cref="InteriorRequests.TryGetFocus"/>).
        /// 그 방이 지금 방이 아니면 그 방으로 가는 첫 문 (위아래로만 이어졌으면 이동 장치)을 가리키고 글로 어디로 가는지.
        /// 목표가 벽 · 기둥 · 가구에 가렸으면 돌아가야 할 모퉁이를 가리킴 (<see cref="InteriorFocusGuide"/>, 사용자 결정 2026-12-22).
        /// 패드를 들었을 때 · 이동 장치 목적지 판 · 들어가고 나오는 중에는 숨김.
        /// </summary>
        private void UpdateFocusMarker()
        {
            if (_focus == null)
                return;
            if (!_inside || _busy || _camera == null || (_pad != null && _pad.IsRaised) || (_transitPanel != null && _transitPanel.IsOpen))
            {
                _focus.Hide();
                _guide.Reset();
                return;
            }
            if (!TryGetFocusTarget(out var bounds, out var room, out bool incident))
            {
                _focus.Hide();
                _guide.Reset();
                return;
            }
            _focusTargets.Clear();
            string label = null;
            var feet = _player.transform.position;
            bool doorstep = false;
            if (room != null && _currentModule != null && room != _currentModule
                && _builder.TryGetWayPoint(_currentModule, room, feet, out var way, out var next, out bool lift, _focusDoors))
            {
                if (lift)
                    _focusTargets.Add(new Bounds(way, new Vector3(1.4f, 2.2f, 1.4f)));
                else
                {
                    foreach (var (door, outward) in _focusDoors)
                    {
                        var size = new Vector3(1.6f, 2.2f, 1.6f);
                        var rel = new Vector3(feet.x - door.x, 0f, feet.z - door.z);
                        float along = Vector3.Dot(rel, outward);
                        // 문 앞에 섰으면 문 너머 안쪽을 가리킴 (플레이 확인 2026-12-23: 열린 문 앞에서 화살표가 발밑의 문을 가리켰음)
                        if (Mathf.Abs(along) < DoorstepNear && (rel - outward * along).magnitude < DoorstepSide)
                        {
                            doorstep = true;
                            _focusTargets.Clear();
                            _focusTargets.Add(new Bounds(door + outward * DoorstepAhead, size));
                            break;
                        }
                        _focusTargets.Add(new Bounds(door, size));
                    }
                }
                string target = RoomLabel(room);
                label = lift ? $"{target} · 위아래 이동 장치" : next == room ? $"{target} 쪽 문" : $"{RoomLabel(next)} 지나 {target}";
            }
            else
                _focusTargets.Add(bounds);
            var show = _focusTargets[0];
            if (doorstep)
                _guide.Reset();
            else if (_currentModule != null)
            {
                show = _guide.Resolve(_builder, _currentModule, _camera.transform.position, _player.transform.position, _focusTargets, out bool corner);
                if (corner)
                    label = label != null ? label + " · 이쪽으로" : "이쪽으로";
            }
            _focus.Show(_camera, show, incident ? IncidentFocusColor : HudTheme.Accent, label);
        }

        /// <summary>지금 가리킬 것: 상황 먼저, 없으면 첫 부탁 (위치 표시 · 이동 장치 목적지가 같이 씀).</summary>
        private bool TryGetFocusTarget(out Bounds bounds, out ModuleInstance room, out bool incident)
        {
            incident = false;
            if (_incidents != null && _incidents.TryGetFocus(out bounds, out room))
            {
                incident = true;
                return true;
            }
            if (_requests != null && _requests.TryGetFocus(out bounds, out room))
                return true;
            bounds = default;
            room = null;
            return false;
        }

        private static string RoomLabel(ModuleInstance m) => m != null && m.Data != null ? m.Data.DisplayName : "옆방";

        /// <summary>
        /// 11-18: 진행 중인 사고 · 부탁을 방 이름 아래에 계속 표시 (알림은 3.5초만 떠서, 그 방에 가거나 패드를 열기 전엔 화면에 안 남았음).
        /// 사고가 있으면 사고(남은 시간)만, 없으면 첫 부탁 + 나머지 수. 0.25초마다.
        /// </summary>
        private void UpdateTracker()
        {
            if (_tracker == null || Time.unscaledTime < _trackerNext)
                return;
            _trackerNext = Time.unscaledTime + 0.25f;
            string text = string.Empty;
            _trackerTarget = null;
            var contact = _station.Simulation.Contact;
            if (contact != null && contact.Boarding)
            {
                int boardLeft = Mathf.CeilToInt(contact.BoardingTimeLeft);
                text = $"{HudTheme.Icon("warning")} <color={HudText.Orange}><b>침입 드론 {contact.DronesLeft}/{contact.DronesTotal}</b></color> · {Where(contact.BoardingTarget)} · <color={(boardLeft <= 30 ? HudText.Red : HudText.Orange)}>{SpaceStation.Core.TimeText.Clock(boardLeft)}</color>";
                _trackerTarget = contact.BoardingTarget;
            }
            else if (_incidents != null && _incidents.TryGetActive(out var incident, out var incidentRoom, out int left))
            {
                // 8번 HUD H6 (사용자 2026-11-29): 사고 + 도구 아이콘 하나 (이름 글자 대신) · 다른 방이면 방 이름 · 남은 시간
                string time = left >= 0 ? $" <color={(left <= 20 ? HudText.Red : HudText.Orange)}>{SpaceStation.Core.TimeText.Clock(left)}</color>" : "";
                string icon = _incidents.TryGetActiveKind(out var kind) ? InteriorIncidentRules.IconName(kind) : "warning";
                text = $"<size=260%>{HudTheme.Icon(icon)}</size>" + (incidentRoom == _currentModule ? "" : $" {Where(incidentRoom)}") + time;
                _trackerTarget = incidentRoom;
            }
            else if (_requests != null && _requests.TryGetPending(out var request, out var requestRoom))
            {
                int more = _requests.ActiveCount - 1;
                text = $"<color={HudTheme.AccentHex}><b>부탁</b></color> {request} · {Where(requestRoom)}" +
                       (more > 0 ? $" <color={HudText.Muted}>외 {more}건</color>" : "");
                _trackerTarget = requestRoom;
            }
            _tracker.SetText(text);
        }

        /// <summary>지금 방이면 "이 방", 아니면 방 이름 + 패드 안내 (패드를 확대했으면 "눌러서 고르기").</summary>
        private string Where(ModuleInstance room)
        {
            if (room == _currentModule)
                return "이 방";
            string name = room != null && room.Data != null ? room.Data.DisplayName : "다른 방";
            string how = _pad != null && _pad.IsZoomed ? "클릭하면 패드에서 고름" : $"{KeyBindings.Label(GameAction.Pad)} 패드 지도";
            return $"{name} <color={HudText.Muted}>({how})</color>";
        }

        private ModuleInstance _trackerTarget;
        private bool _trackerHover;

        /// <summary>
        /// 12-5 패드를 확대해 마우스가 풀린 동안 상단 사고 · 부탁 줄(다른 방)을 누르면 패드가 그 모듈을 고름 → [이 방으로 이동]만 누르면 감
        /// (사용자 요청 2026-10-20 — 바깥에서 파손 창을 누르면 그 모듈로 가는 것처럼). 글자 위에 올리면 밑줄.
        /// </summary>
        private void UpdateTrackerClick()
        {
            if (_tracker == null)
                return;
            bool clickable = _pad != null && _pad.IsZoomed && !_pad.Covered && _trackerTarget != null && _trackerTarget != _currentModule && !string.IsNullOrEmpty(_tracker.text);
            bool over = false;
            var mouse = Mouse.current;
            if (clickable && mouse != null)
            {
                var canvas = _tracker.canvas;
                var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_tracker.rectTransform, mouse.position.ReadValue(), cam, out var local))
                {
                    var b = _tracker.textBounds;
                    over = local.x >= b.min.x - 6f && local.x <= b.max.x + 6f && local.y >= b.min.y - 4f && local.y <= b.max.y + 4f;
                }
            }
            // 글자 위 = UI 위 (패드 홀로그램 모형이 같은 클릭으로 골리지 않게)
            if (_tracker.raycastTarget != over)
                _tracker.raycastTarget = over;
            if (over != _trackerHover)
            {
                _trackerHover = over;
                _tracker.fontStyle = over ? _tracker.fontStyle | FontStyles.Underline : _tracker.fontStyle & ~FontStyles.Underline;
                if (over)
                    AudioService.TryPlay(l => l.UiHover);
            }
            if (over && mouse.leftButton.wasPressedThisFrame)
                _pad.FocusModule(_trackerTarget);
        }

        /// <summary>
        /// 시선이 닿은 물건: 해치(F 한 번) · 11-17 <see cref="InteriorInteractable"/>(F 길게 — 진행 막대, 다 차면 실행, 손을 뗐다 다시 눌러야 다음).
        /// </summary>
        private void UpdateInteraction()
        {
            // 손을 떼면 어디를 보고 있든 "다시 눌러야 함"을 푼다 (2026-11-26: 다 찬 대상이 사라진 뒤 허공을 보며 손을 떼면
            // 이 표시가 남아, 다음 물건에서 처음 누른 F가 먹지 않았음 — UpdateHold는 물건을 볼 때만 불림)
            if (!KeyBindings.IsPressed(GameAction.Interact))
                _holdNeedsRelease = false;
            if (_pad != null && (_pad.IsZoomed || _pad.Covered)) // 2026-12-01 바깥 창이 덮은 동안도 F 작업 쉼
            {
                _prompt.SetText(string.Empty);
                ResetHold();
                return;
            }
            var eye = _player.Eye;
            InteriorHatch hatch = null;
            InteriorInteractable item = null;
            InteriorLiftButton liftButton = null;
            // 해치는 더 멀리서도 (사용자 피드백 2026-10-14: 창고 · 융합로처럼 천장이 높은 방은 천장 해치가 눈에서 약 3.2m라 2.6m 광선이 닿지 않았음)
            float reach = Mathf.Max(_interactDistance, _hatchReach);
            if (LookHit(eye.position, eye.forward, reach, out var hit))
            {
                hatch = hit.collider.GetComponent<InteriorHatch>();
                if (hatch == null && hit.distance <= _interactDistance)
                {
                    liftButton = hit.collider.GetComponent<InteriorLiftButton>();
                    if (liftButton == null)
                        item = hit.collider.GetComponentInParent<InteriorInteractable>();
                }
            }
            if (liftButton != null)
            {
                // 진화 모듈 유리 엘리베이터 버튼 (F 한 번): 층 버튼 = 타고 그 층으로, 호출 버튼 = 엘리베이터를 이 층으로
                ResetHold();
                string label = liftButton.Prompt(_player);
                _prompt.SetText(string.IsNullOrEmpty(label) ? string.Empty : $"<b>{KeyBindings.Label(GameAction.Interact)}</b>  {label}");
                if (!string.IsNullOrEmpty(label) && KeyBindings.WasPressed(GameAction.Interact))
                    liftButton.Press(_player);
                return;
            }
            // 위아래 이동 장치: 발판 위에 섬 (어디를 보든) 또는 몸통을 바라봄 (시선이 먼저 닿은 물건보다 앞)
            float hitDistance = hit.collider != null ? hit.distance : reach;
            var transit = hatch == null ? _builder.TransitUnder(_player.transform.position) : null;
            if (transit == null && hatch == null)
                transit = _builder.TransitLookedAt(eye.position, eye.forward, Mathf.Min(reach, hitDistance + 0.3f));
            if (transit != null)
            {
                ResetHold();
                int count = _builder.Routes.From(transit.Module).Count;
                _prompt.SetText($"<b>{KeyBindings.Label(GameAction.Interact)}</b>  위아래 이동 <color={HudText.Muted}>{count}곳</color>");
                if (KeyBindings.WasPressed(GameAction.Interact))
                    OpenTransitPanel(transit);
                return;
            }
            if (item != null)
            {
                UpdateHold(item);
                return;
            }
            ResetHold();
            if (hatch == null)
                hatch = _builder.SkyLiftUnder(_player.transform.position); // 빛 다리 판 위에 섬 (발밑은 시선에 잘 안 잡힘)
            if (hatch == null || !hatch.DoorPoint.HasValue)
            {
                _prompt.SetText(string.Empty);
                return;
            }
            hatch = InteriorBuilder.Facing(hatch, eye.forward);   // 판 하나를 같이 쓰는 빛 다리 (화물 환적장) — 바라보는 쪽
            bool hasRoom = _layout.TryGetRoom(hatch.ToCell, out var room);
            string target = hasRoom && room.Module.Data != null ? room.Module.Data.DisplayName : "";
            string verb = hatch.Bridge ? "빛 다리 타고 문으로" : "빛 기둥 타고 위 문으로";
            _prompt.SetText($"<b>{KeyBindings.Label(GameAction.Interact)}</b>  {verb} <color={HudText.Muted}>{target}</color>");
            if (KeyBindings.WasPressed(GameAction.Interact))
            {
                if (hasRoom)
                    _builder.EnsureBuilt(room.Module);
                StartCoroutine(RideDoorLiftUp(hatch));
            }
        }

        // ---------------- 위아래 이동 장치 (2026-11-19) ----------------

        /// <summary>떠나는 연출 (떠오르기 · 가라앉기) · 도착 연출 시간 (초), 떠오르는 높이 · 가라앉는 깊이 (m).</summary>
        private const float TransitLeaveSeconds = 1.3f, TransitArriveSeconds = 1.1f, TransitRise = 2.2f, TransitSink = 2.0f;

        private InteriorTransitPanel _transitPanel;
        private InteriorTransit _transitFrom;
        /// <summary>방 입장 표시 (REVIEW_1115 1-9) · 마지막으로 띄운 방 (제목만 다시 그리는 경우엔 안 띄움).</summary>
        private InteriorRoomBanner _roomBanner;
        private ModuleInstance _bannerRoom;

        /// <summary>장치 앞 F: 목적지 판을 엶 (걷기 · 둘러보기 멈춤).</summary>
        private void OpenTransitPanel(InteriorTransit transit)
        {
            var stops = _builder.Routes.From(transit.Module);
            if (stops.Count == 0)
                return;
            _transitFrom = transit;
            _prompt.SetText(string.Empty);
            _player.Frozen = true;
            bool sameFloor = false;   // 같은 층에 둘 이상 = 좌우 안내도
            for (int i = 1; i < stops.Count; i++)
                sameFloor |= stops[i].Up == stops[i - 1].Up && stops[i].Floor == stops[i - 1].Floor;
            string Key(GameAction a) => KeyBindings.Label(a);
            string footer = $"{Key(GameAction.CameraForward)} · {Key(GameAction.CameraBack)} 층" +
                            (sameFloor ? $"   {Key(GameAction.CameraLeft)} · {Key(GameAction.CameraRight)} 같은 층" : "") +
                            $"   <b><color=#FFFFFF>{Key(GameAction.Interact)}</color></b> 출발   Esc 닫기";
            string name = transit.Module.Data != null ? transit.Module.Data.DisplayName : transit.Module.ToString();
            // 2026-12-22 (사용자 결정): 사고 · 부탁 쪽으로 가는 층을 처음부터 골라 두고 글로 알림
            ModuleInstance toward = null;
            string towardNote = null;
            if (TryGetFocusTarget(out _, out var goal, out bool incident))
            {
                toward = InteriorTransitRoutes.StopToward(transit.Module, goal, stops, _builder.LinksOf);
                towardNote = toward != goal ? $"{(incident ? "사고" : "부탁")} · {RoomLabel(goal)} 방향" : incident ? "사고 난 곳" : "부탁한 곳";
            }
            _transitPanel.Open(name, InteriorTransitRoutes.FloorOf(transit.Module), stops, footer, toward, towardNote);
            if (_xray != null) // 8번 HUD H5 (사용자 2026-11-29): 목적지는 X-레이 지도에서 고르기 — 판은 고르기 · 출발만, 보이는 건 지도
            {
                _transitPanel.SetVisualHidden(true);
                var stopModules = new List<ModuleInstance>();
                foreach (var s in stops)
                    stopModules.Add(s.Module);
                string keys = SpaceStation.UI.ExperienceHints.Keys((Key(GameAction.CameraForward) + " " + Key(GameAction.CameraBack), "층"),
                    (Key(GameAction.CameraLeft) + " " + Key(GameAction.CameraRight), "같은 층"), (Key(GameAction.Interact), "출발"), ("Esc", "닫기"));
                _xray.ShowDestinations(stopModules, () => _transitPanel.TryGetSelected(out var st) ? st.Module : null, keys, toward, towardNote);
            }
            AudioService.TryPlay(l => l.TransitOpen);   // 2026-11-25 장치 켜짐 (창 열기 0.5를 빌려 쓰던 자리)
        }

        /// <summary>떠나는 장치 단계의 타기 소리 (0 기본 화물 승강기 · 1 반중력 원판 · 2 혼천의 · 3 수정 꽃 · 4 성운).</summary>
        private static SoundCue TransitRideCue(SoundLibrary l, int stage)
        {
            switch (stage)
            {
                case 1: return l.TransitRide1;
                case 2: return l.TransitRide2;
                case 3: return l.TransitRide3;
                case 4: return l.TransitRide4;
                default: return l.TransitRide0;
            }
        }

        private void CloseTransitPanel()
        {
            _transitPanel.Close();
            _transitPanel.SetVisualHidden(false);
            _xray?.HideDestinations();
            if (_player != null)
                _player.Frozen = false;
        }

        /// <summary>목적지 판이 열린 동안: 위아래 (W · S · 휠 · 화살표) · 같은 층 좌우 (A · D) · F 출발 · Esc 닫기.</summary>
        private void UpdateTransitPanel()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !InputGate.EscapeConsumedThisFrame)
            {
                InputGate.ConsumeEscape();
                CloseTransitPanel();
                return;
            }
            int dRow = 0, dCol = 0;
            if (KeyBindings.WasPressed(GameAction.CameraForward) || (keyboard != null && keyboard.upArrowKey.wasPressedThisFrame))
                dRow = -1;
            else if (KeyBindings.WasPressed(GameAction.CameraBack) || (keyboard != null && keyboard.downArrowKey.wasPressedThisFrame))
                dRow = 1;
            if (KeyBindings.WasPressed(GameAction.CameraLeft) || (keyboard != null && keyboard.leftArrowKey.wasPressedThisFrame))
                dCol = -1;
            else if (KeyBindings.WasPressed(GameAction.CameraRight) || (keyboard != null && keyboard.rightArrowKey.wasPressedThisFrame))
                dCol = 1;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0.1f)
                    dRow = -1;
                else if (scroll < -0.1f)
                    dRow = 1;
            }
            if ((dRow != 0 || dCol != 0) && _transitPanel.Move(dRow, dCol))
                AudioService.TryPlay(l => l.UiHover);
            if (KeyBindings.WasPressed(GameAction.Interact) && _transitPanel.TryGetSelected(out var stop))
            {
                var from = _transitFrom;
                CloseTransitPanel();
                StartCoroutine(RideTransit(from, stop));
            }
        }

        /// <summary>
        /// 이동 장치 타기: 위로 = 발판 가운데로 모이며 떠오르다 어두워짐 → 고른 방 장치 발판 밑에서 솟아올라 섬, 아래로 = 가라앉다 어두워짐 → 위에서 내려앉음.
        /// 설정 <see cref="GameSettings.TransitRide"/>를 끄면 바로 어두워졌다가 발판 위로.
        /// </summary>
        private IEnumerator RideTransit(InteriorTransit from, TransitStop stop)
        {
            _busy = true;
            _prompt.SetText(string.Empty);
            bool ride = GameSettings.TransitRide && from != null;
            if (ride)
                AudioService.TryPlay(l => TransitRideCue(l, from.Stage));   // 2026-11-25 떠오르기 · 가라앉기 → 도착까지 한 소리 (2.7초)
            if (ride)
            {
                from.SetRiding(true);
                var carrier = new GameObject("TransitCarrier").transform;
                var start = _player.transform.position;
                carrier.position = start;
                _player.Ride(carrier);
                var pad = from.Pad(stop.Up);   // 해치 방 = 위로는 천장 해치 밑에서, 아래로는 바닥 해치에서
                float travel = stop.Up ? TransitRise : -TransitSink;
                for (float t = 0f; t < TransitLeaveSeconds; t += Time.unscaledDeltaTime)
                {
                    float k = t / TransitLeaveSeconds;
                    var p = Vector3.Lerp(start, new Vector3(pad.x, start.y, pad.z), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 2.5f)));
                    p.y = start.y + travel * k * k;   // 천천히 떠서 빨라짐
                    carrier.position = p;
                    _fade.alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(stop.Up ? 0.45f : 0.25f, stop.Up ? 0.95f : 0.85f, k));   // 가라앉을 땐 눈이 바닥에 닿기 전에 어둡게
                    yield return null;
                }
                _fade.alpha = 1f;
                _player.Dismount();
                Destroy(carrier.gameObject);
                from.SetRiding(false);
            }
            else
                yield return Fade(0f, 1f, 0.15f);

            var target = stop.Module;
            _builder.EnsureBuilt(target);
            UpdateNearbyRooms(target, force: true);
            var to = _builder.TransitOf(target);
            var arrive = to != null ? to.Pad(!stop.Up) : _builder.SpawnPoint(target, out _);   // 위로 가면 밑에서 솟음 (바닥 해치), 아래로 가면 위에서 내려앉음 (천장 해치 밑)
            float yaw = _player.transform.eulerAngles.y, pitch = _player.Pitch;
            _currentModule = null; // 제목 · 환경음 다시
            if (ride && to != null)
            {
                float offset = stop.Up ? -TransitSink : TransitRise;   // 위로 가면 발판 밑에서 솟음, 아래로 가면 위에서 내려앉음
                _player.Teleport(arrive + Vector3.up * offset, yaw, pitch);
                var carrier = new GameObject("TransitCarrier").transform;
                carrier.position = _player.transform.position;
                _player.Ride(carrier);
                to.SetRiding(true);
                for (float t = 0f; t < TransitArriveSeconds; t += Time.unscaledDeltaTime)
                {
                    float k = t / TransitArriveSeconds;
                    carrier.position = arrive + Vector3.up * (0.02f + offset * (1f - k) * (1f - k));   // 빠르게 와서 발판 앞에서 느려짐
                    _fade.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.55f, k));
                    yield return null;
                }
                _fade.alpha = 0f;
                carrier.position = arrive + Vector3.up * 0.02f;
                _player.Dismount();
                Destroy(carrier.gameObject);
                to.SetRiding(false);
            }
            else
            {
                _player.Teleport(arrive + Vector3.up * 0.05f, yaw, pitch);
                yield return Fade(1f, 0f, 0.2f);
            }
            AudioService.TryPlay(l => l.TransitArrive);   // 2026-11-25 발판에 내려앉음 (연출을 끈 설정에서도)
            UpdateNearbyRooms(RoomAtPlayer(), force: false);
            _busy = false;
        }

        private static readonly RaycastHit[] LookHits = new RaycastHit[16];

        /// <summary>
        /// 시선 광선이 처음 닿은 물체 — 물에 못 들어가게 막는 보이지 않는 벽 (`_LakeHit`)은 지나감: 물 위에 선 배 자리 (궤도 항만 뱃놀이) ·
        /// 물속 물건을 보고 쓸 수 있게 (첫 물체만 보면 물가의 벽에 막혀 배 자리 안내가 뜨지 않았음, 사용자 2026-11-16 "탑승 기능 안 나오는데").
        /// </summary>
        public static bool LookHit(Vector3 from, Vector3 dir, float reach, out RaycastHit hit)
        {
            int n = Physics.RaycastNonAlloc(from, dir, LookHits, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            hit = default;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (LookHits[i].distance >= best || LookHits[i].collider.name.EndsWith("_LakeHit"))
                    continue;
                best = LookHits[i].distance;
                hit = LookHits[i];
            }
            return best < float.MaxValue;
        }

        private void UpdateHold(InteriorInteractable item)
        {
            if (item != _holdTarget)
            {
                _holdTarget = item;
                _holdTime = 0f;
            }
            string key = KeyBindings.Label(GameAction.Interact);
            string blocked = item.Blocked != null ? item.Blocked() : null;
            string text = item.Prompt != null ? item.Prompt() : "";
            bool pressed = KeyBindings.IsPressed(GameAction.Interact);
            if (!pressed)
                _holdNeedsRelease = false;
            if (item.Completed == null)
            {
                _prompt.SetText(text); // 안내만 (11-17 ③)
                _holdTime = 0f;
            }
            else if (blocked != null)
            {
                _prompt.SetText($"<b>{key}</b>  {text}\n<size=80%><color={HudText.Red}>{blocked}</color></size>");
                if (KeyBindings.WasPressed(GameAction.Interact))
                    AudioService.TryPlay(l => l.UiError);
                _holdTime = 0f;
            }
            else if (item.Tap)
            {
                // 12-5 한 번 누르기 (층 버튼 등)
                _prompt.SetText($"<b>{key}</b>  {text}");
                _holdTime = 0f;
                if (KeyBindings.WasPressed(GameAction.Interact))
                {
                    item.Completed?.Invoke();
                    InteriorInteractable.NotifyCompleted(item); // 12-13 도전 과제
                }
            }
            else
            {
                // CONNECT A8 완충 (3번 ④ V4): 비상 공구함을 들었으면 일(사고 · 현장 수리) 하나를 절반 시간에
                bool kit = item.Work && InteriorEmergencyKit.Carrying;
                float holdSeconds = item.HoldSeconds * (kit ? InteriorEmergencyKit.HoldScale : 1f);
                _prompt.SetText($"<b>{key}</b> <size=80%><color={HudText.Muted}>길게</color></size>  {text}"
                                + (kit ? $"  <size=80%><color={HudText.Yellow}>비상 공구함으로 빨리</color></size>" : ""));
                if (pressed && !_holdNeedsRelease)
                {
                    _holdTime += Time.unscaledDeltaTime;
                    float progress = Mathf.Clamp01(_holdTime / Mathf.Max(0.05f, holdSeconds));
                    bool sound = item.HoldSeconds >= HoldSoundMin;
                    if (sound && progress < 1f)
                        HoldTone(progress);
                    item.Holding?.Invoke(progress);
                    if (progress >= 1f)
                    {
                        _holdTime = 0f;
                        _holdNeedsRelease = true;
                        if (sound)
                            AudioService.TryPlay(l => l.HoldDone);
                        if (kit && InteriorEmergencyKit.Use())
                            ShowNotice("비상 공구함을 썼어요", false);
                        item.Completed?.Invoke();
                        InteriorInteractable.NotifyCompleted(item); // 12-13 도전 과제
                    }
                }
                else
                    _holdTime = 0f;
            }
            float barSeconds = item.HoldSeconds * (item.Work && InteriorEmergencyKit.Carrying ? InteriorEmergencyKit.HoldScale : 1f);
            SetHoldBar(_holdTime > 0f ? Mathf.Clamp01(_holdTime / Mathf.Max(0.05f, barSeconds)) : -1f);
        }

        private void ResetHold()
        {
            _holdTarget = null;
            _holdTime = 0f;
            SetHoldBar(-1f);
            if (_holdLoop != null)
                _holdLoop.Target = 0f;
        }

        /// <summary>
        /// 사운드 개편 4-3 (2026-11-25): F 길게 누르기 "차오르는 음" (2D 루프) — 누른 만큼 재생 높이를 파5 → 도6 (1 → 2^(7/12))으로.
        /// 이 프레임에 다시 부르지 않으면 (손을 뗌 · 시선이 벗어남 · 다른 판이 열림) 다음 프레임에 내려감 (<see cref="HoldToneDecay"/>).
        /// </summary>
        private void HoldTone(float progress)
        {
            var s = AudioService.Instance;
            if (s == null || s.Library == null)
                return;
            if (_holdLoop == null)
            {
                if (!s.Library.HoldLoop.HasClip)
                    return;
                _holdLoop = s.CreateLoop(s.Library.HoldLoop);
                _holdLoop.FadeSpeed = 14f; // 0.07초에 켜지고 꺼짐
            }
            _holdLoop.Target = 1f;
            _holdLoop.Pitch = Mathf.Pow(2f, 7f / 12f * Mathf.Clamp01(progress));
            _holdToneFrame = Time.frameCount;
        }

        private void HoldToneDecay()
        {
            if (_holdLoop != null && _holdLoop.Target > 0f && _holdToneFrame < Time.frameCount - 1)
                _holdLoop.Target = 0f;
        }

        /// <summary>진행 막대 (음수 = 숨김).</summary>
        private void SetHoldBar(float progress)
        {
            if (_holdBar == null)
                return;
            bool on = progress >= 0f;
            if (_holdBar.gameObject.activeSelf != on)
                _holdBar.gameObject.SetActive(on);
            if (on)
                _holdFill.fillAmount = progress;
        }

        private void ShowNotice(string text, bool failed)
        {
            if (_notice == null)
                return;
            _notice.SetText(text);
            _notice.color = failed ? HudTheme.Negative : HoloUi.TextColor;
            _noticeUntil = Time.unscaledTime + 3.5f;
        }

        /// <summary>판에서 고리까지 떠오르는 시간 (초속 약 2.8 m, 1.6 ~ 4.5초) — 문 승강판 · 빛 다리.</summary>
        private static float SkyLiftSeconds(float rise) => Mathf.Clamp(rise / 2.8f, 1.6f, 4.5f);

        /// <summary>떠오른 자리 ~ 문 너머 (튜브 안) 미끄러지는 시간 (초속 약 1.6 m, 0.6 ~ 1.6초).</summary>
        private static float DoorGlideSeconds(float distance) => Mathf.Clamp(distance / 1.6f, 0.6f, 1.6f);

        /// <summary>빛 다리로 물길 위를 건너는 시간 (초속 약 1.6 m, 1.2 ~ 6초 — 같이 쓰는 위 승강판 판에서 문까지 12 m까지).</summary>
        private static float BridgeGlideSeconds(float distance) => Mathf.Clamp(distance / 1.6f, 1.2f, 6f);

        /// <summary>
        /// 문 승강판 타고 위 문으로 (2층 높이 옆문 — 모든 면 연결 ②-4): 판 가운데로 모이며 기둥을 따라 문턱 높이까지 떠오른 뒤 문을 지나 튜브 안 1.1 m까지 미끄러져 내려섬.
        /// </summary>
        private IEnumerator RideDoorLiftUp(InteriorHatch hatch)
        {
            _busy = true;
            _prompt.SetText(string.Empty);
            var lift = hatch.SkyLift;
            lift.SetRiding(true);
            AudioService.SetRideLoop(l => l.LightBridgeLoop, 1f);   // 2026-11-26 빛 판 "웅웅" (타는 동안 2D, SOUND_LIST_NEW 4-1)
            var carrier = new GameObject("DoorLiftCarrier").transform;
            var start = _player.transform.position;
            carrier.position = start;
            _player.Ride(carrier);
            var pad = lift.PadTop;
            var door = hatch.DoorPoint.Value;
            float top = door.y + 0.03f + (hatch.Bridge ? InteriorGeometry.BridgeLiftRise : 0f);
            float duration = SkyLiftSeconds(top - start.y);
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                float gather = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 3f));
                var p = Vector3.Lerp(start, new Vector3(pad.x, start.y, pad.z), gather);
                p.y = Mathf.Lerp(start.y, top, k * k * (3f - 2f * k));
                carrier.position = p;
                yield return null;
            }
            var from = new Vector3(pad.x, top, pad.z);
            if (hatch.Bridge)
            {
                // 빛 다리: 물길 위를 건너 문틀 앞 (문 평면 0.6 m 안) → 문턱 + 0.5까지 내려앉은 뒤 문을 지나 튜브로 비스듬히 내려섬
                var over = door - hatch.DoorDirection * InteriorGeometry.BridgeInset;
                over.y = top;
                float cross = BridgeGlideSeconds(Vector3.Distance(from, over));
                for (float t = 0f; t < cross; t += Time.unscaledDeltaTime)
                {
                    carrier.position = Vector3.Lerp(from, over, Mathf.SmoothStep(0f, 1f, t / cross));
                    yield return null;
                }
                float low = door.y + InteriorGeometry.BridgeLowRise;
                float down = SkyLiftSeconds(top - low);
                for (float t = 0f; t < down; t += Time.unscaledDeltaTime)
                {
                    float k = t / down;
                    carrier.position = new Vector3(over.x, Mathf.Lerp(top, low, k * k * (3f - 2f * k)), over.z);
                    yield return null;
                }
                from = new Vector3(over.x, low, over.z);
                top = door.y + 0.03f;
            }
            var to = door + hatch.DoorDirection * 1.1f;
            to.y = top;
            float glide = DoorGlideSeconds(Vector3.Distance(from, to));
            for (float t = 0f; t < glide; t += Time.unscaledDeltaTime)
            {
                carrier.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / glide));
                yield return null;
            }
            carrier.position = to;
            _player.Dismount();
            Destroy(carrier.gameObject);
            lift.SetRiding(false);
            AudioService.SetRideLoop(l => l.LightBridgeLoop, 0f);
            UpdateNearbyRooms(RoomAtPlayer(), force: false);
            _busy = false;
        }

        /// <summary>2층 높이 옆문으로 들어오면 떠오른 자리 (기둥 꼭대기)까지 미끄러진 뒤 판까지 내려앉음.</summary>
        private IEnumerator RideDoorLiftDown(InteriorHatch hatch)
        {
            _busy = true;
            _prompt.SetText(string.Empty);
            var lift = hatch.SkyLift;
            lift.SetRiding(true);
            AudioService.SetRideLoop(l => l.LightBridgeLoop, 1f);   // 2026-11-26 빛 판 "웅웅" (타는 동안 2D, SOUND_LIST_NEW 4-1)
            var carrier = new GameObject("DoorLiftCarrier").transform;
            var start = _player.transform.position;
            carrier.position = start;
            _player.Ride(carrier);
            var pad = lift.PadTop;
            if (hatch.Bridge)
            {
                // 빛 다리로 들어옴: 문틀 앞 (문 평면 0.6 m 안 · 문턱 + 0.5)으로 떠 들어간 뒤 떠올라 물길 위를 건넘 (뒤 내려앉기는 보통 문 승강판과 같음)
                var door = hatch.DoorPoint.Value;
                var low = door - hatch.DoorDirection * InteriorGeometry.BridgeInset + Vector3.up * InteriorGeometry.BridgeLowRise;
                float drift = DoorGlideSeconds(Vector3.Distance(start, low));
                for (float t = 0f; t < drift; t += Time.unscaledDeltaTime)
                {
                    carrier.position = Vector3.Lerp(start, low, Mathf.SmoothStep(0f, 1f, t / drift));
                    yield return null;
                }
                var up = new Vector3(low.x, door.y + 0.03f + InteriorGeometry.BridgeLiftRise, low.z);
                float rise = SkyLiftSeconds(up.y - low.y);
                for (float t = 0f; t < rise; t += Time.unscaledDeltaTime)
                {
                    float k = t / rise;
                    carrier.position = Vector3.Lerp(low, up, k * k * (3f - 2f * k));
                    yield return null;
                }
                start = up;
            }
            var over = new Vector3(pad.x, start.y, pad.z);
            float glide = hatch.Bridge ? BridgeGlideSeconds(Vector3.Distance(start, over)) : DoorGlideSeconds(Vector3.Distance(start, over));
            for (float t = 0f; t < glide; t += Time.unscaledDeltaTime)
            {
                carrier.position = Vector3.Lerp(start, over, Mathf.SmoothStep(0f, 1f, t / glide));
                yield return null;
            }
            float duration = SkyLiftSeconds(over.y - pad.y);
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                carrier.position = new Vector3(pad.x, Mathf.Lerp(over.y, pad.y + 0.02f, k * k * (3f - 2f * k)), pad.z);
                yield return null;
            }
            carrier.position = new Vector3(pad.x, pad.y + 0.02f, pad.z);
            _player.Dismount();
            Destroy(carrier.gameObject);
            lift.SetRiding(false);
            AudioService.SetRideLoop(l => l.LightBridgeLoop, 0f);
            UpdateNearbyRooms(RoomAtPlayer(), force: false);
            _busy = false;
        }

        // ---------------- 11-12 휴대 패드 ----------------

        /// <summary>지금 서 있는 방 (눈 높이 칸).</summary>
        private ModuleInstance RoomAtPlayer()
        {
            if (_player == null || _layout == null)
                return null;
            var cell = _builder.WorldToCell(_player.transform.position + Vector3.up * FirstPersonController.EyeHeight);
            return _layout.TryGetRoom(cell, out var room) ? room.Module : null;
        }

        /// <summary>빠른 이동: 연결된 방의 들어오는 자리로 (페이드).</summary>
        private void TravelTo(ModuleInstance module)
        {
            if (!_inside || _busy || module == null || _layout == null || !_layout.Contains(module))
                return;
            StartCoroutine(TravelRoutine(module));
        }

        private IEnumerator TravelRoutine(ModuleInstance module)
        {
            _busy = true;
            _prompt.SetText(string.Empty);
            AudioService.TryPlay(l => l.PadTravel);   // 2026-11-25 전용 소리 (창 열기 0.5를 빌려 쓰던 자리)
            yield return Fade(0f, 1f, 0.2f);
            UpdateNearbyRooms(module, force: true); // 먼 방은 아직 안 지었을 수 있음 → 도착 전에 지음
            var spawn = _builder.SpawnPoint(module, out float yaw);
            _player.Teleport(spawn + Vector3.up * 0.05f, yaw);
            _currentModule = null; // 제목 · 환경음 다시
            yield return Fade(1f, 0f, 0.25f);
            _busy = false;
        }

        private void Rebuild()
        {
            var feet = _player.transform.position;
            var cell = _builder.WorldToCell(feet + Vector3.up * FirstPersonController.EyeHeight);
            if (!_layout.TryGetRoom(cell, out var room) || !_station.Grid.TryGetModule(cell, out var module) || module != room.Module)
            {
                Exit("있던 모듈이 사라져 밖으로 나왔습니다");
                return;
            }
            _layout = InteriorLayout.Build(_station.Grid, _station.Connectivity.IsActive, module);
            _builder.Build(_layout, _player.transform);
            RefreshAllDim();
            if (_atmosphere != null)
                _atmosphere.Rebuild(_layout);
            if (_residents != null)
                _residents.Rebuild(_layout);
            if (_fieldRepair != null)
                _fieldRepair.Rebuild(_layout);
            if (_supply != null)
                _supply.Rebuild(_layout);
            if (_plants != null)
                _plants.Rebuild(_layout);
            if (_requests != null)
                _requests.Rebuild(_layout);
            if (_incidents != null)
                _incidents.Rebuild(_layout);
            if (_emergencyKit != null)
                _emergencyKit.Rebuild(_layout);
            if (_boarding != null)
                _boarding.Rebuild();
            ResetHold();
            if (_exteriorView != null)
                _exteriorView.CollectWindows();
            _currentModule = null; // 제목 다시
            UpdateNearbyRooms(module, force: true);
        }

        // ---------------- 12-3c-opt 근접 활성화 ----------------
        // 내부는 정거장 전체 방을 짓는다 (패드 지도 · 빠른 이동 · 사고/부탁이 모든 방을 씀). 대륙급(모듈 579)에서는 방을 모두 켜 두면
        // 조명 약 5,900 · 문 약 2,200 · 주민 400(스키닝) · 메시 약 38,700이 한꺼번에 돌아 프레임당 약 52ms (사용자 피드백 2026-10-14: 내부에서 렉).
        // → 플레이어가 있는 방에서 열린 통로로 NearbyDepth단계까지 이어진 방만 켜고 나머지 방(그 방의 조명 · 문 · 주민 · 연출)은 꺼 둔다.
        // 벽 너머는 보이지 않고 통로로 이어진 방만 문 · 튜브 너머로 보이므로 화면은 같다.
        // 2차 (같은 날 피드백: 들어가기 약 3초): 방 안도 처음 근처가 될 때 짓는다 (InteriorBuilder.EnsureBuilt) + 한 단계 더 먼 방은 프레임마다 하나씩 미리.
        // 대륙급 들어가기 3.0초 → 0.6초 (페이드 0.5초 포함).
        private const int NearbyDepth = 2;
        private ModuleInstance _nearbyCenter;
        private readonly HashSet<ModuleInstance> _nearby = new HashSet<ModuleInstance>();
        private readonly HashSet<ModuleInstance> _nearbyNext = new HashSet<ModuleInstance>();
        private readonly List<ModuleInstance> _frontier = new List<ModuleInstance>();
        private readonly List<ModuleInstance> _frontierNext = new List<ModuleInstance>();
        private readonly HashSet<ModuleInstance> _linked = new HashSet<ModuleInstance>();

        private void UpdateNearbyRooms(ModuleInstance center, bool force)
        {
            if (_layout == null || center == null || (!force && center == _nearbyCenter))
                return;
            _nearbyCenter = center;
            _nearbyNext.Clear();
            _nearbyNext.Add(center);
            _frontier.Clear();
            _frontier.Add(center);
            for (int depth = 0; depth < NearbyDepth; depth++)
            {
                _frontierNext.Clear();
                foreach (var room in _frontier)
                {
                    _builder.CollectLinkedRooms(room, _linked);
                    foreach (var n in _linked)
                    {
                        if (_nearbyNext.Add(n))
                            _frontierNext.Add(n);
                    }
                }
                _frontier.Clear();
                _frontier.AddRange(_frontierNext);
            }
            _builder.ShowOnly(_nearbyNext); // 방 + 닿은 통로 튜브(튜브 조명 약 1,300개). 처음 다가간 방은 여기서 지음
            _nearby.Clear();
            _nearby.UnionWith(_nearbyNext);
            // 한 단계 더 먼 방은 미리 지어 둠 (프레임마다 하나, 꺼 둔 채) — 걸어가면 방을 지을 일이 거의 없게
            _prefetch.Clear();
            foreach (var room in _frontier)
            {
                _builder.CollectLinkedRooms(room, _linked);
                foreach (var n in _linked)
                {
                    if (!_nearby.Contains(n) && !_builder.IsBuilt(n) && !_prefetch.Contains(n))
                        _prefetch.Add(n);
                }
            }
        }

        private readonly List<ModuleInstance> _prefetch = new List<ModuleInstance>();

        private void PrefetchRoom()
        {
            while (_prefetch.Count > 0)
            {
                var room = _prefetch[_prefetch.Count - 1];
                _prefetch.RemoveAt(_prefetch.Count - 1);
                if (_builder.IsBuilt(room))
                    continue;
                _builder.EnsureBuilt(room);
                return;
            }
        }

        private void HandleGridChanged(ModuleInstance _)
        {
            if (_inside)
                _rebuildPending = true;
        }

        private void HandleModuleMoved(ModuleInstance module, IReadOnlyList<Vector3Int> _) => HandleGridChanged(module); // 12-3b

        private void HandleActiveChanged(ModuleInstance _, bool __)
        {
            if (_inside)
                _rebuildPending = true; // 끊기면 방 범위도 바뀜
        }

        private void HandleDamage(Simulation.DamageInfo info) => RefreshDim(info.Module);
        private void HandleRepaired(ModuleInstance module) => RefreshDim(module);
        private void HandleGraceEnded(ModuleInstance module) => RefreshDim(module); // 연구 화면 ⑧ 유예 끝 = 지금 끊김처럼 어둡게 + 제목 "비활성"

        private void RefreshAllDim()
        {
            foreach (var room in _layout.Rooms)
                RefreshDim(room.Module);
        }

        private void RefreshDim(ModuleInstance module)
        {
            if (!_inside || _layout == null || !_layout.Contains(module))
                return;
            bool dim = !_station.Simulation.IsRunning(module) || _station.Simulation.Damage.TryGetInfo(module, out _); // 연구 화면 ⑧ 비상 연결 유예 중 = 가동 (밝게)
            _builder.SetRoomDim(module, dim);
            if (module == _currentModule)
                _currentModule = null; // 제목의 상태 갱신
        }

        // ---------------- HUD ----------------

        private void HidePanels(bool hide)
        {
            if (_hud == null)
                return;
            if (!hide)
            {
                foreach (var go in _hiddenNow)
                {
                    if (go != null)
                        go.SetActive(true);
                }
                _hiddenNow.Clear();
                _lent.Clear(); // 잠깐 켠 창 패널도 모두 제자리 (켜짐)
                _lentClosedAt = -1f;
                return;
            }
            HideList(_hiddenPanels);
            HideList(AlwaysHidden); // 12-3 · 12-3c 창 (씬에 저장된 목록에 없어도)
            if (_pausedByUs)
                HideList(_pausedHiddenPanels);
        }

        private void HideList(string[] names)
        {
            foreach (var n in names)
            {
                if (n == "Tutorial" && Tutorial != null)
                    continue; // 11-18 내부 튜토리얼 단계 안내는 안에서도 보임
                var t = _hud.Find(n) ?? FindNested(_hud, n);
                if (t == null || !t.gameObject.activeSelf)
                    continue;
                t.gameObject.SetActive(false);
                _hiddenNow.Add(t.gameObject);
            }
        }

        /// <summary>
        /// 2026-12-01: HUD 바로 아래에 없는 패널 — 11-29 H3부터 모듈 창(SelectionActions)이 실행 중 생기는 SelectionAnchor 아래로 옮겨져
        /// _hud.Find가 못 찾아 내부에서도 패드 위에 겹쳐 떴음. 한 단계 더 아래까지 찾음 (들어갈 때 한 번).
        /// </summary>
        private static Transform FindNested(Transform root, string name)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var hit = root.GetChild(i).Find(name);
                if (hit != null)
                    return hit;
            }
            return null;
        }

        private void BuildOverlay()
        {
            var ui = new HoloUi(_font, _fillSprite, null, null);
            _overlay = HoloUi.Rect("InteriorOverlay", _hud != null ? _hud : transform);
            HoloUi.Stretch(_overlay);
            // 결과 화면·일시정지 메뉴보다 아래
            var result = _hud != null ? _hud.Find("ResultScreen") : null;
            if (result != null)
                _overlay.SetSiblingIndex(result.GetSiblingIndex());

            // REVIEW_1115 1-8 조준점 꾸미기: 설정 [조준점] 탭 값을 따라 그림 (끄면 안 보이되 F 안내 · 길게 누르기 막대는 그대로)
            CrosshairView.Create(_overlay, "Crosshair");
            // CONNECT_1121 3번 ③ 위치 표시 (2026-11-28): 맨 아래 층 — 조준점 · 안내 글 · 길게 누르기 막대가 위에 그려짐
            _focus = InteriorFocusMarker.Create(_overlay, _fillSprite, ui);

            // 13-4 (사용자 피드백 2026-10-18): 방 이름 · 사고/부탁 줄을 상단 중앙으로 (왼쪽 위는 [관리] 메뉴와 겹쳤음).
            // 사건 배너(같은 상단 중앙)가 떠 있는 동안은 그 아래로 비켜 섬 (PlaceTop). 밝은 벽 · 조명 위에서도 읽히게 글자 뒤 반투명 바탕
            _titleBack = HoloUi.Rect("TitleBack", _overlay);
            _titleBack.anchorMin = _titleBack.anchorMax = _titleBack.pivot = new Vector2(0.5f, 1f);
            var back = _titleBack.gameObject.AddComponent<Image>();
            back.sprite = _fillSprite;
            back.color = new Color(0.01f, 0.03f, 0.05f, 0.8f);
            back.raycastTarget = false;
            _title = ui.Label(_overlay, "", 26f, TextAlignmentOptions.Top);
            TopCenter(_title.rectTransform, TitleTop, new Vector2(900f, 80f));

            // 11-18 진행 중인 사고 · 부탁 (방 이름 아래)
            _tracker = ui.Label(_overlay, "", 20f, TextAlignmentOptions.Top);
            TopCenter(_tracker.rectTransform, TrackerTop, new Vector2(900f, 30f));
            var banner = _hud != null ? _hud.Find("EventBanner") : null;
            _banner = banner != null ? banner.GetComponent<CanvasGroup>() : null;
            var tutorialPanel = _hud != null ? _hud.Find("Tutorial") : null;
            _tutorialPanel = tutorialPanel != null ? tutorialPanel.gameObject : null;

            _prompt = ui.Label(_overlay, "", 22f, TextAlignmentOptions.Center);
            var prt = _prompt.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0f); // 사용자 2026-11-29: 화면 아래쪽 고정 자리 (조준점 바로 아래면 바라보는 버튼 글자 · 물건을 가림) — 체험 안내 상자 (아래 52 ~) 위
            prt.anchoredPosition = new Vector2(0f, 236f);
            prt.sizeDelta = new Vector2(700f, 56f);

            // 11-17 길게 누르기 진행 막대 (조준점 바로 아래)
            _holdBar = HoloUi.Rect("HoldBar", _overlay);
            _holdBar.anchorMin = _holdBar.anchorMax = new Vector2(0.5f, 0.5f);
            _holdBar.anchoredPosition = new Vector2(0f, -26f);
            _holdBar.sizeDelta = new Vector2(120f, 6f);
            var barBack = _holdBar.gameObject.AddComponent<Image>();
            barBack.sprite = _fillSprite;
            barBack.color = new Color(0f, 0f, 0f, 0.55f);
            barBack.raycastTarget = false;
            var fillRt = HoloUi.Rect("Fill", _holdBar);
            HoloUi.Stretch(fillRt, new Vector2(1f, 1f), new Vector2(-1f, -1f));
            _holdFill = fillRt.gameObject.AddComponent<Image>();
            _holdFill.sprite = _fillSprite;
            _holdFill.type = Image.Type.Filled;
            _holdFill.fillMethod = Image.FillMethod.Horizontal;
            _holdFill.color = HudTheme.Accent;
            _holdFill.raycastTarget = false;
            _holdBar.gameObject.SetActive(false);

            // 11-17 알림 (현장 수리 완료 · 자원 부족 등)
            _notice = ui.Label(_overlay, "", 20f, TextAlignmentOptions.Center);
            var nrt = _notice.rectTransform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 0.5f);
            nrt.anchoredPosition = new Vector2(0f, 120f);
            nrt.sizeDelta = new Vector2(700f, 34f);

            // REVIEW_1115 1-9 방 입장 표시 (조준점 위, 잠깐)
            _roomBanner = new InteriorRoomBanner(ui, _fillSprite, _overlay);

            // 2026-11-19 위아래 이동 장치 목적지 판
            _transitPanel = new InteriorTransitPanel(ui, _fillSprite, _overlay);

            var hint = ui.Label(_overlay, "", 18f, TextAlignmentOptions.Bottom);
            var hrt = hint.rectTransform;
            hrt.anchorMin = new Vector2(0f, 0f);
            hrt.anchorMax = new Vector2(1f, 0f);
            hrt.pivot = new Vector2(0.5f, 0f);
            hrt.anchoredPosition = new Vector2(0f, 20f);
            hrt.sizeDelta = new Vector2(0f, 30f);
            hint.color = new Color(0.86f, 0.92f, 0.98f, 1f); // 2026-11-30: 흐린 회색은 밝은 방 · 바닥 위에서 안 보였음 → 밝은 글 + 진한 판 + 밝은 키 칸 (C안)
            UI.TextBacking.Attach(hint, pad: new Vector2(14f, 6f), keycaps: true);
            _hint = hint;
            KeyBindings.Changed += RefreshHint;
            RefreshHint();

            var fade = HoloUi.Rect("Fade", _overlay);
            HoloUi.Stretch(fade);
            var black = fade.gameObject.AddComponent<Image>();
            black.color = Color.black;
            black.raycastTarget = false;
            _fade = fade.gameObject.AddComponent<CanvasGroup>();
            _fade.alpha = 0f;
            _fade.blocksRaycasts = false;
            _fade.ignoreParentGroups = true; // 2026-12-01: 바깥 창이 덮은 동안 오버레이를 숨겨도 (_overlayGroup) 페이드는 따로
            _overlayGroup = _overlay.gameObject.AddComponent<CanvasGroup>();
            // 12-3c-opt: 들어가기 화면 (방 이름 · 상태 · 에어록 단계 · 팁) — 들어갈 때만 (나갈 때 · 빠른 이동 페이드에는 없음)
            _enterScreen = InteriorEnterScreen.Create(fade, _holoArt, _font, _fillSprite);
            // 들어갈 때 페이드가 보이도록 오버레이 자체는 켜 두고 내용만 숨김
            _overlay.gameObject.SetActive(true);
            SetContentVisible(false);
            InsideChanged += SetContentVisible;
        }

        private const float TitleTop = 20f, TrackerTop = 88f, BannerGap = 10f, BackPadX = 28f, BackPadY = 8f;
        private CanvasGroup _banner;
        private RectTransform _titleBack;
        private GameObject _tutorialPanel;
        private float _topShift = -1f;
        private readonly Vector3[] _bannerCorners = new Vector3[4];

        private static void TopCenter(RectTransform rt, float top, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -top);
            rt.sizeDelta = size;
        }

        /// <summary>13-4: 사건 배너가 보이는 동안 방 이름 · 사고/부탁 줄을 배너 아래로 + 글자 크기에 맞춘 바탕.</summary>
        private void PlaceTop()
        {
            float shift = 0f;
            if (_banner != null && _banner.alpha > 0.05f)
            {
                ((RectTransform)_banner.transform).GetWorldCorners(_bannerCorners);
                float bottom = _overlay.InverseTransformPoint(_bannerCorners[0]).y; // 배너 아래 끝 (오버레이 좌표)
                shift = Mathf.Max(0f, Mathf.Round(_overlay.rect.yMax - bottom + BannerGap - TitleTop));
            }
            if (!Mathf.Approximately(shift, _topShift))
            {
                _topShift = shift;
                _title.rectTransform.anchoredPosition = new Vector2(0f, -(TitleTop + shift));
                _tracker.rectTransform.anchoredPosition = new Vector2(0f, -(TrackerTop + shift));
            }
            // 바탕: 방 이름 (+ 사고/부탁 줄이 있으면 그 줄까지) 크기 (TMP가 글자가 바뀔 때만 다시 잼)
            bool tracked = !string.IsNullOrEmpty(_tracker.text);
            float width = Mathf.Min(_title.rectTransform.sizeDelta.x, Mathf.Max(_title.preferredWidth, tracked ? _tracker.preferredWidth : 0f));
            float height = tracked ? TrackerTop - TitleTop + _tracker.preferredHeight : _title.preferredHeight;
            bool show = !string.IsNullOrEmpty(_title.text);
            if (_titleBack.gameObject.activeSelf != show)
                _titleBack.gameObject.SetActive(show);
            _titleBack.anchoredPosition = new Vector2(0f, -(TitleTop + shift) + BackPadY);
            _titleBack.sizeDelta = new Vector2(Mathf.Round(width + BackPadX * 2f), Mathf.Round(height + BackPadY * 2f));
        }

        private void SetContentVisible(bool on)
        {
            foreach (Transform child in _overlay)
            {
                if (child != _fade.transform)
                    child.gameObject.SetActive(on);
            }
        }

        private void RefreshHint()
        {
            var hint = _hint;
            if (hint == null)
                return;
            string move = $"{KeyBindings.Label(GameAction.CameraForward)}{KeyBindings.Label(GameAction.CameraLeft)}{KeyBindings.Label(GameAction.CameraBack)}{KeyBindings.Label(GameAction.CameraRight)}";
            // 8번 HUD H8 (사용자 2026-11-29): 키 모양 칸 + 한 단어, 몇 번 써 본 조작은 사라짐 (ControlHints)
            _hintVersion = ControlHints.Version;
            hint.SetText(ControlHints.Line(false,
                ("in.move", move, "이동"), ("in.look", "마우스", "둘러보기"), ("in.run", "Shift", "달리기"),
                ("in.use", KeyBindings.Label(GameAction.Interact), "작업"), ("in.pad", KeyBindings.Label(GameAction.Pad), "패드"),
                ("in.map", KeyBindings.Label(GameAction.XRayMap), "지도"), ("in.exit", "Esc", "나가기")));
        }

        private IEnumerator Fade(float from, float to, float seconds)
        {
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / seconds);
                _fade.alpha = Mathf.Lerp(from, to, t * t * (3f - 2f * t)); // 부드럽게 시작 · 끝 (눈이 적응하게)
                yield return null;
            }
        }

        /// <summary>들어가기 화면이 보이는 최소 시간 (방 이름 · 팁을 읽을 수 있게 — 대륙급도 짓기는 약 0.1초).</summary>
        private const float EnterScreenMinSeconds = 0.8f;

        private IEnumerator FadeEnterScreen(float from, float to, float seconds)
        {
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / seconds);
                _enterScreen.Alpha = Mathf.Lerp(from, to, t * t * (3f - 2f * t));
                yield return null;
            }
        }

        /// <summary>들어갈 방 상태 글 (색만이 아니라 글자로 — 사용자 색약).</summary>
        private string EnterState(ModuleInstance module) => EnterStateText(_station.Simulation, module);

        /// <summary>
        /// 들어가기 화면 상태 글: 멈춤 = 비활성, 연구 화면 ⑧ 비상 연결 유예 중 = "비상 연결: 0:25 뒤 멈춤 · 코어와 다시 이으면 계속 가동" (사용자 결정 2026-11-30),
        /// 파손 · 정상은 지금 그대로. 비상 연결이 없으면 지금과 같음.
        /// </summary>
        public static string EnterStateText(StationSimulation sim, ModuleInstance module)
        {
            if (sim == null || module == null)
                return "";
            if (sim.InDisconnectGrace(module))
                return $"비상 연결: {TimeText.Clock(sim.DisconnectGraceLeft(module))} 뒤 멈춤 · 코어와 다시 이으면 계속 가동";
            if (!sim.IsRunning(module))
                return "비활성 · 비상 조명만 켜져 있어요";
            if (sim.Damage.TryGetInfo(module, out _))
                return "파손 · 안에서 직접 고칠 수 있어요";
            return "정상 가동 중";
        }
    }
}
