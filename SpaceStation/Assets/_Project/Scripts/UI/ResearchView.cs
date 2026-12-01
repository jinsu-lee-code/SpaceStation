using System.Collections.Generic;
using System.Text;
using SpaceStation.Audio;
using SpaceStation.Data;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 1인칭 휴대 패드 연구 탭 (11-13, <see cref="SpaceStation.Interior.InteriorPad"/>): 왼쪽 = 분야 목록(레벨 · 진행 · 잠김), 오른쪽 = 고른 분야 상세
    /// (현재 · 다음 효과, 시작 비용 · 전력 · 시간, 진행 막대, 시작 · 취소). 정비 자동화는 완료 후 설정(자동 정비 · 재건축, 기준 · 보호선, 일괄 정비).
    /// 패드 화면 (너비 width) 탭 줄 아래 (<see cref="Top"/>)에 넣는다.
    /// 연구 화면 ⑪-3 (docs/DESIGN_research_screen.md 1-10 "패드 연구 탭 = 다리 · 연계 줄만 목록에 더함", 2026-12-01): 왼쪽 목록 맨 아래 "통합 연구" 줄 (다리가 있는 판만)
    /// → 오른쪽 칸 = 다리 줄 목록 (이름 · 두 분야 · 단계 · 진행 · [N차 시작] / [취소]), 분야를 고르면 오른쪽 칸 위 [레벨] [연계 n] (그 분야 연계 연구가 있을 때만 —
    /// 판 고리가 연계 칸을 숨기면 없음) → 연계 줄 목록 (상태 · 체험 n/m · [연구 시작] / [취소]). 글 · 단추 = <see cref="ResearchPadText"/> · <see cref="ResearchPadRows"/>,
    /// 시작 · 취소 = 새 화면과 같은 <see cref="ResearchActions"/>.
    /// ⑪-4 (2026-12-01): 옛 바깥 연구 창 (11-15 ② — 이 보기를 <see cref="ResearchPanel"/> 창 안에 크게 넣던 것)을 지워 이제 패드 몫만 (창 몫 매개변수 top · linked · 높이 지움).
    /// 정적 도우미 <see cref="Reason"/> · <see cref="FormatTime"/> · <see cref="WaitText"/>는 main · 서사판 공통 코드 (합성 창 · 상태 줄 · 진행 추적기 · 시험)가 이 이름으로 불러 그대로 둠.
    /// </summary>
    public sealed class ResearchView
    {
        private readonly StationSimulation _sim;
        private readonly RectTransform _root;
        private readonly TMP_Text _labs;
        private readonly List<(ResearchCategoryData Category, Button Button, TMP_Text Title, TMP_Text Sub)> _rows =
            new List<(ResearchCategoryData, Button, TMP_Text, TMP_Text)>();
        private readonly TMP_Text _title, _body, _status;
        private readonly RectTransform _bar, _barFill;
        private readonly Button _start, _cancel, _point;
        private bool _usePoint; // 11-17 ② 연구 포인트로 시작 비용 할인
        private readonly RectTransform _auto;
        private readonly Button _autoMaintain, _autoRebuild, _autoRepair, _batch;
        private readonly TMP_Text _threshold, _reserve, _autoStatus;
        private ResearchCategoryData _selected;

        /// <summary>맨 위 줄 (연구소 사용 줄)의 y — 패드 탭 줄 아래.</summary>
        public const float Top = 72f;

        // ⑪-3 통합 연구 (다리) 줄 · 연계 연구 줄
        private const float TabsWidth = 236f; // [레벨] [연계 n] 단추 둘 + 틈 (제목이 그만큼 좁아짐)
        private readonly float _panelWidth;
        private readonly Button _bridgeRow, _levelTab, _linkedTab;
        private readonly TMP_Text _bridgeTitle, _bridgeSub, _levelTabLabel, _linkedTabLabel;
        private readonly ResearchPadRows _list;
        private readonly ResearchLinkedBranch _branch = new ResearchLinkedBranch();
        private readonly List<ResearchBridgeNode> _bridgeNodes = new List<ResearchBridgeNode>();
        private int _bridgeCount;
        private bool _bridgesSelected; // 왼쪽 목록에서 "통합 연구" 줄을 고름
        private bool _linkedMode;      // 분야 칸에서 [연계]를 고름

        public ResearchView(HoloUi ui, RectTransform root, float width, StationSimulation sim)
        {
            _root = root;
            _sim = sim;
            var accent = HudTheme.Accent;

            _labs = ui.Label(root, "", 14f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(_labs.rectTransform, new Vector2(18f, -Top), new Vector2(width - 36f, 24f));

            // 왼쪽: 분야 목록 + ⑪-3 맨 아래 "통합 연구" 줄 (다리가 있는 판만 보임) — 8줄이 아래 알림줄 위에 들어가게 줄 높이 42
            const float x0 = 16f, listW = 290f, rowH = 42f, rowGap = 4f;
            float listTop = -Top - 28f;
            float y = listTop;
            foreach (var category in sim.Research.Categories)
            {
                var c = category;
                var (b, title, sub) = ListRow(ui, root, new Vector2(x0, y), new Vector2(listW, rowH), () => Select(c));
                _rows.Add((c, b, title, sub));
                y -= rowH + rowGap;
            }
            (_bridgeRow, _bridgeTitle, _bridgeSub) = ListRow(ui, root, new Vector2(x0, y), new Vector2(listW, rowH), SelectBridges);
            _bridgeRow.gameObject.SetActive(false);

            // 오른쪽: 상세
            const float panelH = 364f;
            float px = x0 + listW + 14f, pw = width - px - 16f;
            _panelWidth = pw;
            var panel = HoloUi.Rect("ResearchPanel", root);
            HoloUi.Place(panel, new Vector2(px, listTop), new Vector2(pw, panelH));
            ui.TechPanel(panel.gameObject, new Color(0.03f, 0.1f, 0.15f, 0.88f), new Color(accent.r, accent.g, accent.b, 0.7f), "RESEARCH", 0.2f);
            _title = ui.Label(panel, "", 21f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(_title.rectTransform, new Vector2(16f, -24f), new Vector2(pw - 32f, 30f));
            HoloUi.Glow(_title, 0.55f);
            HoloChroma.Add(_title);
            _body = ui.Label(panel, "", 14f, TextAlignmentOptions.TopLeft, wrap: true);
            HoloUi.Place(_body.rectTransform, new Vector2(16f, -60f), new Vector2(pw - 32f, 150f));
            _status = ui.Label(panel, "", 14f, TextAlignmentOptions.MidlineLeft, wrap: true);
            HoloUi.Place(_status.rectTransform, new Vector2(16f, -214f), new Vector2(pw - 32f, 40f));
            _bar = ui.Bar(panel, new Color(0.1f, 0.2f, 0.28f, 1f), accent, out _barFill);
            HoloUi.Place(_bar, new Vector2(16f, -258f), new Vector2(pw - 32f, 6f));
            _start = ui.TechButton(panel, "연구 시작", 16f, StartSelected);
            HoloUi.Place((RectTransform)_start.transform, new Vector2(pw - 176f, -276f), new Vector2(160f, 46f));
            _point = ui.TechButton(panel, "", 14f, () => { _usePoint = !_usePoint; Refresh(); });
            HoloUi.Place((RectTransform)_point.transform, new Vector2(pw - 352f, -276f), new Vector2(168f, 46f));
            _cancel = ui.TechButton(panel, "취소", 16f, CancelSelected);
            HoloUi.Place((RectTransform)_cancel.transform, new Vector2(pw - 176f, -276f), new Vector2(160f, 46f));

            // ⑪-3 분야 칸 위 [레벨] [연계 n] (그 분야 연계 연구가 있을 때만) + 다리 · 연계 줄 목록 (제목 아래 ~ 칸 아래 끝)
            _levelTab = ui.TechButton(panel, "레벨", 14f, () => SetLinkedMode(false));
            HoloUi.Place((RectTransform)_levelTab.transform, new Vector2(pw - 16f - TabsWidth, -22f), new Vector2(92f, 32f));
            _linkedTab = ui.TechButton(panel, "연계", 14f, () => SetLinkedMode(true));
            HoloUi.Place((RectTransform)_linkedTab.transform, new Vector2(pw - 16f - TabsWidth + 98f, -22f), new Vector2(TabsWidth - 98f, 32f));
            _levelTabLabel = _levelTab.GetComponentInChildren<TMP_Text>();
            _linkedTabLabel = _linkedTab.GetComponentInChildren<TMP_Text>();
            _levelTab.gameObject.SetActive(false);
            _linkedTab.gameObject.SetActive(false);
            _list = new ResearchPadRows(ui, panel, pw, 60f, panelH - 12f, ClickRow, Refresh);

            // 정비 자동화 설정 (연구 완료 후)
            _auto = HoloUi.Rect("Automation", panel);
            HoloUi.Stretch(_auto);
            var auto = sim.Automation;
            _autoMaintain = ui.TechButton(_auto, "", 14f, () => { auto.AutoMaintain = !auto.AutoMaintain; Refresh(); });
            float autoW = (pw - 48f) / 3f;
            HoloUi.Place((RectTransform)_autoMaintain.transform, new Vector2(16f, -62f), new Vector2(autoW, 40f));
            _autoRebuild = ui.TechButton(_auto, "", 14f, () => { auto.AutoRebuild = !auto.AutoRebuild; Refresh(); });
            HoloUi.Place((RectTransform)_autoRebuild.transform, new Vector2(24f + autoW, -62f), new Vector2(autoW, 40f));
            _autoRepair = ui.TechButton(_auto, "", 14f, () => { auto.AutoRepair = !auto.AutoRepair; Refresh(); });
            HoloUi.Place((RectTransform)_autoRepair.transform, new Vector2(32f + 2f * autoW, -62f), new Vector2(autoW, 40f));
            _threshold = ui.Label(_auto, "", 14f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(_threshold.rectTransform, new Vector2(16f, -112f), new Vector2(pw - 140f, 34f));
            Stepper(ui, _auto, new Vector2(pw - 108f, -112f), () => auto.Threshold -= 5f, () => auto.Threshold += 5f);
            _reserve = ui.Label(_auto, "", ResearchPadText.Small, TextAlignmentOptions.MidlineLeft, wrap: true);
            HoloUi.Place(_reserve.rectTransform, new Vector2(16f, -150f), new Vector2(pw - 140f, 40f));
            _reserve.overflowMode = TextOverflowModes.Ellipsis; // 자원별 개수가 붙어 길어질 수 있음 → 두 줄 · 넘치면 "…" (⑪-3: 저절로 작아지는 글 없음, 최소 13)
            Stepper(ui, _auto, new Vector2(pw - 108f, -154f), () => auto.ReserveRatio -= 0.1f, () => auto.ReserveRatio += 0.1f);
            _autoStatus = ui.Label(_auto, "", 13f, TextAlignmentOptions.TopLeft, wrap: true);
            HoloUi.Place(_autoStatus.rectTransform, new Vector2(16f, -196f), new Vector2(pw - 32f, 70f));
            _batch = ui.TechButton(_auto, "지금 일괄 정비", 15f, RunBatch, clickSound: false);
            HoloUi.Place((RectTransform)_batch.transform, new Vector2(pw - 196f, -276f), new Vector2(180f, 46f));

            // 12-4 연계 연구 (상위 모듈이 가동 중일 때만 연구 · 효과): ⑪-3부터 상세 칸 [연계] 줄 목록
            if (sim.Research.Categories.Count > 0)
                _selected = sim.Research.Categories[0];
            root.gameObject.SetActive(false);
        }

        public bool Active => _root.gameObject.activeSelf;

        public void SetActive(bool on)
        {
            _root.gameObject.SetActive(on);
            if (on)
                Refresh();
        }

        private void Stepper(HoloUi ui, RectTransform parent, Vector2 topLeft, System.Action down, System.Action up)
        {
            var minus = ui.TechButton(parent, "-", 18f, () => { down(); Refresh(); });
            HoloUi.Place((RectTransform)minus.transform, topLeft, new Vector2(42f, 34f));
            var plus = ui.TechButton(parent, "+", 18f, () => { up(); Refresh(); });
            HoloUi.Place((RectTransform)plus.transform, topLeft + new Vector2(48f, 0f), new Vector2(42f, 34f));
        }

        /// <summary>왼쪽 목록 한 줄 (제목 16 + 상태 13 — 두 줄 글은 단추 글과 따로).</summary>
        private static (Button Button, TMP_Text Title, TMP_Text Sub) ListRow(HoloUi ui, RectTransform root, Vector2 at, Vector2 size, System.Action click)
        {
            var b = ui.TechButton(root, "", 14f, click);
            HoloUi.Place((RectTransform)b.transform, at, size);
            b.GetComponentInChildren<TMP_Text>().gameObject.SetActive(false); // 두 줄 글은 따로
            var title = ui.Label(b.transform, "", 16f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(title.rectTransform, new Vector2(14f, -2f), new Vector2(size.x - 28f, 21f));
            HoloUi.Glow(title, 0.35f);
            var sub = ui.Label(b.transform, "", ResearchPadText.Small, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(sub.rectTransform, new Vector2(14f, -22f), new Vector2(size.x - 28f, 18f));
            sub.overflowMode = TextOverflowModes.Ellipsis;
            return (b, title, sub);
        }

        private void Select(ResearchCategoryData category)
        {
            if (category != _selected || _bridgesSelected)
                _list.ResetPage();
            _bridgesSelected = false;
            _selected = category;
            Refresh();
        }

        /// <summary>⑪-3 왼쪽 목록 "통합 연구" 줄.</summary>
        private void SelectBridges()
        {
            if (!_bridgesSelected)
                _list.ResetPage();
            _bridgesSelected = true;
            Refresh();
        }

        /// <summary>⑪-3 분야 칸 [레벨] · [연계].</summary>
        private void SetLinkedMode(bool on)
        {
            if (on != _linkedMode)
                _list.ResetPage();
            _linkedMode = on;
            Refresh();
        }

        /// <summary>
        /// ⑪-3 줄 단추 (다리 · 연계): 진행 중이면 취소, 아니면 시작 — 새 화면과 같은 명령 (<see cref="ResearchActions"/> → <see cref="ResearchExpansionSystem.TryStart(BridgeResearchData)"/> ·
        /// <see cref="ResearchExpansionSystem.TryStart(LinkedResearchData)"/>, 소리 포함). 진행 중인지는 누른 때 다시 봄 (줄 글은 0.4초 전 것일 수 있음).
        /// </summary>
        private void ClickRow(int index)
        {
            var ex = _sim.ResearchExpansion;
            if (ex == null)
                return;
            if (_bridgesSelected)
            {
                if (index < 0 || index >= _bridgeCount || _bridgeNodes[index].IsEmpty)
                    return;
                var bridge = _bridgeNodes[index].Bridge;
                if (ex.ProjectOf(bridge) != null)
                    ResearchActions.CancelBridge(_sim, bridge);
                else
                    ResearchActions.StartBridge(_sim, bridge);
            }
            else if (_linkedMode)
            {
                var node = _branch.Node(index);
                if (node == null || node.Linked == null)
                    return;
                if (ex.ProjectOf(node.Linked) != null)
                    ResearchActions.CancelLinked(_sim, node.Linked);
                else
                    ResearchActions.StartLinked(_sim, node.Linked);
            }
            Refresh();
        }

        // 시작 · 취소 · 할인 판정은 새 연구 화면과 같은 도우미 (ResearchActions, 연구 화면 ③)
        private void StartSelected()
        {
            if (_selected == null)
                return;
            ResearchActions.Start(_sim, _selected, _usePoint);
            Refresh();
        }

        private bool UsePoint => ResearchActions.PointUsable(_sim, _usePoint);

        private void CancelSelected()
        {
            ResearchActions.Cancel(_sim, _selected);
            Refresh();
        }

        /// <summary>⑪-3 연계 줄 목록 (고른 분야 — 새 화면 연계 가지와 같은 모델 · 순서 = 줄 레벨 → 목록 순서, 준비 중도 흐린 줄로).</summary>
        private void RefreshLinkedList()
        {
            _list.SetActive(true);
            int first = _list.Begin(_branch.Count, true, ResearchPadText.LinkedNote, out int shown);
            for (int i = 0; i < shown; i++)
            {
                var node = _branch.Node(first + i);
                string button = ResearchPadText.LinkedButton(node, out bool enabled);
                _list.Set(i, ResearchPadText.LinkedTitle(node), ResearchPadText.LinkedState(node), ResearchPadText.LinkedDetail(node),
                    button, enabled, node != null ? ResearchPadText.LinkedAlpha(node.State) : 1f);
            }
        }

        /// <summary>⑪-3 다리 줄 목록 (설정의 다리 목록 순서).</summary>
        private void RefreshBridgeList()
        {
            _list.SetActive(true);
            int first = _list.Begin(_bridgeCount, true, ResearchPadText.BridgeNote, out int shown);
            for (int i = 0; i < shown; i++)
            {
                var node = _bridgeNodes[first + i];
                string button = ResearchPadText.BridgeButton(node, out bool enabled);
                _list.Set(i, ResearchPadText.BridgeTitle(_sim, node), ResearchPadText.BridgeState(node), ResearchPadText.BridgeDetail(node),
                    button, enabled, ResearchPadText.BridgeAlpha(node));
            }
        }

        /// <summary>
        /// ⑪-3 왼쪽 목록 "통합 연구" 줄: 다리마다 새 화면 마름모와 같은 판정으로 채움 (<see cref="ResearchBridgeModel.FillBridge"/>).
        /// 다리 목록이 비면 (다리 데이터가 없는 판 · main의 판 고리가 다리를 숨김 — 서사판) 줄을 숨기고 고른 것도 풂.
        /// </summary>
        private void RefreshBridgeRow()
        {
            var ex = _sim.ResearchExpansion;
            var bridges = ex != null ? ex.Bridges : null;
            int count = 0;
            if (bridges != null)
            {
                for (int i = 0; i < bridges.Count; i++)
                {
                    var bridge = bridges[i];
                    if (bridge == null || bridge.TierCount == 0)
                        continue;
                    if (count == _bridgeNodes.Count)
                        _bridgeNodes.Add(new ResearchBridgeNode());
                    ResearchBridgeModel.FillBridge(_bridgeNodes[count++], _sim, bridge);
                }
            }
            _bridgeCount = count;
            bool show = count > 0;
            if (_bridgeRow.gameObject.activeSelf != show)
                _bridgeRow.gameObject.SetActive(show);
            if (!show)
            {
                _bridgesSelected = false;
                return;
            }
            _bridgeTitle.SetText(ResearchPadText.BridgeListTitle(_bridgeNodes, count));
            _bridgeSub.SetText(ResearchPadText.BridgeListSub(_bridgeNodes, count));
            ((Image)_bridgeRow.targetGraphic).color = _bridgesSelected ? HudTheme.ButtonSelected : HudTheme.ButtonNormal;
        }

        /// <summary>⑪-3 분야 칸 위 [레벨] [연계 n] (고른 쪽 = 밝은 바탕 + 굵은 글).</summary>
        private void ShowTabs(bool on)
        {
            if (_levelTab.gameObject.activeSelf != on)
            {
                _levelTab.gameObject.SetActive(on);
                _linkedTab.gameObject.SetActive(on);
            }
            _title.rectTransform.sizeDelta = new Vector2(on ? _panelWidth - 32f - TabsWidth - 8f : _panelWidth - 32f, 30f);
            if (!on)
                return;
            _levelTabLabel.SetText(_linkedMode ? "레벨" : "<b>레벨</b>");
            string linked = ResearchPadText.LinkedTab(_branch);
            _linkedTabLabel.SetText(_linkedMode ? $"<b>{linked}</b>" : linked);
            ((Image)_levelTab.targetGraphic).color = _linkedMode ? HudTheme.ButtonNormal : HudTheme.ButtonSelected;
            ((Image)_linkedTab.targetGraphic).color = _linkedMode ? HudTheme.ButtonSelected : HudTheme.ButtonNormal;
        }

        /// <summary>⑪-3 다리 · 연계 줄 목록을 보일 때 레벨 연구 상세 (글 · 막대 · 단추 · 자동화 설정)를 숨김 — 레벨 칸으로 돌아오면 아래 RefreshDetail이 다시 켬.</summary>
        private void HideLevelDetail()
        {
            _auto.gameObject.SetActive(false);
            _body.gameObject.SetActive(false);
            _status.gameObject.SetActive(false);
            _bar.gameObject.SetActive(false);
            _start.gameObject.SetActive(false);
            _point.gameObject.SetActive(false);
            _cancel.gameObject.SetActive(false);
        }

        private void RunBatch()
        {
            var (maintained, rebuilt) = _sim.Automation.RunBatch();
            AudioService.TryPlay(l => maintained + rebuilt > 0 ? l.BuildSelect : l.UiError);
            Refresh();
        }

        // ---------------- 표시 ----------------

        public void Refresh()
        {
            if (!Active)
                return;
            var research = _sim.Research;
            int running = Mathf.Min(research.Projects.Count, research.LabSlots);
            int points = _sim.Supply.ResearchPoints;
            string pointText = points > 0 ? $"  <color={HudText.Yellow}>연구 포인트 {points}</color>" : "";
            var gate = research.Gate; // M-19 판 고리
            if (gate != null && !string.IsNullOrEmpty(gate.Status))
                pointText += $"  <color={HudText.Yellow}>{gate.Status}</color>";
            _labs.SetText(!research.IsOpen
                ? $"<color={HudText.Orange}>{gate.ClosedReason}</color>"
                : research.LabSlots == 0
                ? $"<color={HudText.Orange}>연구소가 없습니다 · 건설 탭의 산업에서 연구소를 지으세요</color>{pointText}"
                : $"연구소 {running} / {research.LabSlots} 사용 중  <color={HudText.Muted}>(연구소마다 동시에 하나씩)</color>{pointText}");

            RefreshBridgeRow(); // ⑪-3 (다리 목록이 비면 고른 것을 풀어 아래 분야 줄 색이 맞게 먼저)
            foreach (var (category, button, title, sub) in _rows)
            {
                int level = research.GetLevel(category);
                var project = research.GetProject(category);
                string lv = category.MaxLevel == 1 ? (level >= 1 ? "완료" : "단일") : $"Lv.{level}/{category.MaxLevel}";
                title.SetText($"<b>{category.DisplayName}</b>  <size={ResearchPadText.Small}><color={HudText.Muted}>{lv}</color></size>");
                string state;
                if (project != null)
                    state = project.Paused ? $"<color={HudText.Orange}>멈춤 {project.Progress * 100f:0}%</color>" : $"<color={HudTheme.AccentHex}>연구 중 {project.Progress * 100f:0}% · {FormatTime(project.RemainingSeconds)}</color>";
                else if (level >= category.MaxLevel)
                    state = $"<color={HudTheme.GreenHex}>최고 레벨</color>";
                else
                {
                    var check = _sim.CanStartResearch(category, UsePoint);
                    string reason = Reason(_sim, check, category, level + 1);
                    state = reason != null ? $"<color={HudText.Muted}>{reason}</color>" : $"<color={HudTheme.GreenHex}>시작 가능</color>";
                }
                sub.SetText(state);
                ((Image)button.targetGraphic).color = !_bridgesSelected && category == _selected ? HudTheme.ButtonSelected : HudTheme.ButtonNormal;
            }
            RefreshDetail();
        }

        private void RefreshDetail()
        {
            if (_bridgesSelected) // ⑪-3 통합 연구 줄 = 다리 줄 목록
            {
                ShowTabs(false);
                HideLevelDetail();
                _title.SetText(ResearchPadText.BridgePanelTitle(_bridgeNodes, _bridgeCount));
                RefreshBridgeList();
                return;
            }
            var category = _selected;
            if (category == null)
                return;
            var research = _sim.Research;
            int level = research.GetLevel(category);
            int max = category.MaxLevel;
            var project = research.GetProject(category);
            string progress = max == 1 ? (level >= 1 ? "완료" : "단일 연구") : $"Lv.{level} / {max}";
            _title.SetText($"<b>{category.DisplayName}</b>  <size=72%><color={HudText.Muted}>{progress}</color></size>");

            // ⑪-3 [레벨] [연계 n]: 그 분야 연계 연구가 있을 때만 (판 고리가 연계 칸을 숨기면 가지가 비어 없음 — 새 화면과 같은 모델)
            _branch.Refresh(_sim, category.Category);
            bool tabs = _branch.Count > 0;
            if (!tabs)
                _linkedMode = false;
            ShowTabs(tabs);
            if (_linkedMode)
            {
                HideLevelDetail();
                RefreshLinkedList();
                return;
            }
            _list.SetActive(false);

            bool automationReady = category.Category == ResearchCategory.Automation && level >= max;
            _auto.gameObject.SetActive(automationReady);
            _body.gameObject.SetActive(!automationReady);
            _status.gameObject.SetActive(!automationReady);
            if (automationReady)
            {
                _bar.gameObject.SetActive(false);
                _start.gameObject.SetActive(false);
                _point.gameObject.SetActive(false);
                _cancel.gameObject.SetActive(false);
                RefreshAutomation();
                return;
            }

            var sb = new StringBuilder();
            var gate = research.Gate; // M-19 판 고리: 단계마다 덧붙일 한 줄
            var current = category.GetLevel(level);
            if (max > 1)
                sb.Append(current != null ? $"<color={HudText.Muted}>현재</color> {current.Description}\n" : $"<color={HudText.Muted}>현재 효과 없음</color>\n");
            string currentNote = gate != null && level > 0 ? gate.Note(category, level) : null;
            if (!string.IsNullOrEmpty(currentNote))
                sb.Append($"<size={ResearchPadText.Small}>{currentNote}</size>\n");
            var next = category.GetLevel(level + 1);
            if (next == null)
                sb.Append($"<color={HudTheme.GreenHex}>최고 레벨 달성</color>");
            else
            {
                sb.Append(max == 1 ? next.Description : $"<color={HudTheme.AccentHex}>다음 Lv.{level + 1}</color> {next.Description}");
                string nextNote = gate?.Note(category, level + 1);
                if (!string.IsNullOrEmpty(nextNote))
                    sb.Append($"\n<size={ResearchPadText.Small}>{nextNote}</size>");
                string discount = ResearchActions.DiscountNote(_sim, _usePoint);
                sb.Append($"\n\n비용 {HudText.Cost(_sim.GetResearchStartCost(category, UsePoint))}{discount}  <color={HudText.Muted}>· 전력 +{next.PowerDemand:0} · {next.Duration:0}초</color>");
            }
            _body.SetText(sb.ToString());

            bool researching = project != null;
            _bar.gameObject.SetActive(researching);
            _cancel.gameObject.SetActive(researching);
            _start.gameObject.SetActive(!researching && next != null);
            // 11-17 ②: 연구 포인트가 있을 때만 (보급 특별 상자에서 얻음)
            int points = _sim.Supply.ResearchPoints;
            _point.gameObject.SetActive(!researching && next != null && points > 0);
            if (_point.gameObject.activeSelf)
                _point.GetComponentInChildren<TMP_Text>().SetText(ResearchActions.PointButtonText(_sim, _usePoint));
            if (researching)
            {
                HoloUi.SetBar(_barFill, project.Progress);
                _status.SetText(project.Paused
                    ? $"<color={HudText.Orange}>연구 중 {project.Progress * 100f:0}% · 멈춤 (연구소 부족)</color>"
                    : $"연구 중 {project.Progress * 100f:0}% · 남은 {FormatTime(project.RemainingSeconds)}{(project.Rate < 0.999f ? $" <color={HudText.Yellow}>(전력 {project.Rate * 100f:0}%)</color>" : "")}");
                return;
            }
            if (next == null)
            {
                _status.SetText("");
                return;
            }
            var check = _sim.CanStartResearch(category, UsePoint);
            _start.interactable = check == ResearchStartResult.Ok;
            string reason = Reason(_sim, check, category, level + 1);
            _status.SetText(reason != null ? $"<color={HudText.Orange}>{reason}</color>" : $"<color={HudText.Muted}>{ResearchActions.NoRefundLine}</color>");
        }

        private void RefreshAutomation()
        {
            var auto = _sim.Automation;
            _autoMaintain.GetComponentInChildren<TMP_Text>().SetText($"자동 정비  {OnOff(auto.AutoMaintain)}");
            _autoRebuild.GetComponentInChildren<TMP_Text>().SetText($"자동 재건축  {OnOff(auto.AutoRebuild)}");
            _autoRepair.GetComponentInChildren<TMP_Text>().SetText($"자동 수리  {OnOff(auto.AutoRepair)}");
            _threshold.SetText($"정비 기준 최대치 <b>{auto.Threshold:0}%</b>"); // 12-0: 최대 내구도 대비 %
            var jobs = auto.Plan();
            _reserve.SetText(AutomationSettingsCard.ReserveText(_sim, auto, jobs)); // ⑨ 새 화면 자동화 카드와 같은 글 (한곳)
            int rebuilds = 0;
            foreach (var job in jobs)
                if (job.Rebuild)
                    rebuilds++;
            var sb = new StringBuilder();
            sb.Append(jobs.Count == 0 ? $"<color={HudText.Muted}>기준 미만 모듈 없음</color>"
                : $"대상 {jobs.Count}개{(rebuilds > 0 ? $" (재건축 {rebuilds})" : "")}  {HudText.Cost(auto.TotalCost(jobs))}");
            if (auto.WaitingForReserve)
                sb.Append($"\n<color={HudText.Orange}>대기 중: {WaitText(auto)}</color>");
            sb.Append($"\n<color={HudText.Muted}>자동 처리: 정비 {auto.AutoMaintainCount}회 · 재건축 {auto.AutoRebuildCount}회 · 수리 {auto.AutoRepairCount}건 · 보호선이 높으면 정비가 밀리고, 내구도 0이 된 모듈은 파괴됩니다</color>");
            _autoStatus.SetText(sb.ToString());
            _batch.interactable = jobs.Count > 0;
        }

        /// <summary>대기 사유: "금속을 80개 남겨 두느라 멈춤 · 35 더 모이면 정비 (보호선을 낮추면 바로)" — ⑨ 새 화면 자동화 카드와 같은 글 (<see cref="AutomationSettingsCard.WaitText"/>, 상태 줄 알림도 이 이름으로 부름).</summary>
        public static string WaitText(MaintenanceAutomation auto) => AutomationSettingsCard.WaitText(auto);

        private static string OnOff(bool on) => ResearchActions.OnOff(on);

        /// <summary>연구를 시작할 수 없는 사유 (없으면 null) — 새 연구 화면과 같은 글 (<see cref="ResearchActions.Reason"/>).</summary>
        public static string Reason(StationSimulation sim, ResearchStartResult result, ResearchCategoryData category, int nextLevel)
            => ResearchActions.Reason(sim, result, category, nextLevel);

        public static string FormatTime(float seconds) => ResearchActions.FormatTime(seconds);
    }
}
