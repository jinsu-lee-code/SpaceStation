namespace SpaceStation.Simulation
{
    /// <summary>
    /// 연구 화면 ② 후속 (사용자 결정 2026-11-29): [관리] 메뉴 연구 칸 (T)의 숫자 배지 = 지금 시작할 수 있는 연구 수.
    /// - 센다: 분야마다 다음 레벨 연구 + 연계 연구 + 통합 연구 (다리) 가운데 지금 시작 가능 (Ok)한 것 (레시피 해금 연구는 레시피 슬롯이 따로라 빼고 셈)
    /// - 일반 연구소 슬롯이 꽉 찼으면 (또는 연구소가 없으면) 0 = 배지 없음. 판 고리가 연구를 닫았거나 튜토리얼이 막아도 0
    /// - 판정은 옛 연구 창 (<c>ResearchView</c>)과 같음: <see cref="StationSimulation.CanStartResearch"/> (등급 · 인구 · 판 고리 막음 · 자원, 연구 포인트 할인 없이),
    ///   연계 연구는 판 고리가 연계 칸을 숨기면 셈하지 않고 (<see cref="ResearchSystem.ShowLinked"/>) 분야 목록에 있는 것만, 다리는 <see cref="ResearchExpansionSystem.CanStart(BridgeResearchData)"/>
    /// 순수 함수 (시험: ResearchBridgeTests). 튜토리얼 판정은 화면 쪽 (TutorialGate)이 넘김.
    /// - 다리는 <paramref name="includeBridges"/>일 때만 (2026-11-29: 다리를 시작할 화면이 ⑥에서 생기므로 그 전까지 배지에서 뺌 — 누를 곳 없는 숫자가 섞이지 않게, ⑥에서 기본값을 켬)
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    public static class ResearchStartable
    {
        /// <param name="tutorialAllowed">튜토리얼이 연구를 허락하는지 (false = 0)</param>
        /// <param name="includeBridges">통합 연구 (다리)도 셀지 (⑥ 전 기본 = 뺌)</param>
        public static int Count(StationSimulation sim, bool tutorialAllowed = true, bool includeBridges = false)
        {
            if (sim == null || !tutorialAllowed)
                return 0;
            var research = sim.Research;
            if (research == null || !research.IsOpen || !research.HasFreeSlot)
                return 0; // 연구소 슬롯이 꽉 차면 배지 없음
            int count = 0;
            foreach (var category in research.Categories)
                if (sim.CanStartResearch(category) == ResearchStartResult.Ok)
                    count++;
            var ex = sim.ResearchExpansion;
            if (ex == null)
                return count;
            if (research.ShowLinked && ex.Linked != null)
                foreach (var linked in ex.Linked)
                    if (linked != null && research.Find(linked.Category) != null && ex.CanStart(linked) == ExpansionStartResult.Ok)
                        count++;
            if (includeBridges && ex.Bridges != null)
                foreach (var bridge in ex.Bridges)
                    if (bridge != null && ex.CanStart(bridge) == ExpansionStartResult.Ok)
                        count++;
            return count;
        }

        /// <summary>
        /// 연구 화면 ③: 분야 하나에서 지금 시작 가능한 수 (이웃 노드 숨쉬기, 설계 1-5 ⑤) — <see cref="Count"/>와 같은 판정을 그 분야 것만:
        /// 다음 레벨 + 그 분야 연계 연구 (+ <paramref name="includeBridges"/>면 그 분야가 낀 다리).
        /// </summary>
        public static int CountIn(StationSimulation sim, SpaceStation.Data.ResearchCategoryData category, bool tutorialAllowed = true, bool includeBridges = false)
        {
            if (sim == null || category == null || !tutorialAllowed)
                return 0;
            var research = sim.Research;
            if (research == null || !research.IsOpen || !research.HasFreeSlot)
                return 0;
            int count = sim.CanStartResearch(category) == ResearchStartResult.Ok ? 1 : 0;
            var ex = sim.ResearchExpansion;
            if (ex == null)
                return count;
            if (research.ShowLinked && ex.Linked != null)
                foreach (var linked in ex.Linked)
                    if (linked != null && linked.Category == category.Category && ex.CanStart(linked) == ExpansionStartResult.Ok)
                        count++;
            if (includeBridges && ex.Bridges != null)
                foreach (var bridge in ex.Bridges)
                    if (bridge != null && bridge.Touches(category.Category) && ex.CanStart(bridge) == ExpansionStartResult.Ok)
                        count++;
            return count;
        }
    }
}
