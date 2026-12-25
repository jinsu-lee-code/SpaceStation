using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 외부 위협 2차 ② 방어 갈래 (CONNECT 12번, 사용자 결정 2026-12-07): 연구 트리 방어 줄기의 유일한 갈림길.
    /// 조건 = 방어 연구 Lv 8 + 함선 격추 누적 (<see cref="RaidFleetConfig.BranchKills"/>), 반격형은 격추 대신 연계 연구 "근접 방어"로도. 한 번 고르면 나머지는 닫힘 (<see cref="RaidFleetSystem.ChooseBranch"/>).
    /// </summary>
    public enum DefenseBranch
    {
        None,
        /// <summary>요격형: 포탑 요격 +15%p · 요격한 포탄의 반격 피해 ×2 · 포수 의자 연사.</summary>
        Intercept,
        /// <summary>보호막형: 실드가 빗겨낸 포탄의 30%가 함선에 되튐 · 실드 반경 +1 · 포수 의자 관통.</summary>
        Shield,
        /// <summary>반격형: 방어 편대 피해 ×1.5 · 편대가 침입 드론을 막음 · 포수 의자 범위.</summary>
        Counter,
    }

    /// <summary>갈래 이름 · 설명 (화면 글, 색만으로 구분하지 않음).</summary>
    public static class DefenseBranches
    {
        public const int Count = 3;

        public static DefenseBranch At(int index) => (DefenseBranch)(index + 1);

        public static string Name(DefenseBranch b)
        {
            switch (b)
            {
                case DefenseBranch.Intercept: return "요격형";
                case DefenseBranch.Shield: return "보호막형";
                case DefenseBranch.Counter: return "반격형";
                default: return "없음";
            }
        }

        public static string Describe(DefenseBranch b, RaidFleetConfig c)
        {
            if (c == null)
                return string.Empty;
            switch (b)
            {
                case DefenseBranch.Intercept:
                    return $"포탑 요격 +{c.BranchInterceptBonus * 100f:0}%p · 요격한 포탄의 반격 피해 ×{c.BranchCounterMultiplier:0.#} · 포수 의자 연사";
                case DefenseBranch.Shield:
                    return $"실드가 빗겨낸 포탄의 {c.BranchReflectChance * 100f:0}%가 함선에 되튐 · 실드 반경 +{c.BranchShieldRadius} · 포수 의자 관통";
                case DefenseBranch.Counter:
                    return $"방어 편대 피해 ×{c.BranchSquadronMultiplier:0.#} · 편대가 침입 드론을 막음 · 포수 의자 범위";
                default:
                    return string.Empty;
            }
        }
    }
}
