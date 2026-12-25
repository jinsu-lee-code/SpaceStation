using SpaceStation.Building;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;

namespace SpaceStation.UI
{
    /// <summary>
    /// 하단 상태 표시줄.
    /// 안내 줄: 현재 모드(대기/배치/선택) 조작 안내와 배치 불가 사유 — 상태가 바뀔 때만 갱신.
    /// 알림 줄: 철거·분리·고갈 등 일시 메시지.
    /// </summary>
    public sealed class StatusBar : MonoBehaviour
    {
        [SerializeField] private BuildController _build;
        [SerializeField] private ModuleSelectionController _selection;
        [SerializeField] private StationController _station;
        [SerializeField] private ResourceController _resources;
        [SerializeField] private EventEffectController _eventEffects;
        [SerializeField] private SelectionActionsPanel _selectionActions;
        [SerializeField] private ProgressionController _progression;
        [Tooltip("12-3 합성 위치 지정 (없으면 합성 안내 없음)")]
        [SerializeField] private SynthesisController _synthesis;
        [SerializeField] private TMP_Text _hintText;
        [SerializeField] private TMP_Text _messageText;
        [SerializeField] private float _messageSeconds = 3f;
        [Tooltip("5-8: 시작 후 이 시간(실시간 초) 동안만 조작 안내를 보여주고, 이후에는 H로 켜고 끈다")]
        [SerializeField] private float _idleHintSeconds = 60f;

        /// <summary>
        /// 알림 한 줄이 나올 때 (아이콘까지 붙인 글) — 연구 화면이 열린 동안 오른쪽 자원 창 아래 알림 카드 (<see cref="NoticeCards"/>)가 받음 (2026-11-30 사용자).
        /// </summary>
        public static event System.Action<string> MessageShown;
        /// <summary>참이면 아래 가운데 알림 줄을 띄우지 않음 (HUD 알림 카드 <see cref="HudNotices"/>가 있으면 늘 그쪽 — 시작 순서와 상관없이 지금 있는지로 판단).</summary>
        public static bool CardsTakeOver => HudNotices.Instance != null;

        /// <summary>바깥 조작 안내 줄 글자 크기 (2026-11-30 — 씬 값이 더 작으면 이것으로).</summary>
        public const float HintFontSize = 18f;

        private float _messageUntil;
        private bool _helpPinned;      // H로 켠 상태
        private bool _helpDismissed;   // 시간이 지났거나 첫 건설을 함
        private UiTween _messageTween;
        private int _disconnectedThisFrame;

        // 안내 줄 캐시 키
        private ModuleData _shownBuild;
        private ModuleInstance _shownSelection;
        private bool _shownSelectionActive;
        private bool _shownHasTarget;
        private PlacementResult _shownResult;
        private int _shownDamageState;
        private Vector3Int _shownTargetCell;
        private int _shownRotation;
        private int _shownGroupCount; // CONNECT M7 묶음 수 · 끊김 경고
        private int _shownGroupCut;
        private bool _hintInitialized;
        private Settings.HintMode _shownHints;
        private readonly System.Collections.Generic.List<AppliedAdjacency> _previewSelf = new System.Collections.Generic.List<AppliedAdjacency>();
        private readonly System.Collections.Generic.List<string> _previewNeighbors = new System.Collections.Generic.List<string>();

