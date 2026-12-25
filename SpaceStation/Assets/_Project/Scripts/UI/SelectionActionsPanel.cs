using System;
using System.Collections.Generic;
using SpaceStation.Building;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 모듈 선택 시 좌측 하단 패널: 이름·상태·내구도 + [수리 R] [정비 M] [재건축 B] [철거 Del].
    /// 키 입력도 여기서 처리한다 (배치 모드에서는 R이 회전이므로 선택 모드에서만). 철거 키는 ModuleSelectionController.
    /// </summary>
    public sealed class SelectionActionsPanel : MonoBehaviour
    {
        [SerializeField] private ModuleSelectionController _selection;
        [SerializeField] private BuildController _build;
        [SerializeField] private ResourceController _resources;
        [SerializeField] private StationController _station;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private Button _repairButton;
        [SerializeField] private TMP_Text _repairLabel;
        [Tooltip("수리 대기 중일 때만 보임 (4-6)")]
        [SerializeField] private Button _cancelRepairButton;
        [SerializeField] private TMP_Text _cancelRepairLabel;
        [SerializeField] private Button _maintainButton;
        [SerializeField] private TMP_Text _maintainLabel;
        [SerializeField] private Button _rebuildButton;
        [SerializeField] private TMP_Text _rebuildLabel;
        [SerializeField] private Button _demolishButton;
        [SerializeField] private TMP_Text _demolishLabel;
        [Header("12-3b 이동")]
        [SerializeField] private Button _moveButton;
        [SerializeField] private TMP_Text _moveLabel;
        [Header("Phase 11 내부 방문")]
        [SerializeField] private SpaceStation.Interior.InteriorMode _interior;
        [SerializeField] private Button _enterButton;
        [SerializeField] private TMP_Text _enterLabel;
        [Header("CONNECT M7 묶음 (없으면 가지 선택 키만)")]
        [SerializeField] private Button _branchButton;
        [SerializeField] private TMP_Text _branchLabel;
        private readonly List<ModuleInstance> _branch = new List<ModuleInstance>();

        // 연구 화면 ⑩-6 원격 현장 수리 (현장 교범, 2026-11-30): 수리 줄 바로 아래 단추 한 줄 — 실행할 때 만듦 (씬 작업 없음),
        // 현장 교범을 익혔고 고른 모듈이 파손일 때만 보임 (아니면 꺼진 줄 = 레이아웃에서 빠짐 → 지금 창 그대로)
        private RectTransform _remoteRow;
        private Button _remoteButton;
        private TMP_Text _remoteLabel;
        private string _remoteShown;

        // 연구 화면 ⑩-8 정거장 행사 (2026-11-30): 원격 현장 수리 줄 아래 단추 한 줄 — 같은 방식으로 실행할 때 만듦 (씬 작업 없음),
        // 정거장 행사 연구를 마쳤고 고른 모듈이 명소일 때만 보임 (효과가 꺼졌으면 흐린 단추, 아니면 꺼진 줄 = 레이아웃에서 빠짐 → 지금 창 그대로)
        private RectTransform _eventRow;
        private Button _eventButton;
        private TMP_Text _eventLabel;
        private string _eventShown;

        private bool _dirty = true;

        // 8번 HUD H3 (사용자 2026-11-29): 왼쪽 아래 고정 → 고른 모듈 옆에 뜨는 설명 창 (등장 효과 = 다른 창과 같은 UiTween 지지직)
        private RectTransform _anchor;
        private UiTween _tween;
        private ModuleInstance _lastShown;
        private Canvas _canvas;

        private void SetupFollow()
        {
            var panel = (RectTransform)_group.transform;
            _canvas = panel.GetComponentInParent<Canvas>();
            _anchor = new GameObject("SelectionAnchor", typeof(RectTransform)).GetComponent<RectTransform>();
            _anchor.SetParent(panel.parent, false);
            _anchor.anchorMin = _anchor.anchorMax = new Vector2(0.5f, 0.5f);
            _anchor.pivot = new Vector2(0f, 0.5f);
            _anchor.sizeDelta = Vector2.zero;
            panel.SetParent(_anchor, false);
            panel.anchorMin = panel.anchorMax = new Vector2(0f, 0.5f);
            panel.pivot = new Vector2(0f, 0.5f);
            panel.anchoredPosition = Vector2.zero;
            _tween = new UiTween(panel, _group, Vector2.zero, 0.22f, 0.18f, glitch: true);
            _tween.HideNow();
        }

        /// <summary>창을 고른 모듈의 화면 자리 오른쪽 옆에 (넘치면 왼쪽) — 위아래는 화면 안 · 아래 건설 바 위.</summary>
        private void FollowSelected()
        {
            var module = _lastShown;
            var cam = Camera.main;
            if (module == null || _anchor == null || cam == null || module.Cells.Count == 0)
                return;
            Vector3 center = Vector3.zero;
            foreach (var cell in module.Cells)
                center += GridConfig.CellToWorld(cell);
            center /= module.Cells.Count;
            var sc = cam.WorldToScreenPoint(center);
            if (sc.z <= 0f)
                return;
            float radius = GridConfig.CellSize * 0.55f * Mathf.Sqrt(module.Cells.Count);
            var edge = cam.WorldToScreenPoint(center + cam.transform.right * radius);
            float k = _canvas != null ? _canvas.scaleFactor : 1f;
            var panel = (RectTransform)_group.transform;
            float w = panel.rect.width * k, h = panel.rect.height * k, gap = Mathf.Abs(edge.x - sc.x) + 28f * k;
            float x = sc.x + gap;
            if (x + w > Screen.width - 16f * k)
                x = sc.x - gap - w;
            x = Mathf.Clamp(x, 16f * k, Screen.width - w - 16f * k);
            float y = Mathf.Clamp(sc.y, h * 0.5f + 176f * k, Screen.height - h * 0.5f - 16f * k); // 아래 건설 바 위
            var parent = (RectTransform)_anchor.parent;
            var cameraForCanvas = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, new Vector2(x, y), cameraForCanvas, out var local))
                _anchor.localPosition = local;
        }
        private bool _blinking;
        private bool _blinkOn;

        /// <summary>명령 실패 사유 (상태 표시줄 알림용).</summary>
        public event Action<string> ActionFailed;
        /// <summary>정비·재건축 성공 알림.</summary>
        public event Action<string> ActionDone;
        /// <summary>재건축 성공 (새 모듈).</summary>
        public event Action<ModuleInstance> Rebuilt;

        /// <summary>Phase 9 튜토리얼 강조: 패널이 보이고 수리 버튼이 켜져 있을 때만 수리 버튼, 아니면 null.</summary>
        public RectTransform RepairButtonIfShown =>
            _group != null && _group.alpha > 0.5f && _repairButton.gameObject.activeInHierarchy && _repairButton.interactable
                ? (RectTransform)_repairButton.transform : null;

        /// <summary>11-18 튜토리얼 내부 단계 강조: 패널이 보이고 [들어가기] 버튼이 켜져 있을 때만.</summary>
        public RectTransform EnterButtonIfShown =>
            _group != null && _group.alpha > 0.5f && _enterButton != null && _enterButton.gameObject.activeInHierarchy && _enterButton.interactable
                ? (RectTransform)_enterButton.transform : null;

        /// <summary>패널이 보이면 패널 사각형, 아니면 null (2026-11-28 — 왼쪽 아래 열 상태 줄이 패널 위로 비켜 가게).</summary>
        public RectTransform PanelIfShown => _group != null && _group.alpha > 0.5f ? (RectTransform)_group.transform : null;

        /// <summary>11-18 튜토리얼 정비 단계 강조: 패널이 보이고 정비 버튼이 켜져 있을 때만.</summary>
        public RectTransform MaintainButtonIfShown =>
            _group != null && _group.alpha > 0.5f && _maintainButton.gameObject.activeInHierarchy && _maintainButton.interactable
                ? (RectTransform)_maintainButton.transform : null;

        /// <summary>
        /// ⑩-6 원격 현장 수리 단추 줄을 만듦: 수리 단추가 든 줄 (Row1) 바로 아래, 줄 높이 · 단추 바탕 · 글꼴 · 글 칸 = 수리 단추 그대로 (테크 단추 꾸밈은 같은 HoloArt).
        /// 꺼 둔 채 시작 (꺼진 자식은 세로 레이아웃 · 크기 맞춤에서 빠짐). 씬 구조가 다르면 (수리 단추가 창 바로 아래 줄에 없음) 만들지 않음 = 단추 없음.
        /// </summary>
        private void SetupRemoteRepair()
        {
            var row = _repairButton != null ? _repairButton.transform.parent as RectTransform : null;
            if (row == null || _group == null || row.parent != _group.transform || _repairLabel == null)
                return;
            _remoteRow = RepairLikeRow(row, "RemoteRepairRow", row.GetSiblingIndex() + 1, RemoteRepairUi.Title, RemoteRepairSelected, out _remoteButton, out _remoteLabel);
        }

        /// <summary>
        /// ⑩-8 정거장 행사 단추 줄을 만듦: ⑩-6 원격 현장 수리 줄 바로 아래 (없으면 수리 줄 바로 아래), 모양 = 수리 단추 그대로 (<see cref="RepairLikeRow"/>).
        /// 꺼 둔 채 시작. 씬 구조가 다르면 만들지 않음 = 단추 없음.
        /// </summary>
        private void SetupLandmarkEvent()
        {
            var row = _repairButton != null ? _repairButton.transform.parent as RectTransform : null;
            if (row == null || _group == null || row.parent != _group.transform || _repairLabel == null)
                return;
            int at = (_remoteRow != null ? _remoteRow.GetSiblingIndex() : row.GetSiblingIndex()) + 1;
            _eventRow = RepairLikeRow(row, "LandmarkEventRow", at, LandmarkEventUi.Title, LandmarkEventSelected, out _eventButton, out _eventLabel);
        }

        /// <summary>
        /// 수리 단추 줄 (Row1)과 같은 높이 · 단추 바탕 · 색 · 글꼴 · 발광 재질 · 글 칸의 단추 한 줄을 창의 그 자리에 만듦 (테크 단추 꾸밈은 같은 HoloArt) — ⑩-6 · ⑩-8 공용.
        /// 꺼 둔 채 돌려줌 (꺼진 자식은 세로 레이아웃 · 크기 맞춤에서 빠짐).
        /// </summary>
        private RectTransform RepairLikeRow(RectTransform row, string name, int siblingIndex, string title, Action onClick, out Button button, out TMP_Text label)
        {
            var skin = _repairButton.GetComponent<HoloSkin>();
            var ui = new HoloUi(skin != null ? skin.Art : null, tech: true);
            var line = HoloUi.Rect(name, _group.transform);
            line.SetSiblingIndex(siblingIndex);
            var layout = line.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = layout.preferredHeight = row.rect.height > 1f ? row.rect.height : 52f;
            layout.flexibleHeight = 0f;
            button = ui.TechButton(line, title, _repairLabel.fontSize, onClick);
            HoloUi.Stretch((RectTransform)button.transform);
            if (_repairButton.targetGraphic is Image from && button.targetGraphic is Image to)
            {
                to.sprite = from.sprite;
                to.type = from.type;
                to.color = from.color;
            }
            button.colors = _repairButton.colors;
            label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.font = _repairLabel.font;
                label.fontSharedMaterial = _repairLabel.fontSharedMaterial; // 글자 발광 재질도 수리 단추와 같게
                label.rectTransform.offsetMin = _repairLabel.rectTransform.offsetMin;
                label.rectTransform.offsetMax = _repairLabel.rectTransform.offsetMax;
            }
            line.gameObject.SetActive(false);
            return line;
        }

        private void Start()
        {
            SetupRemoteRepair(); // 등장 효과 (SetupFollow)보다 먼저 — 창의 자식으로 함께 움직임
            SetupLandmarkEvent(); // ⑩-8 원격 현장 수리 줄 아래
            // 정보 글은 창 폭에서 줄바꿈 (2026-12-01 화면 확인: "꺼짐 · 전력 배분 (… 다시 켜져요)" 같은 긴 상태 줄이 창 오른쪽 밖으로 넘쳐 자원 창을 덮었음 —
            // 세로 레이아웃 그룹이 글 높이를 정하므로 줄이 늘면 창이 아래로 늘어남)
            if (_title != null)
                _title.textWrappingMode = TextWrappingModes.Normal;
            SetupFollow();
            _repairButton.onClick.AddListener(RepairSelected);
            if (_cancelRepairButton != null)
                _cancelRepairButton.onClick.AddListener(CancelRepairSelected);
            _maintainButton.onClick.AddListener(MaintainSelected);
            _rebuildButton.onClick.AddListener(RebuildSelected);
            _demolishButton.onClick.AddListener(DemolishSelected);
            if (_enterButton != null)
                _enterButton.onClick.AddListener(EnterSelected);
            if (_moveButton != null)
                _moveButton.onClick.AddListener(MoveSelected);
            if (_branchButton != null)
                _branchButton.onClick.AddListener(_selection.SelectBranch);
            if (_interior != null)
            {
                _interior.Notice += HandleInteriorNotice;
                _interior.Settled += MarkDirty; // 11-18: 나오는 페이드 중에 그린 [들어가기]가 꺼진 채 남았음
            }
            _selection.SelectionChanged += HandleSelectionChanged;
            _selection.GroupChanged += MarkDirty;
            _selection.GroupNotice += HandleGroupNotice;
            _resources.Simulation.Changed += MarkDirty;
            _resources.Damage.Changed += MarkDirty;
            _station.Connectivity.ActiveStateChanged += HandleActiveStateChanged;
            KeyBindings.Changed += MarkDirty; // 7-5: 버튼의 키 표시
            Refresh();
        }

        private void OnDestroy()
        {
            if (_selection != null)
            {
                _selection.SelectionChanged -= HandleSelectionChanged;
                _selection.GroupChanged -= MarkDirty;
                _selection.GroupNotice -= HandleGroupNotice;
            }
            if (_resources != null && _resources.Simulation != null)
            {
                _resources.Simulation.Changed -= MarkDirty;
                _resources.Damage.Changed -= MarkDirty;
            }
            if (_station != null && _station.Connectivity != null)
                _station.Connectivity.ActiveStateChanged -= HandleActiveStateChanged;
            KeyBindings.Changed -= MarkDirty;
            if (_interior != null)
            {
                _interior.Notice -= HandleInteriorNotice;
                _interior.Settled -= MarkDirty;
            }
        }

        private void HandleInteriorNotice(string message) => ActionFailed?.Invoke(message);

        private void HandleGroupNotice(string message, bool failed)
        {
            if (failed)
                ActionFailed?.Invoke(message);
            else
                ActionDone?.Invoke(message);
        }

        private const string OneOnly = "묶음을 고른 동안에는 모듈 하나만 하는 일을 할 수 없습니다 (Shift+클릭으로 빼거나 하나만 고르기)";

        public void EnterSelected()
        {
            if (_interior != null && _selection.Selected != null && TutorialGate.Check(TutorialAction.EnterInterior))
                _interior.Enter(_selection.Selected);
        }

        private static string K(GameAction action) => KeyBindings.Label(action);

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || InputGate.Blocked || HudWindows.FullScreen || _build.Selected != null || _selection.Selected == null) // 연구 화면 ②: 수리 · 정비 · 옮기기 키 멈춤
                return;
            if (_selection.IsGroup)
            {
                // CONNECT M7 묶음: 옮기기만 (수리 · 정비 · 재건축 · 들어가기는 모듈 하나만)
                if (KeyBindings.WasPressed(GameAction.Move))
                    MoveSelected();
                else if (KeyBindings.WasPressed(GameAction.Repair) || KeyBindings.WasPressed(GameAction.Maintain) || KeyBindings.WasPressed(GameAction.Rebuild)
                         || KeyBindings.WasPressed(GameAction.CancelRepair) || KeyBindings.WasPressed(GameAction.EnterInterior))
                    ActionFailed?.Invoke(OneOnly);
                return;
            }
            if (KeyBindings.WasPressed(GameAction.Repair))
                RepairSelected();
            else if (KeyBindings.WasPressed(GameAction.Maintain))
                MaintainSelected();
            else if (KeyBindings.WasPressed(GameAction.Rebuild))
                RebuildSelected();
            else if (KeyBindings.WasPressed(GameAction.CancelRepair))
                CancelRepairSelected();
            else if (KeyBindings.WasPressed(GameAction.EnterInterior))
                EnterSelected();
            else if (KeyBindings.WasPressed(GameAction.Move))
                MoveSelected();
        }

        /// <summary>12-3b: 선택한 모듈을 옮기는 고스트 모드 (확정하면 다시 선택됨).</summary>
        public void MoveSelected()
        {
            var module = _selection.Selected;
            if (module == null || !TutorialGate.Check(TutorialAction.Move))
                return;
            if (_selection.IsGroup)
            {
                // CONNECT M7 묶음째 (모양 그대로 · 대표 모듈 중심 회전)
                var group = _selection.Group;
                var groupBlock = _station.Simulation.CheckGroupMovable(group, out var blocker);
                if (groupBlock != MoveBlock.None)
                {
                    ActionFailed?.Invoke($"묶음을 옮길 수 없습니다: {MoveBlockText(groupBlock)} ({(blocker != null ? Name(blocker) : "-")})");
                    return;
                }
                int count = group.Count;
                if (_build.BeginGroupMove(group, module))
                    ActionDone?.Invoke($"묶음 {count}개 옮기기 · 새 자리를 클릭 (비용 {HudText.Cost(_build.GroupCost)}, {K(GameAction.Rotate)} 회전 · {Name(module)} 중심, 오른쪽 클릭 · Esc 취소)");
                return;
            }
            var block = _station.Simulation.CheckMovable(module);
            if (block != MoveBlock.None)
            {
                ActionFailed?.Invoke($"옮길 수 없습니다: {MoveBlockText(block)}");
                return;
            }
            if (_build.BeginMove(module))
                ActionDone?.Invoke($"{Name(module)} 옮기기 · 새 자리를 클릭 (비용 {HudText.Cost(_station.Simulation.GetMoveCost(module))}, {K(GameAction.Rotate)} 회전, 오른쪽 클릭 · Esc 취소)");
        }

        public static string MoveBlockText(MoveBlock block)
        {
            switch (block)
            {
                case MoveBlock.Synthesizing: return "합성 중인 재료";
                case MoveBlock.Damaged: return "파손 · 수리 중인 모듈";
                case MoveBlock.Supporting: return "다른 모듈의 받침";
                default: return "옮길 수 없는 모듈";
            }
        }

        private void LateUpdate()
        {
            _tween?.Update();
            FollowSelected();
            // 7-1: 25% 미만이면 글자 깜빡임 (켜짐/꺼짐이 바뀔 때만 다시 그림)
            if (_blinking && EfficiencyBands.BlinkOn(Time.time) != _blinkOn)
                _dirty = true;
            if (_dirty)
                Refresh();
        }

        public void RepairSelected()
        {
            var module = _selection.Selected;
            if (module == null || !TutorialGate.Check(TutorialAction.Repair))
                return;
            var damage = _resources.Damage;
            if (damage.TryGetInfo(module, out var info) && info.IsQueued)
            {
                // 대기 중이면 R = 우선 수리 (맨 앞으로)
                if (_resources.TryPrioritizeRepair(module))
                    ActionDone?.Invoke($"{Name(module)} 우선 수리 · 대기 1번째");
                else
                    ActionFailed?.Invoke("이미 대기열 맨 앞입니다");
                return;
            }
            var result = _resources.TryRepair(module);
            if (result == RepairResult.Queued)
                ActionDone?.Invoke($"수리 슬롯이 모두 사용 중 · {Name(module)} 대기 {damage.GetQueuePosition(module)}번째 ({K(GameAction.Repair)}: 우선 수리, {K(GameAction.CancelRepair)}: 취소)");
            else if (result == RepairResult.InsufficientResources)
                ActionFailed?.Invoke("수리 비용(금속)이 부족합니다");
            else if (result == RepairResult.AlreadyRepairing)
                ActionFailed?.Invoke("이미 수리 중입니다");
            else if (result == RepairResult.NotDamaged)
                ActionFailed?.Invoke("파손된 모듈이 아닙니다");
        }

        /// <summary>
        /// 연구 화면 ⑩-6 원격 현장 수리 (단추): 1인칭 현장 수리 완료와 같은 결과 (현장 수리 비용 · 무료 수리권 · 이미 낸 수리비) + 다시 쓰기까지 판 데이터 초.
        /// 수리 튜토리얼 단계 판정은 수리 단추와 같음. 결과 = 알림 한 줄 (못 하면 오류음 — 실패 알림).
        /// </summary>
        public void RemoteRepairSelected()
        {
            var module = _selection.Selected;
            if (module == null || !TutorialGate.Check(TutorialAction.Repair))
                return;
            if (_selection.IsGroup)
            {
                ActionFailed?.Invoke(OneOnly);
                return;
            }
            var sim = _station.Simulation;
            string name = Name(module);
            var status = sim.TryRemoteFieldRepair(module);
            if (status == RemoteRepairStatus.Done)
                ActionDone?.Invoke(RemoteRepairUi.DoneText(name, sim.RemoteRepair.CooldownLeft));
            else
                ActionFailed?.Invoke(RemoteRepairUi.FailText(sim, module, status));
            _dirty = true;
        }

        /// <summary>
        /// 연구 화면 ⑩-8 정거장 행사 (단추): 명소에서 행사를 엶 — 비용 · 만족도 바로 + · 상한 + · 그 모듈은 쉼 · 다시 열기까지 (판 데이터).
        /// 연 알림은 시뮬레이션이 냄 (시작 · 끝 · 예보로 일찍 끝), 못 열면 까닭 + 오류음 (실패 알림).
        /// </summary>
        public void LandmarkEventSelected()
        {
            var module = _selection.Selected;
            if (module == null)
                return;
            if (_selection.IsGroup)
            {
                ActionFailed?.Invoke(OneOnly);
                return;
            }
            var sim = _station.Simulation;
            var status = sim.TryOpenStationEvent(module);
            if (status != LandmarkEventStatus.Opened)
                ActionFailed?.Invoke(LandmarkEventUi.FailText(sim, module, status));
            _dirty = true;
        }

        /// <summary>⑩-8 단추 줄: 정거장 행사 연구 + 명소 모듈 하나를 골랐을 때만 보임, 글은 바뀔 때만 다시 씀 (남은 시간 = 틱마다 자원 변화로 다시 그림).</summary>
        private void RefreshLandmarkEvent(ModuleInstance module, bool group)
        {
            if (_eventRow == null)
                return;
            var sim = _station.Simulation;
            bool shown = !group && LandmarkEventUi.Shown(sim, module);
            if (_eventRow.gameObject.activeSelf != shown)
                _eventRow.gameObject.SetActive(shown);
            if (!shown)
                return;
            _eventButton.interactable = LandmarkEventUi.CanUse(sim, module);
            string text = LandmarkEventUi.ButtonText(sim, module);
            if (text != _eventShown && _eventLabel != null)
            {
                _eventShown = text;
                _eventLabel.SetText(text);
            }
        }

        /// <summary>⑩-6 단추 줄: 현장 교범 + 파손 모듈 하나를 골랐을 때만 보임, 글은 바뀔 때만 다시 씀 (다시 쓰기까지 = 틱마다 자원 변화로 다시 그림).</summary>
        private void RefreshRemoteRepair(ModuleInstance module, bool group)
        {
            if (_remoteRow == null)
                return;
            var sim = _station.Simulation;
            bool shown = !group && RemoteRepairUi.Shown(sim, module);
            if (_remoteRow.gameObject.activeSelf != shown)
                _remoteRow.gameObject.SetActive(shown);
            if (!shown)
                return;
            _remoteButton.interactable = RemoteRepairUi.CanUse(sim, module) && TutorialGate.IsAllowed(TutorialAction.Repair);
            string text = RemoteRepairUi.ButtonText(sim, module);
            if (text != _remoteShown && _remoteLabel != null)
            {
                _remoteShown = text;
                _remoteLabel.SetText(text);
            }
        }

        /// <summary>철거 (11-18 튜토리얼 중엔 막음).</summary>
        public void DemolishSelected()
        {
            if (_selection.IsGroup)
            {
                ActionFailed?.Invoke(OneOnly);
                return;
            }
            if (TutorialGate.Check(TutorialAction.Demolish))
                _selection.RemoveSelected();
        }

        public void CancelRepairSelected()
        {
            var module = _selection.Selected;
            if (module == null || !_resources.Damage.TryGetInfo(module, out var info) || !info.IsQueued)
                return;
            var refund = _resources.GetCancelRefund(module);
            if (_resources.TryCancelRepair(module))
                ActionDone?.Invoke($"{Name(module)} 수리 대기 취소 · 환불 {HudText.Cost(refund)} ({_resources.Balance.RepairCancelRefundRate * 100f:0}%)");
        }

        public void MaintainSelected()
        {
            var module = _selection.Selected;
            if (module == null || !TutorialGate.Check(TutorialAction.Maintain))
                return;
            switch (_resources.TryMaintain(module))
            {
                case MaintainResult.Done:
                    _resources.Durability.TryGetInfo(module, out var info);
                    ActionDone?.Invoke($"{Name(module)} 정비 완료 · 내구도 {info.Current:0} (최대 {info.Max:0})");
                    break;
                case MaintainResult.InsufficientResources: ActionFailed?.Invoke("정비 비용(금속)이 부족합니다"); break;
                case MaintainResult.AlreadyAtMax: ActionFailed?.Invoke("이미 최대 내구도입니다"); break;
                default: ActionFailed?.Invoke("정비할 수 없는 모듈입니다"); break;
            }
            _dirty = true;
        }

        public void RebuildSelected()
        {
            var module = _selection.Selected;
            if (module == null || !TutorialGate.Check(TutorialAction.Rebuild))
                return;
            string name = Name(module);
            switch (_resources.TryRebuild(module, out var rebuilt))
            {
                case RebuildResult.Done:
                    _selection.Select(rebuilt);
                    ActionDone?.Invoke($"{name} 재건축 완료 · 내구도 100");
                    Rebuilt?.Invoke(rebuilt);
                    break;
                case RebuildResult.InsufficientResources: ActionFailed?.Invoke("재건축 비용(금속)이 부족합니다"); break;
                case RebuildResult.Locked: ActionFailed?.Invoke("현재 등급에서 다시 지을 수 없는 모듈입니다"); break;
                default: ActionFailed?.Invoke("재건축할 수 없는 모듈입니다"); break;
            }
        }

        private void HandleSelectionChanged(ModuleInstance _) => _dirty = true;
        private void HandleActiveStateChanged(ModuleInstance _, bool __) => _dirty = true;
        /// <summary>다음 프레임에 다시 그림 (11-18: 튜토리얼 단계가 바뀌면 버튼 허용 상태가 바뀜).</summary>
        public void MarkDirty() => _dirty = true;

        /// <summary>4-8: 방어 모듈이면 가동률·보호 수, 보호받는 모듈이면 받는 효과.</summary>
        private string DefenseLine(ModuleInstance module)
        {
            var defense = _resources.Defense;
            var grid = _station.Grid;
            string line = string.Empty;
            if (module.Data != null && module.Data.IsDefense)
            {
                float strength = defense.GetStrength(module);
                int covered = defense.CountCoveredWithResearch(grid, module.Data, module.Cells) - 1; // 자신 제외, 연구 반경 반영
                string color = EfficiencyBands.Hex(EfficiencyBands.Classify(strength), Time.time);
                line += $"\n<size=85%><color={HudText.Muted}>방어</color> 범위 안 모듈 {covered}개 · <color={color}>가동률 {strength * 100f:0}%</color></size>";
                line += DefensePriorityUi.TurretLine(_station.Simulation, module); // 연구 화면 ⑩-7 포탑 · 방어망이 지금 노리는 대상 (무료 등급 · 요격 교범 전이면 "")
            }
            float shield = defense.GetShieldBlockChance(grid, module);
            float intercept = defense.GetInterceptChance(grid, module);
            var control = defense.GetDamageControl(grid, module); // 8-3
            bool controlled = control.DestroyMultiplier > 1.001f || control.SpreadMultiplier > 1.001f;
            if (shield > 0.001f || intercept > 0.001f || controlled)
            {
                line += $"\n<size=85%><color={HudText.Muted}>보호</color>"
                        + (shield > 0.001f ? $" 실드 빗겨냄 {shield * 100f:0}%" : "")
                        + (intercept > 0.001f ? $" 포탑 격추 {intercept * 100f:0}%" : "")
                        + (controlled ? $" 손상 통제 (확산 ×{control.SpreadMultiplier:0.#} · 파괴 ×{control.DestroyMultiplier:0.#})" : "") + "</size>";
            }
            return line;
        }

        /// <summary>4-9: 서비스 모듈이면 담당 주민, 거주 모듈이면 요구별 충족 비율.</summary>
        private string NeedsLine(ModuleInstance module)
        {
            var needs = _resources.Needs;
            var data = module.Data;
            if (data == null)
                return string.Empty;
            if (data.IsService)
            {
                float strength = needs.GetStrength(module);
                string color = EfficiencyBands.Hex(EfficiencyBands.Classify(strength), Time.time);
                int needCount = 0; // 12-3 복지 센터: 요구마다 담당 인원을 따로 씀
                foreach (var _ in data.ServiceNeeds)
                    needCount++;
                return $"\n<size=85%>{HudTheme.Icon("population")} {needs.GetServed(module):0}<color={HudText.Muted}> / {data.ServiceCapacity * needCount * strength:0}</color></size>"; // 8번 HUD H3: 담당 주민 (설명은 이름 · 아이콘으로)
            }
            if (data.FoodKinds != FoodKind.None)
            {
                // 남은 요구 식단: 식량 모듈은 식품 종류 · 정거장 식단 균형 (식단 요구가 열렸을 때만)
                foreach (var status in needs.Statuses)
                {
                    if (status.Need != ResidentNeed.Diet)
                        continue;
                    string c = status.Ratio >= 0.999f ? "#7CFF9A" : status.Ratio >= 0.5f ? HudText.Yellow : HudText.Red;
                    return $"\n<size=85%><color={HudText.Muted}>식단 {data.FoodKinds.Text()}</color> · 정거장 식단 균형 <color={c}>{status.Ratio * 100f:0}%</color></size>";
                }
            }
            if (data.HousingCapacity <= 0 || needs.Statuses.Count == 0)
                return string.Empty;
            var sb = new System.Text.StringBuilder($"\n<size=85%><color={HudText.Muted}>주민 요구</color>");
            foreach (var status in needs.Statuses)
            {
                float coverage = needs.GetHabitatCoverage(module, status.Need);
                if (coverage < 0f)
                    continue;
                string c = coverage >= 0.999f ? "#7CFF9A" : coverage > 0.001f ? HudText.Yellow : HudText.Red;
                sb.Append($" {status.Need.DisplayName()} <color={c}>{coverage * 100f:0}%</color>");
            }
            return sb.Append("</size>").ToString();
        }

        /// <summary>M-120 거주 모듈이면 집 환경 (열 · 방사선, 규칙이 열렸을 때만).</summary>
        private string HomeEnvironmentLine(ModuleInstance module)
        {
            var sim = _station.Simulation;
            if (module.Data == null || module.Data.HousingCapacity <= 0 || !(sim.Radiation.Active || sim.Heat.Active))
                return string.Empty;
            var sb = new System.Text.StringBuilder($"\n<size=85%><color={HudText.Muted}>집 환경</color>");
            if (sim.Radiation.Active)
            {
                float rad = sim.Radiation.LevelOf(module);
                bool over = rad > sim.Radiation.Comfort;
                sb.Append($" 방사선 <color={(over ? HudText.Orange : "#7CFF9A")}>{rad:0.#}{(over ? " 넘음" : "")}</color>"); // 색만이 아니라 글자로 (사용자 색약)
            }
            if (sim.Heat.Active)
            {
                float heat = sim.Heat.HeatOf(module);
                bool hot = heat > sim.Balance.HomeHeatComfort;
                sb.Append($" 열 <color={(hot ? HudText.Orange : "#7CFF9A")}>{heat:0.#}{(hot ? " 넘음" : "")}</color>");
            }
            return sb.Append("</size>").ToString();
        }

        private readonly List<Resident> _occupants = new List<Resident>();

        /// <summary>Phase 10: 거주 모듈이면 입주 인원·환경·주민 이름 (3명까지 + 외 N명).</summary>
        private string ResidentsLine(ModuleInstance module)
        {
            var roster = _station.Simulation.Residents;
            if (roster == null || module.Data == null || module.Data.HousingCapacity <= 0)
                return string.Empty;
            roster.GetOccupants(module, _occupants);
            string env = ResidentText.Environment(roster.GetEnvironment(module));
            var sb = new System.Text.StringBuilder($"\n<size=85%><color={HudText.Muted}>입주</color> {_occupants.Count}/{roster.GetCapacity(module)}");
            if (env.Length > 0)
                sb.Append($" · {env}");
            if (_occupants.Count > 0)
            {
                sb.Append('\n');
                // 패널 폭에 맞게 이름만 (특성은 명단 창)
                for (int i = 0; i < _occupants.Count && i < 3; i++)
                    sb.Append(i > 0 ? ", " : "").Append(ResidentText.FullName(roster.Config, _occupants[i]));
                sb.Append($" <color={HudText.Muted}>{(_occupants.Count > 3 ? $"외 {_occupants.Count - 3}명 · " : "")}{KeyBindings.Label(GameAction.Roster)} 명단</color>");
            }
            return sb.Append("</size>").ToString();
        }

        private static bool UsesPower(SpaceStation.Data.ModuleData data)
        {
            if (data == null)
                return false;
            foreach (var c in data.Consumption)
            {
                if (c.Type == SpaceStation.Data.ResourceType.Power && c.Amount > 0f)
                    return true;
            }
            return false;
        }

        private static string Name(ModuleInstance module) => module.Data != null ? module.Data.DisplayName : module.ToString();

        /// <summary>연구 화면 ⑧ 자재 회수로 늘어난 철거 환급 (" · 회수 +10%p", 상한에 걸리면 실제로 늘어난 만큼, 없으면 빈 글). 순수 함수 (시험).</summary>
        public static string RefundBonusNote(ResearchEffects effects)
        {
            float add = effects != null ? effects.DemolishRefundRate - effects.DemolishRefundBase : 0f;
            return add > 0.0005f ? $" <color={HudTheme.GreenHex}>· 회수 +{add * 100f:0}%p</color>" : string.Empty;
        }

        /// <summary>비용이 모자라면 " · 부족" (글로 — 색만으로 구분하지 않음). 단추는 눌리게 두고 누르면 이유 알림 (2026-12-06 4번 검증).</summary>
        public static string Short(bool affordable) => affordable ? "" : $" · <color={HudText.Orange}><b>부족</b></color>";

        /// <summary>연구 화면 ⑧ 자재 회수로 줄어든 재건축 순비용 (" · 회수 -10%p", 없으면 빈 글 — 늘어난 환급으로 줄어든 몫은 비용 숫자에 이미 들어 있음). 순수 함수 (시험).</summary>
        public static string RebuildBonusNote(ResearchEffects effects)
        {
            float cut = effects != null ? effects.RebuildCostBase - effects.RebuildCostMultiplier : 0f;
            return cut > 0.0005f ? $" <color={HudTheme.GreenHex}>· 회수 -{cut * 100f:0}%p</color>" : string.Empty;
        }

        /// <summary>모듈 정보 글과 수리 · 정비 · 재건축 버튼 상태 (선택 패널 · 11-12 휴대 패드 공용).</summary>
        public struct ModuleView
        {
            public string Info;
            public bool Critical;   // 효율 25% 미만 (글자 깜빡임)
            public bool CanRepair, CanMaintain, CanRebuild;
            public string RepairLabel, MaintainLabel, RebuildLabel;
            public bool RepairQueued;
        }

        public ModuleView Describe(ModuleInstance module)
        {
            var view = new ModuleView();
            // 7-1: 모듈 자체 효율 (선택 테두리와 같은 구간 색)
            float efficiency = _station.Simulation.GetModuleEfficiency(module);
            var band = EfficiencyBands.Classify(efficiency);
            view.Critical = band == EfficiencyBand.Critical;
            string efficiencyText = $"{HudTheme.Icon("production")} <color={EfficiencyBands.Hex(band, Time.time)}>{efficiency * 100f:0}%</color>"; // 8번 HUD H3: 글자 → 아이콘

            string state;
            var damage = _resources.Damage;
            if (damage.TryGetInfo(module, out var dmg))
            {
                state = dmg.IsRepairing
                    ? $"<color=#7FD8FF>수리 중 {SpaceStation.Core.TimeText.Clock(dmg.RepairRemaining)}</color>"
                    : dmg.NeverDestroyed // 8-5 장갑 격벽
                    ? (dmg.IsQueued ? $"<color={HudText.Yellow}>수리 대기 {damage.GetQueuePosition(module)}번째</color> · " : "")
                      + $"<color={HudText.Orange}>장갑 파손</color> <color={HudText.Muted}>(파괴·누출·확산 없음, 고칠 때까지 미끼 효과 없음)</color>"
                    : (dmg.IsQueued
                        ? $"<color={HudText.Yellow}>수리 대기 {damage.GetQueuePosition(module)}번째</color> · <color={HudText.Red}>{SpaceStation.Core.TimeText.Clock(dmg.TimeUntilDestroyed)} 후 파괴</color>"
                        : $"<color={HudText.Red}>파손: {SpaceStation.Core.TimeText.Clock(dmg.TimeUntilDestroyed)} 후 파괴</color>")
                      + (dmg.SpreadPending ? $" · <color={HudText.Orange}>{SpaceStation.Core.TimeText.Clock(dmg.TimeUntilSpread)} 후 이웃으로 확산</color>" : "");
            }
            else if (!_station.Connectivity.IsActive(module))
            {
                var station = _station.Simulation;
                state = station.InDisconnectGrace(module) // 연구 화면 ⑧ 비상 연결: 끊겼지만 남은 시간 동안 가동
                    ? $"<color={HudText.Yellow}>비상 연결: {SpaceStation.Core.TimeText.Clock(station.DisconnectGraceLeft(module))} 뒤 멈춤</color> <color={HudText.Muted}>(코어와 분리됨 · 다시 이으면 계속 가동)</color>"
                    : $"<color={HudText.Orange}>비활성 (코어와 분리됨)</color>";
            }
            else if (_station.Simulation.IsPowerShed(module)) // 연구 화면 ⑩-4 전력 배분 (끄는 차례)으로 꺼짐 — 3D 모습은 멈춤과 같아 글로 구분
            {
                state = PowerPriorityUi.InfoLine(_station.Simulation, module);
            }
            else if (_station.Simulation.IsEventResting(module)) // 연구 화면 ⑩-8 정거장 행사로 쉼 — 3D 모습은 그대로 (행사 중) · 글로 구분
            {
                state = LandmarkEventUi.InfoLine(_station.Simulation, module);
            }
            else if (module.Data != null && module.Data.OnDemandPower) // 8-5 연료전지
            {
                var res = _resources.Simulation;
                state = res.IsHeldByReserve(module.Data)
                    ? $"<color={HudText.Orange}>정지: 물이 저장 한도의 {module.Data.InputReserveRatio * 100f:0}% 이하 (주민 몫 보호)</color>"
                    : res.OnDemandLoad > 0.005f
                        ? $"<color=#7FE8DA>보조 발전 중 {res.OnDemandLoad * 100f:0}%</color>"
                        : $"<color={HudText.Muted}>대기 (전력 충분)</color>";
            }
            else if (module.Data != null && module.Data.IsCargoTerminal) // 8-5 화물 터미널
            {
                float strength = _station.Simulation.Defense.GetStrength(module);
                float left = (1f - _station.Simulation.Cargo.GetProgress(module)) * _station.Simulation.Cargo.IntervalOf(module) / Mathf.Max(0.01f, strength); // ⑪-1 항로 개설이면 짧은 간격
                state = strength > 0.01f
                    ? $"다음 화물선 {SpaceStation.Core.TimeText.Clock(left)} <color={HudText.Muted}>(가장 부족한 자원 · 가동률 {strength * 100f:0}%{CargoRouteUi.InfoNote(_station.Simulation)})</color>"
                    : $"<color={HudText.Orange}>화물선 대기 중지 (가동률 0)</color>";
            }
            else if (_resources.Simulation.PowerEfficiency < 1f && UsesPower(module.Data))
            {
                state = $"<color={EfficiencyBands.Hex(EfficiencyBands.Classify(_resources.Simulation.PowerEfficiency), Time.time)}>{HudTheme.Icon("power")} ▲ {_resources.Simulation.PowerEfficiency * 100f:0}%</color>";
            }
            else
            {
                state = string.Empty; // 정상은 줄 없음
            }

            string durabilityLine = string.Empty;
            var durability = _resources.Durability;
            bool tracked = durability.TryGetInfo(module, out var dur);
            if (tracked)
            {
                float eff = durability.EfficiencyFor(dur.Current);
                // 노후로 효율이 깎이면 내구도 숫자가 빨강 (퍼센트는 이름 옆 "효율 N%" 하나로 통일, 7-1)
                string color = eff < 1f ? HudText.Red : dur.Current < 60f ? HudText.Yellow : "#FFFFFF";
                durabilityLine = $"\n<size=85%>{HudTheme.Icon("worn")} <color={color}>{dur.Current:0}</color><color={HudText.Muted}> / {dur.Max:0}</color>" +
                                 (dur.MaintenanceCount > 0 ? $"  <color={HudText.Muted}>정비 {dur.MaintenanceCount}회</color>" : "") + "</size>";
            }
            string adjacencyLine = string.Empty;
            var applied = _resources.Adjacency.GetApplied(module);
            if (applied.Count > 0)
                adjacencyLine = "\n<size=85%>" + AdjacencyIcons(applied) + "</size>";
            // 4a ③ 밖 → 안: 이웃 때문에 이 방 안이 어떻게 달라지는지 (안쪽만 관계 · 허브 건너편 포함 — 사고 변형과 같은 판정)
            _resources.Adjacency.InnerFor(_station.Grid, module, _innerHits);
            var innerFaces = InnerFace.None;
            foreach (var h in _innerHits)
                innerFaces |= h.Face;
            string inner = InnerLine(innerFaces, maxFaces: 2); // 창은 간략하게 (두 가지 + "외 N")
            if (inner.Length > 0)
                adjacencyLine += $"\n<size=80%>{inner}</size>";
            string guildText = SpecialistGuildUi.InfoLine(_station.Simulation, module); // 연구 화면 ⑪-1 전문가 조합: 전문가 일터 자신 · 일터 옆에서 더 받는 직업 효과 (없으면 줄 없음)
            if (!string.IsNullOrEmpty(guildText))
                adjacencyLine += $"\n<size=85%>{guildText}</size>";
            string modeText = _station.Simulation.ModuleInfoText?.Invoke(module); // 판이 더하는 한 줄 (엔드리스 광맥 = 채굴 도킹 생산 비율)
            string modeLine = string.IsNullOrEmpty(modeText) ? string.Empty : $"\n<size=85%>{modeText}</size>";
            string heatText = _station.Simulation.Heat?.StateText(module); // CONNECT A10 열 · 온기 · 과열
            string heatLine = string.IsNullOrEmpty(heatText) ? string.Empty : $"\n<size=85%>{heatText}</size>"; // 글이 "열 …"로 시작
            string overload = _station.Simulation.Heat?.OverloadText(module); // CONNECT A11 배전 범위 밖 (안쪽만, 글이 "배전 범위 밖"으로 시작)
            if (!string.IsNullOrEmpty(overload))
                heatLine += $"\n<size=85%>{overload}</size>";
            view.Info = $"<b>{Name(module)}</b>  <size=85%>{efficiencyText}</size>{(string.IsNullOrEmpty(state) ? "" : $"\n<size=85%>{state}</size>")}{durabilityLine}{adjacencyLine}{heatLine}{modeLine}{DefenseLine(module)}{NeedsLine(module)}{HomeEnvironmentLine(module)}{ResidentsLine(module)}";

            var sim = _resources.Simulation;

            // 수리
            bool damaged = dmg != null;
            bool repairing = damaged && dmg.IsRepairing;
            bool queued = damaged && dmg.IsQueued;
            view.RepairQueued = queued;
            var repairCost = damaged ? damage.GetRepairCost(module) : null;
            if (queued)
            {
                int position = damage.GetQueuePosition(module);
                view.CanRepair = position > 1;
                view.RepairLabel = position > 1 ? $"우선 수리 ({K(GameAction.Repair)})\n<size=80%>대기 {position}번째 → 1번째</size>" : "대기 1번째\n<size=80%>다음 차례</size>";
            }
            else
            {
                // 2026-12-06 4번 검증 판 1: 금속이 모자라면 단추가 꺼져 눌러도 아무 말이 없었음 → 눌리게 두고 "부족"을 글로 (누르면 이유 알림)
                view.CanRepair = damaged && !repairing;
                string slotNote = damage.HasFreeRepairSlot ? "" : $" · <color={HudText.Yellow}>대기</color>";
                view.RepairLabel = !damaged ? "수리"
                    : repairing ? "수리 중"
                    : $"수리 ({K(GameAction.Repair)})\n<size=80%>{HudText.Cost(repairCost)}{Short(sim.CanAfford(repairCost))}{slotNote}</size>";
            }

            // 정비
            if (tracked)
            {
                bool atMax = dur.Current >= dur.Max - 0.5f;
                var cost = durability.GetMaintenanceCost(module);
                view.CanMaintain = !atMax;
                view.MaintainLabel = atMax ? "정비"
                    : $"정비 ({K(GameAction.Maintain)}) →{durability.MaxAfterMaintenance(dur):0}\n<size=80%>{HudText.Cost(cost)}{Short(sim.CanAfford(cost))}</size>";
            }
            else
            {
                view.CanMaintain = false;
                view.MaintainLabel = "정비";
            }

            // 재건축
            if (tracked && _station.Simulation.IsRemovableKind(module)) // 받침 모듈도 재건축은 가능 (같은 자리에 다시 지음)
            {
                var net = _resources.GetRebuildCost(module);
                view.CanRebuild = true;
                view.RebuildLabel = $"재건축 ({K(GameAction.Rebuild)}) → 100\n<size=80%>{HudText.Cost(net)}{Short(sim.CanAfford(net))}{RebuildBonusNote(_station.Simulation.Effects)}</size>";
            }
            else
            {
                view.CanRebuild = false;
                view.RebuildLabel = "재건축";
            }
            return view;
        }

        /// <summary>
        /// 4a ③ 밖 → 안 (2026-12-07, 4번 검증 판정 4 "바깥 배치 때문에 안이 달라졌다고 알았나" 불합격 — 바깥 화면에 안쪽 얼굴이 한 번도 안 보였음):
        /// 적용 중인 인접 관계들의 안쪽 얼굴 (<see cref="AdjacencyRule.Inner"/>)을 한 줄로 — "안: 소음 민원 · 화재 때 문 옆 소화기 하나 더". 나쁜 것 먼저 · 주황, 좋은 것 초록
        /// (글이 뜻을 말함 — 색만 X), 많으면 "외 N". 없으면 빈 글. 배치 미리보기 (상태 표시줄)도 씀.
        /// </summary>
        public static string InnerLine(IReadOnlyList<AppliedAdjacency> applied, int maxFaces = 3)
        {
            var all = InnerFace.None;
            foreach (var a in applied)
                if (a.Rule != null)
                    all |= a.Rule.Inner;
            return InnerLine(all, maxFaces);
        }

        private readonly List<InnerHit> _innerHits = new List<InnerHit>();

        /// <summary>안쪽 얼굴 묶음 → 한 줄 (위 설명).</summary>
        public static string InnerLine(InnerFace all, int maxFaces = 3)
        {
            if (all == InnerFace.None)
                return string.Empty;
            var faces = new List<InnerFace>();
            foreach (bool badPass in new[] { true, false })
                foreach (InnerFace f in System.Enum.GetValues(typeof(InnerFace)))
                {
                    int bits = (int)f;
                    if (bits == 0 || (bits & (bits - 1)) != 0 || (all & f) == 0)
                        continue; // 한 가지 얼굴만 (묶음 값 · 없음 빼고)
                    if (((AdjacencyEffects.BadInner & f) != 0) == badPass)
                        faces.Add(f);
                }
            var sb = new System.Text.StringBuilder();
            sb.Append($"<color={HudText.Muted}>안:</color> ");
            int shown = Mathf.Min(maxFaces, faces.Count);
            for (int i = 0; i < shown; i++)
            {
                if (i > 0)
                    sb.Append(" · ");
                bool bad = (AdjacencyEffects.BadInner & faces[i]) != 0;
                sb.Append("<color=").Append(bad ? HudText.Orange : "#7CFF9A").Append('>').Append(AdjacencyEffects.InnerText(faces[i])).Append("</color>");
            }
            if (faces.Count > shown)
                sb.Append($" <color={HudText.Muted}>외 {faces.Count - shown}</color>");
            return sb.ToString();
        }

        /// <summary>8번 HUD H3: 받는 인접 효과 = 배치 미리보기와 같은 모양 (아이콘 + 수치, 좋으면 초록 · 나쁘면 주황).</summary>
        private static string AdjacencyIcons(IReadOnlyList<AppliedAdjacency> applied)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var a in applied)
            {
                if (sb.Length > 0)
                    sb.Append("  ");
                var resource = AdjacencySystem.EffectResource(a.Rule, a.Target);
                sb.Append(resource.HasValue ? HudTheme.Icon(resource.Value) : HudTheme.Icon(AdjacencyEffects.IconName(a.Rule.Effect)))
                  .Append(" <color=").Append(AdjacencySystem.IsBeneficial(a.Rule, a.Total) ? "#7CFF9A" : HudText.Orange).Append('>')
                  .Append(AdjacencySystem.ShortValue(a.Rule, a.Total)).Append("</color>");
            }
            return sb.ToString();
        }

        private void Refresh()
        {
            _dirty = false;
            var module = _build.Selected == null ? _selection.Selected : null;
            bool visible = module != null;
            if (visible && module != _lastShown)
            {
                _lastShown = module;
                FollowSelected();
                _tween?.Play(); // 새로 고를 때마다 등장 효과
            }
            else if (!visible && _lastShown != null)
            {
                _lastShown = null;
                _tween?.Hide();
            }
            if (_tween == null)
                _group.alpha = visible ? 1f : 0f;
            _group.blocksRaycasts = visible;
            _group.interactable = visible;
            _blinking = false;
            if (!visible)
                return;
            RefreshRemoteRepair(module, _selection.IsGroup); // ⑩-6 (묶음 = 숨김)
            RefreshLandmarkEvent(module, _selection.IsGroup); // ⑩-8 (묶음 = 숨김)
            if (_selection.IsGroup)
            {
                RefreshGroup(module);
                return;
            }

            var view = Describe(module);
            _blinkOn = EfficiencyBands.BlinkOn(Time.time);
            _blinking = view.Critical;
            _title.SetText(view.Info);
            _repairButton.interactable = view.CanRepair && TutorialGate.IsAllowed(TutorialAction.Repair); // 11-18 튜토리얼 중엔 그 단계 조작만
            _repairLabel.SetText(view.RepairLabel);
            if (_cancelRepairButton != null)
            {
                if (_cancelRepairButton.gameObject.activeSelf != view.RepairQueued)
                    _cancelRepairButton.gameObject.SetActive(view.RepairQueued);
                if (view.RepairQueued)
                    _cancelRepairLabel.SetText($"대기 취소 ({K(GameAction.CancelRepair)})\n<size=80%>환불 {HudText.Cost(_resources.GetCancelRefund(module))}</size>");
            }
            _maintainButton.interactable = view.CanMaintain && TutorialGate.IsAllowed(TutorialAction.Maintain);
            _maintainLabel.SetText(view.MaintainLabel);
            _rebuildButton.interactable = view.CanRebuild && TutorialGate.IsAllowed(TutorialAction.Rebuild);
            _rebuildLabel.SetText(view.RebuildLabel);

            // 철거
            bool removable = _station.CanRemove(module);
            bool supporting = _station.IsSupportingOthers(module);
            _demolishButton.interactable = removable && TutorialGate.IsAllowed(TutorialAction.Demolish);
            _demolishLabel.SetText(removable
                ? $"철거 ({K(GameAction.Demolish)})\n<size=80%>환급 {HudText.Cost(_resources.GetRefund(module))}{RefundBonusNote(_station.Simulation.Effects)}</size>"
                : supporting ? "철거 불가\n<size=80%>다른 모듈의 받침</size>" : "철거 불가");

            // 12-3b 이동
            if (_moveButton != null)
            {
                var block = _station.Simulation.CheckMovable(module);
                var moveCost = _station.Simulation.GetMoveCost(module);
                bool movable = block == MoveBlock.None;
                _moveButton.interactable = movable && _resources.Simulation.CanAfford(moveCost) && TutorialGate.IsAllowed(TutorialAction.Move);
                _moveLabel.SetText(movable
                    ? $"옮기기 ({K(GameAction.Move)})\n<size=80%>{HudText.Cost(moveCost)}</size>"
                    : block == MoveBlock.NotMovable ? "옮기기 불가" : $"옮기기 불가\n<size=80%>{MoveBlockText(block)}</size>");
            }

            // 내부 방문
            if (_enterButton != null)
            {
                _enterButton.interactable = _interior != null && _interior.CheckEnter(module) == null && TutorialGate.IsAllowed(TutorialAction.EnterInterior);
                _enterLabel.SetText($"들어가기 ({K(GameAction.EnterInterior)})"); // 2026-12-03 다른 단추처럼 단축키 칸 (HoloButtonFx가 글의 "(키)"를 칸으로)
            }
            RefreshBranchButton(module);
        }

        // ---------------- CONNECT M7 묶음 ----------------

        /// <summary>묶음을 고른 동안: 종류별 개수 · [묶음 옮기기] (모듈 하나만 하는 일은 꺼 둠).</summary>
        private void RefreshGroup(ModuleInstance primary)
        {
            var group = _selection.Group;
            var sim = _station.Simulation;
            _title.SetText(GroupInfo(group, primary));
            SetOneOnly(_repairButton, _repairLabel, "수리");
            SetOneOnly(_maintainButton, _maintainLabel, "정비");
            SetOneOnly(_rebuildButton, _rebuildLabel, "재건축");
            SetOneOnly(_demolishButton, _demolishLabel, "철거");
            if (_cancelRepairButton != null && _cancelRepairButton.gameObject.activeSelf)
                _cancelRepairButton.gameObject.SetActive(false);
            if (_enterButton != null)
                SetOneOnly(_enterButton, _enterLabel, "들어가기");
            if (_moveButton != null)
            {
                var block = sim.CheckGroupMovable(group, out var blocker);
                var cost = sim.GetGroupMoveCost(group);
                bool movable = block == MoveBlock.None;
                _moveButton.interactable = movable && sim.Resources.CanAfford(cost) && TutorialGate.IsAllowed(TutorialAction.Move);
                _moveLabel.SetText(movable
                    ? $"묶음 옮기기 ({K(GameAction.Move)})\n<size=80%>{HudText.Cost(cost)}</size>"
                    : $"옮기기 불가\n<size=80%>{MoveBlockText(block)}{(blocker != null ? $" · {Name(blocker)}" : "")}</size>");
            }
            RefreshBranchButton(primary);
        }

        private static void SetOneOnly(Button button, TMP_Text label, string name)
        {
            button.interactable = false;
            label.SetText($"{name}\n<size=80%>모듈 하나만</size>");
        }

        /// <summary>"묶음 N개 · 대표" + 종류별 개수 (많은 순, 한 줄에 둘 · 두 줄까지 — 정보 창 너비) + 비활성 수 + 조작 안내.</summary>
        private string GroupInfo(IReadOnlyList<ModuleInstance> group, ModuleInstance primary)
        {
            var counts = new Dictionary<string, int>();
            var order = new List<string>();
            int inactive = 0;
            foreach (var m in group)
            {
                string name = Name(m);
                if (!counts.ContainsKey(name))
                {
                    counts[name] = 0;
                    order.Add(name);
                }
                counts[name]++;
                if (!_station.Simulation.IsRunning(m)) // 연구 화면 ⑧ 비상 연결 유예 중은 가동으로 셈
                    inactive++;
            }
            order.Sort((a, b) => counts[b].CompareTo(counts[a]));
            var sb = new System.Text.StringBuilder($"<b>묶음 {group.Count}개</b>  <size=85%><color={HudText.Muted}>대표 {Name(primary)}</color></size>");
            int shown = Mathf.Min(order.Count, 4);
            for (int i = 0; i < shown; i++)
            {
                sb.Append(i % 2 == 0 ? "\n<size=85%>" : " · ");
                sb.Append(order[i]).Append(' ').Append(counts[order[i]]);
                if (i % 2 == 1 || i == shown - 1)
                    sb.Append("</size>");
            }
            if (order.Count > shown)
                sb.Append($"\n<size=85%><color={HudText.Muted}>외 {order.Count - shown}종</color></size>");
            if (inactive > 0)
                sb.Append($"\n<size=85%><color={HudText.Orange}>비활성 {inactive}개 (코어와 분리됨)</color></size>");
            sb.Append($"\n<size=85%><color={HudText.Muted}>Shift+클릭: 더하기 · 빼기</color></size>");
            return sb.ToString();
        }

        /// <summary>[가지 선택]: 대표 모듈을 빼면 끊기는 쪽 수 (이미 다 골랐으면 꺼 둠).</summary>
        private void RefreshBranchButton(ModuleInstance primary)
        {
            if (_branchButton == null || _branchLabel == null)
                return;
            _station.Simulation.CollectBranch(primary, _branch);
            int beyond = _branch.Count - 1;
            int missing = 0;
            var group = _selection.Group;
            foreach (var m in _branch)
            {
                bool inGroup = false;
                for (int i = 0; i < group.Count && !inGroup; i++)
                    inGroup = group[i] == m;
                if (!inGroup)
                    missing++;
            }
            _branchButton.interactable = beyond > 0 && missing > 0;
            // 2026-12-06 4번 검증 (X1): "가지 선택 · 이 너머 N개"가 무슨 뜻인지 몰랐음 → 받침 (이 모듈이 부서지면 코어와 끊길 모듈)
            _branchLabel.SetText(beyond <= 0 ? $"받침 고르기 ({K(GameAction.SelectBranch)})\n<size=80%>받치는 모듈 없음</size>"
                : missing == 0 ? $"받침 고르기 ({K(GameAction.SelectBranch)})\n<size=80%>{beyond}개 · 다 고름</size>"
                : $"받침 고르기 ({K(GameAction.SelectBranch)})\n<size=80%>부서지면 {beyond}개 끊김</size>");
        }
    }
}
