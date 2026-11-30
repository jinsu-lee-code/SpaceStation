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
    /// 연구 화면 ⑨ 자동화 줄 ① 칸 고정 카드 = 정비 자동화 설정 (docs/DESIGN_research_screen.md 2-5 "지금 ResearchView의 자동화 설정 그대로"):
    /// 자동 정비 · 자동 재건축 (· ③ 자동 수리) 켜고 끄기 / 규칙 1 (모든 모듈) 기준 % / ② 규칙 2 · 3 (모듈 분류 · 기준 %, 칸이 열리기 전엔 흐린 안내) /
    /// 자원 보호선 (개수까지) / 대상 · 대기 까닭 · 자동 처리 횟수 / [지금 일괄 정비].
    /// 옛 창 (<see cref="ResearchView"/>)과 같은 판정 · 글 (보호선 글 <see cref="ReserveText"/> · 대기 까닭 <see cref="WaitText"/>은 여기 하나 — 옛 창도 이것을 부름).
    /// 테크 틀 (안내 · 고정 카드와 같은 꼴), Esc · 빈 곳 클릭 = 닫기 (화면 몫). 공통 코드 (main).
    /// </summary>
    public sealed class AutomationSettingsCard
    {
        /// <summary>
        /// 카드 폭 (안내 카드와 같은 420 — 1920 · UI 130 %에서 왼쪽 이웃 · 줄기 사이, 4:3에서 줄기 오른쪽 아래에 꼭 피할 칸을 안 덮고 들어감, 시험 AutomationSystemTests).
        /// </summary>
        public const float Width = 420f;
        private const float Pad = 14f, TitleH = 24f, RowH = 30f, RowGap = 3f, ToggleH = 34f, StepW = 38f, StepGap = 6f, CategoryW = 112f;
        private const float StatusH = 60f, BatchH = 34f, BatchW = 170f;

        private readonly StationSimulation _sim;
        private readonly RectTransform _rect;
        private readonly TMP_Text _title, _rule1, _reserve, _status;
        private readonly Button _maintain, _rebuild, _repair, _batch;
        private readonly TMP_Text _maintainLabel, _rebuildLabel, _repairLabel;
        private readonly Button[] _category = new Button[AutomationSystem.MaxRuleSlots - 1];
        private readonly TMP_Text[] _categoryLabel = new TMP_Text[AutomationSystem.MaxRuleSlots - 1];
        private readonly TMP_Text[] _ruleLabel = new TMP_Text[AutomationSystem.MaxRuleSlots - 1];
        private readonly RectTransform[] _ruleStepper = new RectTransform[AutomationSystem.MaxRuleSlots - 1];
        private readonly Dictionary<TMP_Text, string> _shown = new Dictionary<TMP_Text, string>();
        private bool _repairShown = true;

        public RectTransform Rect => _rect;
        public bool Visible => _rect.gameObject.activeSelf;
        public Vector2 Size => _rect.sizeDelta;

        /// <summary>카드 높이 (자리 계산 · 시험) = 327.</summary>
        public static float Height => Pad + TitleH + 4f + ToggleH + 6f + 3f * (RowH + RowGap) + (RowH + 4f) + StatusH + 4f + BatchH + Pad;

        private AutomationSettingsCard(StationSimulation sim, RectTransform rect, TMP_Text title, TMP_Text rule1, TMP_Text reserve, TMP_Text status,
            Button maintain, Button rebuild, Button repair, Button batch)
        {
            _sim = sim;
            _rect = rect;
            _title = title;
            _rule1 = rule1;
            _reserve = reserve;
            _status = status;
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
            float y = -Pad;
            var title = ui.Label(rect, "", 17f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(title.rectTransform, new Vector2(Pad, y), new Vector2(w, TitleH));
            HoloUi.Glow(title, 0.4f);
            title.enableAutoSizing = true;
            title.fontSizeMin = 12f;
            title.fontSizeMax = 17f;
            y -= TitleH + 4f;

            // 켜고 끄기 (자동 정비 · 자동 재건축 · ③ 자동 수리) — 자동 수리 칸은 연구 전엔 숨기고 둘이 폭을 나눔 (Refresh)
            AutomationSettingsCard card = null;
            var maintain = ui.TechButton(rect, "", 13f, () => { auto.AutoMaintain = !auto.AutoMaintain; card?.Refresh(); });
            var rebuild = ui.TechButton(rect, "", 13f, () => { auto.AutoRebuild = !auto.AutoRebuild; card?.Refresh(); });
            var repair = ui.TechButton(rect, "", 13f, () => { rules.AutoRepair.Enabled = !rules.AutoRepair.Enabled; card?.Refresh(); });
            float toggleY = y;
            y -= ToggleH + 6f;

            // 규칙 1 (모든 모듈)
            var rule1 = ui.Label(rect, "", 14f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(rule1.rectTransform, new Vector2(Pad, y), new Vector2(w - 2f * StepW - StepGap - 8f, RowH));
            Stepper(ui, rect, new Vector2(Width - Pad - 2f * StepW - StepGap, y), () => auto.Threshold -= 5f, () => auto.Threshold += 5f, () => card?.Refresh());
            y -= RowH + RowGap;

            // 규칙 2 · 3 (② 정비 규칙 확장 — 모듈 분류 · 기준)
            var categories = new Button[AutomationSystem.MaxRuleSlots - 1];
            var categoryLabels = new TMP_Text[categories.Length];
            var ruleLabels = new TMP_Text[categories.Length];
            var steppers = new RectTransform[categories.Length];
            for (int k = 0; k < categories.Length; k++)
            {
                int slot = k + 2;
                var b = ui.TechButton(rect, "", 13f, () => { rules.CycleCategory(slot); card?.Refresh(); }); // 누를 때마다 빈 칸 → 생산 → 생활 → 산업 → 방어 → 빈 칸
                HoloUi.Place((RectTransform)b.transform, new Vector2(Pad, y), new Vector2(CategoryW, RowH));
                categories[k] = b;
                categoryLabels[k] = b.GetComponentInChildren<TMP_Text>();
                var label = ui.Label(rect, "", 14f, TextAlignmentOptions.MidlineLeft);
                HoloUi.Place(label.rectTransform, new Vector2(Pad + CategoryW + 8f, y), new Vector2(w - CategoryW - 2f * StepW - StepGap - 16f, RowH));
                label.enableAutoSizing = true;
                label.fontSizeMin = 10f;
                label.fontSizeMax = 14f;
                ruleLabels[k] = label;
                steppers[k] = Stepper(ui, rect, new Vector2(Width - Pad - 2f * StepW - StepGap, y),
                    () => { var r = rules.RuleAt(slot); if (r != null) r.Threshold -= 5f; },
                    () => { var r = rules.RuleAt(slot); if (r != null) r.Threshold += 5f; }, () => card?.Refresh());
                y -= RowH + RowGap;
            }

            // 자원 보호선
            var reserve = ui.Label(rect, "", 14f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(reserve.rectTransform, new Vector2(Pad, y), new Vector2(w - 2f * StepW - StepGap - 8f, RowH));
            reserve.enableAutoSizing = true; // 자원별 개수가 붙어 길어질 수 있음
            reserve.fontSizeMin = 10f;
            reserve.fontSizeMax = 14f;
            Stepper(ui, rect, new Vector2(Width - Pad - 2f * StepW - StepGap, y), () => auto.ReserveRatio -= 0.1f, () => auto.ReserveRatio += 0.1f, () => card?.Refresh());
            y -= RowH + 4f;

            var status = ui.Label(rect, "", 13f, TextAlignmentOptions.TopLeft, wrap: true);
            HoloUi.Place(status.rectTransform, new Vector2(Pad, y), new Vector2(w, StatusH));
            status.enableAutoSizing = true;
            status.fontSizeMin = 10f;
            status.fontSizeMax = 13f;
            y -= StatusH + 4f;

            var batch = ui.TechButton(rect, "지금 일괄 정비", 14f, () => card?.RunBatch(), clickSound: false);
            HoloUi.Place((RectTransform)batch.transform, new Vector2(Width - Pad - BatchW, y), new Vector2(BatchW, BatchH));

            card = new AutomationSettingsCard(sim, rect, title, rule1, reserve, status, maintain, rebuild, repair, batch);
            for (int k = 0; k < categories.Length; k++)
            {
                card._category[k] = categories[k];
                card._categoryLabel[k] = categoryLabels[k];
                card._ruleLabel[k] = ruleLabels[k];
                card._ruleStepper[k] = steppers[k];
            }
            card.PlaceToggles(toggleY, repairShown: false);
            rect.gameObject.SetActive(false);
            return card;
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
            int slots = rules.RuleSlots;
            Set(_title, TitleText(_sim));
            bool repairShown = rules.AutoRepair.Available || rules.AutoRepair.Count > 0;
            if (repairShown != _repairShown)
                PlaceToggles(((RectTransform)_maintain.transform).anchoredPosition.y, repairShown);
            Set(_maintainLabel, $"자동 정비  {ResearchActions.OnOff(auto.AutoMaintain)}");
            Set(_rebuildLabel, $"자동 재건축  {ResearchActions.OnOff(auto.AutoRebuild)}");
            Set(_repairLabel, $"자동 수리  {ResearchActions.OnOff(rules.AutoRepair.Enabled)}");
            Set(_rule1, slots > 1 || AnyRuleChosen(rules)
                ? $"규칙 1 · 모든 모듈  기준 <b>{auto.Threshold:0}%</b>"
                : $"정비 기준 최대치 <b>{auto.Threshold:0}%</b>"); // 옛 창 글 그대로 (규칙 칸이 하나일 때)
            for (int k = 0; k < _category.Length; k++)
            {
                var rule = rules.CategoryRules[k];
                bool open = rule.HasSlot;
                // 칸이 열리기 전에도 미리 골라 둘 수 있음 (열리면 바로 돎)
                Set(_categoryLabel[k], rule.Enabled ? $"{rule.Category.DisplayName()} 모듈" : "분류 고르기");
                Set(_ruleLabel[k], RuleLine(rules, rule));
                bool stepper = rule.Enabled;
                if (_ruleStepper[k].gameObject.activeSelf != stepper)
                    _ruleStepper[k].gameObject.SetActive(stepper);
                _categoryLabel[k].alpha = open ? 1f : 0.55f; // 닫힌 칸 = 흐리게 (글로도 "닫힘")
            }
            var jobs = auto.Plan();
            Set(_reserve, ReserveText(_sim, auto, jobs));
            Set(_status, StatusText(_sim, jobs));
            _batch.interactable = jobs.Count > 0;
        }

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

        /// <summary>
        /// 규칙 2 · 3 한 줄: 칸이 닫힘 = "닫힘 · 자동화 센터 + 정비 규칙 확장 (자동화 줄 2번 칸)", 빈 칸 = "고르면 그 분류만 다른 기준",
        /// 고름 = "기준 70%" (+ 닿는 거리가 정해진 판이면 "센터 둘레 N칸" — AI 중추가 가동 중이면 정거장 전체라 뺌).
        /// </summary>
        public static string RuleLine(AutomationSystem rules, MaintenanceCategoryRule rule)
        {
            string head = $"규칙 {rule.Slot}";
            if (!rule.HasSlot)
                return rule.Enabled
                    ? $"<color={HudText.Muted}>{head} · 기준 {rule.Threshold:0}% · 닫힘 (자동화 센터 + 정비 규칙 확장)</color>"
                    : $"<color={HudText.Muted}>{head} · 닫힘 · 자동화 센터 + 정비 규칙 확장 (자동화 줄 2번 칸)</color>";
            if (!rule.Enabled)
                return $"<color={HudText.Muted}>{head} · 비어 있음 · 고른 분류만 다른 기준</color>";
            string reach = rules.WholeStation ? "" : $" <size=85%><color={HudText.Muted}>· 센터 둘레 {rules.Reach}칸</color></size>";
            return $"{head} · 기준 <b>{rule.Threshold:0}%</b>{reach}";
        }

        /// <summary>대상 · 대기 까닭 · 자동 수리 · 자동 처리 횟수 (옛 창 글 + ③ 자동 수리 한 줄).</summary>
        public static string StatusText(StationSimulation sim, IReadOnlyList<MaintenanceAutomation.Job> jobs)
        {
            var auto = sim.Automation;
            var rules = sim.AutomationRules;
            int rebuilds = 0;
            foreach (var job in jobs)
                if (job.Rebuild)
                    rebuilds++;
            var sb = new StringBuilder(256);
            sb.Append(jobs.Count == 0 ? $"<color={HudText.Muted}>기준 미만 모듈 없음</color>"
                : $"대상 {jobs.Count}개{(rebuilds > 0 ? $" (재건축 {rebuilds})" : "")}  {HudText.Cost(auto.TotalCost(jobs))}");
            if (auto.WaitingForReserve)
                sb.Append($"\n<color={HudText.Orange}>대기 중: {WaitText(auto)}</color>");
            var repair = rules.AutoRepair;
            if (repair.Available)
            {
                if (!repair.Enabled)
                    sb.Append($"\n<color={HudText.Muted}>자동 수리 꺼짐 · 파손은 손으로 수리</color>");
                else if (repair.Waiting)
                    sb.Append($"\n<color={HudText.Orange}>자동 수리 대기: {AutomationSystem.WaitLine(auto, repair.WaitingResource, repair.WaitingShortfall, "수리")}</color>");
                else
                    sb.Append(rules.AutoRepairGranted || rules.WholeStation
                        ? $"\n자동 수리: 파손이 나면 수리 대기열에 저절로 ({(rules.AutoRepairKeepsReserve ? "보호선 지킴" : "보호선 무시")})"
                        : $"\n자동 수리: 정비 공창 둘레 {rules.Reach}칸의 파손을 수리 대기열에 저절로 (보호선 지킴 · AI 중추가 있으면 정거장 전체)");
            }
            sb.Append($"\n<color={HudText.Muted}>자동 처리: 정비 {auto.AutoMaintainCount}회 · 재건축 {auto.AutoRebuildCount}회");
            if (repair.Count > 0 || repair.Available)
                sb.Append($" · 수리 등록 {repair.Count}건");
            sb.Append(" · 파손 모듈은 수리가 우선 · 일괄 정비는 남겨 둘 양을 무시</color>");
            return sb.ToString();
        }

        /// <summary>
        /// 자원 보호선을 개수로 (사용자 피드백 2026-10-15: "%"만으로는 정비가 왜 안 되는지 알기 어려움).
        /// 예: "자원 보호선 40% · 금속 80개 이상은 남김 (지금 45)" — 금속과 지금 정비 비용에 드는 자원. 옛 창 (<see cref="ResearchView"/>)도 이것을 부름.
        /// </summary>
        public static string ReserveText(StationSimulation sim, MaintenanceAutomation auto, IReadOnlyList<MaintenanceAutomation.Job> jobs)
        {
            var sb = new StringBuilder($"자원 보호선 <b>{auto.ReserveRatio * 100f:0}%</b>");
            if (auto.ReserveRatio <= 0f)
                return sb.Append($"  <color={HudText.Muted}>· 남기지 않고 바로 정비</color>").ToString();
            var types = new List<ResourceType> { ResourceType.Metal };
            foreach (var a in auto.TotalCost(jobs))
                if (ResourceSimulation.IsStock(a.Type) && !types.Contains(a.Type))
                    types.Add(a.Type);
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