        private void Start()
        {
            // 2026-11-30 사용자 "조작 안내가 잘 안 보인다는 평" (두 번): 안내 줄 18 px · 밝은 글 + 글 뒤 진한 판 (둥근 틀), 접힌 줄도 같은 크기 · 밝기
            if (_hintText != null)
            {
                _hintText.fontSize = Mathf.Max(_hintText.fontSize, HintFontSize);
                _hintText.color = new Color(0.86f, 0.92f, 0.98f, 1f);
                TextBacking.Attach(_hintText, pad: new Vector2(14f, 4f), keycaps: true); // C안: 진한 판 + 밝은 테두리 + 밝은 키 칸
            }
            _selection.Removed += HandleRemoved;
            _selection.RemoveRejected += HandleRemoveRejected;
            _station.Connectivity.ActiveStateChanged += HandleActiveStateChanged;
            _resources.Simulation.DepletionChanged += HandleDepletionChanged;
            _resources.Population.PopulationChanged += HandlePopulationChanged;
            if (_station.Simulation.Residents != null)
            {
                _station.Simulation.Residents.Arrived += HandleResidentArrived;
                _station.Simulation.Residents.Left += HandleResidentLeft;
                _station.Simulation.Residents.Promoted += HandleResidentsPromoted;
            }
            _resources.Damage.Destroyed += HandleDestroyed;
            _resources.Damage.Repaired += HandleRepaired;
            _resources.Durability.WornOut += HandleWornOut;
            if (_eventEffects != null)
                _eventEffects.Reported += HandleEffectReported;
            if (_selectionActions != null)
            {
                _selectionActions.ActionFailed += HandleActionFailed;
                _selectionActions.ActionDone += HandleActionDone;
            }
            if (_progression != null)
                _progression.Progression.GradeChanged += HandleGradeChanged;
            _station.Simulation.Research.Completed += HandleResearchCompleted;
            if (_station.Simulation.Supply != null)
                _station.Simulation.Supply.ResearchPointsGained += HandleResearchPointsGained; // 4a R3: 연구소 없이 처음 포인트 → 건설 바 연구소 칸 깜빡임
            _station.Simulation.Automation.Performed += HandleAutomationPerformed;
            _station.Simulation.Automation.ReserveWaitStarted += HandleReserveWaitStarted;
            Save.SaveManager.Notice += HandleSaveNotice;
            TutorialGate.Blocked += HandleActionFailed; // 11-18 튜토리얼 중 막힌 조작
            KeyBindings.Changed += HandleKeysChanged;
            _station.Grid.ModulePlaced += HandleModulePlaced;
            _station.Grid.ModuleRemoved += HandleModuleRemovedForLimit;
            if (_progression != null)
                _shownLimit = _progression.Progression.CurrentLimit(_station.Grid);
            _messageText.SetText(string.Empty);
            var group = _messageText.GetComponent<CanvasGroup>();
            if (group == null)
                group = _messageText.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            // 레이아웃 그룹 안이라 위치는 그대로 두고 알파만 (offset 0)
            _messageTween = new UiTween(null, group, Vector2.zero, 0.15f, 0.45f);
        }

        private void OnDestroy()
        {
            if (_selection != null)
            {
                _selection.Removed -= HandleRemoved;
                _selection.RemoveRejected -= HandleRemoveRejected;
            }
            if (_station != null && _station.Connectivity != null)
                _station.Connectivity.ActiveStateChanged -= HandleActiveStateChanged;
            if (_resources != null && _resources.Simulation != null)
                _resources.Simulation.DepletionChanged -= HandleDepletionChanged;
            if (_resources != null && _resources.Population != null)
                _resources.Population.PopulationChanged -= HandlePopulationChanged;
            if (_station != null && _station.Simulation != null && _station.Simulation.Residents != null)
            {
                _station.Simulation.Residents.Arrived -= HandleResidentArrived;
                _station.Simulation.Residents.Left -= HandleResidentLeft;
                _station.Simulation.Residents.Promoted -= HandleResidentsPromoted;
            }
            if (_station != null && _station.Simulation != null && _station.Simulation.Supply != null)
                _station.Simulation.Supply.ResearchPointsGained -= HandleResearchPointsGained;
            if (_resources != null && _resources.Damage != null)
            {
                _resources.Damage.Destroyed -= HandleDestroyed;
                _resources.Damage.Repaired -= HandleRepaired;
                _resources.Durability.WornOut -= HandleWornOut;
            }
            if (_eventEffects != null)
                _eventEffects.Reported -= HandleEffectReported;
            if (_selectionActions != null)
            {
                _selectionActions.ActionFailed -= HandleActionFailed;
                _selectionActions.ActionDone -= HandleActionDone;
            }
            if (_progression != null && _progression.Progression != null)
                _progression.Progression.GradeChanged -= HandleGradeChanged;
            if (_station != null && _station.Simulation != null)
            {
                _station.Simulation.Research.Completed -= HandleResearchCompleted;
                _station.Simulation.Automation.Performed -= HandleAutomationPerformed;
                _station.Simulation.Automation.ReserveWaitStarted -= HandleReserveWaitStarted;
            }
            Save.SaveManager.Notice -= HandleSaveNotice;
            TutorialGate.Blocked -= HandleActionFailed;
            KeyBindings.Changed -= HandleKeysChanged;
            if (_station != null && _station.Grid != null)
            {
                _station.Grid.ModulePlaced -= HandleModulePlaced;
                _station.Grid.ModuleRemoved -= HandleModuleRemovedForLimit;
            }
        }

        /// <summary>철거·등급 변화로 바뀐 한도는 알림 없이 기준값만 갱신 (다시 늘 때만 알림).</summary>
        private void HandleModuleRemovedForLimit(ModuleInstance _) => SyncShownLimit();

