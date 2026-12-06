using System.Collections.Generic;
using System.Text;
using SpaceStation.Audio;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ⑩-7 방어 목표 우선순위 글 · 판정 (docs/DESIGN_research_screen.md 2-6, 2026-11-30) — 순수 (시험 DefensePriorityTests).
    /// - 무료 몫 (판 데이터 등급부터, <see cref="DefensePriority.Shown"/>): 포탑 · 방어망 정보 창 (<see cref="SelectionActionsPanel"/>) 방어 줄 아래 "노림" 한 줄
    ///   (습격 중 = 반격 대상 · 유성우 / 포격 = 오는 쪽 + 범위 안 앞면 수 · 운석 예상 대상 = 범위 안 이름 · 경보 · 대기)과 습격 창 (<see cref="RaidFleetPanel"/>) "포탑 반격 노림" 한 줄.
    ///   대상은 이름 · 체력 · 손상 단계 글자로 (색만으로 구분하지 않음).
    /// - 연구 몫 = 요격 교범 연계 카드 (끝난 뒤): 규칙 셋 중 고른 것 (괄호 + 굵게) · 설명 + [규칙 바꾸기] (카드 셋째 단추 자리), 노림 줄 끝에 "· 규칙 ○○".
    /// 글자 = 정보 창 85 % · 습격 창 16 px · 카드 82 ~ 84 % (최소 13 px). 글꼴에 없는 U+00A0 · U+2014를 쓰지 않음. 키 표시 없음 (단추만).
    /// </summary>
    public static class DefensePriorityUi
    {
        /// <summary>규칙 바꾸기 단추 글 (연계 카드 셋째 단추 자리).</summary>
        public const string CycleText = "규칙 바꾸기";
        /// <summary>노림 줄 아이콘 (포탑 격추 확률과 같은 그림).</summary>
        public const string IconName = "adj_crosshair";

        private static readonly List<string> Names = new List<string>();

        /// <summary>그 연계 연구가 방어 목표 규칙을 주는지 (효과에 <see cref="ResearchStat.DefensePriorityRules"/> &gt; 0 — 요격 교범).</summary>
        public static bool IsGiver(LinkedResearchData linked)
        {
            if (linked == null || linked.Level == null || linked.Level.Modifiers == null)
                return false;
            foreach (var m in linked.Level.Modifiers)
                if (m.Stat == ResearchStat.DefensePriorityRules && m.Value > 0.5f)
                    return true;
            return false;
        }

        /// <summary>연계 카드에서 규칙을 고를 수 있는지 (요격 교범을 마쳐 효과가 켜짐).</summary>
        public static bool CanCycle(StationSimulation sim, ResearchLinkedNode node)
            => sim != null && node != null && node.State == LinkedNodeState.Active && IsGiver(node.Linked)
               && sim.DefensePriority != null && sim.DefensePriority.CanChoose;

        /// <summary>다음 규칙으로 (연계 카드 [규칙 바꾸기]). 못 하면 오류음.</summary>
        public static void Cycle(StationSimulation sim)
        {
            if (sim == null || sim.DefensePriority == null || !sim.DefensePriority.Cycle())
                AudioService.TryPlay(l => l.UiError);
        }

        /// <summary>
        /// 연계 카드 (끝남) 세 줄: "방어 목표 <b>[큰 것 먼저]</b> · 거주 쪽 먼저 · 기함 파츠 먼저" + 규칙 설명 + 보는 곳.
        /// 고른 것 = 괄호 + 굵게, 나머지 = 흐림 (색만으로 구분하지 않음).
        /// </summary>
        public static string CardLines(StationSimulation sim)
        {
            var rule = sim != null && sim.DefensePriority != null ? sim.DefensePriority.Rule : DefensePrioritySystem.DefaultRule;
            var sb = new StringBuilder(320);
            sb.Append($"\n<size=84%><color={HudText.Muted}>방어 목표</color> ");
            for (int i = 0; i < DefensePriority.RuleCount; i++)
            {
                var r = (DefenseRule)i;
                if (i > 0)
                    sb.Append($"<color={HudText.Muted}> · </color>");
                sb.Append(r == rule ? $"<b>[{DefensePriority.Name(r)}]</b>" : $"<color={HudText.Muted}>{DefensePriority.Name(r)}</color>");
            }
            sb.Append("</size>");
            sb.Append($"\n<size=82%><color={HudText.Muted}>{DefensePriority.Describe(rule)}</color></size>");
            sb.Append($"\n<size=82%><color={HudText.Muted}>지금 노리는 대상 = 포탑 정보 창 · 습격 창의 노림 줄</color></size>");
            return sb.ToString();
        }

        // ---------------- 무료 몫: 지금 노리는 대상 ----------------

        /// <summary>
        /// 포탑 · 방어망 정보 창 한 줄 (방어 줄 아래): "{조준} 노림 반격 <b>호위함</b> (연기 · 2/4) · 규칙 큰 것 먼저".
        /// 포탑 계통이 아니거나 무료 등급 전 · 요격 교범 전이면 "" (= 지금 창 그대로).
        /// </summary>
        public static string TurretLine(StationSimulation sim, ModuleInstance turret)
        {
            if (sim == null || turret == null || turret.Data == null || !turret.Data.IsTurret || !DefensePriority.Shown(sim))
                return "";
            return $"\n<size=85%>{HudTheme.Icon(IconName)} <color={HudText.Muted}>노림</color> {Threat(sim, turret)}{RuleSuffix(sim)}</size>";
        }

        /// <summary>
        /// 습격 창 한 줄 (습격 중 · 무료 등급부터): "{조준} 포탑 반격 노림 <b>기함 방패 발생기</b> (12/12) · 규칙 큰 것 먼저". 보이지 않으면 null.
        /// 가동 중인 포탑이 없으면 (사용자 결정 2026-11-30) "{조준} <b>반격할 포탑 없음</b> (포탑 3곳 모두 가동률 0)".
        /// </summary>
        public static string RaidLine(StationSimulation sim)
        {
            var raid = sim != null ? sim.RaidFleet : null;
            if (raid == null || !raid.Active || !DefensePriority.Shown(sim))
                return null;
            if (!DefensePriority.CanCounter(sim))
                return $"{HudTheme.Icon(IconName)} <b>{NoCounterText}</b> <color={HudText.Muted}>({NoCounterWhy(sim)})</color>{RuleSuffix(sim)}";
            return $"{HudTheme.Icon(IconName)} <color={HudText.Muted}>포탑 반격 노림</color> {CounterText(raid, raid.CounterTargetNow)}{RuleSuffix(sim)}";
        }

        /// <summary>반격할 포탑이 없을 때 노림 글 (습격 창 · 포탑 정보 창).</summary>
        public const string NoCounterText = "반격할 포탑 없음";

        /// <summary>까닭: "포탑 없음" · "포탑 1곳 가동률 0" · "포탑 3곳 모두 가동률 0".</summary>
        private static string NoCounterWhy(StationSimulation sim)
        {
            int n = DefensePriority.TurretCount(sim);
            return n == 0 ? "포탑 없음" : n == 1 ? "포탑 1곳 가동률 0" : $"포탑 {n}곳 모두 가동률 0";
        }

        /// <summary>노림 줄 끝 "· 규칙 ○○" (요격 교범 뒤에만).</summary>
        private static string RuleSuffix(StationSimulation sim)
        {
            var rule = DefensePriority.ActiveRule(sim);
            return rule.HasValue ? $" <color={HudText.Muted}>· 규칙</color> {DefensePriority.Name(rule.Value)}" : "";
        }

        /// <summary>
        /// 그 포탑이 지금 노리는 것: 가동률 0 = 멈춤 · 습격 중 = 반격 대상 · 유성우 / 포격 = 오는 쪽 + 범위 안 앞면 수 · 운석 예상 대상 (방어 연구 미리 보기) = 범위 안 이름 ·
        /// 운석 경보 = 범위 안 모듈 · 그 밖 = 대기.
        /// </summary>
        public static string Threat(StationSimulation sim, ModuleInstance turret)
        {
            var raid = sim.RaidFleet;
            if (sim.Defense.GetStrength(turret) <= 0f)
            {
                // 습격 중인데 가동 중인 포탑이 하나도 없음 = 반격 없음 (사용자 결정 2026-11-30 — 습격 창 줄과 같은 말)
                if (raid != null && raid.Active && !DefensePriority.CanCounter(sim))
                    return $"멈춤 (가동률 0) · <b>{NoCounterText}</b>";
                return "멈춤 (가동률 0 · 격추 · 반격 없음)";
            }
            if (raid != null && raid.Active)
                return "반격 " + CounterText(raid, raid.CounterTargetNow);
            int radius = sim.Defense.Effects.TurretRadius(turret.Data);
            var shower = sim.MeteorShower;
            if (shower != null && shower.Active)
            {
                int n = 0;
                foreach (var m in shower.FacingModules)
                    if (DefenseSystem.InRange(turret.Cells, m.Cells, radius))
                        n++;
                string where = MeteorShowerSystem.DirectionName(shower.Direction);
                return n > 0 ? $"<b>{shower.Label}</b> {where} · 범위 안 앞면 {n}곳" : $"{shower.Label} {where} · 범위 안 앞면 없음";
            }
            if (sim.PlannedMeteorHits > 0)
            {
                Names.Clear();
                int k = 0;
                foreach (var m in sim.PlannedMeteorTargets)
                {
                    if (m == null || !DefenseSystem.InRange(turret.Cells, m.Cells, radius))
                        continue;
                    k++;
                    if (Names.Count < 2)
                        Names.Add(m.Data != null ? m.Data.DisplayName : "모듈");
                }
                if (k == 0)
                    return $"운석 {sim.PlannedMeteorHits}발 예상 · 범위 안 대상 없음";
                string names = string.Join(" · ", Names) + (k > Names.Count ? $" 외 {k - Names.Count}" : "");
                return $"<b>운석</b> 예상 대상 {names}";
            }
            if (sim.Events != null && sim.Events.Upcoming is MeteorEventData)
                return $"<b>운석</b> 경보 {TimeText.Clock(sim.Events.TimeUntilNext)} · 범위 안 모두";
            return $"<color={HudText.Muted}>대기 (위협 없음)</color>";
        }

        /// <summary>반격 대상 글: "<b>호위함</b> (연기 · 2/4)" · "<b>기함 좌현 주포</b> (8/10)" · "<b>기함 함교</b> (30/40)" · "<b>기함</b> (파츠 무작위 · 나머지 함교)".</summary>
        public static string CounterText(RaidFleetSystem raid, CounterTarget target)
        {
            if (raid == null || !target.Valid || target.Ship >= raid.Ships.Count)
                return $"<color={HudText.Muted}>없음</color>";
            var ship = raid.Ships[target.Ship];
            if (ship.Class != RaidShipClass.Flagship)
                return $"<b>{ClassName(ship.Class)}</b> ({StageWord(ship)} · {Hp(ship.Hp)}/{Hp(ship.MaxHp)})";
            if (target.RandomPart)
                return "<b>기함</b> (파츠 무작위 · 나머지 함교)";
            var part = target.HasPart && target.Part != RaidPartKind.Bridge ? ship.Part(target.Part) : null;
            if (part != null)
                return $"<b>기함 {RaidFleetSystem.PartName(target.Part)}</b> ({Hp(part.Hp)}/{Hp(part.MaxHp)})";
            return $"<b>기함 함교</b> ({Hp(ship.Hp)}/{Hp(ship.MaxHp)}{(raid.ShieldUp ? " · 방패 발생기가 피해를 줄임" : "")})";
        }

        public static string ClassName(RaidShipClass c) => c == RaidShipClass.Scout ? "정찰선" : c == RaidShipClass.Escort ? "호위함" : "기함";

        /// <summary>손상 단계 글자 (습격 창과 같은 말 — 색약).</summary>
        public static string StageWord(RaidShip s) => !s.Alive ? "꺾임" : s.DamageStage == 0 ? "멀쩡" : s.DamageStage == 1 ? "연기" : "불";

        private static string Hp(float v) => (v < 0f ? 0f : v).ToString("0");
    }
}
