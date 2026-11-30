using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ⑩-6 원격 현장 수리 글 · 판정 (docs/DESIGN_research_screen.md 2-6, 2026-11-30) — 순수 (시험 RemoteFieldRepairTests).
    /// - 모듈 정보 창 (<see cref="SelectionActionsPanel"/>) 수리 줄 바로 아래 단추 한 줄: 현장 교범을 익혔고 고른 모듈이 파손일 때만 (아니면 줄 없음 = 지금 창 그대로).
    ///   첫 줄 "원격 현장 수리" + 둘째 줄 = "{현장 수리 비용 · 무료 수리권 · 수리비 이미 냄} · 바로 복구" / "다시 쓰기까지 1:12" (흐린 단추) / "{비용} 부족" (흐린 단추).
    /// - 현장 교범 연계 카드 (익힌 뒤) 두 줄: 지금 쓸 수 있는지 / 다시 쓰기까지 + 쓰는 곳.
    /// 둘째 줄 글자 = 단추 글 16 px × 84 % = 13.4 px (최소 13 px). 글꼴에 없는 U+00A0 · U+2014를 쓰지 않음. 키 표시 없음 (단추만).
    /// </summary>
    public static class RemoteRepairUi
    {
        /// <summary>단추 · 카드 이름.</summary>
        public const string Title = "원격 현장 수리";

        /// <summary>그 연계 연구가 원격 현장 수리를 주는지 (효과에 <see cref="ResearchStat.RemoteFieldRepair"/> &gt; 0 — 현장 교범).</summary>
        public static bool IsGiver(LinkedResearchData linked)
        {
            if (linked == null || linked.Level == null || linked.Level.Modifiers == null)
                return false;
            foreach (var m in linked.Level.Modifiers)
                if (m.Stat == ResearchStat.RemoteFieldRepair && m.Value > 0.5f)
                    return true;
            return false;
        }

        /// <summary>모듈 정보 창에 단추 줄을 보이는지: 현장 교범을 익힘 + 파손 모듈 (기다리는 중 · 비용 부족이면 흐린 단추로 보임).</summary>
        public static bool Shown(StationSimulation sim, ModuleInstance module)
            => sim != null && sim.RemoteRepair != null && sim.RemoteRepair.Unlocked && module != null && sim.Damage.IsDamaged(module);

        /// <summary>단추를 누를 수 있는지 (지금 할 수 있음).</summary>
        public static bool CanUse(StationSimulation sim, ModuleInstance module)
            => sim != null && sim.RemoteRepair != null && sim.RemoteRepair.Check(module) == RemoteRepairStatus.Ready;

        /// <summary>현장 수리 값: 무료 수리권 · 수리비 이미 냄 (대기 · 수리 중) · 현장 수리 비용 (1인칭 마무리 안내와 같은 판정).</summary>
        public static string Price(StationSimulation sim, ModuleInstance module)
        {
            if (sim.FieldRepairUsesFreeRepair(module))
                return "무료 수리권";
            var cost = sim.GetFieldRepairCost(module);
            return cost.Count > 0 ? HudText.Cost(cost) : "수리비 이미 냄";
        }

        /// <summary>단추 글 두 줄 (둘째 줄 = 값 · 바로 복구 / 다시 쓰기까지 / 비용 부족).</summary>
        public static string ButtonText(StationSimulation sim, ModuleInstance module)
        {
            var status = sim != null && sim.RemoteRepair != null ? sim.RemoteRepair.Check(module) : RemoteRepairStatus.Locked;
            string sub;
            switch (status)
            {
                case RemoteRepairStatus.CoolingDown:
                    sub = $"다시 쓰기까지 {TimeText.Clock(sim.RemoteRepair.CooldownLeft)}";
                    break;
                case RemoteRepairStatus.InsufficientResources:
                    sub = $"{HudText.Cost(sim.GetFieldRepairCost(module))} <b>부족</b>";
                    break;
                case RemoteRepairStatus.Ready:
                    sub = $"{Price(sim, module)} · 바로 복구";
                    break;
                default:
                    sub = status == RemoteRepairStatus.NotDamaged ? "파손 모듈만" : "연구 '현장 교범' 뒤";
                    break;
            }
            return $"{Title}\n<size=84%>{sub}</size>";
        }

        /// <summary>했을 때 알림 (모듈 이름은 고치기 전에 받아 둠): "○○ 원격 현장 수리 완료 · 다시 쓰기까지 1:30".</summary>
        public static string DoneText(string moduleName, float cooldown)
            => cooldown > 0f
                ? $"{moduleName} {Title} 완료 · 다시 쓰기까지 {TimeText.Clock(cooldown)}"
                : $"{moduleName} {Title} 완료";

        /// <summary>못 했을 때 알림 (오류음은 정보 창 실패 알림이 냄).</summary>
        public static string FailText(StationSimulation sim, ModuleInstance module, RemoteRepairStatus status)
        {
            switch (status)
            {
                case RemoteRepairStatus.CoolingDown:
                    return $"{Title}: 다시 쓰기까지 {TimeText.Clock(sim.RemoteRepair.CooldownLeft)}";
                case RemoteRepairStatus.InsufficientResources:
                    return $"{Title} 비용이 부족합니다 ({HudText.Cost(sim.GetFieldRepairCost(module))})";
                case RemoteRepairStatus.NotDamaged:
                    return "파손된 모듈이 아닙니다";
                default:
                    return $"{Title}는 연구 '현장 교범'을 마친 뒤 쓸 수 있습니다";
            }
        }

        // ---------------- 연구 카드 (현장 교범, 익힌 뒤) ----------------

        /// <summary>연계 카드에 원격 현장 수리 줄을 붙이는지 (현장 교범을 마쳐 효과가 켜짐).</summary>
        public static bool CardShown(StationSimulation sim, ResearchLinkedNode node)
            => sim != null && sim.RemoteRepair != null && node != null && node.State == LinkedNodeState.Active && IsGiver(node.Linked);

        /// <summary>
        /// 카드 두 줄: "원격 현장 수리 <b>지금 쓸 수 있음</b>" / "원격 현장 수리 · 다시 쓰기까지 <b>1:12</b>" (글 + 굵게 — 색만으로 구분하지 않음) +
        /// "파손 모듈을 고르면 정보 창 수리 단추 아래 · 현장 수리와 같은 비용".
        /// </summary>
        public static string CardLines(StationSimulation sim)
        {
            float left = sim != null && sim.RemoteRepair != null ? sim.RemoteRepair.CooldownLeft : 0f;
            string state = left > 0f
                ? $"<color={HudText.Muted}>· 다시 쓰기까지</color> <b>{TimeText.Clock(left)}</b>"
                : "<b>지금 쓸 수 있음</b>";
            return $"\n<size=84%>{Title} {state}</size>"
                   + $"\n<size=82%><color={HudText.Muted}>파손 모듈을 고르면 정보 창 수리 단추 아래 · 현장 수리와 같은 비용</color></size>";
        }
    }
}