        private void SyncShownLimit()
        {
            if (_progression != null)
                _shownLimit = _progression.Progression.CurrentLimit(_station.Grid);
        }

        private int _shownLimit = -1;

        /// <summary>8-0: 최고 등급에서 모듈 수로 채굴 도킹 최대 수가 늘면 알림.</summary>
        private void HandleModulePlaced(ModuleInstance _)
        {
            if (_progression == null)
                return;
            var p = _progression.Progression;
            int limit = p.CurrentLimit(_station.Grid);
            if (_shownLimit >= 0 && limit > _shownLimit && p.IsAtOrAboveVictory && p.LimitedModule != null && !p.NoLimits) // 12-12 자유 건설은 한도 없음
                ShowMessage($"<color={HudTheme.GreenHex}>{p.LimitedModule.DisplayName} 최대 {limit}개로 증가 (모듈 {SpaceStation.Simulation.StationProgression.CountGradeModules(_station.Grid)}개)</color>");
            _shownLimit = limit;
        }

        private void HandleKeysChanged() => _hintInitialized = false; // 7-5: 안내 문구의 키 이름 다시 그림

        private static string K(GameAction action) => KeyBindings.Label(action);

        /// <summary>대기 중 조작 안내 (현재 키 설정 반영) — 8번 HUD H8: 키 모양 칸 + 한 단어, 익숙해진 조작은 뺌 (고정이면 모두).</summary>
        private string IdleHint(bool pinned) => ControlHints.Line(pinned,
            ("out.tab", K(GameAction.NextCategory), "건설 탭"), ("out.slot", "1~9", "모듈"), ("out.select", "클릭", "선택"),
            ("out.orbit", $"휠 드래그{ControlHints.KeySeparator}{K(GameAction.CameraYawLeft)}{ControlHints.KeySeparator}{K(GameAction.CameraYawRight)}", "회전")); // 2026-12-06 4번 검증: 가운데 버튼만 적혀 있어 키 회전을 못 찾음

        private int _hintVersion = -1;

