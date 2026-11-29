using SpaceStation.Simulation;

namespace SpaceStation.UI
{
    /// <summary>타이쿤판 전용 새 시스템 처음 안내 (광맥 · 비리 · 공급 사슬, 사용자 2026-11-29).</summary>
    public sealed partial class SystemIntroTriggers
    {
        partial void CheckEdition(StationSimulation sim)
        {
            if (!SystemIntroCards.Seen("vein"))
            {
                var veins = sim.GetSystem<OreVeinSystem>();
                if (veins != null && veins.Active)
                    SystemIntroCards.Offer("vein", "metal", "광맥", "채굴 도킹을 광맥에 붙여 지으면 금속이 많이 나와요 · 다 캐면 새 신호를 찾아요");
            }
            if (!SystemIntroCards.Seen("corruption"))
            {
                var corruption = sim.GetSystem<CorruptionSystem>();
                if (corruption != null && corruption.Open)
                    SystemIntroCards.Offer("corruption", "need_admin", "비리", "행정이 모자라면 관리들이 금속을 빼돌려요 · 징후 카드에서 대응을 골라요");
            }
            if (!SystemIntroCards.Seen("supply"))
            {
                var supply = sim.GetSystem<SupplyChainSystem>();
                if (supply != null && supply.SuppliedCount + supply.ShortCount > 0)
                    SystemIntroCards.Offer("supply", "adj_cargo", "공급 사슬", "고급 모듈은 금속 · 식량 · 물을 계속 써요 · 재고가 바닥나면 효율이 떨어져요");
            }
        }
    }
}
