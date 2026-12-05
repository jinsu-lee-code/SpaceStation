namespace SpaceStation.Simulation
{
    /// <summary>
    /// 연구 화면 ② 후속 (사용자 결정 2026-11-29): [관리] 메뉴 연구 칸 (T)의 숫자 배지 = 지금 시작할 수 있는 연구 수.
    /// - 센다: 분야마다 다음 레벨 연구 + 연계 연구 + 통합 연구 (다리) 가운데 지금 시작 가능 (Ok)한 것 (레시피 해금 연구는 레시피 슬롯이 따로라 빼고 셈)
    /// - 일반 연구소 슬롯이 꽉 찼으면 (또는 연구소가 없으면) 0 = 배지 없음. 판 고리가 연구를 닫았거나 튜토리얼이 막아도 0
    /// - 판정은 옛 연구 창 (<c>ResearchView</c>)과 같음: <see cref="StationSimulation.CanStartResearch"/> (등급 · 인구 · 판 고리 막음 · 자원, 연구 포인트 할인 없이),
    ///   연계 연구는 판 고리가 연계 칸을 숨기면 셈하지 않고 (<see cref="ResearchSystem.ShowLinked"/>) 분야 목록에 있는 것만, 다리는 <see cref="ResearchExpansionSystem.CanStart(BridgeResearchData)"/>
    /// 순수 함수 (시험: ResearchBridgeTests). 튜토리얼 판정은 화면 쪽 (TutorialGate)이 넘김.
    /// - 연구 화면 ⑧ (2026-11-30): 해 봄형 연계 연구도 <see cref="ResearchExpansionSystem.CanStart(SpaceStation.Data.LinkedResearchData)"/> 그대로 — 그 분야가 줄 레벨 전 · 준비 중 · 해 봐서 이미 켜진 것은 빠짐
    ///   (시험: ResearchExperienceTests.ComingSoon_CannotStart_NoEffect_EvenWithRecord)
    /// - 다리는 <paramref name="includeBridges"/>일 때 (⑥ 2026-11-30: 새 화면에 다리 마름모가 생겨 기본 = 셈. ⑪-4 2026-12-01: 옛 창 · 그 스위치를 지워
    ///   [관리] 배지 · 추적기 (<c>ResearchPanel</c>)도 늘 셈 — 2026-12-01부터 1인칭 패드도 같은 새 화면을 엶. 끄는 값은 시험 · 비교용)
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    public static class ResearchStartable
    {
        /// <param name="tutorialAllowed">튜토리얼이 연구를 허락하는지 (false = 0)</param>
        /// <param name="includeBridges">통합 연구 (다리)도 셀지 (⑥부터 기본 = 셈)</param>
        public static int Count(StationSimulation sim, bool tutorialAllowed = true, bool includeBridges = true)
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
        /// 연구 화면 ⑩-1 무료 몫 (설계 2-6 "연구 대기열 — 등급 무료: 연구소가 놀면 알림 칩", 2026-11-30): 판 데이터가 정한 등급
        /// (<see cref="SpaceStation.Data.ResearchExpansionConfig.IdleLabNoticeGrade"/>, -1 = 없음)에 한 번이라도 닿았는지 (<see cref="StationProgression.HighestGradeIndex"/> — 등급이 내려가도 그대로).
        /// 연구 확장 설정이 없는 판 = 없음.
        /// </summary>
        public static bool IdleNoticeUnlocked(StationSimulation sim)
        {
            var config = sim?.ResearchExpansion?.Config;
            if (config == null)
                return false;
            if (sim.Effects.BoardOpened(SpaceStation.Data.ConvenienceFeature.IdleLabNotice)) // D-21 판 (서사판 장)이 엶
                return true;
            if (config.IdleLabNoticeGrade < 0)
                return false;
            return sim.Progression.HighestGradeIndex >= config.IdleLabNoticeGrade;
        }

        /// <summary>
        /// ⑩-1 알림 칩에 쓸 수: 그 등급에 닿았고 (<see cref="IdleNoticeUnlocked"/>) 연구소 슬롯이 비었고 시작할 수 있는 연구가 있으면 <see cref="Count"/> (같은 판정), 아니면 0 = 칩 없음.
        /// </summary>
        public static int IdleNotice(StationSimulation sim, bool tutorialAllowed = true, bool includeBridges = true)
            => IdleNoticeUnlocked(sim) ? Count(sim, tutorialAllowed, includeBridges) : 0;

        /// <summary>
        /// 연구 화면 ③: 분야 하나에서 지금 시작 가능한 수 (이웃 노드 숨쉬기, 설계 1-5 ⑤) — <see cref="Count"/>와 같은 판정을 그 분야 것만:
        /// 다음 레벨 + 그 분야 연계 연구 (+ <paramref name="includeBridges"/>면 그 분야가 낀 다리).
        /// </summary>
        public static int CountIn(StationSimulation sim, SpaceStation.Data.ResearchCategoryData category, bool tutorialAllowed = true, bool includeBridges = true)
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