        /// <summary>8번 HUD H8: 바깥 조작을 써 본 횟수 (누른 순간만).</summary>
        private void NoteControlsUsed()
        {
            if (KeyBindings.WasPressed(GameAction.NextCategory))
                ControlHints.Used("out.tab");
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && !HudWindows.FullScreen) // 연구 화면 ③: 1 ~ 8 = 레벨 고르기 (건설 칸을 쓴 것으로 세지 않음)
                for (var k = UnityEngine.InputSystem.Key.Digit1; k <= UnityEngine.InputSystem.Key.Digit9; k++)
                    if (keyboard[k].wasPressedThisFrame)
                    {
                        ControlHints.Used("out.slot");
                        break;
                    }
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && _selection != null && _selection.Selected != null)
                ControlHints.Used("out.select");
            if ((mouse != null && mouse.middleButton.wasPressedThisFrame) || KeyBindings.WasPressed(GameAction.CameraYawLeft) || KeyBindings.WasPressed(GameAction.CameraYawRight))
                ControlHints.Used("out.orbit");
            if (_hintVersion != ControlHints.Version)
            {
                _hintVersion = ControlHints.Version;
                _hintInitialized = false;
            }
        }

        private void HandleSaveNotice(string message, bool warning)
        {
            ShowMessage($"<color={(warning ? HudText.Orange : "#7FD8FF")}>{message}</color>");
        }

        private bool _labNudged;

        /// <summary>
        /// 4a R3 (2026-12-07, 사용자 고른 "R3 둘 다"): 연구소가 없을 때 처음 연구 포인트를 받으면 건설 바 연구소 칸을 45초 깜빡임 (판에 한 번 · 튜토리얼 중엔 안 함).
        /// 4번 검증 세 판 모두 등급 보상 포인트를 받고도 연구소를 짓지 않음. 알림 글의 다음 할 일은 등급 보상 쪽 (InteriorBonusSystem).
        /// </summary>
        private void HandleResearchPointsGained(SpaceStation.Simulation.ResearchPointSource source, int amount)
        {
            var sim = _station.Simulation;
            if (_labNudged || amount <= 0 || sim.Research == null || sim.Research.LabSlots > 0 || !sim.Research.IsOpen || (sim.Tutorial != null && sim.Tutorial.Active))
                return;
            var lab = BuildAttention.FindLab(FindFirstObjectByType<SpaceStation.Building.BuildController>());
            if (lab == null)
                return;
            _labNudged = true;
            BuildAttention.Point(lab, 45f);
        }

        private void HandleResearchCompleted(ResearchCategoryData category, int level)
        {
            var def = category.GetLevel(level);
            string name = category.MaxLevel == 1 ? category.DisplayName : $"{category.DisplayName} Lv.{level}";
            ShowMessage($"<color=#7CFF9A><b>연구 완료: {name}</b>  ·  {def?.Description}</color>");
        }

        private void HandleAutomationPerformed(int maintained, int rebuilt, bool batch)
        {
            if (!batch)
                return; // 자동 정비는 알리지 않음 — 잦아서 하단 알림을 다 가림 (사용자 피드백 2026-11-02)
            var sb = new System.Text.StringBuilder("일괄 정비: ");
            if (maintained > 0)
                sb.Append("정비 ").Append(maintained).Append("개");
            if (rebuilt > 0)
                sb.Append(maintained > 0 ? " · " : "").Append("재건축 ").Append(rebuilt).Append("개");
            ShowMessage($"<color=#7FD8FF>{sb}</color>");
        }

        /// <summary>자원 보호선 때문에 자동 정비가 멈추기 시작함 — 한 번만 (사용자 피드백 2026-10-15).</summary>
        private void HandleReserveWaitStarted(ResourceType type, float shortfall)
        {
            var auto = _station.Simulation.Automation;
            ShowMessage($"<color={HudText.Orange}>자동 정비 대기: {ResearchView.WaitText(auto)} · 연구 창({KeyBindings.Label(GameAction.Research)})</color>");
        }

        private void Update()
        {
            NoteControlsUsed();
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && !InputGate.Blocked && KeyBindings.WasPressed(GameAction.ToggleHelp))
            {
                _helpPinned = !_helpPinned;
                _hintInitialized = false; // 다시 그림
            }
            if (!_helpDismissed && (Time.unscaledTime > _idleHintSeconds || _build.Selected != null))
            {
                _helpDismissed = true;
                _hintInitialized = false;
            }
            if (Settings.GameSettings.Hints != _shownHints)
            {
                _shownHints = Settings.GameSettings.Hints;
                _hintInitialized = false;
            }
            UpdateHint();
            if (CardsTakeOver && _messageUntil > 0f) // 카드가 맡은 동안 떠 있던 줄도 거둠
            {
                _messageUntil = 0f;
                _messageTween?.Hide();
            }
            _messageTween?.Update();
            if (_messageUntil > 0f && Time.unscaledTime >= _messageUntil)
            {
                _messageUntil = 0f;
                _messageTween?.Hide();
            }
        }

        private void LateUpdate()
        {
            _disconnectedThisFrame = 0;
        }

        private string _shownSynthesisHint;

        private void UpdateHint()
        {
            // 12-3: 합성 위치 지정 중이면 그 안내 (판정 사유 포함)
            if (_synthesis != null && _synthesis.Active)
            {
                if (_synthesis.Hint != _shownSynthesisHint)
                {
                    _shownSynthesisHint = _synthesis.Hint;
                    _hintText.SetText(_shownSynthesisHint);
                }
                _hintInitialized = false; // 끝나면 원래 안내를 다시 그림
                return;
            }
            _shownSynthesisHint = null;

            var build = _build.Selected;
            var selected = build == null ? _selection.Selected : null;
            bool selectedActive = selected != null && _station.Simulation.IsRunning(selected); // 연구 화면 ⑧ 비상 연결 유예 중은 가동 (남은 시간은 선택 정보 창)
            bool hasTarget = build != null && _build.HasTarget;
            var result = hasTarget ? _build.TargetResult : PlacementResult.Valid;
            // 0 정상, 1 파손, 2 수리 중
            // 3 수리 대기 (4-6)
            int damageState = selected != null && _resources.Damage.TryGetInfo(selected, out var info) ? (info.IsRepairing ? 2 : info.IsQueued ? 3 : 1) : 0;

            var targetCell = hasTarget ? _build.TargetCell : Vector3Int.zero;
            int rotation = build != null ? _build.Rotation : 0;
            var movingGroup = build != null ? _build.MovingGroup : null;
            int groupCount = movingGroup != null ? movingGroup.Count : selected != null ? _selection.Group.Count : 0;
            int groupCut = movingGroup != null && hasTarget ? _build.GroupCut : 0;

            if (_hintInitialized && build == _shownBuild && selected == _shownSelection && selectedActive == _shownSelectionActive
                && hasTarget == _shownHasTarget && result == _shownResult && damageState == _shownDamageState
                && targetCell == _shownTargetCell && rotation == _shownRotation && groupCount == _shownGroupCount && groupCut == _shownGroupCut)
                return;
            _shownTargetCell = targetCell;
            _shownRotation = rotation;
            _shownGroupCount = groupCount;
            _shownGroupCut = groupCut;

            _hintInitialized = true;
            _shownBuild = build;
            _shownSelection = selected;
            _shownSelectionActive = selectedActive;
            _shownHasTarget = hasTarget;
            _shownResult = result;
            _shownDamageState = damageState;

            if (build != null)
            {
                var moving = _build.Moving; // 12-3b 이동 모드
                string text = movingGroup != null // CONNECT M7 묶음째
                    ? $"<b>묶음 {movingGroup.Count}개</b> 옮기기 ({HudText.Cost(_build.GroupCost)})    {ControlHints.Key("좌클릭")} 확정    {ControlHints.Key(K(GameAction.Rotate))} 회전 <size=80%>({build.DisplayName} 중심)</size>    {ControlHints.Key("우클릭 · Esc")} 취소" // H8 꼴 (2026-11-29)
                    : moving != null
                    ? $"<b>{build.DisplayName}</b> 옮기기 ({HudText.Cost(_station.Simulation.GetMoveCost(moving))})    {ControlHints.Key("좌클릭")} 확정    {ControlHints.Key(K(GameAction.Rotate))} 회전    {ControlHints.Key("우클릭 · Esc")} 취소"
                    : $"<b>{build.DisplayName}</b>    {ControlHints.Key("좌클릭")} 배치    {ControlHints.Key(K(GameAction.Rotate))} 회전    {ControlHints.Key("우클릭 · Esc")} 취소";
                if (hasTarget && result != PlacementResult.Valid)
                    text += $"\n<color={HudText.Red}>{(moving != null ? "옮기기" : "배치")} 불가: {HudText.PlacementReason(result, _station.Simulation.BuildZone)}</color>";
                else if (hasTarget && movingGroup != null)
                {
                    // 끊김은 경고만 · 놓기는 허용 (사용자 결정 2026-11-27)
                    if (groupCut > 0)
                        text += $"\n<color={HudText.Orange}>주의: 여기에 놓으면 코어에서 끊기는 모듈 {groupCut}개 (비활성)</color>";
                }
                else if (hasTarget)
                {
                    text += AdjacencyPreviewLine(build, targetCell, rotation);
                    var heatCells = StationGrid.ResolveCells(build.CellOffsets, targetCell, rotation);
                    string heat = _station.Simulation.Heat?.PreviewText(build, heatCells, moving); // CONNECT A10 그 자리의 열 · 온기
                    if (!string.IsNullOrEmpty(heat))
                        text += $"\n<size=90%>{heat}</size>"; // "열 1.0 · ♨ 온기" · "이웃 ♨ 온기 +1"
                    string grid = _station.Simulation.Heat?.OverloadPreviewText(build, heatCells, moving); // CONNECT A11 배전 범위
                    if (!string.IsNullOrEmpty(grid))
                        text += $"\n<size=90%>{grid}</size>"; // "배전 범위 밖 · …" · "배전 범위에 넣음 n곳"
                    if (build.IsDefense) // 4-8: 범위 안에 들어올 모듈 수
                    {
                        var cells = StationGrid.ResolveCells(build.CellOffsets, targetCell, rotation);
                        int covered = _resources.Defense.CountCoveredWithResearch(_station.Grid, build, cells);
                        int radius = _resources.Defense.RangeOf(build); // 연구 반경 반영
                        text += $"\n<size=90%><color=#7FD8FF>방어 범위 (반경 {radius}칸): 모듈 {covered}개 보호</color></size>";
                    }
                    if (build.IsService) // 4-9: 범위 안 거주 모듈·주민
                    {
                        var cells = StationGrid.ResolveCells(build.CellOffsets, targetCell, rotation);
                        int habitats = _resources.Needs.CountHabitatsInRange(_station.Grid, build, cells, _resources.Simulation.Population, out float residents, out int relayed);
                        string color = habitats > 0 ? "#7CFF9A" : HudText.Orange;
                        string relay = relayed > 0 ? $" · 허브 중계 {relayed}개" : ""; // 연구 화면 ⑦ 구역 계획 (다리가 없으면 늘 0)
                        text += $"\n<size=90%><color={color}>{build.ServiceNeedsText()} 범위 (반경 {_station.Simulation.Effects.ServiceRadius(build)}칸): 거주 모듈 {habitats}개{relay} · 주민 약 {residents:0}명 (담당 최대 {build.ServiceCapacity}명)</color></size>";
                    }
                }
                _hintText.SetText(text);
            }
            else if (selected != null)
            {
                string name = selected.Data != null ? selected.Data.DisplayName : selected.ToString();
                string state = selectedActive ? string.Empty : $"  <color={HudText.Orange}>(비활성: 코어와 분리됨)</color>";
                if (_station.Simulation.IsHalted(selected))
                    state += "  <color=#B79CFF>(합성 중: 가동 정지 · 철거 불가)</color>"; // 12-3
                string action = _station.CanRemove(selected) ? $"{K(GameAction.Maintain)}: 정비  ·  {K(GameAction.Rebuild)}: 재건축  ·  {K(GameAction.Demolish)}/{K(GameAction.DemolishAlt)}: 철거" : "철거 불가";
                string repair = damageState == 1 ? $"  ·  <color={HudText.Red}>{K(GameAction.Repair)}: 수리</color>"
                    : damageState == 3 ? $"  ·  <color={HudText.Yellow}>{K(GameAction.Repair)}: 우선 수리  ·  {K(GameAction.CancelRepair)}: 대기 취소</color>" : string.Empty;
                string lab = selected.Data != null && selected.Data.ResearchSlots > 0 ? $"  ·  <color=#B79CFF>{K(GameAction.Research)}: 연구 창</color>" : string.Empty;
                if (groupCount > 1) // CONNECT M7 묶음
                    _hintText.SetText($"묶음 <b>{groupCount}개</b> (대표 {name})    {ControlHints.Key(K(GameAction.Move))} 묶음 옮기기    {ControlHints.Key(K(GameAction.SelectBranch))} 받침 고르기    {ControlHints.Key("Shift+클릭")} 더하기 · 빼기    {ControlHints.Key("Esc")} 해제");
                else
                    _hintText.SetText($"{ControlHints.Key("Shift+클릭")} 묶음    {ControlHints.Key("Esc")} 해제{state}"); // 8번 HUD H3: 동작은 모듈 옆 창 단추에 (같은 말 두 번 X)
            }
            else
            {
                // 5-8: 조작 안내는 처음 잠시만, 이후에는 작게 "H: 도움말" (5-10 설정: 항상 / 처음 1분 / 끔)
                var hints = Settings.GameSettings.Hints;
                bool full = _helpPinned || hints == Settings.HintMode.Always || (!_helpDismissed && hints == Settings.HintMode.FirstMinute);
                string idle = full ? IdleHint(_helpPinned) : string.Empty; // 다 익숙해졌으면 비어서 접힌 안내만
                // 2026-11-30 "조작 안내가 잘 안 보임": 접힌 줄을 작은 회색 (85 %) 대신 같은 크기 · 밝은 글로 (H를 누르면 모두 보임)
                _hintText.SetText(!string.IsNullOrEmpty(idle)
                    ? $"{idle}    {ControlHints.Key(K(GameAction.ToggleHelp))} 안내 {(_helpPinned ? "숨기기" : "고정")}"
                    : $"{HudTheme.Icon("info")} {ControlHints.Key(K(GameAction.ToggleHelp))} 조작 안내 보기");
            }
        }

        /// <summary>4-4: 이 자리에 놓으면 생길 인접 효과 (자신 / 이웃). 없으면 빈 문자열.</summary>
        private string AdjacencyPreviewLine(ModuleData data, Vector3Int cell, int rotation)
        {
            _station.Simulation.PreviewAdjacency(data, cell, rotation, _previewSelf, _previewNeighbors);
            if (_previewSelf.Count == 0 && _previewNeighbors.Count == 0)
                return string.Empty;
            var sb = new System.Text.StringBuilder("\n<size=90%>인접: ");
            bool first = true;
            foreach (var a in _previewSelf)
            {
                if (!first) sb.Append("  ·  ");
                first = false;
                sb.Append(AdjacencySystem.IsBeneficial(a.Rule, a.Total) ? "<color=#7CFF9A>" : $"<color={HudText.Orange}>") // 소비 −는 좋은 효과
                  .Append(AdjacencySystem.Describe(a)).Append("</color>");
            }
            foreach (var line in _previewNeighbors)
            {
                if (!first) sb.Append("  ·  ");
                first = false;
                sb.Append($"<color={HudText.Muted}>이웃</color> ").Append(line);
            }
            string inner = SelectionActionsPanel.InnerLine(_previewSelf); // 4a ③ 밖 → 안: 이 자리에 놓으면 안이 어떻게 달라지는지
            if (inner.Length > 0)
                sb.Append("\n").Append(inner);
            sb.Append("</size>");
            return sb.ToString();
        }

        private void ShowMessage(string message)
        {
            // 5-8: 색으로 중요도를 판단해 아이콘을 붙이고, 짧게 나타났다 사라짐
            string icon = message.Contains(HudText.Red) || message.Contains(HudText.Orange) ? "warning"
                : message.Contains(HudTheme.GreenHex) ? "event" : "info";
            string shown = $"{HudTheme.Icon(icon)} {message}";
            MessageShown?.Invoke(shown);
            if (CardsTakeOver)
                return;
            _messageText.SetText(shown);
            _messageUntil = Time.unscaledTime + _messageSeconds;
            _messageTween?.Play(restart: !_messageTween.Visible);
        }

        private void HandleGradeChanged(int previous, int current)
        {
            SyncShownLimit(); // 등급으로 바뀐 한도는 아래 등급 알림에 포함
            var p = _progression.Progression;
            var grade = p.GetGrade(current);
            if (current > previous)
            {
                var sb = new System.Text.StringBuilder();
                sb.Append($"<color=#7CFF9A><b>등급 상승: {grade.DisplayName}!</b>");
                bool chapters = _progression.Chapters != null; // 13-1: 장 틀이면 ★ · 해금은 장 쪽 (등급은 규모 표시)
                if (!chapters && current > p.HighestGradeIndex && grade.Milestone == GradeMilestone.Star)
                    sb.Append("  <color=#FFD36A>★</color>"); // 12-1: 첫 도달 (가운데 배너는 ResultScreen)
                // 이전 등급 초과 ~ 현재 등급까지의 해금 목록
                for (int i = previous + 1; i <= current && !chapters; i++)
                {
                    foreach (var m in p.GetGrade(i).Unlocks)
                        sb.Append($"  ·  {m.DisplayName} 해금");
                }
                if (p.LimitedModule != null && !p.NoLimits)
                    sb.Append($"  ·  {p.LimitedModule.DisplayName} 최대 {p.CurrentLimit(_station.Grid)}개");
                sb.Append("</color>");
                ShowMessage(sb.ToString());
            }
            else
            {
                ShowMessage($"<color={HudText.Orange}>등급 하락: {grade.DisplayName} (조건 미달)</color>");
            }
        }

        private void HandleEffectReported(string message, bool positive)
        {
            ShowMessage($"<color={(positive ? "#7CFF9A" : HudText.Orange)}>{message}</color>");
        }

        private void HandleDestroyed(ModuleInstance module)
        {
            string name = module.Data != null ? module.Data.DisplayName : module.ToString();
            string message = $"<color={HudText.Red}>{name} 파괴됨 (수리하지 않고 방치)</color>";
            if (_disconnectedThisFrame > 0)
                message += DisconnectedLine();
            ShowMessage(message);
        }

        private void HandleRepaired(ModuleInstance module)
        {
            string name = module.Data != null ? module.Data.DisplayName : module.ToString();
            ShowMessage($"<color=#7FD8FF>{name} 수리 완료</color>");
        }

        private void HandleWornOut(ModuleInstance module)
        {
            string name = module.Data != null ? module.Data.DisplayName : module.ToString();
            string message = $"<color={HudText.Red}>{name} 노후로 파괴됨 (내구도 0)</color>";
            if (_disconnectedThisFrame > 0)
                message += DisconnectedLine();
            ShowMessage(message);
        }

        private void HandleActionFailed(string reason)
        {
            ShowMessage($"<color={HudText.Red}>{reason}</color>");
        }

        private void HandleActionDone(string message)
        {
            ShowMessage($"<color=#7FD8FF>{message}</color>");
        }

        /// <summary>
        /// 철거 · 파괴 알림의 끊김 줄. 연구 화면 ⑧ 비상 연결이 켜져 있으면 끊긴 모듈이 바로 멈추지 않으므로 "비상 연결로 0:30 동안 가동" (없으면 지금 글 그대로).
        /// </summary>
        private string DisconnectedLine()
        {
            float grace = _station.Simulation.Effects.DisconnectGrace;
            return grace > 0f
                ? $"\n<color={HudText.Orange}>모듈 {_disconnectedThisFrame}개가 코어와 분리됨 · 비상 연결로 {SpaceStation.Core.TimeText.Clock(grace)} 동안 가동</color>"
                : $"\n<color={HudText.Orange}>모듈 {_disconnectedThisFrame}개가 코어와 분리되어 비활성화됨</color>";
        }

        private void HandleActiveStateChanged(ModuleInstance module, bool active)
        {
            // 철거 직후 같은 프레임에 비활성이 된 모듈 수 (Removed보다 먼저 발생)
            if (!active)
                _disconnectedThisFrame++;
        }

        private void HandleRemoved(ModuleInstance module)
        {
            string name = module.Data != null ? module.Data.DisplayName : module.ToString();
            string refund = HudText.Cost(_selection.LastRemovedRefund); // 내구도 반영, 철거 직전에 계산됨
            string message = $"{name} 철거  ·  환급 {refund}{SelectionActionsPanel.RefundBonusNote(_station.Simulation.Effects)}"; // 연구 화면 ⑧ 자재 회수
            if (_disconnectedThisFrame > 0)
                message += DisconnectedLine();
            ShowMessage(message);
        }

        private void HandleRemoveRejected(ModuleInstance module)
        {
            bool isCore = module == _station.Core;
            string reason = isCore ? "코어는 철거할 수 없습니다"
                : _station.IsSupportingOthers(module) ? "코어 2층 옆·코어 위 모듈을 받치고 있어 철거할 수 없습니다 (그 모듈을 먼저 철거)"
                : "철거할 수 없는 모듈입니다";
            ShowMessage($"<color={HudText.Red}>{reason}</color>");
        }

        // Phase 10: 명단이 있으면 이름으로 알림
        private void HandleResidentArrived(Resident r, PopulationChangeReason? reason)
        {
            if (reason == null)
                return; // 불러오기·명단 보정
            var roster = _station.Simulation.Residents;
            ShowMessage($"<color={HudTheme.AccentHex}>새 주민 {ResidentText.FullName(roster.Config, r)}</color> · {ResidentText.Traits(roster.Config, r)} · {ResidentText.HomeName(roster, r.Home)}");
        }

        /// <summary>직함 승진 (2026-10-20): 한 명이면 "두부 → 선임 기관사", 여럿이면 "주민 n명 승진 · 선임 기관사 두부 외".</summary>
        private void HandleResidentsPromoted(System.Collections.Generic.IReadOnlyList<Resident> promoted)
        {
            if (promoted == null || promoted.Count == 0)
                return;
            var config = _station.Simulation.Residents.Config;
            var first = promoted[0];
            string title = config != null ? config.TitleOf(first.Traits, first.Rank) : "";
            ShowMessage(promoted.Count == 1
                ? $"<color={HudTheme.AccentHex}>승진 · {first.Name} → {title}</color>"
                : $"<color={HudTheme.AccentHex}>주민 {promoted.Count}명 승진 · {title} {first.Name} 외</color>");
        }

        private void HandleResidentLeft(Resident r, PopulationChangeReason? reason)
        {
            string cause = ResidentText.Reason(reason);
            ShowMessage($"<color={HudText.Red}>{ResidentText.FullName(_station.Simulation.Residents?.Config, r)} 떠남{(cause != null ? $" ({cause})" : "")}</color>");
        }

        private void HandlePopulationChanged(int delta, PopulationChangeReason reason)
        {
            if (_station.Simulation.Residents != null)
                return; // 이름 알림 (HandleResidentLeft)
            if (delta >= 0)
                return; // 증가는 패널 진행도로 충분 (알림 과다 방지)
            string cause;
            switch (reason)
            {
                case PopulationChangeReason.OxygenDepleted: cause = "산소 고갈"; break;
                case PopulationChangeReason.LowSatisfaction: cause = "만족도 낮음"; break;
                case PopulationChangeReason.Overcrowded: cause = "수용 인구 초과"; break;
                case PopulationChangeReason.Crisis: cause = "사회 위기"; break;
                case PopulationChangeReason.Environment: cause = "열 · 방사선"; break;
                default: cause = reason.ToString(); break;
            }
            ShowMessage($"<color={HudText.Red}>주민 {-delta}명 감소 ({cause})</color>");
        }

        private void HandleDepletionChanged(ResourceType type, bool depleted)
        {
            if (depleted && type != ResourceType.Metal)
                ShowMessage($"<color={HudText.Red}>{HudText.ResourceName(type)} 고갈!</color>");
        }
    }
}
