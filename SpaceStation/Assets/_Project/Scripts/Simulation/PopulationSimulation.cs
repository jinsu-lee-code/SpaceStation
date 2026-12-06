using System;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    public enum PopulationChangeReason
    {
        Growth,
        OxygenDepleted,
        LowSatisfaction,
        Overcrowded,
        /// <summary>12-3c 사회 위기 (강경 대응 등).</summary>
        Crisis,
        /// <summary>12-5 여객 도킹 포트 이민선.</summary>
        Immigration,
        /// <summary>M-122 폭풍 때 집의 열 · 방사선을 못 견딤.</summary>
        Environment,
        /// <summary>REVIEW_1115 5번 플레이어가 명단에서 내보냄 (<see cref="ExileSystem"/>).</summary>
        Exiled,
    }

    /// <summary>
    /// 인구·만족도 계산 (BALANCE.md 8번). 자원 틱 직후에 호출한다.
    /// 만족도: 고갈된 자원마다 초당 감소, 고갈이 없으면 초당 회복 (0~100).
    /// 증가: 거주자 소비 자원 고갈 없음 + 만족도 최소값 이상 + 수용 여유 → 만족도에 비례한 간격마다 +1.
    /// 감소: 산소 고갈 / 만족도 미달 / 수용 초과 — 각각 독립 타이머로 -1.
    /// </summary>
    public sealed class PopulationSimulation
    {
        public const float MaxSatisfaction = 100f;

        private readonly BalanceConfig _config;
        private readonly ResourceSimulation _resources;
        private float _oxygenLossTimer;
        private float _lowSatisfactionLossTimer;
        private float _overcrowdedLossTimer;

        /// <summary>(변화량, 사유).</summary>
        public event Action<int, PopulationChangeReason> PopulationChanged;
        /// <summary>만족도·진행도 등 표시값이 바뀐 뒤 (UI 갱신용).</summary>
        public event Action Changed;

        public float Satisfaction { get; private set; }
        /// <summary>
        /// 만족도 상한 (4-9 거주자 요구, 소유자가 매 틱 갱신). 회복은 상한까지만,
        /// 상한보다 높으면 초당 SatisfactionAboveCapDecayPerSecond씩 상한으로 내려간다.
        /// </summary>
        public float SatisfactionCap { get; set; } = MaxSatisfaction;
        /// <summary>마지막 틱의 초당 만족도 변화량.</summary>
        public float SatisfactionRate { get; private set; }
        /// <summary>다음 +1까지 진행도 0~1. 증가 조건이 아니면 0.</summary>
        public float GrowthProgress { get; private set; }
        public bool IsGrowing { get; private set; }
        /// <summary>거주자 소비 자원(산소·물·식량 등) 중 하나라도 고갈되어 증가가 막힘.</summary>
        public bool IsGrowthBlockedByShortage { get; private set; }
        public bool IsLosingFromOxygen { get; private set; }
        public bool IsLosingFromLowSatisfaction { get; private set; }
        public bool IsOvercrowded { get; private set; }

        public PopulationSimulation(BalanceConfig config, ResourceSimulation resources)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _resources = resources ?? throw new ArgumentNullException(nameof(resources));
            Satisfaction = Mathf.Clamp(config.StartingSatisfaction, 0f, MaxSatisfaction);
        }

        public float OxygenLossTimer => _oxygenLossTimer;
        public float LowSatisfactionLossTimer => _lowSatisfactionLossTimer;
        public float OvercrowdedLossTimer => _overcrowdedLossTimer;

        /// <summary>세이브 복원 (이벤트 없음).</summary>
        internal void Restore(float satisfaction, float growthProgress, float oxygenLoss, float lowSatisfactionLoss, float overcrowdedLoss)
        {
            Satisfaction = Mathf.Clamp(satisfaction, 0f, MaxSatisfaction);
            GrowthProgress = Mathf.Clamp01(growthProgress);
            _oxygenLossTimer = Mathf.Max(0f, oxygenLoss);
            _lowSatisfactionLossTimer = Mathf.Max(0f, lowSatisfactionLoss);
            _overcrowdedLossTimer = Mathf.Max(0f, overcrowdedLoss);
        }

        /// <summary>테스트/디버그용.</summary>
        public void SetSatisfaction(float value)
        {
            Satisfaction = Mathf.Clamp(value, 0f, MaxSatisfaction);
            Changed?.Invoke();
        }

        /// <summary>12-3c 사회 위기 결과: 만족도를 바로 더하거나 뺌 (0~100).</summary>
        internal void AdjustSatisfaction(float delta)
        {
            Satisfaction = Mathf.Clamp(Satisfaction + delta, 0f, MaxSatisfaction);
            Changed?.Invoke();
        }

        /// <summary>12-3c 사회 위기 결과: 주민이 떠남.</summary>
        internal void Remove(int count, PopulationChangeReason reason)
        {
            if (count > 0)
                Change(-count, reason);
        }

        /// <summary>12-5 이민선: 주민이 들어옴.</summary>
        internal void Add(int count, PopulationChangeReason reason)
        {
            if (count > 0)
                Change(count, reason);
        }

        /// <summary>만족도에 따른 +1 간격(초). 최소 만족도 미만이면 무한대.</summary>
        public float GetGrowthInterval(float satisfaction)
        {
            float min = _config.GrowthMinSatisfaction;
            if (satisfaction < min)
                return float.PositiveInfinity;
            float t = Mathf.InverseLerp(min, MaxSatisfaction, satisfaction);
            return Mathf.Lerp(_config.GrowthIntervalAtMinSatisfaction, _config.GrowthIntervalAtMaxSatisfaction, t) * GrowthIntervalMultiplier;
        }

        /// <summary>8-4 회전 링: 인구 증가 간격 배율 (1 = 기본, 0.8 = 20% 빨리). 소유자가 매 틱 갱신.</summary>
        public float GrowthIntervalMultiplier { get; set; } = 1f;

        /// <summary>REVIEW_1115 5번 정책(사면): 만족도 미달 · 수용 초과로 저절로 떠나는 간격 배율 (1 = 기본, 클수록 덜 떠남). 소유자가 매 틱 갱신.</summary>
        public float LossIntervalMultiplier { get; set; } = 1f;

        /// <summary>
        /// 연구 화면 ⑦ 대피 훈련 (다리): 수용 초과로 셈하지 않는 인원 = 미리 대피했다가 집이 파괴된 주민 (임시 거처, <see cref="EvacuationSystem"/>가 매 틱 갱신).
        /// 수용 초과 이탈만 막고 증가 조건 (수용 여유)은 그대로 — 0이면 예전 그대로.
        /// </summary>
        public int OvercrowdingAllowance { get; set; }

        public void Tick(float deltaSeconds)
        {
            UpdateSatisfaction(deltaSeconds);
            ApplyLosses(deltaSeconds);
            ApplyGrowth(deltaSeconds);
            Changed?.Invoke();
        }

        private void UpdateSatisfaction(float dt)
        {
            float rate = 0f;
            bool anyDepleted = false;
            foreach (var penalty in _config.SatisfactionPenaltyPerSecond)
            {
                if (!_resources.IsDepleted(penalty.Type))
                    continue;
                rate -= penalty.Amount;
                anyDepleted = true;
            }
            if (!anyDepleted)
                rate += _config.SatisfactionRecoveryPerSecond;

            float cap = Mathf.Clamp(SatisfactionCap, 0f, MaxSatisfaction);
            float next;
            if (Satisfaction > cap)
            {
                // 상한 초과: 적어도 감소 속도만큼 내려가되, 고갈 벌점이 없으면 상한 아래로는 안 내려감
                rate = Mathf.Min(rate, -_config.SatisfactionAboveCapDecayPerSecond);
                next = Satisfaction + rate * dt;
                if (!anyDepleted)
                    next = Mathf.Max(next, cap);
            }
            else
            {
                next = Satisfaction + rate * dt;
                if (rate > 0f)
                {
                    next = Mathf.Min(next, cap); // 회복은 상한까지만
                    if (Satisfaction >= cap - 1e-4f)
                        rate = 0f; // 상한에 붙어 있음 (UI 표시용)
                }
            }
            SatisfactionRate = rate;
            Satisfaction = Mathf.Clamp(next, 0f, MaxSatisfaction);
        }

        private void ApplyLosses(float dt)
        {
            IsLosingFromOxygen = _resources.IsDepleted(ResourceType.Oxygen);
            IsLosingFromLowSatisfaction = Satisfaction < _config.LowSatisfactionThreshold;
            IsOvercrowded = _resources.Population > _resources.HousingCapacity + Mathf.Max(0, OvercrowdingAllowance); // ⑦ 대피 훈련 임시 거처 (없으면 0)

            if (Advance(IsLosingFromOxygen, ref _oxygenLossTimer, _config.OxygenDepletedLossInterval, dt))
                Change(-1, PopulationChangeReason.OxygenDepleted);
            float loss = Mathf.Max(0.01f, LossIntervalMultiplier);
            if (Advance(IsLosingFromLowSatisfaction, ref _lowSatisfactionLossTimer, _config.LowSatisfactionLossInterval * loss, dt))
                Change(-1, PopulationChangeReason.LowSatisfaction);
            if (Advance(IsOvercrowded, ref _overcrowdedLossTimer, _config.OvercrowdedLossInterval * loss, dt))
                Change(-1, PopulationChangeReason.Overcrowded);
        }

        private void ApplyGrowth(float dt)
        {
            IsGrowthBlockedByShortage = IsAnyResidentResourceDepleted();
            IsGrowing = !IsGrowthBlockedByShortage
                        && Satisfaction >= _config.GrowthMinSatisfaction
                        && _resources.Population < _resources.HousingCapacity;
            if (!IsGrowing)
            {
                GrowthProgress = 0f;
                return;
            }

            GrowthProgress += dt / GetGrowthInterval(Satisfaction);
            if (GrowthProgress >= 1f - 1e-4f) // 부동소수 누적 오차 허용 (0.1 × 10 등)
            {
                GrowthProgress = 0f;
                Change(+1, PopulationChangeReason.Growth);
            }
        }

        private bool IsAnyResidentResourceDepleted()
        {
            foreach (var a in _config.ConsumptionPerResident)
            {
                if (a.Amount > 0f && _resources.IsDepleted(a.Type))
                    return true;
            }
            return false;
        }

        /// <summary>조건이 유지되는 동안 타이머를 누적하고, 간격을 채우면 true. 조건이 풀리면 초기화.</summary>
        private static bool Advance(bool condition, ref float timer, float interval, float dt)
        {
            if (!condition)
            {
                timer = 0f;
                return false;
            }
            timer += dt;
            if (timer < interval)
                return false;
            timer -= interval;
            return true;
        }

        private void Change(int delta, PopulationChangeReason reason)
        {
            int before = _resources.Population;
            _resources.SetPopulation(before + delta);
            int actual = _resources.Population - before;
            if (actual != 0)
                PopulationChanged?.Invoke(actual, reason);
        }
    }
}
