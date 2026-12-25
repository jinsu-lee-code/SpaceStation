namespace SpaceStation.Data
{
    /// <summary>
    /// 판이 등급 없이 여는 무료 편의 몫 (SPLIT 3-1 U1 "무엇을 언제 여는지는 판마다", 2026-12-05 서사판 D-21 '코어가 배운다').
    /// 엔드리스 = 판 데이터 등급 (<see cref="ResearchExpansionConfig"/>의 각 등급 칸)으로 열림, 서사판 = 장이 엶
    /// (<see cref="SpaceStation.Simulation.ResearchEffects.SetBoardUnlocks"/>). 끝에만 덧붙임 (장 데이터 에셋이 번호로 저장).
    /// </summary>
    public enum ConvenienceFeature
    {
        /// <summary>⑩-1 연구소가 놀면 알림 칩 (<see cref="ResearchExpansionConfig.IdleLabNoticeGrade"/>).</summary>
        IdleLabNotice,
        /// <summary>⑩-2 방 상태 화면 사고 잦음 칩 (<see cref="ResearchExpansionConfig.IncidentNoticeGrade"/>).</summary>
        IncidentNotice,
        /// <summary>⑩-3 HUD 파손 목록 · 우선 수리 (<see cref="ResearchExpansionConfig.RepairListGrade"/>).</summary>
        RepairList,
        /// <summary>⑩-4 전력 끄는 차례 카드 (<see cref="ResearchExpansionConfig.PowerOrderGrade"/>).</summary>
        PowerOrder,
        /// <summary>⑩-5 이민선 예보 남은 시간 (<see cref="ResearchExpansionConfig.ImmigrationForecastGrade"/> — 포트 시계만 읽음).</summary>
        ImmigrationForecast,
        /// <summary>⑩-7 포탑 · 습격 창 노림 표시 (<see cref="ResearchExpansionConfig.DefenseTargetGrade"/>).</summary>
        DefenseTargets,
    }
}
