using System;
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
    /// 연구 화면 ⑨ 자동화 줄 ① 칸 고정 카드 = 정비 자동화 설정 (docs/DESIGN_research_screen.md 2-5 "지금 ResearchView의 자동화 설정 그대로").
    /// 2026-11-30 사용자 "지저분해 보임 · 간략하고 가시성 좋게" → 표 꼴로 다시 짬 (글자 최소 13 px, 저절로 작아지는 글 없음):
    ///   제목 (정비 자동화 · 켜짐 · 규칙 N칸 · 자동 수리) / 켜고 끄기 단추 (자동 정비 · 자동 재건축 · ③ 자동 수리) /
    ///   규칙 표 = 한 줄에 [이름] 값 % (둘레) [-][+] — 규칙 1 (모든 모듈) · ② 규칙 2 · 3 (분류 단추, 칸이 닫혀 있으면 두 줄 대신 "닫힘" 한 줄) · 자원 보호선 (+ 아래 작은 줄 = 남길 개수) /
    ///   상태 두 줄 (대상 · 대기 / 자동 수리) / 아래 작은 글 (자동 처리 횟수 · 일괄 정비는 보호선 무시) + [지금 일괄 정비].
    /// 옛 창 (<see cref="ResearchView"/>)과 같은 판정 (보호선 글 <see cref="ReserveText"/> · 대기 까닭 <see cref="WaitText"/>은 옛 창도 부름).
    /// 테크 틀 (안내 · 고정 카드와 같은 꼴), Esc · 빈 곳 클릭 = 닫기 (화면 몫). 공통 코드 (main).
    /// </summary>
    public sealed class AutomationSettingsCard
    {
        /// <summary>
        /// 카드 폭 (안내 카드와 같은 420 — 1920 · UI 130 %에서 왼쪽 이웃 · 줄기 사이, 4:3에서 줄기 오른쪽 아래에 꼭 피할 칸을 안 덮고 들어감, 시험 AutomationSystemTests).
        /// </summary>
        public const float Width = 420f;
        private const float Pad = 14f, TitleH = 24f, ToggleH = 30f, RowH = 30f, RowGap = 2f, SubH = 17f, StatusH = 44f, FooterH = 32f;
        private const float StepW = 36f, StepGap = 6f, NameW = 128f, BatchW = 150f;
        /// <summary>가장 작은 글자 (2026-11-30 화면 확인: 저절로 10 px까지 줄던 글을 없앰).</summary>
        public const float MinFont = 13f;

        private readonly StationSimulation _sim;
        private readonly RectTransform _rect;
        private readonly TMP_Text _title, _rule1Name, _rule1Value, _reserveValue, _reserveSub, _status, _footer, _closed;
        private readonly Button _maintain, _rebuild, _repair, _batch;
        private readonly TMP_Text _maintainLabel, _rebuildLabel, _repairLabel;
        private readonly RectTransform[] _ruleRow = new RectTransform[AutomationSystem.MaxRuleSlots - 1];
        private readonly TMP_Text[] _categoryLabel = new TMP_Text[AutomationSystem.MaxRuleSlots - 1];
        private readonly TMP_Text[] _ruleValue = new TMP_Text[AutomationSystem.MaxRuleSlots - 1];
        private readonly RectTransform[] _ruleStepper = new RectTransform[AutomationSystem.MaxRuleSlots - 1];
        private readonly Dictionary<TMP_Text, string> _shown = new Dictionary<TMP_Text, string>();
        private bool _repairShown = true;

        public RectTransform Rect => _rect;
        public bool Visible => _rect.gameObject.activeSelf;
        public Vector2 Size => _rect.sizeDelta;

        /// <summary>카드 높이 (자리 계산 · 시험) = 327 (다시 짜기 전과 같은 높이 — 화면마다 자리 계산 그대로).</summary>
        public static float Height => Pad + TitleH + 6f + ToggleH + 8f + 3f * (RowH + RowGap) + RowH + SubH + 6f + StatusH + 6f + FooterH + Pad;

        private AutomationSettingsCard(StationSimulation sim, RectTransform rect, TMP_Text title, TMP_Text rule1Name, TMP_Text rule1Value,
            TMP_Text reserveValue, TMP_Text reserveSub, TMP_Text status, TMP_Text footer, TMP_Text closed,
            Button maintain, Button rebuild, Button repair, Button batch)
        {
            _sim = sim;
            _rect = rect;
            _title = title;
            _rule1Name = rule1Name;
            _rule1Value = rule1Value;
            _reserveValue = reserveValue;
            _reserveSub = reserveSub;
            _status = status;
            _footer = footer;
            _closed = closed;
            _maintain = maintain;
            _rebuild = rebuild;
            _repair = repair;
            _batch = batch;
            _maintainLabel = maintain.GetComponentInChildren<TMP_Text>();
            _rebuildLabel = rebuild.GetComponentInChildren<TMP_Text>();
            _repairLabel = repair.GetComponentInChildren<TMP_Text>();
        }

        public static AutomationSettingsCard Create(HoloUi ui, RectTransform parent, StationSimulation sim)
        {
            var rect = HoloUi.Rect("AutomationCard", parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(Width, Height);
            var accent = HudTheme.Accent;
            ui.TechPanel(rect.gameObject, new Color(0.03f, 0.08f, 0.12f, 0.95f), new Color(accent.r, accent.g, accent.b, 0.85f), null, 0.3f); // 고정 카드와 같은 밝은 테두리
            var back = rect.GetComponent<Image>();
            if (back != null)
                back.raycastTarget = true; // 카드 위 클릭이 뒤 (빈 곳 = 닫기)로 새지 않게

            var auto = sim.Automation;
            var rules = sim.AutomationRules;
            float w = Width - 2f * Pad;
            float stepX = Width - Pad - 2f * StepW - StepGap;
            float valueX = Pad + NameW + 10f;
            float valueW = stepX - 8f - valueX;
            float y = -Pad;

            var title = ui.Label(rect, "", 18f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(title.rectTransform, new Vector2(Pad, y), new Vector2(w, TitleH));
            HoloUi.Glow(title, 0.4f);
            title.overflowMode = TextOverflowModes.Ellipsis;
            y -= TitleH + 6f;

            // 켜고 끄기 (자동 정비 · 자동 재건축 · ③ 자동 수리) — 자동 수리 칸은 연구 전엔 숨기고 둘이 폭을 나눔 (Refresh)
            AutomationSettingsCard card = null;
            var maintain = ui.TechButton(rect, "", 14f, () => { auto.AutoMaintain = !auto.AutoMaintain; card?.Refresh(); });
            var rebuild = ui.TechButton(rect, "", 14f, () => { auto.AutoRebuild = !auto.AutoRebuild; card?.Refresh(); });
            var repair = ui.TechButton(rect, "", 14f, () => { rules.AutoRepair.Enabled = !rules.AutoRepair.Enabled; card?.Refresh(); });
            float toggleY = y;
            y -= ToggleH + 8f;

            // 규칙 1 (모든 모듈) — [이름] 값 [-][+]
            var rule1Name = NameCell(ui, rect, new Vector2(Pad, y));
            var rule1Value = ValueCell(ui, rect, new Vector2(valueX, y), valueW);
            Stepper(ui, rect, new Vector2(stepX, y), () => auto.Threshold -= 5f, () => auto.Threshold += 5f, () => card?.Refresh());
            y -= RowH + RowGap;

            // 규칙 2 · 3 (② 정비 규칙 확장 — 분류 단추 · 기준) — 칸이 닫혀 있으면 두 줄 대신 아래 "닫힘" 한 줄
            var rows = new RectTransform[AutomationSystem.MaxRuleSlots - 1];
            var categoryLabels = new TMP_Text[rows.Length];
            var values = new TMP_Text[rows.Length];
            var steppers = new RectTransform[rows.Length];
            float closedY = y;
            for (int k = 0; k < rows.Length; k++)
            {
                int slot = k + 2;
                var row = HoloUi.Rect($"Rule{slot}", rect);
                HoloUi.Place(row, new Vector2(0f, y), new Vector2(Width, RowH));
                var b = ui.TechButton(row, "", 14f, () => { rules.CycleCategory(slot); card?.Refresh(); }); // 누를 때마다 빈 칸 → 생산 → 생활 → 산업 → 방어 → 빈 칸
                HoloUi.Place((RectTransform)b.transform, new Vector2(Pad, 0f), new Vector2(NameW, RowH));
                categoryLabels[k] = b.GetComponentInChildren<TMP_Text>();
                values[k] = ValueCell(ui, row, new Vector2(valueX, 0f), valueW);
                steppers[k] = Stepper(ui, row, new Vector2(stepX, 0f),
                    () => { var r = rules.RuleAt(slot); if (r != null) r.Threshold -= 5f; },
                    () => { var r = rules.RuleAt(slot); if (r != null) r.Threshold += 5f; }, () => card?.Refresh());
                rows[k] = row;
                y -= RowH + RowGap;
            }
            var closed = ui.Label(rect, "", 14f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(closed.rectTransform, new Vector2(Pad, closedY), new Vector2(w, RowH));
            closed.overflowMode = TextOverflowModes.Ellipsis;

            // 자원 보호선 — [이름] 값 [-][+] + 아래 작은 줄 (남길 개수 · 지금)
            var reserveName = NameCell(ui, rect, new Vector2(Pad, y));
            reserveName.SetText("자원 보호선");
            var reserveValue = ValueCell(ui, rect, new Vector2(valueX, y), valueW);
            Stepper(ui, rect, new Vector2(stepX, y), () => auto.ReserveRatio -= 0.1f, () => auto.ReserveRatio += 0.1f, () => card?.Refresh());
            y -= RowH;
            var reserveSub = ui.Label(rect, "", MinFont, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(reserveSub.rectTransform, new Vector2(Pad + 4f, y), new Vector2(w - 4f, SubH));
            reserveSub.overflowMode = TextOverflowModes.Ellipsis;
            y -= SubH + 6f;

            // 상태 두 줄 (대상 · 대기 / 자동 수리)
            var status = ui.Label(rect, "", 14f, TextAlignmentOptions.TopLeft, wrap: true);
            HoloUi.Place(status.rectTransform, new Vector2(Pad, y), new Vector2(w, StatusH));
            status.overflowMode = TextOverflowModes.Ellipsis;
            y -= StatusH + 6f;

            // 아래: 작은 글 (처리 횟수 · 일괄 정비 설명) + [지금 일괄 정비]
            var footer = ui.Label(rect, "", MinFont, TextAlignmentOptions.MidlineLeft, wrap: true);
            HoloUi.Place(footer.rectTransform, new Vector2(Pad, y), new Vector2(w - BatchW - 10f, FooterH));
            footer.overflowMode = TextOverflowModes.Ellipsis;
            var batch = ui.TechButton(rect, "지금 일괄 정비", 14f, () => card?.RunBatch(), clickSound: false);
            HoloUi.Place((RectTransform)batch.transform, new Vector2(Width - Pad - BatchW, y), new Vector2(BatchW, FooterH));

            card = new AutomationSettingsCard(sim, rect, title, rule1Name, rule1Value, reserveValue, reserveSub, status, footer, closed, maintain, rebuild, repair, batch);
            for (int k = 0; k < rows.Length; k++)
            {
                card._ruleRow[k] = rows[k];
                card._categoryLabel[k] = categoryLabels[k];
                card._ruleValue[k] = values[k];
                card._ruleStepper[k] = steppers[k];
            }
            card.PlaceToggles(toggleY, repairShown: false);
            rect.gameObject.SetActive(false);
            return card;
        }

        /// <summary>규칙 이름 칸 (단추와 같은 폭 · 가운데 정렬 — 분류 단추 줄과 세로로 맞음).</summary>
        private static TMP_Text NameCell(HoloUi ui, RectTransform parent, Vector2 topLeft)
        {
            var label = ui.Label(parent, "", 14f, TextAlignmentOptions.Center);
            HoloUi.Place(label.rectTransform, topLeft, new Vector2(NameW, RowH));
            return label;
        }

        /// <summary>값 칸 (굵은 % + 작은 둘레 글).</summary>
        private static TMP_Text ValueCell(HoloUi ui, RectTransform parent, Vector2 topLeft, float width)
        {
            var label = ui.Label(parent, "", 16f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(label.rectTransform, topLeft, new Vector2(width, RowH));
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        /// <summary>[-] [+] 한 쌍 (부모 = 한 칸 — 칸을 통째로 숨길 수 있게).</summary>
        private static RectTransform Stepper(HoloUi ui, RectTransform parent, Vector2 topLeft, Action down, Action up, Action refresh)
        {
            var box = HoloUi.Rect("Stepper", parent);
            HoloUi.Place(box, topLeft, new Vector2(2f * StepW + StepGap, RowH));
            var minus = ui.TechButton(box, "-", 18f, () => { down(); refresh(); });
            HoloUi.Place((RectTransform)minus.transform, Vector2.zero, new Vector2(StepW, RowH));
            var plus = ui.TechButton(box, "+", 18f, () => { up(); refresh(); });
            HoloUi.Place((RectTransform)plus.transform, new Vector2(StepW + StepGap, 0f), new Vector2(StepW, RowH));
            return box;
        }

        /// <summary>켜고 끄기 단추 자리 (자동 수리 칸이 있으면 셋이 폭을 나눔, 없으면 둘).</summary>
        private void PlaceToggles(float y, bool repairShown)
        {
            _repairShown = repairShown;
            int n = repairShown ? 3 : 2;
            float w = (Width - 2f * Pad - (n - 1) * 8f) / n;
            HoloUi.Place((RectTransform)_maintain.transform, new Vector2(Pad, y), new Vector2(w, ToggleH));
            HoloUi.Place((RectTransform)_rebuild.transform, new Vector2(Pad + w + 8f, y), new Vector2(w, ToggleH));
            HoloUi.Place((RectTransform)_repair.transform, new Vector2(Pad + 2f * (w + 8f), y), new Vector2(w, ToggleH));
            if (_repair.gameObject.activeSelf != repairShown)
                _repair.gameObject.SetActive(repairShown);
        }

        public void Show(bool on)
        {
            if (_rect.gameObject.activeSelf != on)
                _rect.gameObject.SetActive(on);
            if (on)
                Refresh();
        }

        public void SetPosition(Vector2 center) => _rect.anchoredPosition = new Vector2(Mathf.Round(center.x), Mathf.Round(center.y));

        private void RunBatch()
        {
            var (maintained, rebuilt) = _sim.Automation.RunBatch();
            AudioService.TryPlay(l => maintained + rebuilt > 0 ? l.BuildSelect : l.UiError);
            Refresh();
        }

        /// <summary>글 · 단추 상태 (0.25초마다 · 누를 때, 글은 바뀔 때만 다시 씀).</summary>
        public void Refresh()
        {
            if (!Visible)
                return;
            var auto = _sim.Automation;
            var rules = _sim.AutomationRules;
            Set(_title, TitleText(_sim));
            bool repairShown = rules.AutoRepair.Available || rules.AutoRepair.Count > 0;
            if (repairShown != _repairShown)
                PlaceToggles(((RectTransform)_maintain.transform).anchoredPosition.y, repairShown);
            SetToggle(_maintainLabel, "자동 정비", auto.AutoMaintain);
            SetToggle(_rebuildLabel, "자동 재건축", auto.AutoRebuild);
            SetToggle(_repairLabel, "자동 수리", rules.AutoRepair.Enabled);

            bool showRules = RulesShown(rules);
            Set(_rule1Name, showRules ? "모든 모듈" : "정비 기준");
            Set(_rule1Value, $"<b>{auto.Threshold:0}%</b>  <size=13><color={HudText.Muted}>밑이면 정비</color></size>");
            for (int k = 0; k < _ruleRow.Length; k++)
            {
                var rule = rules.CategoryRules[k];
                if (_ruleRow[k].gameObject.activeSelf != showRules)
                    _ruleRow[k].gameObject.SetActive(showRules);
                if (!showRules)
                    continue;
                Set(_categoryLabel[k], RuleName(rule));
                _categoryLabel[k].alpha = rule.HasSlot ? 1f : 0.55f; // 닫힌 칸 = 흐리게 (글로도 "닫힘")
                Set(_ruleValue[k], RuleLine(rules, rule));
                if (_ruleStepper[k].gameObject.activeSelf != rule.Enabled)
                    _ruleStepper[k].gameObject.SetActive(rule.Enabled);
            }
            if (_closed.gameObject.activeSelf == showRules)
                _closed.gameObject.SetActive(!showRules);
            if (!showRules)
                Set(_closed, ClosedLine());

            var jobs = auto.Plan();
            Set(_reserveValue, auto.ReserveRatio <= 0f
                ? $"<b>0%</b>  <size=13><color={HudText.Muted}>남기지 않음</color></size>"
                : $"<b>{auto.ReserveRatio * 100f:0}%</b>");
            Set(_reserveSub, ReserveSub(_sim, auto, jobs));
            Set(_status, StatusText(_sim, jobs));
            Set(_footer, FooterText(_sim));
            _batch.interactable = jobs.Count > 0;
        }

        private void SetToggle(TMP_Text label, string name, bool on)
        {
            Set(label, $"{name}  {ResearchActions.OnOff(on)}");
            label.alpha = on ? 1f : 0.7f; // 꺼짐 = 조금 흐리게 (글로도 "꺼짐")
        }

        /// <summary>규칙 2 · 3 줄을 보일지: 칸이 열렸거나 (② 정비 규칙 확장) 열리기 전에 골라 둔 규칙이 있으면. 아니면 "닫힘" 한 줄.</summary>
        public static bool RulesShown(AutomationSystem rules) => rules.RuleSlots > 1 || AnyRuleChosen(rules);

        private static bool AnyRuleChosen(AutomationSystem rules)
        {
            foreach (var r in rules.CategoryRules)
                if (r.Enabled)
                    return true;
            return false;
        }

        private void Set(TMP_Text label, string text)
        {
            if (label == null || (_shown.TryGetValue(label, out var shown) && shown == text))
                return;
            _shown[label] = text;
            label.SetText(text);
        }

        // ---------------- 글 (순수 — 시험 AutomationSystemTests) ----------------

        /// <summary>제목: "정비 자동화 · 켜짐 · 정비 규칙 N칸 (· 자동 수리)".</summary>
        public static string TitleText(StationSimulation sim)
        {
            var rules = sim.AutomationRules;
            string repair = rules.AutoRepair.Running ? " · 자동 수리" : "";
            return $"{HudTheme.Icon("module")} <b>정비 자동화</b>  <size=80%><color={HudTheme.GreenHex}>켜짐</color> <color={HudText.Muted}>· 정비 규칙 {rules.RuleSlots}칸{repair}</color></size>";
        }

        /// <summary>규칙 2 · 3 분류 단추 글: 고름 = "생산 모듈", 빈 칸 = "분류 고르기".</summary>
        public static string RuleName(MaintenanceCategoryRule rule) => rule.Enabled ? $"{rule.Category.DisplayName()} 모듈" : "분류 고르기";

        /// <summary>규칙 2 · 3이 닫힌 동안 두 줄 대신 보이는 한 줄: "규칙 2 · 3 닫힘 · 자동화 센터 + 정비 규칙 확장 (자동화 줄 ②)".</summary>
        public static string ClosedLine()
            => $"<color={HudText.Muted}>규칙 2 · 3 <b>닫힘</b> · 자동화 센터 + 정비 규칙 확장 (자동화 줄 ②)</color>";

        /// <summary>
        /// 규칙 2 · 3 값 칸: 고름 = "<b>70%</b> 센터 둘레 N칸" (닿는 거리가 정해진 판이고 AI 중추가 멈춰 있을 때만 둘레), 빈 칸 = "비어 있음 · 그 분류만 다른 기준",
        /// 고른 채 닫힘 = "<b>70%</b> 닫힘", 비고 닫힘 = "닫힘 · 자동화 센터 + 정비 규칙 확장".
        /// </summary>
        public static string RuleLine(AutomationSystem rules, MaintenanceCategoryRule rule)
        {
            if (!rule.HasSlot)
                return rule.Enabled
                    ? $"<b>{rule.Threshold:0}%</b>  <size=13><color={HudText.Muted}>닫힘 · 자동화 센터 + 정비 규칙 확장</color></size>"
                    : $"<size=13><color={HudText.Muted}>닫힘 · 자동화 센터 + 정비 규칙 확장</color></size>";
            if (!rule.Enabled)
                return $"<size=13><color={HudText.Muted}>비어 있음 · 그 분류만 다른 기준</color></size>";
            string reach = rules.WholeStation ? "" : $"  <size=13><color={HudText.Muted}>센터 둘레 {rules.Reach}칸</color></size>";
            return $"<b>{rule.Threshold:0}%</b>{reach}";
        }

        /// <summary>상태 두 줄: ① 대상 (또는 대기 까닭) ② 자동 수리 (연구 뒤에만).</summary>
        public static string StatusText(StationSimulation sim, IReadOnlyList<MaintenanceAutomation.Job> jobs)
        {
            var auto = sim.Automation;
            var rules = sim.AutomationRules;
            int rebuilds = 0;
            foreach (var job in jobs)
                if (job.Rebuild)
                    rebuilds++;
            var sb = new StringBuilder(192);
            if (auto.WaitingForReserve)
                sb.Append($"<color={HudText.Orange}>{HudTheme.Icon("warning")} 정비 대기 · {WaitShort(auto)}</color>");
            else
                sb.Append(jobs.Count == 0 ? $"<color={HudText.Muted}>기준 미만 모듈 없음</color>"
                    : $"정비 대상 {jobs.Count}개{(rebuilds > 0 ? $" (재건축 {rebuilds})" : "")}  {HudText.Cost(auto.TotalCost(jobs))}");
            var repair = rules.AutoRepair;
            if (repair.Available)
            {
                sb.Append('\n');
                if (!repair.Enabled)
                    sb.Append($"<color={HudText.Muted}>자동 수리 꺼짐 · 파손은 손으로 수리</color>");
                else if (repair.Waiting)
                    sb.Append($"<color={HudText.Orange}>{HudTheme.Icon("warning")} 자동 수리 대기 · {HudText.ResourceName(repair.WaitingResource)} {Mathf.Ceil(repair.WaitingShortfall):0} 더 모이면 수리</color>");
                else
                {
                    string where = rules.AutoRepairGranted || rules.WholeStation ? "정거장 전체" : $"정비 공창 둘레 {rules.Reach}칸";
                    sb.Append($"자동 수리 · {where} <color={HudText.Muted}>· {(rules.AutoRepairKeepsReserve ? "보호선 지킴" : "보호선 무시")}</color>");
                }
            }
            return sb.ToString();
        }

        /// <summary>아래 작은 글: "자동 처리 정비 0 · 재건축 0 (· 수리 0)" + "일괄 정비는 보호선 무시 · 파손은 수리가 먼저".</summary>
        public static string FooterText(StationSimulation sim)
        {
            var auto = sim.Automation;
            var repair = sim.AutomationRules.AutoRepair;
            string repairCount = repair.Count > 0 || repair.Available ? $" · 수리 {repair.Count}" : "";
            return $"<color={HudText.Muted}>자동 처리 정비 {auto.AutoMaintainCount} · 재건축 {auto.AutoRebuildCount}{repairCount}\n일괄 정비는 보호선 무시 · 파손은 수리가 먼저</color>";
        }

        /// <summary>보호선 아래 작은 줄 (카드): "금속 2540 이상 남김 · 지금 6048" (지금이 모자라면 주황) — 금속과 지금 정비 비용에 드는 자원.</summary>
        public static string ReserveSub(StationSimulation sim, MaintenanceAutomation auto, IReadOnlyList<MaintenanceAutomation.Job> jobs)
        {
            if (auto.ReserveRatio <= 0f)
                return $"<color={HudText.Muted}>남기지 않고 바로 정비</color>";
            var sb = new StringBuilder(96);
            var res = sim.Resources;
            foreach (var t in ReserveTypes(auto, jobs))
            {
                float line = auto.ReserveLine(t), stock = res.GetStock(t);
                string color = stock < line ? HudText.Orange : HudText.Muted;
                if (sb.Length > 0)
                    sb.Append(" · ");
                sb.Append($"<color={color}>{HudText.ResourceName(t)} {line:0} 이상 남김 (지금 {stock:0})</color>");
            }
            return sb.ToString();
        }

        private static List<ResourceType> ReserveTypes(MaintenanceAutomation auto, IReadOnlyList<MaintenanceAutomation.Job> jobs)
        {
            var types = new List<ResourceType> { ResourceType.Metal };
            foreach (var a in auto.TotalCost(jobs))
                if (ResourceSimulation.IsStock(a.Type) && !types.Contains(a.Type))
                    types.Add(a.Type);
            return types;
        }

        /// <summary>
        /// 자원 보호선을 개수로 (사용자 피드백 2026-10-15: "%"만으로는 정비가 왜 안 되는지 알기 어려움) — 옛 창 (<see cref="ResearchView"/>) 한 줄.
        /// 예: "자원 보호선 40% · 금속 80개 이상은 남김 (지금 45)" — 금속과 지금 정비 비용에 드는 자원.
        /// </summary>
        public static string ReserveText(StationSimulation sim, MaintenanceAutomation auto, IReadOnlyList<MaintenanceAutomation.Job> jobs)
        {
            var sb = new StringBuilder($"자원 보호선 <b>{auto.ReserveRatio * 100f:0}%</b>");
            if (auto.ReserveRatio <= 0f)
                return sb.Append($"  <color={HudText.Muted}>· 남기지 않고 바로 정비</color>").ToString();
            var types = ReserveTypes(auto, jobs);
            var res = sim.Resources;
            for (int i = 0; i < types.Count; i++)
            {
                var t = types[i];
                float line = auto.ReserveLine(t), stock = res.GetStock(t);
                string color = stock < line ? HudText.Orange : HudText.Muted;
                sb.Append(i == 0 ? "  · " : " · ").Append($"<color={color}>{HudText.ResourceName(t)} {line:0}개 이상 남김 (지금 {stock:0})</color>");
            }
            return sb.ToString();
        }

        /// <summary>카드 대기 한 줄 (짧게): "금속 35 더 모이면 정비" — 남길 개수는 바로 위 보호선 줄에 있음.</summary>
        public static string WaitShort(MaintenanceAutomation auto)
        {
            var t = auto.WaitingResource;
            string name = HudText.ResourceName(t);
            if (!ResourceSimulation.IsStock(t))
                return $"{name}{SpaceStation.Interior.ResidentRequestRules.Particle(name, "이", "가")} 모자람";
            return $"{name} {Mathf.Ceil(auto.WaitingShortfall):0} 더 모이면 정비";
        }

        /// <summary>대기 사유: "금속을 80개 남겨 두느라 멈춤 · 35 더 모이면 정비 (보호선을 낮추면 바로)" — 옛 창 · 상태 줄 알림과 같은 글.</summary>
        public static string WaitText(MaintenanceAutomation auto)
        {
            var t = auto.WaitingResource;
            string name = HudText.ResourceName(t);
            if (!ResourceSimulation.IsStock(t))
                return $"{name}{SpaceStation.Interior.ResidentRequestRules.Particle(name, "이", "가")} 모자라 멈춤";
            return $"{name}{SpaceStation.Interior.ResidentRequestRules.Particle(name, "을", "를")} {auto.ReserveLine(t):0}개 남겨 두느라 멈춤 · {Mathf.Ceil(auto.WaitingShortfall):0} 더 모이면 정비 (보호선을 낮추면 바로)";
        }
    }
}
