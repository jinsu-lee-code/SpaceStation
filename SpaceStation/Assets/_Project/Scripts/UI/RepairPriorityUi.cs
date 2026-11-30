using System.Text;
using SpaceStation.Audio;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;

namespace SpaceStation.UI
{
    /// <summary>HUD 파손 목록 한 줄의 단추.</summary>
    public enum DamageRowAction
    {
        /// <summary>없음 (수리 중 · 이미 맨 앞).</summary>
        None,
        /// <summary>[우선] = 대기열 맨 앞으로 (선택 창 R과 같은 명령).</summary>
        Prioritize,
        /// <summary>[수리] = 비용을 내고 수리 (빈 슬롯이 없으면 대기열 — 선택 창 R과 같은 명령).</summary>
        Repair,
    }

    /// <summary>
    /// 연구 화면 ⑩-3 수리 자동 우선순위 글 · 단추 판정 (설계 2-6, 2026-11-30) — 순수 (시험 RepairPriorityTests).
    /// - 무료 몫 = HUD 파손 목록 (<see cref="DamageListView"/>): 칩 글 · 줄 글 (모듈 · 파괴까지 · 수리 중 / 대기 순번 / 수리 안 함) · 줄 단추 ([우선] · [수리]).
    /// - 연구 몫 = 수리 순서 연계 카드 (끝난 뒤): 규칙 셋 중 고른 것 (괄호 + 굵게 — 색만으로 X) · 설명 + [순서 바꾸기] (카드 셋째 단추 자리), HUD 목록 머리 [바꾸기].
    /// 글꼴에 없는 U+00A0 · U+2014를 쓰지 않음 (가운뎃점 " · ").
    /// </summary>
    public static class RepairPriorityUi
    {
        /// <summary>규칙 바꾸기 단추 글 (연계 카드 셋째 단추 자리).</summary>
        public const string CycleText = "순서 바꾸기";
        /// <summary>HUD 목록 머리 단추 글.</summary>
        public const string HeaderButtonText = "바꾸기";

        /// <summary>그 연계 연구가 수리 순서 규칙을 주는지 (효과에 <see cref="ResearchStat.RepairPriorityRules"/> &gt; 0).</summary>
        public static bool IsGiver(LinkedResearchData linked)
        {
            if (linked == null || linked.Level == null || linked.Level.Modifiers == null)
                return false;
            foreach (var m in linked.Level.Modifiers)
                if (m.Stat == ResearchStat.RepairPriorityRules && m.Value > 0.5f)
                    return true;
            return false;
        }

        /// <summary>연계 카드에서 규칙을 고를 수 있는지 (수리 순서를 마쳐 효과가 켜짐).</summary>
        public static bool CanCycle(StationSimulation sim, ResearchLinkedNode node)
            => sim != null && node != null && node.State == LinkedNodeState.Active && IsGiver(node.Linked) && sim.AutomationRules.RepairRulesOn;

        /// <summary>다음 규칙으로 바꿈 (연계 카드 [순서 바꾸기] · HUD 목록 머리 [바꾸기]).</summary>
        public static void Cycle(StationSimulation sim)
        {
            if (sim == null || !sim.AutomationRules.RepairRulesOn)
            {
                AudioService.TryPlay(l => l.UiError);
                return;
            }
            sim.AutomationRules.CycleRepairOrder();
        }

