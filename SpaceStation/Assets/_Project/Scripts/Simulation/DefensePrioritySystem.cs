using System;
using SpaceStation.Core;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 연구 화면 ⑩-7 방어 목표 우선순위 — 고른 규칙 (<see cref="DefenseRule"/>, 기본 큰 것 먼저) 하나만 들고 있음. 판정은 <see cref="DefensePriority"/> (순수),
    /// 쓰는 곳 = 습격 반격 (<see cref="RaidFleetSystem"/>) · 튕김 · 장갑 격벽 끌어오기 (<see cref="StationMeteors"/>).
    /// 요격 교범 전에는 바꿀 수 없음 (고르는 곳 = 연구 화면 요격 교범 카드) → 연구 전 상태 · 세이브 그대로.
    /// 세이브: 기본 규칙이 아닐 때만 칸 (<see cref="SystemKey"/>), 옛 세이브 · 칸 없음 = 큰 것 먼저.
    /// 공통 코드 (main): 연구 확장 설정이 있는 판에만 붙음 (<see cref="StationSimulation.DefensePriority"/>), 틱 없음.
    /// </summary>
    public sealed class DefensePrioritySystem : StationSystem
    {
        public const string SystemKey = "defense-priority";
        public const DefenseRule DefaultRule = DefenseRule.Largest;

        public override string Key => SystemKey;

        /// <summary>고른 규칙 (요격 교범 전에도 값은 있지만 돌지 않음 — <see cref="DefensePriority.ActiveRule"/>).</summary>
        public DefenseRule Rule { get; private set; } = DefaultRule;

        /// <summary>규칙이 바뀜 (화면).</summary>
        public event Action Changed;

        /// <summary>요격 교범을 익혀 규칙을 고를 수 있는지.</summary>
        public bool CanChoose => DefensePriority.RulesOn(Sim);

        /// <summary>규칙을 고름 (요격 교범 전이면 false · 아무것도 안 바뀜).</summary>
        public bool SetRule(DefenseRule rule)
        {
            if (!CanChoose || (int)rule < 0 || (int)rule >= DefensePriority.RuleCount)
                return false;
            if (Rule != rule)
            {
                Rule = rule;
                Changed?.Invoke();
            }
            return true;
        }

        /// <summary>다음 규칙으로 (연구 카드 [규칙 바꾸기]).</summary>
        public bool Cycle() => SetRule(DefensePriority.Next(Rule));

        // ---------------- 세이브 ----------------

        [Serializable]
        private sealed class State
        {
            public int Rule;
        }

        /// <summary>기본 규칙이면 null (= 전과 같은 세이브).</summary>
        public override string Capture(Func<ModuleInstance, int> indexOf)
            => Rule != DefaultRule ? JsonUtility.ToJson(new State { Rule = (int)Rule }) : null;

        /// <summary>옛 세이브 · 칸 없음 · 모르는 값 = 기본 규칙.</summary>
        public override void Restore(string state, Func<int, ModuleInstance> moduleAt)
        {
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            Rule = s != null && s.Rule >= 0 && s.Rule < DefensePriority.RuleCount ? (DefenseRule)s.Rule : DefaultRule;
            Changed?.Invoke();
        }
    }
}
