using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace SpaceStation.Building
{
    /// <summary>
    /// 면 클릭 고스트 배치.
    /// Tab / Shift+Tab: 건설 탭 전환 (4-5) / 숫자키 1~9: 현재 탭 안의 모듈 선택 / 좌클릭: 배치 확정 (선택 유지)
    /// 회전(기본 R) / 우클릭·Esc: 선택 취소. 키는 KeyBindings(7-5)에서 바꿀 수 있다
    /// 12-3b 이동 모드(<see cref="BeginMove"/>): 같은 고스트로 옮길 자리를 고르고 좌클릭 = 이동 확정(모드 끝, 옮긴 모듈 다시 선택).
    /// 옮기는 모듈의 콜라이더는 모드 동안 꺼서 그 모듈 면이 아니라 주변 모듈 면을 가리키게 한다.
    /// CONNECT M7 묶음 옮기기(<see cref="BeginGroupMove"/>): 묶음 모양 그대로 고스트 여럿 · 회전 키 = 대표 모듈 중심으로 묶음째 90도 ·
    /// 가리킨 면에 묶음의 가장 안쪽 층이 붙음 · 옮기면 끊기는 모듈은 경고만 (<see cref="GroupCut"/>).
    /// </summary>
    public sealed class BuildController : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private StationController _station;
        [SerializeField] private Camera _camera;
        [Tooltip("건설 메뉴 순서. 탭은 ModuleData.Category로 나뉘고, 숫자키는 탭 안의 순서")]
        [SerializeField] private List<ModuleData> _buildableModules = new List<ModuleData>();

        [Header("Ghost")]
        [SerializeField] private Material _ghostMaterial;
        [SerializeField] private Color _validColor = new Color(0.2f, 1f, 0.3f, 0.45f);
        [SerializeField] private Color _invalidColor = new Color(1f, 0.2f, 0.2f, 0.45f);
        [Tooltip("배치 가능/불가 색 전환 속도")]
        [SerializeField, Min(0.1f)] private float _colorBlendSpeed = 14f;
        [Header("Dock Lane (8-0)")]
        [Tooltip("배치 중 이미 지은 채굴 도킹의 접근로 표시 색")]
        [SerializeField] private Color _existingLaneColor = new Color(1f, 0.72f, 0.2f, 0.16f);
        [Tooltip("고스트 도킹 접근로: 고스트 색에 곱하는 알파")]
        [SerializeField, Range(0f, 1f)] private float _ghostLaneAlpha = 0.5f;
        [Tooltip("접근로 판 크기 (칸 대비 가로·세로)")]
        [SerializeField, Range(0.3f, 1f)] private float _laneCellScale = 0.7f;
        [Tooltip("접근로 판 두께 (칸 대비) — 얇은 활주로처럼")]
        [SerializeField, Range(0.01f, 1f)] private float _laneThickness = 0.05f;
        private Color _ghostColor;
        private Color _appliedGhostColor = new Color(-1f, -1f, -1f, -1f);

        [Header("Raycast")]
        [SerializeField] private LayerMask _moduleMask = ~0;
        [SerializeField] private float _maxRayDistance = 500f;

        [Header("빈 곳 자석 (4b ⑦, 2026-12-07)")]
        [Tooltip("빈 곳을 가리키면 커서에서 이 거리(화면 픽셀) 안의 가장 가까운 붙일 자리에 미리보기 (0 = 끔)")]
        [SerializeField, Min(0f)] private float _snapMaxPixels = 280f;
        [SerializeField, Range(0.02f, 0.3f)] private float _snapDotSize = 0.07f;
        [SerializeField, Range(0f, 1f)] private float _snapDotAlpha = 0.55f;

        private ModuleData _selected;
        private ModuleInstance _moving; // 12-3b 이동 모드 (null = 건설) · 묶음이면 대표 모듈
        private readonly List<Collider> _movingColliders = new List<Collider>();
        // CONNECT M7 묶음 옮기기 (null = 한 개)
        private List<ModuleInstance> _movingGroup;
        private readonly List<Vector3Int> _groupOrigins = new List<Vector3Int>();
        private readonly List<int> _groupRotations = new List<int>();
        private readonly List<Transform> _groupGhostParts = new List<Transform>();
        private List<SpaceStation.Data.ResourceAmount> _groupCost;
        private int _groupCut;
        private PlacementResult _groupSpatial;
        private Vector3Int _groupKeyCell;
        private int _groupKeyRotation = -1;
        private int _groupKeyVersion = -1;
        private int _rotation;
        private GameObject _ghost;
        private Renderer[] _ghostRenderers;
        private MaterialPropertyBlock _propertyBlock;
        private bool _hasTarget;
        private bool _targetValid;
        private PlacementResult _targetResult;
        private bool? _appliedValid;
        private Vector3Int _targetCell;
        private readonly List<ModuleCategory> _categories = new List<ModuleCategory>();
        private readonly List<ModuleData> _categoryModules = new List<ModuleData>();
        private ModuleCategory _category;
        private StationConnectors _connectors; // 5-6 고스트 통로 미리보기
        // 8-0 도킹 접근로 표시 (반투명 홀로그램 칸, 풀링)
        private readonly List<GameObject> _laneCells = new List<GameObject>();
        private readonly List<Renderer> _laneRenderers = new List<Renderer>();
        private readonly List<Vector3Int> _existingLanes = new List<Vector3Int>();
        private readonly List<Vector3Int> _laneScratch = new List<Vector3Int>();
        private bool _existingLanesDirty = true;
        private int _laneUsed;

        /// <summary>선택된 모듈이 바뀔 때 (null = 배치 모드 해제).</summary>
        public event Action<ModuleData> SelectionChanged;
        /// <summary>건설 탭이 바뀔 때.</summary>
        public event Action<ModuleCategory> CategoryChanged;
        /// <summary>배치 중 회전 (R).</summary>
        public event Action Rotated;
        /// <summary>배치 확정 성공.</summary>
        public event Action<ModuleInstance> Placed;
        /// <summary>배치할 수 없는 자리에 클릭함.</summary>
        public event Action<PlacementResult> PlaceRejected;
        /// <summary>12-3b 이동 확정 (옮긴 모듈).</summary>
        public event Action<ModuleInstance> Moved;
        /// <summary>12-3b 이동 모드 취소 (옮기려던 모듈).</summary>
        public event Action<ModuleInstance> MoveCancelled;
        /// <summary>CONNECT M7 묶음 옮기기 끝 · 취소 (묶음, 대표) — <see cref="Moved"/> · <see cref="MoveCancelled"/> 다음에 옴.</summary>
        public event Action<IReadOnlyList<ModuleInstance>, ModuleInstance> GroupMoveEnded;

        public ModuleData Selected => _selected;
        /// <summary>12-3b 옮기는 중인 모듈 (건설 중이면 null). 묶음이면 대표 모듈.</summary>
        public ModuleInstance Moving => _moving;
        /// <summary>CONNECT M7 묶음째 옮기는 중이면 그 묶음 (아니면 null).</summary>
        public IReadOnlyList<ModuleInstance> MovingGroup => _movingGroup;
        /// <summary>묶음 옮기기: 모듈마다 새 자리 · 회전 (<see cref="MovingGroup"/> 순서, 미리보기용).</summary>
        public IReadOnlyList<Vector3Int> GroupOrigins => _groupOrigins;
        public IReadOnlyList<int> GroupRotations => _groupRotations;
        /// <summary>묶음 자리 · 회전 · 격자가 바뀔 때마다 오름 (미리보기가 다시 계산할 때를 앎).</summary>
        public int GroupTargetVersion { get; private set; }
        private int _groupPreviewVersion = -1;
        /// <summary>CONNECT M7 지금 자리로 옮기면 코어에서 끊기는 모듈 수 (묶음 · 대상이 있을 때만 의미).</summary>
        public int GroupCut => _groupCut;
        /// <summary>CONNECT M7 묶음 이동 비용 (묶음 옮기는 중일 때만).</summary>
        public IReadOnlyList<SpaceStation.Data.ResourceAmount> GroupCost => _groupCost;
        public StationController Station => _station;
        public IReadOnlyList<ModuleData> BuildableModules => _buildableModules;
        /// <summary>모듈이 있는 탭만 (방어 탭은 모듈이 생기면 나타남).</summary>
        public IReadOnlyList<ModuleCategory> Categories => _categories;
        public ModuleCategory Category => _category;
        /// <summary>현재 탭의 모듈 (숫자키 순서).</summary>
        public IReadOnlyList<ModuleData> CategoryModules => _categoryModules;
        /// <summary>고스트를 놓을 대상 면이 있는지 (마우스가 모듈 위에 있고 UI 위가 아님).</summary>
        public bool HasTarget => _hasTarget;
        /// <summary>현재 대상 셀의 배치 판정 결과. HasTarget일 때만 의미 있음.</summary>
        public PlacementResult TargetResult => _targetResult;
        public Vector3Int TargetCell => _targetCell;
        public int Rotation => _rotation;

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();
            if (_camera == null)
                _camera = Camera.main;
            if (_station != null)
                _connectors = _station.GetComponent<StationConnectors>();
            // 12-12 자유 건설 (사용자 결정 2026-11-29): 진화 모듈도 건설 메뉴에 바로 — 분류마다 "진화 …" 탭 (재료 없이 놓음, 합성도 그대로)
            var sim = _station != null ? _station.Simulation : null;
            if (sim != null && sim.FreeBuild && sim.Synthesis != null)
            {
                foreach (var recipe in sim.Synthesis.Recipes)
                    if (recipe != null && recipe.Result != null && !_buildableModules.Contains(recipe.Result))
                        _buildableModules.Add(recipe.Result);
                var synthesis = sim.Synthesis;
                BuildCategories.TabOf = m => synthesis.IsRecipeResult(m) ? m.Category.Evolved() : m.Category;
            }
            else
                BuildCategories.TabOf = null;
            BuildCategories.GetAvailable(_buildableModules, _categories);
            _category = _categories.Count > 0 ? _categories[0] : default;
            BuildCategories.Filter(_buildableModules, _category, _categoryModules);
        }

        private void Start()
        {
            // StationController.Awake에서 그리드가 만들어진 뒤 구독
            if (_station == null || _station.Grid == null)
                return;
            RefreshModules(); // 13-6a 시뮬레이션이 생긴 뒤 열린 것만
            _station.Grid.ModulePlaced += MarkLanesDirty;
            _station.Grid.ModuleRemoved += MarkLanesDirty;
            _station.Grid.ModuleMoved += MarkLanesDirtyMoved;
        }

        private void MarkLanesDirtyMoved(ModuleInstance _, IReadOnlyList<Vector3Int> __) => _existingLanesDirty = true;

        private void OnDestroy()
        {
            BuildCategories.TabOf = null; // 12-12 판이 끝나면 탭 나누기 비움
            if (_station != null && _station.Grid != null)
            {
                _station.Grid.ModulePlaced -= MarkLanesDirty;
                _station.Grid.ModuleRemoved -= MarkLanesDirty;
                _station.Grid.ModuleMoved -= MarkLanesDirtyMoved;
            }
        }

        private void MarkLanesDirty(ModuleInstance _) => _existingLanesDirty = true;

        public void SetCategory(ModuleCategory category)
        {
            if (category == _category || !_categories.Contains(category))
                return;
            _category = category;
            FilterCategory();
            CategoryChanged?.Invoke(_category); // 배치 중인 모듈은 유지
        }

        /// <summary>13-6a: 보이는 모듈 · 탭이 바뀜 (해금 · 규칙이 열림).</summary>
        public event Action ModulesChanged;

        /// <summary>
        /// 13-6a (사용자 결정 2026-10-16): 열린 모듈만 · 열리는 등급 → 가격 순으로 탭 · 숫자키 목록을 다시 계산.
        /// 건설 메뉴가 해금이 바뀔 때 부른다. 지금 탭이 비면 첫 탭으로.
        /// </summary>
        public void RefreshModules()
        {
            BuildCategories.GetAvailable(_buildableModules, _categories, Revealed);
            bool moved = !_categories.Contains(_category) && _categories.Count > 0;
            if (moved)
                _category = _categories[0];
            FilterCategory();
            ModulesChanged?.Invoke();
            if (moved)
                CategoryChanged?.Invoke(_category);
        }

        private void FilterCategory() => BuildCategories.Filter(_buildableModules, _category, _categoryModules, Revealed, UnlockGrade);

        private SpaceStation.Simulation.StationProgression Progression =>
            _station != null && _station.Simulation != null ? _station.Simulation.Progression : null;

        /// <summary>건설 메뉴에 보이는지 (시뮬레이션이 없으면 모두).</summary>
        public bool Revealed(ModuleData data)
        {
            var p = Progression;
            return p == null || p.IsRevealed(data);
        }

        private int UnlockGrade(ModuleData data)
        {
            var p = Progression;
            return p != null ? p.UnlockOrder(data) : 0;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null || mouse == null || InputGate.Blocked || SpaceStation.UI.HudWindows.FullScreen) // 연구 화면 ②: 건설 단축키 · 배치 멈춤
                return;

            HandleSelectionKeys(keyboard);
            if (_selected == null)
                return;

            if ((keyboard.escapeKey.wasPressedThisFrame && !InputGate.EscapeConsumedThisFrame) || mouse.rightButton.wasPressedThisFrame)
            {
                var cancelled = _moving;
                var cancelledGroup = _movingGroup;
                Select(null);
                InputGate.NoteSelectionEnded(); // 2026-12-06: 배치를 막 끝낸 바로 뒤 Esc는 일시정지 메뉴를 열지 않음
                if (keyboard.escapeKey.wasPressedThisFrame)
                    InputGate.ConsumeEscape(); // 같은 프레임 일시정지 메뉴도 (실행 순서와 무관하게)
                if (cancelled != null)
                {
                    InputGate.ConsumeEscape(); // 다시 선택한 모듈을 같은 Esc로 풀지 않게 (일시정지 메뉴도 안 열림)
                    MoveCancelled?.Invoke(cancelled);
                    if (cancelledGroup != null)
                        GroupMoveEnded?.Invoke(cancelledGroup, cancelled);
                }
                return;
            }

            if (KeyBindings.WasPressed(GameAction.Rotate))
            {
                _rotation = GridDirections.NormalizeRotation(_rotation + 1);
                Rotated?.Invoke();
            }

            if (UiPointer.IsOverUi())
                _hasTarget = false; // HUD 위에서는 고스트 숨김, 클릭 무시
            else
                UpdateTarget(mouse.position.ReadValue());
            UpdateGhost();
            UpdateLanes();
            UpdateSnapLine();

            if (_hasTarget && mouse.leftButton.wasPressedThisFrame)
            {
                if (!_targetValid)
                    PlaceRejected?.Invoke(_targetResult);
                else if (_movingGroup != null)
                {
                    var pivot = _moving;
                    var group = _movingGroup;
                    if (_station.Simulation.TryMoveGroup(group, _groupOrigins, _groupRotations))
                    {
                        InputGate.ConsumeClick();
                        Select(null);
                        Moved?.Invoke(pivot);
                        GroupMoveEnded?.Invoke(group, pivot);
                    }
                }
                else if (_moving != null)
                {
                    var module = _moving;
                    if (_station.Simulation.TryMove(module, _targetCell, _rotation))
                    {
                        InputGate.ConsumeClick(); // 같은 클릭으로 다른 모듈이 선택되지 않게
                        Select(null);
                        Moved?.Invoke(module);
                    }
                }
                else if (_station.TryPlace(_selected, _targetCell, _rotation, out var placed))
                    Placed?.Invoke(placed);
                // 배치 직후 같은 셀은 점유되므로 다음 프레임에 다시 판정된다.
            }
        }

        /// <summary>
        /// 12-3b: 이미 지은 모듈을 옮기는 모드 시작 (지금 회전에서 시작). 옮길 수 없는 모듈이면 false
        /// (사유는 <see cref="StationSimulation.CheckMovable"/>).
        /// </summary>
        public bool BeginMove(ModuleInstance module)
        {
            if (module == null || _station.Simulation.CheckMovable(module) != SpaceStation.Simulation.MoveBlock.None)
                return false;
            Select(null);
            _moving = module;
            if (_station.TryGetView(module, out var view))
            {
                foreach (var c in view.GetComponentsInChildren<Collider>())
                {
                    if (!c.enabled)
                        continue;
                    c.enabled = false;
                    _movingColliders.Add(c);
                }
            }
            _selected = module.Data;
            _rotation = module.Rotation;
            _hasTarget = false;
            _existingLanesDirty = true; // 옮기는 도킹의 접근로는 빼고 다시
            RebuildGhost();
            UpdateLanes();
            SelectionChanged?.Invoke(_selected);
            return true;
        }

        /// <summary>
        /// CONNECT M7: 묶음째 옮기는 모드 시작 (pivot = 대표 모듈 — 회전 중심 · 고스트 이름). 묶음이 하나뿐이면 한 개 옮기기와 같음.
        /// 옮길 수 없는 묶음이면 false (사유는 <see cref="StationSimulation.CheckGroupMovable"/>).
        /// </summary>
        public bool BeginGroupMove(IReadOnlyList<ModuleInstance> group, ModuleInstance pivot)
        {
            if (group == null || group.Count == 0 || pivot == null || !Contains(group, pivot))
                return false;
            if (group.Count == 1)
                return BeginMove(pivot);
            if (_station.Simulation.CheckGroupMovable(group, out _) != SpaceStation.Simulation.MoveBlock.None)
                return false;
            Select(null);
            _moving = pivot;
            _movingGroup = new List<ModuleInstance>(group);
            _groupCost = _station.Simulation.GetGroupMoveCost(_movingGroup);
            _groupKeyVersion = -1;
            foreach (var m in _movingGroup)
            {
                if (!_station.TryGetView(m, out var view))
                    continue;
                foreach (var c in view.GetComponentsInChildren<Collider>())
                {
                    if (!c.enabled)
                        continue;
                    c.enabled = false;
                    _movingColliders.Add(c);
                }
            }
            _selected = pivot.Data;
            _rotation = pivot.Rotation;
            _hasTarget = false;
            _existingLanesDirty = true;
            RebuildGhost();
            UpdateLanes();
            SelectionChanged?.Invoke(_selected);
            return true;
        }

        private static bool Contains(IReadOnlyList<ModuleInstance> list, ModuleInstance module)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == module)
                    return true;
            }
            return false;
        }

        private void EndMove()
        {
            foreach (var c in _movingColliders)
            {
                if (c != null)
                    c.enabled = true;
            }
            _movingColliders.Clear();
            _moving = null;
            _movingGroup = null;
            _groupCost = null;
            _groupCut = 0;
            _existingLanesDirty = true;
        }

        public void Select(ModuleData data)
        {
            if (data == _selected && _moving == null)
                return;

            if (_moving != null)
                EndMove();
            _selected = data;
            _rotation = 0;
            _hasTarget = false;
            RebuildGhost();
            UpdateLanes(); // 해제하면 접근로 표시도 숨김
            _snapped = false;
            UpdateSnapLine(); // 자석 점도
            SelectionChanged?.Invoke(_selected);
        }

        /// <summary>건설 메뉴 버튼용: 같은 모듈을 다시 고르면 해제.</summary>
        public void ToggleSelect(ModuleData data)
        {
            Select(_selected == data ? null : data);
        }

        private void HandleSelectionKeys(Keyboard keyboard)
        {
            if (KeyBindings.WasPressed(GameAction.NextCategory))
            {
                SetCategory(BuildCategories.Cycle(_categories, _category, keyboard.shiftKey.isPressed ? -1 : 1));
                return;
            }
            int count = Mathf.Min(_categoryModules.Count, 9);
            for (int i = 0; i < count; i++)
            {
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame)
                {
                    ToggleSelect(_categoryModules[i]);
                    return;
                }
            }
        }

        private void UpdateTarget(Vector2 screenPosition)
        {
            _hasTarget = false;
            _snapped = false;
            var ray = _camera.ScreenPointToRay(screenPosition);
            // 배치는 칸 상자(Visual)로 면을 판정한다 — 모델 모양 Pick 콜라이더(12-0)는 제외
            if (!Physics.Raycast(ray, out var hit, _maxRayDistance, ModulePick.PlacementMask(_moduleMask), QueryTriggerInteraction.Ignore))
            {
                TrySnap(screenPosition); // 4b ⑦: 빈 곳 = 가장 가까운 붙일 자리
                return;
            }

            var hitCell = GridConfig.GetHitCell(hit.point, hit.normal);
            if (!_station.Grid.IsOccupied(hitCell))
            {
                TrySnap(screenPosition); // 모듈이 아닌 콜라이더 (광맥 바위 등)
                return;
            }

            _targetCell = GridConfig.GetAdjacentCell(hit.point, hit.normal);
            var outward = _targetCell - hitCell;
            if (_movingGroup != null)
            {
                UpdateGroupTarget(outward);
                return;
            }
            if (_selected.TerminalOnly)
                AutoOrientDock(outward);
            // 8-4: 면 안쪽으로 뻗는 셀이 있는 모듈(가운데 원점인 회전 링 등)은 그만큼 바깥으로 띄워 면에 붙인다
            _targetCell = PlacementRules.AnchorOnFace(_selected, _targetCell, outward, _rotation);
            _targetResult = _moving != null
                ? _station.Simulation.EvaluateMove(_moving, _targetCell, _rotation)
                : _station.EvaluatePlacement(_selected, _targetCell, _rotation);
            _targetValid = _targetResult == PlacementResult.Valid;
            _hasTarget = true;
        }

        /// <summary>
        /// CONNECT M7: 묶음 자리 = 가리킨 면에 묶음의 가장 안쪽 층이 붙게 · 대표 모듈 중심 회전. 공간 판정은 자리 · 회전 · 격자가 바뀔 때만
        /// (묶음을 잠깐 옮겨 보고 코어에서 닿는 모듈을 세므로), 비용은 매 프레임.
        /// </summary>
        private void UpdateGroupTarget(Vector3Int outward)
        {
            int delta = GridDirections.NormalizeRotation(_rotation - _moving.Rotation);
            _targetCell = GroupMove.AnchorOnFace(_movingGroup, _moving, _targetCell, outward, delta);
            var grid = _station.Grid;
            if (_targetCell != _groupKeyCell || _rotation != _groupKeyRotation || grid.Version != _groupKeyVersion)
            {
                _groupKeyCell = _targetCell;
                _groupKeyRotation = _rotation;
                _groupKeyVersion = grid.Version;
                GroupMove.Resolve(_movingGroup, _moving, _targetCell, delta, _groupOrigins, _groupRotations);
                GroupTargetVersion++;
                _groupSpatial = _station.Simulation.EvaluateGroupMove(_movingGroup, _groupOrigins, _groupRotations, out _groupCut);
                if (_groupSpatial == PlacementResult.InsufficientResources)
                    _groupSpatial = PlacementResult.Valid; // 비용은 아래에서 매 프레임
            }
            _targetResult = _groupSpatial == PlacementResult.Valid && !_station.Simulation.Resources.CanAfford(_groupCost)
                ? PlacementResult.InsufficientResources
                : _groupSpatial;
            _targetValid = _targetResult == PlacementResult.Valid;
            _hasTarget = true;
        }

        /// <summary>
        /// 8-0: 도킹은 클릭한 면에서 바깥쪽(normal)으로 입구가 향하도록 회전을 자동으로 맞춘다 (뒷면 = 클릭한 모듈).
        /// 위·아래 면이면 입구가 수평이라 맞출 수 없으므로 수동 회전 유지.
        /// </summary>
        private void AutoOrientDock(Vector3Int outward)
        {
            _rotation = DockRotationFor(outward, _rotation);
        }

        private int DockRotationFor(Vector3Int outward, int fallback)
        {
            if (outward.y != 0)
                return fallback;
            for (int r = 0; r < 4; r++)
            {
                if (PlacementRules.DockFrontWorld(_selected, r) == outward)
                    return r;
            }
            return fallback;
        }

        // ---------------- 4b ⑦ 빈 곳 자석 (2026-12-07, 사용자 고른 A) ----------------
        // 검증 판 6 · 7: 모듈을 고른 뒤 빈 곳을 가리키면 미리보기가 안 떠 "안 지어진다"고 헤맴 (모듈 면을 가리켜야만 떴음)
        // → 빈 곳이면 커서에서 가장 가까운 (화면 거리) 붙일 자리에 미리보기 + 커서 → 자리 옅은 점. 모듈 면을 가리키면 지금과 같음.

        private struct SnapCandidate
        {
            public Vector3Int Cell;
            public int Rotation;
            public Vector3 Center;
        }

        private readonly List<SnapCandidate> _snapCandidates = new List<SnapCandidate>();
        private readonly HashSet<(Vector3Int, int)> _snapSeen = new HashSet<(Vector3Int, int)>();
        private int _snapKeyVersion = -1;
        private ModuleData _snapKeyData;
        private int _snapKeyRotation;
        private ModuleInstance _snapKeyMoving;
        private bool _snapped;
        private Vector2 _snapCursor;
        private readonly List<GameObject> _snapDots = new List<GameObject>();
        private readonly List<Renderer> _snapDotRenderers = new List<Renderer>();
        private int _snapDotUsed;

        /// <summary>공간 규칙은 통과한 자리 (비용 · 해금 · 개수 · 튜토리얼로 막힌 것은 빨간 미리보기로 이유를 보여 줌).</summary>
        private static bool SnapAllowed(PlacementResult r) =>
            r == PlacementResult.Valid || r == PlacementResult.InsufficientResources || r == PlacementResult.ModuleLocked
            || r == PlacementResult.LimitReached || r == PlacementResult.TutorialLocked;

        private void TrySnap(Vector2 screenPosition)
        {
            if (_movingGroup != null || _selected == null || _snapMaxPixels <= 0f)
                return;
            RefreshSnapCandidates();
            float best = _snapMaxPixels * _snapMaxPixels;
            int bestIndex = -1;
            for (int i = 0; i < _snapCandidates.Count; i++)
            {
                var sp = _camera.WorldToScreenPoint(_snapCandidates[i].Center);
                if (sp.z <= 0f)
                    continue;
                float d = ((Vector2)sp - screenPosition).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    bestIndex = i;
                }
            }
            if (bestIndex < 0)
                return;
            var c = _snapCandidates[bestIndex];
            _targetCell = c.Cell;
            _rotation = c.Rotation;
            _targetResult = _moving != null
                ? _station.Simulation.EvaluateMove(_moving, _targetCell, _rotation)
                : _station.EvaluatePlacement(_selected, _targetCell, _rotation);
            _targetValid = _targetResult == PlacementResult.Valid;
            _hasTarget = true;
            _snapped = true;
            _snapCursor = screenPosition;
        }

        /// <summary>붙일 수 있는 자리 목록 — 격자 · 고른 모듈 · 회전 (도킹은 면마다 자동) · 옮기는 모듈이 바뀔 때만 다시 셈.</summary>
        private void RefreshSnapCandidates()
        {
            var grid = _station.Grid;
            int keyRotation = _selected.TerminalOnly ? -1 : _rotation;
            if (grid.Version == _snapKeyVersion && _selected == _snapKeyData && keyRotation == _snapKeyRotation && _moving == _snapKeyMoving)
                return;
            _snapKeyVersion = grid.Version;
            _snapKeyData = _selected;
            _snapKeyRotation = keyRotation;
            _snapKeyMoving = _moving;
            _snapCandidates.Clear();
            _snapSeen.Clear();
            foreach (var m in grid.Modules)
            {
                if (m == _moving)
                    continue;
                foreach (var cell in m.Cells)
                {
                    foreach (var outward in GridDirections.Faces)
                    {
                        var adjacent = cell + outward;
                        if (grid.IsOccupied(adjacent))
                            continue;
                        int rotation = _rotation;
                        if (_selected.TerminalOnly)
                        {
                            if (outward.y != 0)
                                continue; // 도킹은 옆면에만
                            rotation = DockRotationFor(outward, _rotation);
                        }
                        var target = PlacementRules.AnchorOnFace(_selected, adjacent, outward, rotation);
                        if (!_snapSeen.Add((target, rotation)))
                            continue;
                        var result = _moving != null
                            ? _station.Simulation.EvaluateMove(_moving, target, rotation)
                            : _station.EvaluatePlacement(_selected, target, rotation);
                        if (SnapAllowed(result))
                            _snapCandidates.Add(new SnapCandidate { Cell = target, Rotation = rotation, Center = GridConfig.CellToWorld(target) });
                    }
                }
            }
        }

        /// <summary>자석으로 붙었을 때 커서 → 미리보기 사이 옅은 점 (고스트 재질 · 색, 양 끝은 비움).</summary>
        private void UpdateSnapLine()
        {
            _snapDotUsed = 0;
            if (_snapped && _hasTarget && _selected != null)
            {
                var ray = _camera.ScreenPointToRay(_snapCursor);
                Vector3 end = GridConfig.CellToWorld(_targetCell);
                float depth = Vector3.Dot(end - ray.origin, ray.direction);
                if (depth > 0f)
                {
                    Vector3 start = ray.origin + ray.direction * depth;
                    float length = Vector3.Distance(start, end);
                    int count = Mathf.Clamp(Mathf.RoundToInt(length / (GridConfig.CellSize * 0.3f)), 2, 16);
                    var color = _ghostColor;
                    color.a *= _snapDotAlpha;
                    for (int i = 1; i < count; i++)
                        AddSnapDot(Vector3.Lerp(start, end, i / (float)count), color);
                }
            }
            for (int i = _snapDotUsed; i < _snapDots.Count; i++)
            {
                if (_snapDots[i].activeSelf)
                    _snapDots[i].SetActive(false);
            }
        }

        private void AddSnapDot(Vector3 position, Color color)
        {
            if (_snapDotUsed >= _snapDots.Count)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "SnapDot";
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one * (_snapDotSize * GridConfig.CellSize);
                var r = go.GetComponent<Renderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (_ghostMaterial != null)
                    r.sharedMaterial = _ghostMaterial;
                _snapDots.Add(go);
                _snapDotRenderers.Add(r);
            }
            var dot = _snapDots[_snapDotUsed];
            dot.transform.position = position;
            if (!dot.activeSelf)
                dot.SetActive(true);
            _propertyBlock.SetColor(BaseColorId, color);
            _snapDotRenderers[_snapDotUsed].SetPropertyBlock(_propertyBlock);
            _snapDotUsed++;
        }

        /// <summary>8-0: 배치 중 도킹 접근로 표시. 이미 지은 도킹 = 호박색, 고스트 도킹 = 고스트 색.</summary>
        private void UpdateLanes()
        {
            _laneUsed = 0;
            if (_selected != null)
            {
                if (_existingLanesDirty)
                    RebuildExistingLanes();
                foreach (var cell in _existingLanes)
                    AddLane(cell, _existingLaneColor);
                if (_hasTarget && _movingGroup != null)
                {
                    // CONNECT M7: 묶음 속 도킹 · 고리의 새 접근로
                    var c = _ghostColor;
                    c.a *= _ghostLaneAlpha;
                    for (int i = 0; i < _movingGroup.Count && i < _groupOrigins.Count; i++)
                    {
                        var data = _movingGroup[i].Data;
                        if (data == null || (!data.TerminalOnly && data.KeepClearCells.Count == 0))
                            continue;
                        PlacementRules.GetDockLane(data, _groupOrigins[i], _groupRotations[i], _laneScratch);
                        foreach (var cell in _laneScratch)
                            AddLane(cell, c);
                        PlacementRules.GetKeepClearCells(data, _groupOrigins[i], _groupRotations[i], _laneScratch);
                        foreach (var cell in _laneScratch)
                            AddLane(cell, c);
                    }
                }
                else if (_hasTarget && (_selected.TerminalOnly || _selected.KeepClearCells.Count > 0))
                {
                    var c = _ghostColor;
                    c.a *= _ghostLaneAlpha;
                    PlacementRules.GetDockLane(_selected, _targetCell, _rotation, _laneScratch);
                    foreach (var cell in _laneScratch)
                        AddLane(cell, c);
                    PlacementRules.GetKeepClearCells(_selected, _targetCell, _rotation, _laneScratch);
                    foreach (var cell in _laneScratch)
                        AddLane(cell, c);
                }
            }
            for (int i = _laneUsed; i < _laneCells.Count; i++)
            {
                if (_laneCells[i].activeSelf)
                    _laneCells[i].SetActive(false);
            }
        }

        private void RebuildExistingLanes()
        {
            _existingLanesDirty = false;
            _existingLanes.Clear();
            foreach (var m in _station.Grid.Modules)
            {
                if (m.Data == null || m == _moving || (_movingGroup != null && _movingGroup.Contains(m)))
                    continue;
                if (m.Data.TerminalOnly)
                    PlacementRules.GetDockLane(m.Data, m.Origin, m.Rotation, _laneScratch);
                else if (m.Data.KeepClearCells.Count > 0) // 대형 토러스 고리 안쪽도 접근로처럼 표시
                    PlacementRules.GetKeepClearCells(m.Data, m.Origin, m.Rotation, _laneScratch);
                else
                    continue;
                foreach (var cell in _laneScratch)
                {
                    if (!_station.Grid.IsOccupied(cell)) // 예전 규칙 도킹 · 예전 세이브 토러스는 막혀 있을 수 있음
                        _existingLanes.Add(cell);
                }
            }
        }

        private void AddLane(Vector3Int cell, Color color)
        {
            if (_laneUsed >= _laneCells.Count)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "DockLane";
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                go.transform.localScale = new Vector3(_laneCellScale, _laneThickness, _laneCellScale) * GridConfig.CellSize;
                var r = go.GetComponent<Renderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (_ghostMaterial != null)
                    r.sharedMaterial = _ghostMaterial;
                _laneCells.Add(go);
                _laneRenderers.Add(r);
            }
            var cellGo = _laneCells[_laneUsed];
            cellGo.transform.position = GridConfig.CellToWorld(cell);
            if (!cellGo.activeSelf)
                cellGo.SetActive(true);
            _propertyBlock.SetColor(BaseColorId, color);
            _laneRenderers[_laneUsed].SetPropertyBlock(_propertyBlock);
            _laneUsed++;
        }

        private void UpdateGhost()
        {
            if (_ghost == null)
                return;

            _ghost.SetActive(_hasTarget);
            if (!_hasTarget)
            {
                if (_connectors != null)
                    _connectors.HidePreview();
                return;
            }

            if (_movingGroup != null)
            {
                // CONNECT M7: 부모는 그대로 두고 모듈마다 새 자리 (고스트 순서 = 묶음 순서)
                for (int i = 0; i < _groupGhostParts.Count && i < _groupOrigins.Count; i++)
                {
                    if (_groupGhostParts[i] != null)
                        _groupGhostParts[i].SetPositionAndRotation(GridConfig.CellToWorld(_groupOrigins[i]), GridDirections.ToQuaternion(_groupRotations[i]));
                }
            }
            else
                _ghost.transform.SetPositionAndRotation(
                    GridConfig.CellToWorld(_targetCell),
                    GridDirections.ToQuaternion(_rotation));

            // 5-4: 초록 ↔ 빨강을 부드럽게 전환 (홀로그램 셰이더의 _BaseColor)
            var target = _targetValid ? _validColor : _invalidColor;
            if (_appliedValid == null)
                _ghostColor = target;
            _appliedValid = _targetValid;
            if (_ghostColor != target)
                _ghostColor = Color.Lerp(_ghostColor, target, 1f - Mathf.Exp(-_colorBlendSpeed * Time.unscaledDeltaTime));
            if ((Vector4)_ghostColor != (Vector4)_appliedGhostColor)
            {
                _appliedGhostColor = _ghostColor;
                _propertyBlock.SetColor(BaseColorId, _ghostColor);
                foreach (var r in _ghostRenderers)
                    r.SetPropertyBlock(_propertyBlock);
            }
            if (_connectors != null)
            {
                if (_movingGroup != null)
                {
                    // 사용자 2026-11-29: 묶음 전체로 통로 미리보기 (전엔 묶음이면 껐음) — 모양은 자리가 바뀔 때만
                    bool recompute = GroupTargetVersion != _groupPreviewVersion;
                    _groupPreviewVersion = GroupTargetVersion;
                    _connectors.ShowGroupPreview(_movingGroup, _groupOrigins, _groupRotations, _ghostColor, recompute);
                }
                else
                    _connectors.ShowPreview(_selected, _targetCell, _rotation, _ghostColor, _moving);
            }
        }

        private void RebuildGhost()
        {
            if (_ghost != null)
                Destroy(_ghost);
            _ghost = null;
            _ghostRenderers = null;
            _appliedValid = null;
            _appliedGhostColor = new Color(-1f, -1f, -1f, -1f); // 새 렌더러에 색을 다시 적용
            if (_connectors != null)
                _connectors.HidePreview();

            _groupGhostParts.Clear();
            if (_movingGroup != null)
            {
                // CONNECT M7: 묶음 고스트 = 빈 부모 아래 모듈마다 하나 (프리팹 없는 모듈은 자리만 비워 둠)
                _ghost = new GameObject("Ghost_Group");
                _ghost.transform.SetParent(transform, false);
                foreach (var m in _movingGroup)
                {
                    if (m.Data == null || m.Data.Prefab == null)
                    {
                        _groupGhostParts.Add(null);
                        continue;
                    }
                    var part = Instantiate(m.Data.Prefab, _ghost.transform);
                    part.name = "Ghost_" + m.Data.name;
                    _groupGhostParts.Add(part.transform);
                }
            }
            else
            {
                if (_selected == null || _selected.Prefab == null)
                    return;
                _ghost = Instantiate(_selected.Prefab, transform);
                _ghost.name = "Ghost_" + _selected.name;
            }
            foreach (var c in _ghost.GetComponentsInChildren<Collider>())
            {
                c.enabled = false; // 같은 프레임 레이캐스트에 걸리지 않도록 즉시 끔
                Destroy(c);
            }

            _ghostRenderers = _ghost.GetComponentsInChildren<Renderer>();
            foreach (var r in _ghostRenderers)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (_ghostMaterial != null)
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++)
                        mats[i] = _ghostMaterial;
                    r.sharedMaterials = mats;
                }
            }
            _ghost.SetActive(false);
        }
    }
}