        /// <summary>
        /// 연계 카드 (끝남) 세 줄: "수리 순서 <b>[확산 임박]</b> · 코어 가까움 · 거주 먼저" + "파괴까지 남은 시간이 짧은 것부터 · 수리 대기열 다음 차례 · 자동 수리가 따름" +
        /// "우선 수리 [R] · 파손 목록 [우선]은 늘 맨 앞" (키 = 키 칸 <see cref="ControlHints.Cap"/>).
        /// 고른 것 = 괄호 + 굵게 + 밝은 글, 나머지 = 흐림 (색만으로 구분하지 않음).
        /// </summary>
        public static string CardLines(StationSimulation sim)
        {
            var order = sim != null ? sim.AutomationRules.RepairOrder : RepairOrder.Urgent;
            var sb = new StringBuilder(256);
            sb.Append($"\n<size=84%><color={HudText.Muted}>수리 순서</color> ");
            for (int i = 0; i < RepairPriority.OrderCount; i++)
            {
                var o = (RepairOrder)i;
                if (i > 0)
                    sb.Append($"<color={HudText.Muted}> · </color>");
                sb.Append(o == order ? $"<b>[{RepairPriority.Name(o)}]</b>" : $"<color={HudText.Muted}>{RepairPriority.Name(o)}</color>");
            }
            sb.Append("</size>");
            sb.Append($"\n<size=82%><color={HudText.Muted}>{RepairPriority.Describe(order)} · 수리 대기열 다음 차례 · 자동 수리가 따름</color></size>");
            sb.Append($"\n<size=82%><color={HudText.Muted}>우선 수리</color> {ControlHints.Cap(KeyBindings.Label(GameAction.Repair))} <color={HudText.Muted}>· 파손 목록 [우선]은 늘 맨 앞</color></size>"); // 카드 속 키 = 키 칸 (ControlHints.Cap)
            return sb.ToString();
        }

        /// <summary>HUD 목록 머리 (연구 뒤에만): "수리 순서 <b>확산 임박</b> · 파괴까지 남은 시간이 짧은 것부터".</summary>
        public static string HeaderText(StationSimulation sim)
        {
            var order = sim.AutomationRules.RepairOrder;
            return $"<color={HudText.Muted}>수리 순서</color> <b>{RepairPriority.Name(order)}</b> <size=86%><color={HudText.Muted}>· {RepairPriority.Describe(order)}</color></size>";
        }

        // ---------------- HUD 파손 목록 ----------------

        /// <summary>
        /// 칩 글: "{수리} <b>파손 3곳</b> · 수리 중 1 · 대기 1 (· {경고} <b>급함 1</b>)  펼치기 / 접기". 급함 = 파괴까지 남은 초 ≤ 깜빡임 초 (수리 중 제외).
        /// </summary>
        public static string ChipText(StationSimulation sim, bool expanded)
        {
            var damage = sim.Damage;
            int repairing = 0, queued = 0, urgent = 0;
            float blink = RepairPriority.BlinkSeconds(sim);
            foreach (var info in damage.DamagedModules)
            {
                if (info.IsRepairing)
                    repairing++;
                else if (info.IsQueued)
                    queued++;
                if (RepairPriority.IsUrgent(info, blink))
                    urgent++;
            }
            var sb = new StringBuilder(160);
            sb.Append(HudTheme.Icon("repair")).Append(" <b>파손 ").Append(damage.DamagedCount).Append("곳</b>");
            sb.Append($"<color={HudText.Muted}> · 수리 중 {repairing} · 대기 {queued}</color>");
            if (urgent > 0)
                sb.Append($" · {HudTheme.Icon("warning")}<b>급함 {urgent}</b>");
            sb.Append($"  <size=86%><color={HudText.Muted}>{(expanded ? "접기" : "펼치기")}</color></size>");
            return sb.ToString();
        }

        /// <summary>급한 파손 수 (칩 테두리 깜빡임).</summary>
        public static int UrgentCount(StationSimulation sim)
        {
            int n = 0;
            float blink = RepairPriority.BlinkSeconds(sim);
            foreach (var info in sim.Damage.DamagedModules)
                if (RepairPriority.IsUrgent(info, blink))
                    n++;
            return n;
        }

        /// <summary>줄 이름 칸 (모듈 이름, 굵게).</summary>
        public static string RowName(DamageInfo info)
            => info?.Module?.Data != null ? $"<b>{info.Module.Data.DisplayName}</b>" : "<b>?</b>";

