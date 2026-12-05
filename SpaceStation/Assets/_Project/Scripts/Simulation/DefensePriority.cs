using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>방어 목표 규칙 (요격 교범 — 연구 화면 ⑩-7). 세이브에 정수로 들어가므로 끝에만 덧붙임 · 카드 순서 = 이 순서.</summary>
    public enum DefenseRule
    {
        /// <summary>큰 것 먼저: 반격이 가장 큰 적 (기함 &gt; 호위함 &gt; 정찰선)을 가장 빨리 꺾는 길로 — 기함 세부 전투 = 방패 발생기 다음 함교.</summary>
        Largest,
        /// <summary>거주 쪽 먼저: 실드 · 방어망이 빗겨낸 운석은 거주 모듈로 튕기지 않게, 장갑 격벽은 거주 모듈로 오던 운석부터 끌어옴 (반격은 기본 그대로).</summary>
        Habitat,
        /// <summary>기함 파츠 먼저: 반격이 기함 무장부터 차례로 (<see cref="DefensePriority.PartOrder"/> 다음 함교).</summary>
        FlagshipParts,
    }

    /// <summary>포탑 반격이 지금 노리는 대상 (습격 함선 번호 · 기함 파츠) — <see cref="DefensePriority.CounterTargetFor"/>.</summary>
    public struct CounterTarget
    {
        /// <summary><see cref="RaidFleetSystem.Ships"/> 번호 (-1 = 노릴 것 없음).</summary>
        public int Ship;
        /// <summary>기본 기함 세부 전투: 살아 있는 파츠 중 무작위 (맞을 확률 = 설정) · 나머지 함교.</summary>
        public bool RandomPart;
        /// <summary>파츠 하나를 겨눔 (<see cref="Part"/> = 함교면 선체 — 방패 발생기가 살아 있으면 피해 줄어듦).</summary>
        public bool HasPart;
        public RaidPartKind Part;

        public bool Valid => Ship >= 0;
        public static CounterTarget None => new CounterTarget { Ship = -1 };
    }

    /// <summary>
    /// 연구 화면 ⑩-7 방어 목표 우선순위 (2026-11-30, docs/DESIGN_research_screen.md 2-6 "방어 목표 우선순위 | 대륙: 포탑 · 방어망이 지금 노리는 대상 표시 |
    /// 요격 교범: 규칙 (큰 것 · 거주 쪽 · 기함 파츠 순서)") — 순수 판정 (시험 DefensePriorityTests).
    /// 지금 (기본 순서 = 끈 상태, 바꾸지 않음):
    /// - 운석 요격 (<see cref="DefenseSystem.GetInterceptChance"/>): 포탑은 고르지 않음 — 운석마다 그 운석이 노린 모듈을 범위에 둔 모든 포탑 확률의 합 (상한)으로 한 번 굴림.
    ///   그래서 규칙이 바꿀 "차례"가 없음 → 운석 쪽은 지금 노리는 대상을 보이기만 (규칙 "거주 쪽 먼저"는 튕김 · 장갑 격벽 끌어오기 차례만 바꿈).
    /// - 습격 반격 (<see cref="RaidFleetSystem"/>): 포격을 격추할 때마다 반격 하나 — 정찰 · 함대 = 살아 있는 첫 함선 (목록 순서, 한 척을 꺾을 때까지),
    ///   기함 단계 = 기함 (세부 전투면 설정 확률로 살아 있는 파츠 무작위 · 나머지 함교).
    /// - 실드 튕김 (<see cref="StationMeteors"/>): 실드 범위 밖 바깥 모듈 노출 무게대로 무작위 · 장갑 격벽 끌어오기 (<see cref="DefenseSystem.RedirectToDecoys"/>): 운석 목록 순서.
    /// - 포수석 (1인칭 <c>InteriorGunnerSeat</c>): 사람이 겨눔 (규칙과 상관없음).
    /// 무료 몫 = 판 데이터 등급 (<see cref="ResearchExpansionConfig.DefenseTargetGrade"/>, 기본 -1 = 없음)부터 지금 노리는 대상 글 (포탑 정보 창 · 습격 창) — 보이기만.
    /// 연구 몫 = 요격 교범 (<see cref="ResearchEffects.DefensePriorityRules"/>) → 고른 규칙 (<see cref="DefensePrioritySystem.Rule"/>, 기본 큰 것 먼저)이 위 차례를 바꿈.
    /// </summary>
    public static class DefensePriority
    {
        public const int RuleCount = 3;

        /// <summary>기함 파츠 먼저: 겨누는 차례 (다 꺾이면 함교).</summary>
        public static readonly RaidPartKind[] PartOrder =
        {
            RaidPartKind.MainGunA, RaidPartKind.MainGunB, RaidPartKind.ShieldGen, RaidPartKind.Hangar, RaidPartKind.Engine,
        };

        private static readonly Predicate<ModuleInstance> HomeMatch = IsHome;

        public static string Name(DefenseRule rule)
        {
            switch (rule)
            {
                case DefenseRule.Habitat: return "거주 쪽 먼저";
                case DefenseRule.FlagshipParts: return "기함 파츠 먼저";
                default: return "큰 것 먼저";
            }
        }

        /// <summary>규칙 설명 한 줄 (연구 카드).</summary>
        public static string Describe(DefenseRule rule)
        {
            switch (rule)
            {
                case DefenseRule.Habitat: return "빗겨낸 운석이 거주 모듈로 튕기지 않고 장갑 격벽이 거주 모듈로 오던 운석부터 끌어옴 · 반격은 지금처럼";
                case DefenseRule.FlagshipParts: return "습격 반격이 기함 무장부터 (주포 둘 → 방패 발생기 → 격납고 → 엔진 → 함교)";
                default: return "습격 반격이 가장 큰 적부터 · 기함은 방패 발생기 → 함교 (가장 빨리 꺾는 길)";
            }
        }

        public static DefenseRule Next(DefenseRule rule) => (DefenseRule)(((int)rule + 1 + RuleCount) % RuleCount);

        /// <summary>거주 모듈 (수용 칸이 있는 모듈, 코어 포함 — ⑩-3 수리 순서 "거주 먼저"와 같은 판정).</summary>
        public static bool IsHome(ModuleInstance module) => RepairPriority.IsHome(module);

        /// <summary>무료 몫이 열렸는지: 판 데이터 등급에 한 번 닿음 (-1 · 설정 없음 = 없음).</summary>
        public static bool FreeUnlocked(StationSimulation sim)
        {
            var config = sim?.ResearchExpansion?.Config;
            if (config == null)
                return false;
            if (sim.Effects.BoardOpened(ConvenienceFeature.DefenseTargets)) // D-21 판 (서사판 장)이 엶
                return true;
            if (config.DefenseTargetGrade < 0 || sim.Progression == null)
                return false;
            return sim.Progression.HighestGradeIndex >= config.DefenseTargetGrade;
        }

        /// <summary>요격 교범을 익혔는지 (규칙이 돎).</summary>
        public static bool RulesOn(StationSimulation sim) => sim?.Effects != null && sim.Effects.DefensePriorityRules;

        /// <summary>지금 노리는 대상 글을 보일지 (무료 등급 또는 요격 교범).</summary>
        public static bool Shown(StationSimulation sim) => FreeUnlocked(sim) || RulesOn(sim);

        /// <summary>돌고 있는 규칙 (요격 교범 전 = null = 기본 순서 그대로).</summary>
        public static DefenseRule? ActiveRule(StationSimulation sim)
        {
            if (!RulesOn(sim))
                return null;
            return sim.DefensePriority != null ? sim.DefensePriority.Rule : DefenseRule.Largest;
        }

        /// <summary>"거주 쪽 먼저"가 돌고 있음 (튕김 · 장갑 격벽 끌어오기 차례).</summary>
        public static bool HomesFirst(StationSimulation sim) => ActiveRule(sim) == DefenseRule.Habitat;

        /// <summary>
        /// 반격할 포탑이 있는지 (사용자 결정 2026-11-30): 포탑 계통 (<see cref="ModuleData.IsTurret"/>) 중 가동률 &gt; 0인 것이 하나라도 있음.
        /// 없으면 습격 포격을 격추할 수 없어 반격도 없음 → 노림 글 = "반격할 포탑 없음" · 3D 조준 테 숨김. 읽기만 (모듈 전체를 훑음 — 화면은 몇 번에 한 번만 부름).
        /// </summary>
        public static bool CanCounter(StationSimulation sim)
        {
            if (sim == null || sim.Grid == null || sim.Defense == null)
                return false;
            foreach (var m in sim.Grid.Modules)
                if (m.Data != null && m.Data.IsTurret && sim.Defense.GetStrength(m) > 0f)
                    return true;
            return false;
        }

        /// <summary>포탑 계통 모듈 수 (가동률과 상관없이 — "반격할 포탑 없음" 까닭 글).</summary>
        public static int TurretCount(StationSimulation sim)
        {
            if (sim == null || sim.Grid == null)
                return 0;
            int n = 0;
            foreach (var m in sim.Grid.Modules)
                if (m.Data != null && m.Data.IsTurret)
                    n++;
            return n;
        }

        // ---------------- 습격 반격 ----------------

        /// <summary>
        /// 포탑 반격이 노리는 대상. rule = null (요격 교범 전) · 거주 쪽 먼저 = 지금 그대로 (정찰 · 함대 = 살아 있는 첫 함선, 기함 = 세부 전투면 파츠 무작위 · 나머지 함교).
        /// 큰 것 먼저 = 가장 큰 급 (같은 급이면 목록 순서 — 한 척을 꺾을 때까지), 기함 세부 전투 = 방패 발생기가 살아 있으면 방패 발생기 · 아니면 함교.
        /// 기함 파츠 먼저 = 정찰 · 함대는 지금 그대로, 기함 세부 전투 = <see cref="PartOrder"/>에서 살아 있는 첫 파츠 · 다 꺾이면 함교.
        /// 세부 전투가 아니면 (파츠 없음) 기함 = 선체.
        /// </summary>
        public static CounterTarget CounterTargetFor(RaidStage stage, IReadOnlyList<RaidShip> ships, bool detailed, DefenseRule? rule)
        {
            if (stage == RaidStage.None || ships == null)
                return CounterTarget.None;
            if (stage == RaidStage.Flagship)
            {
                int f = -1;
                for (int i = 0; i < ships.Count && f < 0; i++)
                    if (ships[i] != null && ships[i].Class == RaidShipClass.Flagship)
                        f = i;
                if (f < 0 || !ships[f].Alive)
                    return CounterTarget.None;
                var flag = ships[f];
                if (!detailed || flag.Parts == null || flag.Parts.Count == 0)
                    return new CounterTarget { Ship = f };
                switch (rule)
                {
                    case DefenseRule.Largest:
                    {
                        var shield = flag.Part(RaidPartKind.ShieldGen);
                        return PartTarget(f, shield != null && shield.Alive ? RaidPartKind.ShieldGen : RaidPartKind.Bridge);
                    }
                    case DefenseRule.FlagshipParts:
                        foreach (var kind in PartOrder)
                        {
                            var p = flag.Part(kind);
                            if (p != null && p.Alive)
                                return PartTarget(f, kind);
                        }
                        return PartTarget(f, RaidPartKind.Bridge);
                    default:
                        foreach (var p in flag.Parts)
                            if (p.Alive)
                                return new CounterTarget { Ship = f, RandomPart = true };
                        return PartTarget(f, RaidPartKind.Bridge);
                }
            }
            int best = -1;
            for (int i = 0; i < ships.Count; i++)
            {
                var s = ships[i];
                if (s == null || !s.Alive || s.Class == RaidShipClass.Flagship)
                    continue;
                if (best < 0 || (rule == DefenseRule.Largest && s.Class > ships[best].Class))
                    best = i;
            }
            return best >= 0 ? new CounterTarget { Ship = best } : CounterTarget.None;
        }

        private static CounterTarget PartTarget(int ship, RaidPartKind kind) => new CounterTarget { Ship = ship, HasPart = true, Part = kind };

        // ---------------- 거주 쪽 먼저 (운석) ----------------

        /// <summary>튕길 곳에서 거주 모듈을 뺌 — 거주가 아닌 후보가 하나라도 있을 때만 (없으면 그대로 = 튕길 곳이 사라지지 않음).</summary>
        public static void PreferAwayFromHomes(List<ModuleInstance> candidates)
        {
            if (candidates == null)
                return;
            foreach (var c in candidates)
            {
                if (!IsHome(c))
                {
                    candidates.RemoveAll(HomeMatch);
                    return;
                }
            }
        }

        /// <summary>장갑 격벽 끌어오기 차례: 거주 모듈로 오던 운석 먼저 (각 무리 안은 목록 순서). order에 운석 번호를 채워 돌려줌.</summary>
        public static List<int> HomeFirstOrder(IReadOnlyList<ModuleInstance> targets, List<int> order)
        {
            order.Clear();
            for (int i = 0; i < targets.Count; i++)
                if (IsHome(targets[i]))
                    order.Add(i);
            for (int i = 0; i < targets.Count; i++)
                if (!IsHome(targets[i]))
                    order.Add(i);
            return order;
        }
    }
}
