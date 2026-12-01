using System.Text;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ⑪-1 전문가 조합 글 (docs/DESIGN_research_screen.md 2-3, 2026-12-01 · 사용자 결정 = 일터 둘레) — 순수 (시험 LinkedRemainderTests).
    /// - 연계 카드 (켜진 뒤) 세 줄: "전문가 일터 <b>n곳</b> · 일터와 맞닿은 모듈도 직업 효과 50% 더" + 직업마다 "원예가 식량 생산 +7.5% (3곳)" (몫을 받는 모듈 수 — 0곳도 글로) + 규칙 한 줄.
    /// - 모듈 정보 창 한 줄 (그 모듈이 몫을 받을 때만): 일터 = "전문가 일터 (원예가): 식량 생산 +7.5%", 일터와 맞닿음 = "전문가 일터 옆: 노후 속도 -4.5% · 수리 시간 -6%".
    /// 글자 = 82 ~ 85 % (카드 16 px × 82 % = 13.1 px, 최소 13 px). 글꼴에 없는 U+00A0 · U+2014 · U+2212를 쓰지 않음 (빼기 = '-'). 키 표시 없음.
    /// </summary>
    public static class SpecialistGuildUi
    {
        /// <summary>카드 · 정보 창 이름.</summary>
        public const string Title = "전문가 조합";

        /// <summary>그 연계 연구가 전문가 조합인지 (효과에 <see cref="ResearchStat.SpecialistAdjacentShare"/> &gt; 0).</summary>
        public static bool IsGiver(LinkedResearchData linked)
        {
            if (linked == null || linked.Level == null || linked.Level.Modifiers == null)
                return false;
            foreach (var m in linked.Level.Modifiers)
                if (m.Stat == ResearchStat.SpecialistAdjacentShare && m.Value > 0f)
                    return true;
            return false;
        }

        /// <summary>연계 카드에 전문가 조합 줄을 붙이는지 (마쳐서 효과가 켜짐).</summary>
        public static bool CardShown(StationSimulation sim, ResearchLinkedNode node)
            => sim != null && sim.Residents != null && node != null && node.State == LinkedNodeState.Active && IsGiver(node.Linked);

        /// <summary>
        /// 카드 세 줄: "전문가 일터 <b>3곳</b> · 일터와 맞닿은 모듈도 직업 효과 50% 더" (굵게 — 색만으로 X) +
        /// "원예가 식량 생산 +7.5% (3곳) · 정비공 노후 속도 -4.5% (5곳) · 기술자 수리 시간 -6% (0곳)" (값 = 지금 정거장 전체 직업 효과 × 비율) + 규칙 (어느 모듈이 일터가 되는지).
        /// </summary>
        public static string CardLines(StationSimulation sim)
        {
            var guild = sim != null ? sim.Specialists : null;
            if (guild == null)
                return string.Empty;
            var sb = new StringBuilder(320);
            sb.Append($"\n<size=84%>전문가 일터 <b>{guild.Workplaces}곳</b> <color={HudText.Muted}>· 일터와 맞닿은 모듈도 직업 효과 {guild.Share * 100f:0.#}% 더</color></size>");
            sb.Append("\n<size=82%>");
            for (int i = 0; i < SpecialistGuild.Jobs.Length; i++)
            {
                var job = SpecialistGuild.Jobs[i];
                if (i > 0)
                    sb.Append(" · ");
                sb.Append(JobName(sim, job)).Append(' ').Append(EffectText(job, guild.Share * guild.AbilityOf(job)))
                  .Append($" <color={HudText.Muted}>({guild.CountModules(job)}곳)</color>");
            }
            sb.Append("</size>");
            sb.Append($"\n<size=82%><color={HudText.Muted}>직함 (선임 · 수석)이 있는 직업 주민마다 집에서 가장 가까운 가동 중 일터: 원예가 = 식량 모듈 · 정비공 = 정비 베이 계통 · 기술자 = 손상 통제실 계통 (직업마다 한 번)</color></size>");
            return sb.ToString();
        }

        /// <summary>
        /// 모듈 정보 창 한 줄 (그 모듈이 몫을 하나라도 받을 때만, 아니면 ""): 일터 = "전문가 일터 (원예가): 식량 생산 +7.5%",
        /// 일터와 맞닿기만 함 = "전문가 일터 옆: 노후 속도 -4.5% · 수리 시간 -6%" (그 모듈이 받는 몫 모두 — 다른 직업 일터 옆 몫도 함께).
        /// </summary>
        public static string InfoLine(StationSimulation sim, ModuleInstance module)
        {
            var guild = sim != null ? sim.Specialists : null;
            if (guild == null || module == null || !guild.Active)
                return string.Empty;
            StringBuilder effects = null;
            foreach (var job in SpecialistGuild.Jobs)
            {
                float scale = Scale(guild, job, module);
                if (scale == 1f)
                    continue;
                if (effects == null)
                    effects = new StringBuilder(64);
                else
                    effects.Append(" · ");
                effects.Append(EffectText(job, job == ResidentTrait.Gardener ? scale - 1f : 1f - scale));
            }
            if (effects == null)
                return string.Empty;
            var sb = new StringBuilder(128).Append(HudTheme.Icon("population"));
            if (guild.IsWorkplace(module))
            {
                sb.Append(" 전문가 일터 (");
                bool first = true;
                foreach (var job in SpecialistGuild.Jobs)
                {
                    if (!guild.IsWorkplace(module, job))
                        continue;
                    if (!first)
                        sb.Append(" · ");
                    sb.Append(JobName(sim, job));
                    first = false;
                }
                sb.Append("): ");
            }
            else
                sb.Append(" 전문가 일터 옆: ");
            return sb.Append(effects).ToString();
        }

        private static float Scale(SpecialistGuild guild, ResidentTrait job, ModuleInstance module)
        {
            switch (job)
            {
                case ResidentTrait.Gardener: return guild.FoodScale(module);
                case ResidentTrait.Mechanic: return guild.DecayScale(module);
                case ResidentTrait.Technician: return guild.RepairScale(module);
                default: return 1f;
            }
        }

        /// <summary>직업 효과 글 (more = 더 받는 몫, 0.075 = 7.5 %): 원예가 = "식량 생산 +7.5%", 정비공 = "노후 속도 -4.5%", 기술자 = "수리 시간 -6%".</summary>
        public static string EffectText(ResidentTrait job, float more)
        {
            float p = more * 100f;
            switch (job)
            {
                case ResidentTrait.Gardener: return $"식량 생산 +{p:0.#}%";
                case ResidentTrait.Mechanic: return $"노후 속도 -{p:0.#}%";
                case ResidentTrait.Technician: return $"수리 시간 -{p:0.#}%";
                default: return "";
            }
        }

        /// <summary>직업 이름 (명단 설정의 특성 이름 — 없으면 기본 이름).</summary>
        public static string JobName(StationSimulation sim, ResidentTrait job)
        {
            var def = sim != null && sim.Residents != null && sim.Residents.Config != null ? sim.Residents.Config.Get(job) : null;
            if (def != null && !string.IsNullOrEmpty(def.DisplayName))
                return def.DisplayName;
            switch (job)
            {
                case ResidentTrait.Technician: return "기술자";
                case ResidentTrait.Gardener: return "원예가";
                case ResidentTrait.Mechanic: return "정비공";
                default: return job.ToString();
            }
        }
    }
}