        /// <summary>줄 시간 칸: "1:20 뒤 파괴" · 급함 = 경고 아이콘 + 굵게 · 장갑 = "파괴 안 됨" · 수리 중 = 흐린 "멈춤".</summary>
        public static string RowTime(DamageInfo info, float blinkSeconds)
        {
            if (info == null)
                return "";
            if (info.IsRepairing)
                return $"<color={HudText.Muted}>파괴 멈춤</color>";
            if (info.NeverDestroyed)
                return $"<color={HudText.Muted}>파괴 안 됨</color>";
            string clock = TimeText.Clock(info.TimeUntilDestroyed);
            return RepairPriority.IsUrgent(info, blinkSeconds)
                ? $"{HudTheme.Icon("warning")}<b>{clock} 뒤 파괴</b>"
                : $"{clock} 뒤 파괴";
        }

        /// <summary>줄 상태 칸: "수리 중 0:12" · "대기 2번째" (· "우선" = 고정, 규칙이 돌 때만) · "수리 안 함" (흐림).</summary>
        public static string RowState(StationSimulation sim, DamageInfo info)
        {
            if (info == null)
                return "";
            if (info.IsRepairing)
                return $"<color={HudTheme.AccentHex}>수리 중 {TimeText.Clock(info.RepairRemaining)}</color>";
            if (info.IsQueued)
            {
                int position = sim.Damage.GetQueuePosition(info.Module);
                string pin = info.Pinned && sim.Damage.QueueKey != null ? " · 우선" : "";
                return $"대기 {position}번째{pin}";
            }
            return $"<color={HudText.Muted}>수리 안 함</color>";
        }

        /// <summary>
        /// 줄 단추: 수리 중 = 없음, 대기 = [우선] (2번째 이후 · 규칙이 돌면 맨 앞이어도 고정 전이면), 손 안 댄 파손 = [수리].
        /// </summary>
        public static DamageRowAction ActionOf(StationSimulation sim, DamageInfo info)
        {
            if (sim == null || info == null || info.IsRepairing || !sim.Damage.IsDamaged(info.Module))
                return DamageRowAction.None;
            if (info.IsQueued)
            {
                int position = sim.Damage.GetQueuePosition(info.Module);
                return position > 1 || (sim.Damage.QueueKey != null && !info.Pinned) ? DamageRowAction.Prioritize : DamageRowAction.None;
            }
            return DamageRowAction.Repair;
        }

        /// <summary>[수리]를 누를 수 있는지 (무료 수리권 또는 비용).</summary>
        public static bool CanPay(StationSimulation sim, DamageInfo info)
            => sim.Supply.FreeRepairs > 0 || sim.Resources.CanAfford(sim.Damage.GetRepairCost(info.Module));

        /// <summary>줄 단추 글.</summary>
        public static string ActionText(DamageRowAction action)
            => action == DamageRowAction.Prioritize ? "우선" : action == DamageRowAction.Repair ? "수리" : "";

        /// <summary>
        /// 줄 단추를 누름: [우선] = 우선 수리 (<see cref="StationSimulation.TryPrioritizeRepair"/>), [수리] = 수리 명령 (<see cref="StationSimulation.TryRepair"/> — 손 수리와 같은 비용 · 무료 수리권 · 대기열).
        /// 결과는 목록 줄이 바로 보여 줌 (대기 순번 · 수리 중), 못 하면 오류음 + 알림 한 줄. 반환 = 무언가 바뀜.
        /// </summary>
        public static bool Run(StationSimulation sim, DamageInfo info)
        {
            var action = ActionOf(sim, info);
            if (action == DamageRowAction.None || !TutorialGate.IsAllowed(TutorialAction.Repair))
                return false;
            var module = info.Module;
            if (action == DamageRowAction.Prioritize)
            {
                bool ok = sim.TryPrioritizeRepair(module);
                if (!ok)
                    AudioService.TryPlay(l => l.UiError);
                return ok;
            }
            var result = sim.TryRepair(module);
            if (result == RepairResult.Started || result == RepairResult.Queued)
                return true;
            AudioService.TryPlay(l => l.UiError);
            if (result == RepairResult.InsufficientResources)
                sim.Report($"{(module.Data != null ? module.Data.DisplayName : "모듈")} 수리 비용이 부족합니다 ({HudText.Cost(sim.Damage.GetRepairCost(module))})", false);
            return false;
        }
    }
}
