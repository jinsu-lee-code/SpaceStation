using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 연구 화면 ⑩-3 수리 순서 규칙 (설계 2-6 "수리 순서: 규칙 (확산 임박 · 코어 가까움 · 거주 먼저)"). 정수가 세이브 (<see cref="AutomationSystem"/> 상태)에 들어가므로 끝에만 덧붙임.
    /// </summary>
    public enum RepairOrder
    {
        /// <summary>확산 임박 — 파괴까지 남은 시간이 짧은 것부터 (⑨ 자동 수리의 지금 순서 = 기본).</summary>
        Urgent = 0,
        /// <summary>코어 가까움 — 코어에서 칸 거리 (가장 가까운 칸끼리, 가로 + 세로 + 높이)가 짧은 것부터, 같으면 급한 것.</summary>
        NearCore = 1,
        /// <summary>거주 먼저 — 주민이 사는 모듈 (수용 &gt; 0)부터, 그 안에서 급한 것.</summary>
        HomesFirst = 2,
    }

    /// <summary>수리 순서 비교 열쇠 (작을수록 먼저): 묶음 → 첫째 값 → 둘째 값. 같으면 부르는 쪽의 순서 (대기열 = 들어온 순서 · 자동 수리 = 그리드 순서).</summary>
    public readonly struct RepairKey : IComparable<RepairKey>
    {
        public readonly int Group;
        public readonly float Primary;
        public readonly float Secondary;

        public RepairKey(int group, float primary, float secondary)
        {
            Group = group;
            Primary = primary;
            Secondary = secondary;
        }

        public int CompareTo(RepairKey other)
        {
            if (Group != other.Group)
                return Group.CompareTo(other.Group);
            int c = Primary.CompareTo(other.Primary);
            return c != 0 ? c : Secondary.CompareTo(other.Secondary);
        }
    }

    /// <summary>
    /// 연구 화면 ⑩-3 수리 자동 우선순위 (docs/DESIGN_research_screen.md 2-6, 2026-11-30) — 순수 판정 · 글 (시험 RepairPriorityTests).
    /// - 연구 몫 (수리 순서, <see cref="ResearchEffects.RepairPriorityRules"/>): 고른 규칙 (<see cref="AutomationSystem.RepairOrder"/>)의 열쇠 (<see cref="Key"/>)로
    ///   수리 대기열 다음 차례 (<see cref="DamageSystem.QueueKey"/> — 슬롯이 비면 맨 앞부터) · ⑨ 자동 수리가 등록하는 순서를 정함. 연구 전 = 대기열은 들어온 순서 · 자동 수리는 파괴까지 남은 시간 순 (지금 그대로).
    /// - 무료 몫 (등급 = 판 데이터 <see cref="ResearchExpansionConfig.RepairListGrade"/>): HUD 파손 목록 (<see cref="ListUnlocked"/> · 줄 순서 <see cref="BuildList"/>).
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    public static class RepairPriority
    {
        /// <summary>규칙 수 (고르기 = 차례로 돌림).</summary>
        public const int OrderCount = 3;

        /// <summary>규칙 이름 (카드 · 목록 머리): 확산 임박 · 코어 가까움 · 거주 먼저.</summary>
        public static string Name(RepairOrder order)
        {
            switch (order)
            {
                case RepairOrder.NearCore: return "코어 가까움";
                case RepairOrder.HomesFirst: return "거주 먼저";
                default: return "확산 임박";
            }
        }

        /// <summary>규칙 한 줄 설명.</summary>
        public static string Describe(RepairOrder order)
        {
            switch (order)
            {
                case RepairOrder.NearCore: return "코어에서 가까운 모듈부터 (같으면 급한 것)";
                case RepairOrder.HomesFirst: return "주민이 사는 모듈부터 (그 안에서 급한 것)";
                default: return "파괴까지 남은 시간이 짧은 것부터";
            }
        }

        /// <summary>다음 규칙 (확산 임박 → 코어 가까움 → 거주 먼저 → 확산 임박).</summary>
        public static RepairOrder Next(RepairOrder order) => (RepairOrder)(((int)order + 1 + OrderCount) % OrderCount);

        /// <summary>거주 모듈 = 주민 수용 칸이 있는 모듈 (코어 포함).</summary>
        public static bool IsHome(ModuleInstance module) => module != null && module.Data != null && module.Data.HousingCapacity > 0;

        /// <summary>코어와 그 모듈 사이 칸 거리 = 가장 가까운 칸끼리 |가로| + |세로| + |높이| (코어 자신 = 0, 코어가 없으면 0).</summary>
        public static int CoreDistance(ModuleInstance core, ModuleInstance module)
        {
            if (core == null || module == null || core == module)
                return 0;
            int best = int.MaxValue;
            var a = module.Cells;
            var b = core.Cells;
            for (int i = 0; i < a.Count; i++)
            {
                for (int j = 0; j < b.Count; j++)
                {
                    var d = a[i] - b[j];
                    int n = Math.Abs(d.x) + Math.Abs(d.y) + Math.Abs(d.z);
                    if (n < best)
                        best = n;
                }
            }
            return best == int.MaxValue ? 0 : best;
        }

        /// <summary>
        /// 그 규칙의 열쇠 (작을수록 먼저). 확산 임박 = (0, 파괴까지 남은 초, 0) — 방치해도 안 부서지는 것 (무한)은 자연히 마지막 ·
        /// 코어 가까움 = (0, 칸 거리, 파괴까지) · 거주 먼저 = (거주 0 / 아님 1, 파괴까지, 0).
        /// </summary>
        public static RepairKey Key(RepairOrder order, DamageInfo info, ModuleInstance core)
        {
            if (info == null)
                return new RepairKey(int.MaxValue, float.PositiveInfinity, float.PositiveInfinity);
            float urgent = info.TimeUntilDestroyed;
            switch (order)
            {
                case RepairOrder.NearCore: return new RepairKey(0, CoreDistance(core, info.Module), urgent);
                case RepairOrder.HomesFirst: return new RepairKey(IsHome(info.Module) ? 0 : 1, urgent, 0f);
                default: return new RepairKey(0, urgent, 0f);
            }
        }

        // ---------------- 무료 몫 (HUD 파손 목록) ----------------

        /// <summary>
        /// ⑩-3 무료 몫 (설계 2-6 "수리 자동 우선순위 — 등급 무료: 파손 목록 한눈에 + 우선 수리"): 판 데이터가 정한 등급
        /// (<see cref="ResearchExpansionConfig.RepairListGrade"/>, -1 = 없음 — main · 서사판은 그대로)에 한 번이라도 닿았는지 (<see cref="StationProgression.HighestGradeIndex"/>).
        /// 연구 확장 설정이 없는 판 = 없음 (⑩-1 <see cref="ResearchStartable.IdleNoticeUnlocked"/>과 같은 방식).
        /// </summary>
        public static bool ListUnlocked(StationSimulation sim)
        {
            var config = sim?.ResearchExpansion?.Config;
            if (config == null)
                return false;
            if (sim.Effects.BoardOpened(ConvenienceFeature.RepairList)) // D-21 판 (서사판 장)이 엶
                return true;
            if (config.RepairListGrade < 0 || sim.Progression == null)
                return false;
            return sim.Progression.HighestGradeIndex >= config.RepairListGrade;
        }

        /// <summary>HUD 파손 목록을 보이는지: 무료 몫 등급에 닿았거나 수리 순서 연구가 켜짐 (규칙을 고를 곳이 늘 있게).</summary>
        public static bool ListShown(StationSimulation sim)
            => ListUnlocked(sim) || (sim?.AutomationRules != null && sim.AutomationRules.RepairRulesOn);

        /// <summary>파손 목록에서 깜빡이기 시작하는 파괴까지 남은 초 (판 데이터, 0 = 깜빡이지 않음 — 설정이 없으면 기본 30).</summary>
        public static float BlinkSeconds(StationSimulation sim) => sim?.ResearchExpansion?.Config != null ? sim.ResearchExpansion.Config.RepairListBlinkSeconds : 30f;

        /// <summary>그 파손이 급한지 (수리 중이 아니고 · 부서질 수 있고 · 파괴까지 남은 초 ≤ 깜빡임 초).</summary>
        public static bool IsUrgent(DamageInfo info, float blinkSeconds)
            => info != null && !info.IsRepairing && !info.NeverDestroyed && blinkSeconds > 0f && info.TimeUntilDestroyed <= blinkSeconds;

        private static readonly List<(RepairKey Key, int Order, DamageInfo Info)> Untouched = new List<(RepairKey, int, DamageInfo)>();
        private static readonly List<(float Left, int Order, DamageInfo Info)> Repairing = new List<(float, int, DamageInfo)>();

        /// <summary>
        /// 파손 목록 줄 순서 = 실제로 고쳐지는 순서: 수리 중 (끝나는 차례) → 대기열 (순번대로) → 손 대지 않은 파손 (지금 규칙 = 자동 수리가 등록할 순서, 연구 전 = 파괴까지 남은 시간 순).
        /// 같으면 그리드 순서. 할당 없음 (목록 하나를 다시 씀).
        /// </summary>
        public static void BuildList(StationSimulation sim, List<DamageInfo> results)
        {
            results.Clear();
            if (sim == null || sim.Damage.DamagedCount == 0)
                return;
            Untouched.Clear();
            Repairing.Clear();
            var rules = sim.AutomationRules;
            var modules = sim.Grid.Modules;
            for (int i = 0; i < modules.Count; i++)
            {
                if (!sim.Damage.TryGetInfo(modules[i], out var info))
                    continue;
                if (info.IsRepairing)
                    Repairing.Add((info.RepairRemaining, i, info));
                else if (!info.IsQueued)
                    Untouched.Add((rules != null ? rules.RepairKeyOf(info) : Key(RepairOrder.Urgent, info, sim.Core), i, info));
            }
            Repairing.Sort((a, b) => a.Left != b.Left ? a.Left.CompareTo(b.Left) : a.Order.CompareTo(b.Order));
            Untouched.Sort((a, b) =>
            {
                int c = a.Key.CompareTo(b.Key);
                return c != 0 ? c : a.Order.CompareTo(b.Order);
            });
            foreach (var r in Repairing)
                results.Add(r.Info);
            foreach (var q in sim.Damage.Queue)
                results.Add(q);
            foreach (var u in Untouched)
                results.Add(u.Info);
            Untouched.Clear();
            Repairing.Clear();
        }
    }
}
