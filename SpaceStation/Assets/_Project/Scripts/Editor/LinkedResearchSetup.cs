using System.Collections.Generic;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 연구 화면 ⑧ 연계 연구 첫 묶음 = 중형 열 8개 (타이쿤판, 메뉴 SpaceStation/Research/Setup Linked, docs/DESIGN_research_screen.md 2-3 표,
    /// 사용자 결정 2026-11-29 Q10 "중형 열 모두" · Q12 "해 보면 저절로 켜짐 + 알림, 안 해 봤으면 자원 + 시간"). 여러 번 실행해도 결과가 같다.
    /// - 에셋 LR_* (Data/Research) + ResearchExpansionConfig의 연계 연구 목록 (기존 셋 · 다른 메뉴가 넣은 것 뒤에 붙임, 씬은 이미 그 설정을 씀 = 씬 작업 없음)
    ///   + 구간 표 (2-3 바깥 비용 가안: 중형 · 도시 · 대륙 · 지구 — 국가는 설계에 값이 없어 뺌, 첫 묶음은 중형만 씀).
    /// - 해 봄형 다섯 (현장 교범 · 사고 대응 훈련 · 상담 창구 · 탐광 · 비상 연결) · 모듈 가동형 셋 (자재 회수 · 냉각 순환 · 궤도 감시), 모두 구간 = 중형.
    /// - 효과 값 (2-7 "연계 (더하기 전용)" · 새 기능 켜기)은 에셋 값 — 읽는 곳은 ResearchEffects의 ⑧ 묶음 (2026-11-30 효과 단계, 시험 LinkedEffectsTests · OreVeinTests).
    ///   현장 교범 = ⑩-6 원격 현장 수리 (2026-11-30 "(준비 중)"을 뗌 — 읽는 곳 = 모듈 정보 창 단추, 다시 쓰기 초는 연구 확장 설정 기본값 90 그대로).
    ///   사고 대응 훈련 = ⑩-2 다음 사고 예고 (2026-11-30 "(준비 중)"을 뗌 — 읽는 곳 = 방 상태 화면).
    /// - 해 봄 대기 (<see cref="ExperienceWaitsForRow"/>) = 켬 (사용자 결정 2026-11-30).
    /// - 냉각 순환 = 서사판 (main M-127)의 LR_CoolingLoop와 같은 이름 · guid (세이브 이름이 같게), 분야는 이 표대로 에너지 (main은 생산) · 비용은 구간 표.
    /// - 연구 화면 ⑨ 자동화 줄 셋 (<see cref="AutomationDefs"/>, 설계 2-5 · 2-3 표 "자동화 줄", 2026-11-30): 분야 = 자동화, 줄 = 1 (① 정비 자동화를 마친 뒤),
    ///   정비 규칙 확장 (모듈: 자동화 센터) · 자동 수리 (모듈: 정비 공창) = 구간 중형, 학습 경로 (해 봄: 뇌 미로 · 시냅스 각 1회 · 처리 모듈 = AI 중추) = 구간 대륙 · 효과 = ⑩-1 연구 대기열 3칸.
    ///   목록 맨 뒤 (첫 묶음 다음). 연구 확장 설정의 자동화 닿는 거리 = 6칸 · 정거장 전체 모듈 = AI 중추 (사용자 결정 2026-11-30).
    /// - 연구 화면 ⑩ 새 기능 무료 몫 등급 (설계 2-6 Q11 "기본형 = 등급 무료", U1 "얻는 법은 판마다"): ⑩-1 연구소가 쉬면 알림 칩 = 소형 (<see cref="IdleLabNoticeGrade"/>, 2026-11-30),
    ///   ⑩-2 방 상태 화면 "사고 잦음" 칩 = 중형 (<see cref="IncidentNoticeGrade"/>, 2026-11-30 — 기준 무게 · 예고 깜빡임 초는 설정 기본값 그대로),
    ///   ⑩-3 HUD 파손 목록 = 중형 (<see cref="RepairListGrade"/>, 2026-11-30 — 깜빡임 초 · 줄 수는 설정 기본값 그대로),
    ///   ⑩-4 전력이 모자랄 때 끄는 차례 카드 = 중형 (<see cref="PowerOrderGrade"/>, 2026-11-30 — 판단 값은 설정 기본값 그대로),
    ///   ⑩-5 자원 창 인구 줄 끝 "다음 이민선 m:ss" = 도시 (<see cref="ImmigrationForecastGrade"/>, 2026-11-30 — 정시 운행 알림 초는 설정 기본값 그대로),
    ///   ⑩-7 포탑 · 방어망이 지금 노리는 대상 = 대륙 (<see cref="DefenseTargetGrade"/>, 2026-11-30).
    /// - 연구 화면 ⑩ 새 기능 연계 (<see cref="FeatureDefs"/>, 2-3 표 "새 기능" 줄): ⑩-3 수리 순서 (유지보수 · 해 봄: 수리 사령부 드론 순서 기억하기 1회 · 구간 대륙 = Lv.7 줄 ·
    ///   효과 = 수리 순서 규칙), ⑩-5 정시 운행 (건설 · 해 봄: 궤도 도시 궤도열차 멈추기 1회 · 구간 대륙 = Lv.7 줄 · 효과 = 이민선 예보에 승객 수 · 특성 + 도착 전 알림),
    ///   ⑩-7 요격 교범 (방어 · 해 봄: 궤도 방어망 별똥별 막기 1회 · 구간 대륙 = Lv.7 줄 · 효과 = 방어 목표 규칙),
    ///   ⑩-8 명소 등록 (거주환경 · 해 봄: 2단계 탑승 체험 1회 · 구간 도시 = Lv.5 줄 · 효과 = 탄 탈것 종류마다 이민선 승객 +1, 최대 +4) →
    ///   정거장 행사 (거주환경 · 모듈 가동형: 문화 센터 계통 (문화 센터 · 시민 회관) 가동 + 명소 등록 뒤 · 구간 도시 · 줄 = 문화 센터 레시피 공개 Lv.5 ·
    ///   효과 = 명소 (<see cref="EventVenues"/>)에서 정거장 행사 — 축제 정책 = <see cref="EventFestivalPolicy"/>, 사용자 결정 2026-11-30 = 설계 2-3 표대로 둘).
    ///   목록 자리 = 첫 묶음 다음 · 자동화 줄 셋 앞 (자동화 줄 셋은 늘 맨 뒤). 새 연계를 더하면 이 메뉴를 다시 돌려 목록 순서를 맞춤 (에셋 목록을 손으로 고치지 않음).
    /// </summary>
    public static class LinkedResearchSetup
    {
        private const string ResearchDir = "Assets/_Project/Data/Research";
        private const string EvolvedDir = "Assets/_Project/Data/Modules/Evolved";
        private const string ModuleDir = "Assets/_Project/Data/Modules";
        private const string ConfigPath = ResearchDir + "/ResearchExpansionConfig.asset";

        /// <summary>구간 = 정거장 등급 인덱스 (StationGrades).</summary>
        public const int Mid = 2, City = 4, Continent = 6, Planet = 7;

        /// <summary>⑨ 자동화 줄: 분류 규칙 · 자동 수리가 닿는 거리 (칸, 자동화 센터 · 정비 공창 둘레 — 사용자 결정 2026-11-30 "둘레 6칸 + AI 중추 가동 = 정거장 전체").</summary>
        public const int AutomationReach = 6;
        /// <summary>⑨ 가동 중이면 정거장 전체로 닿게 하는 모듈 (설계 2-5 "AI 중추 = 범위 정거장 전체").</summary>
        public const string AutomationHub = "MD_Evo_AICore";

        /// <summary>해 봄으로 켜지는 것도 줄 레벨을 기다리는지 (사용자 결정 2026-11-30 "해 봤지만 그 분야 레벨이 줄 전이면 레벨에 닿을 때 켜짐" = 켬, 설정 SO 값).</summary>
        public const bool ExperienceWaitsForRow = true;

        /// <summary>⑩-1 무료 몫: 연구소가 쉬면 알림 칩이 생기는 등급 (설계 2-6 표 "소형: 연구소가 놀면 알림 칩" — 1 = 소형, 설정 SO 값).</summary>
        public const int IdleLabNoticeGrade = 1;

        /// <summary>⑩-2 무료 몫: 방 상태 화면 "사고 잦음" 칩이 생기는 등급 (설계 2-6 표 "중형: 방 상태 화면에 사고 잦음 칩" — 2 = 중형, 설정 SO 값).</summary>
        public const int IncidentNoticeGrade = Mid;

        /// <summary>⑩-3 무료 몫: HUD 파손 목록 (한눈에 + 우선 수리)이 생기는 등급 (설계 2-6 표 "중형: 파손 목록 한눈에 + 우선 수리" — 2 = 중형, 설정 SO 값).</summary>
        public const int RepairListGrade = Mid;

        /// <summary>
        /// ⑩-4 무료 몫: 자원 창 전력 줄을 눌러 "전력이 모자랄 때 끄는 차례"를 고르는 카드가 생기는 등급 (설계 2-6 표 "중형: 부족할 때 끄는 순서를 손으로 정함" — 2 = 중형, 설정 SO 값).
        /// 미리 보는 초 · 다시 켜는 기준 · 배터리 남김 · 추세 · 알림 간격은 설정 기본값 그대로.
        /// </summary>
        public const int PowerOrderGrade = Mid;

        /// <summary>
        /// ⑩-5 무료 몫: 자원 창 인구 줄 끝에 다음 이민선까지 남은 시간이 생기는 등급 (설계 2-6 표 "도시: 다음 이민선 남은 시간" — 4 = 도시, 설정 SO 값).
        /// 정시 운행의 도착 전 알림 초는 설정 기본값 (30초) 그대로.
        /// </summary>
        public const int ImmigrationForecastGrade = City;

        /// <summary>
        /// ⑩-7 무료 몫: 포탑 · 방어망이 지금 노리는 대상 (포탑 정보 창 "노림" 줄 · 습격 창 "포탑 반격 노림" 줄)이 생기는 등급 (설계 2-6 표 "대륙: 포탑 · 방어망이 지금 노리는 대상 표시" — 6 = 대륙, 설정 SO 값).
        /// </summary>
        public const int DefenseTargetGrade = Continent;

        /// <summary>
        /// ⑩-8 정거장 행사를 열 수 있는 명소 (CONNECT R14 "바깥 연출이 이미 있는 체험 모듈만 (드론 라이트 쇼 · 폭죽)" · 대가 예 "드론 정비창 = 수리 슬롯 ↓, 요새 포대 = 방어 빔"):
        /// 2단계 드론 정비창 (옥상 드론 쇼 DroneShowFx · 내부 = 드론 쇼 관람) · 2단계 요새 포대 (박격포대 불꽃 FireworkFx · 내부 = 폭죽놀이 직관). 설정 SO 목록 (Data/Modules/Evolved의 에셋 이름).
        /// 비용 · 길이 · 만족도 · 상한 · 다시 열기까지 · 파업 경고 늘림 · 축제 배율은 설정 기본값 그대로 (두 판 공통).
        /// </summary>
        public static readonly string[] EventVenues = { "MD_Evo_DroneDepot", "MD_Evo_Fortress" };

        /// <summary>⑩-8 시행 중이면 행사를 다시 열기까지가 짧아지는 정책 (R14 "축제 문화와는 대기 시간만 잇는다" — 효과는 겹쳐 쌓지 않음, 설정 SO 값).</summary>
        public const string EventFestivalPolicy = "Assets/_Project/Data/Policies/PO_FestivalCulture.asset";

        /// <summary>구간 표 (2-3 "바깥 비용 가안 (구간별 고정)" + "구간 → 줄"). 산소 · 물 · 금속 · 전력 · 초.</summary>
        public static readonly (int Grade, int Row, float Oxygen, float Water, float Metal, float Power, float Duration)[] Brackets =
        {
            (Mid, 3, 60f, 60f, 120f, 10f, 150f),
            (City, 5, 80f, 80f, 200f, 14f, 180f),       // = 폐쇄 순환 · 공공 복지 (둘은 에셋 값 그대로 — 구간 없음)
            (Continent, 7, 120f, 120f, 320f, 20f, 240f), // = 심우주 청취 (에셋 값 그대로)
            (Planet, 8, 160f, 160f, 420f, 26f, 300f),
        };

        /// <summary>연계 연구 하나의 정의 (2-3 표 한 줄).</summary>
        public sealed class Def
        {
            public string File, Name;
            public ResearchCategory Category;
            public LinkedResearchKind Kind;
            /// <summary>모듈 가동형: Data/Modules/Evolved의 에셋 이름.</summary>
            public string Module;
            /// <summary>해 봄형: 기록 키 (쉼표 = 모두) · 키마다 횟수 · 조건 글.</summary>
            public string Key, Condition;
            public int Count = 1;
            public int Bracket = Mid;
            /// <summary>⑨ 줄 (0 = 자동, 자동화 줄 = 1 = 정비 자동화를 마친 뒤).</summary>
            public int Row;
            public string Description;
            public ResearchModifier[] Modifiers;
            /// <summary>⑩-8 계통 모듈 (Data/Modules/Evolved의 에셋 이름 — 필요 모듈 대신 가동 중이어도 됨). 없으면 null.</summary>
            public string[] Line;
            /// <summary>⑩-8 선행 연계 연구 (에셋 이름 — 마친 뒤 시작). 없으면 null.</summary>
            public string After;
            /// <summary>⑪-1 필요 모듈 가동 수 (0 · 1 = 하나라도, 항로 개설 = 통신 중계소 3).</summary>
            public int ModuleCount;
            /// <summary>⑪-1 아직 기능이 없는 자리 (빈자리로 그림 · 연구 · 효과 없음 — 방어 편대 · 근접 방어).</summary>
            public bool ComingSoon;
        }

        /// <summary>첫 묶음 8개 (2-3 표의 중형 열).</summary>
        public static readonly Def[] Defs =
        {
            new Def
            {
                File = "LR_FieldManual", Name = "현장 교범", Category = ResearchCategory.Maintenance, Kind = LinkedResearchKind.Experience,
                Key = ExperienceKeys.FieldRepair, Condition = "내부에서 현장 긴급 수리 1회",
                Description = "바깥에서 원격 현장 수리 (현장 수리와 같은 효과 · 다시 쓰기까지 90초)", // ⑩-6 (2026-11-30) "(준비 중)"을 뗌 — 90초 = 연구 확장 설정 기본값 (RemoteRepairCooldown)
                Modifiers = new[] { M(ResearchStat.RemoteFieldRepair, 1f) },
            },
            new Def
            {
                File = "LR_IncidentDrill", Name = "사고 대응 훈련", Category = ResearchCategory.Maintenance, Kind = LinkedResearchKind.Experience,
                Key = string.Join(",", ExperienceKeys.Incident(IncidentKind.Leak), ExperienceKeys.Incident(IncidentKind.Breaker),
                    ExperienceKeys.Incident(IncidentKind.Fire), ExperienceKeys.Incident(IncidentKind.Filter)),
                Condition = "내부 기본 사고 네 종류 (누출 · 차단기 · 화재 · 환기) 각 1회 처리",
                Description = "방 상태 화면에 다음 사고 종류 아이콘 + 남은 시간", // ⑩-2 (2026-11-30) "(준비 중)"을 뗌
                Modifiers = new[] { M(ResearchStat.IncidentForecast, 1f) },
            },
            new Def
            {
                File = "LR_CounselDesk", Name = "상담 창구", Category = ResearchCategory.Habitation, Kind = LinkedResearchKind.Experience,
                Key = ExperienceKeys.Request, Condition = "내부에서 주민 요청 1회 들어주기",
                Description = "주민 명단에 불만 원인 아이콘",
                Modifiers = new[] { M(ResearchStat.ResidentComplaintCause, 1f) },
            },
            new Def
            {
                File = "LR_Prospecting", Name = "탐광", Category = ResearchCategory.Production, Kind = LinkedResearchKind.Experience,
                Key = ExperienceKeys.VeinExhausted, Condition = "광맥 하나를 다 캐기",
                Description = "광맥을 다 캔 뒤 새 신호까지 5분 → 3분",
                Modifiers = new[] { M(ResearchStat.VeinRespawnDelay, 180f) },
            },
            new Def
            {
                File = "LR_EmergencyLink", Name = "비상 연결", Category = ResearchCategory.Construction, Kind = LinkedResearchKind.Experience,
                Key = ExperienceKeys.BranchCut, Condition = "가동 중인 모듈이 끊겨 멈춰 보기",
                Description = "가지가 끊겨도 끊긴 쪽 모듈이 30초 동안 가동을 이어 감",
                Modifiers = new[] { M(ResearchStat.DisconnectGrace, 30f) },
            },
            new Def
            {
                File = "LR_MaterialRecovery", Name = "자재 회수", Category = ResearchCategory.Construction, Kind = LinkedResearchKind.Module,
                Module = "MD_Evo_MaterialReclaimer",
                Description = "자재 재생 플랜트가 철거 자재를 되살려 철거 환급 +10%p (최대 90%) · 재건축 비용 -10%p",
                Modifiers = new[] { M(ResearchStat.DemolishRefundExtra, 0.1f), M(ResearchStat.RebuildCostExtra, -0.1f) },
            },
            new Def
            {
                File = "LR_CoolingLoop", Name = "냉각 순환", Category = ResearchCategory.Energy, Kind = LinkedResearchKind.Module,
                Module = "MD_Evo_FusionStation",
                Description = "융합 발전소의 냉각수를 정거장 전체로 돌려 모든 모듈의 발열 -25%",
                Modifiers = new[] { M(ResearchStat.HeatOutputMultiplier, 0.75f) },
            },
            new Def
            {
                File = "LR_OrbitWatch", Name = "궤도 감시", Category = ResearchCategory.Defense, Kind = LinkedResearchKind.Module,
                Module = "MD_Evo_ShieldMatrix",
                Description = "실드 매트릭스가 궤도를 늘 살펴 운석 · 태양 폭풍 예보 +20초",
                Modifiers = new[] { M(ResearchStat.EarlyWarningExtra, 20f) },
            },
        };

        /// <summary>
        /// ⑨ 자동화 줄 연계 연구 셋 (설계 2-5: ① 정비 자동화 → ② 정비 규칙 확장 → ③ 자동 수리 → ④ 학습 경로, 이 순서 = 줄 칸 순서).
        /// 학습 경로 = 해 봄형 + 처리 모듈 (AI 중추 — 설계 2-3 "효과가 자동 처리면 그 처리를 하는 모듈이 가동 중일 때만"), 기록 = 뇌 미로 · 시냅스 둘 다 각 1회 (사용자 결정 2026-11-30, 쉼표 = 모두).
        /// </summary>
        public static readonly Def[] AutomationDefs =
        {
            new Def
            {
                File = "LR_AutoRuleExpansion", Name = "정비 규칙 확장", Category = ResearchCategory.Automation, Kind = LinkedResearchKind.Module,
                Module = "MD_Evo_AutomationCenter", Bracket = Mid, Row = 1,
                Description = "자동화 센터가 정비 규칙을 나눠 맡아 규칙 1 → 3칸 · 모듈 분류마다 다른 기준 (센터 둘레 · AI 중추가 있으면 정거장 전체, 자동화 줄 1번 칸에서 정함)",
                Modifiers = new[] { M(ResearchStat.AutomationRuleSlots, 2f) },
            },
            new Def
            {
                File = "LR_AutoRepair", Name = "자동 수리", Category = ResearchCategory.Automation, Kind = LinkedResearchKind.Module,
                Module = "MD_Evo_MaintenanceWorks", Bracket = Mid, Row = 1,
                Description = "정비 공창 둘레의 파손을 수리 대기열에 저절로 등록 · 자원 보호선은 지킴 (AI 중추가 있으면 정거장 전체, 켜고 끄기는 자동화 줄 1번 칸)",
                Modifiers = new[] { M(ResearchStat.AutoRepair, 1f) },
            },
            new Def
            {
                File = "LR_LearningPath", Name = "학습 경로", Category = ResearchCategory.Automation, Kind = LinkedResearchKind.Experience,
                Key = string.Join(",", ExperienceKeys.Game("maze-run"), ExperienceKeys.Game("synapse")), Condition = "AI 중추에서 뇌 미로 · 시냅스 각 1회",
                Module = "MD_Evo_AICore", Bracket = Continent, Row = 1,
                Description = "AI 중추가 연구 순서를 익혀 연구 대기열 3칸 · AI 중추가 가동 중일 때 돎", // ⑩-1 (2026-11-30) "(준비 중)"을 뗌 — 규칙 설명은 익힌 뒤 ④ 칸 카드 목록 머리 (카드를 짧게)
                Modifiers = new[] { M(ResearchStat.ResearchQueueSlots, 3f) },
            },
        };

        /// <summary>
        /// 연구 화면 ⑩ 새 기능 연계 (2-3 표에서 "새 기능"인 것 — 기능이 생긴 차례대로 덧붙임): ⑩-3 수리 순서 = 유지보수 Lv.7 줄 (구간 대륙) · 해 봄 = 수리 사령부 미니게임
        /// "드론 순서 기억하기" 1회 (<c>InteriorDroneMemory</c>가 남기는 키 game:drone-memory) · 효과 = 수리 대기열 · 자동 수리가 고른 순서 규칙을 따름.
        /// ⑩-5 정시 운행 = 건설 Lv.7 줄 (구간 대륙) · 해 봄 = 궤도 도시 미니게임 "궤도열차를 정지선에 맞춰 멈추기" 1회 (<c>InteriorOrbitTrain</c>이 남기는 키 game:orbit-train) ·
        /// 효과 = 이민선 예보에 승객 수 · 특성까지 + 도착 전 알림 카드 (무료 몫 = 도시부터 남은 시간만).
        /// ⑩-7 요격 교범 = 방어 Lv.7 줄 (구간 대륙) · 해 봄 = 궤도 방어망 미니게임 "별똥별 막기" 1회 (<c>InteriorStarfall</c>이 남기는 키 game:starfall) ·
        /// 효과 = 방어 목표 규칙 (큰 것 먼저 · 거주 쪽 먼저 · 기함 파츠 먼저 — 습격 반격 대상 · 튕김 · 장갑 격벽 끌어오기 차례, 무료 몫 = 대륙부터 지금 노리는 대상 표시).
        /// ⑩-8 명소 등록 = 거주환경 Lv.5 줄 (구간 도시) · 해 봄 = 2단계 탑승 체험 (관람차 · 회전목마 · 후룸 · 은하철도에 앉는 순간 남는 키 ride:2) 1회 ·
        /// 효과 = 탄 탈것 모듈 종류마다 이민선 승객 +1 (그 모듈이 가동 중일 때 · 최대 = 설정 4, 설계 2-3 "타 본 체험 모듈마다 이민선 승객 +1 (최대 +4)").
        /// ⑩-8 정거장 행사 = 거주환경 · 모듈 가동형 (문화 센터 · 계통 = 시민 회관) · 선행 = 명소 등록 · 구간 도시 · 줄 자동 (문화 센터 레시피 공개 = Lv.5) ·
        /// 효과 = 명소 (드론 정비창 · 요새 포대)에서 정거장 행사 (무료 몫 없음 — 설계 2-6 "명소 등록 → 정거장 행사", 2-3 "모듈: 문화 센터 계통 + 명소 등록").
        /// ⑪-1 남은 연계 넷 (2026-12-01, 2-3 표 그대로): 전문가 조합 = 거주환경 Lv.5 줄 (구간 도시) · 해 봄 = 직함 승진 3회 (명단이 남기는 키 promotion) ·
        /// 효과 = 직함 있는 직업 주민마다 집에서 가장 가까운 일터 (맞는 가동 중 모듈) 자신과 맞닿은 모듈이 직업 효과 50 % 더 (SpecialistGuild — 사용자 결정 2026-12-01 = 일터 둘레),
        /// 항로 개설 = 건설 Lv.8 줄 (구간 지구) · 모듈 가동형 (통신 중계소 3개 가동 — 기본 모듈 폴더) · 효과 = 화물선 간격 × 0.8 (금속 차례는 양도 × 0.8),
        /// 방어 편대 (방어 · 모듈: 조선소) · 근접 방어 (방어 · 해 봄: 침입 드론 직접 끔) = 준비 중 빈자리 (Lv.8 줄 · 효과 없음 — 외부 위협 2차 때 채움).
        /// </summary>
        public static readonly Def[] FeatureDefs =
        {
            new Def
            {
                File = "LR_RepairOrder", Name = "수리 순서", Category = ResearchCategory.Maintenance, Kind = LinkedResearchKind.Experience,
                Key = ExperienceKeys.Game("drone-memory"), Condition = "수리 사령부에서 드론 순서 기억하기 1회", Bracket = Continent,
                Description = "수리 대기열 다음 차례 · 자동 수리가 고른 순서를 따름 (확산 임박 · 코어 가까움 · 거주 먼저 중 하나, 마친 뒤 이 카드나 파손 목록에서 고름)", // 글꼴에 U+2014 없음
                Modifiers = new[] { M(ResearchStat.RepairPriorityRules, 1f) },
            },
            // ⑩-5 정시 운행 (2-3 표 "정시 운행 | 건설 (Lv.7) | 해 봄: 궤도열차 멈추기 1회 | 이민선 도착 예보 (승객 수 · 특성까지)") — InteriorOrbitTrain이 정지선 판정 때 남기는 키
            new Def
            {
                File = "LR_OnTimeService", Name = "정시 운행", Category = ResearchCategory.Construction, Kind = LinkedResearchKind.Experience,
                Key = ExperienceKeys.Game("orbit-train"), Condition = "궤도 도시에서 궤도열차를 정지선에 맞춰 멈추기 1회", Bracket = Continent,
                Description = "이민선 예보에 승객 수 · 특성까지 (자원 창 인구 줄 끝 · 마우스를 올리면 승객마다) · 도착 30초 전 알림 카드", // 글꼴에 U+2014 없음
                Modifiers = new[] { M(ResearchStat.ImmigrationForecast, 1f) },
            },
            // ⑩-7 요격 교범 (2-3 표 "요격 교범 | 방어 (Lv.7) | 해 봄: 별똥별 막기 1회 | 방어 목표 우선순위 규칙") — InteriorStarfall이 한 판을 마칠 때 남기는 키
            new Def
            {
                File = "LR_InterceptManual", Name = "요격 교범", Category = ResearchCategory.Defense, Kind = LinkedResearchKind.Experience,
                Key = ExperienceKeys.Game("starfall"), Condition = "궤도 방어망에서 별똥별 막기 1회", Bracket = Continent,
                Description = "포탑 · 방어망이 노리는 차례를 규칙으로 (큰 것 먼저 · 거주 쪽 먼저 · 기함 파츠 먼저 중 하나, 마친 뒤 이 카드에서 고름)", // 글꼴에 U+2014 없음
                Modifiers = new[] { M(ResearchStat.DefensePriorityRules, 1f) },
            },
            // ⑩-8 명소 등록 (2-3 표 "명소 등록 | 거주환경 (Lv.5) | 해 봄: 2단계 탑승 체험 1회" · 2-6 표 "정거장 행사 | 없음 | 명소 등록 → 정거장 행사") — 탑승 체험 넷이 앉는 순간 남기는 키
            new Def
            {
                File = "LR_LandmarkRegistry", Name = "명소 등록", Category = ResearchCategory.Habitation, Kind = LinkedResearchKind.Experience,
                Key = ExperienceKeys.Ride2, Condition = "2단계 탑승 체험 (관람차 · 회전목마 · 후룸 · 은하철도) 1회", Bracket = City,
                Description = "타 본 탈것 모듈 종류마다 이민선 승객 +1 (그 모듈이 가동 중일 때 · 최대 +4)", // 글꼴에 U+2014 없음 · 최대 = 설정 기본값 (RidePassengerMax)
                Modifiers = new[] { M(ResearchStat.ImmigrantPerRide, 1f) },
            },
            // ⑩-8 정거장 행사 (2-3 표 "정거장 행사 | 거주환경 (Lv.5) | 모듈: 문화 센터 계통 + 명소 등록 | R14") — 모듈 가동형 (문화 센터 · 시민 회관 중 하나 가동) · 명소 등록 뒤
            new Def
            {
                File = "LR_StationEvents", Name = "정거장 행사", Category = ResearchCategory.Habitation, Kind = LinkedResearchKind.Module,
                Module = "MD_Evo_CultureCenter", Line = new[] { "MD_Evo_CivicHall" }, After = "LR_LandmarkRegistry", Bracket = City, Row = 5, // 줄 = Lv.5 (설계 표 · 선행 명소 등록과 같은 줄 — 자동이면 문화 센터 레시피 공개 Lv.2라 선행보다 아래에 놓였음)
                Description = "명소 (드론 정비창 · 요새 포대) 정보 창에서 정거장 행사: 만족도 +4 · 2분 동안 상한 +8 · 그동안 그 모듈은 쉼 (예보 중에는 못 엶 · 다시 열기까지 6분)", // 글꼴에 U+2014 없음 · 수치 = 설정 기본값
                Modifiers = new[] { M(ResearchStat.StationEvents, 1f) },
            },
            // ⑪-1 전문가 조합 (2-3 표 "전문가 조합 | 거주환경 (Lv.5) | 해 봄: 직함 승진자 3명 | 직업 효과가 맞닿은 모듈에도 50 %") — 명단이 승진 때 남기는 키 (오른 주민마다 1)
            new Def
            {
                File = "LR_SpecialistGuild", Name = "전문가 조합", Category = ResearchCategory.Habitation, Kind = LinkedResearchKind.Experience,
                Key = ExperienceKeys.Promotion, Count = 3, Condition = "주민 직함 승진 3회 (선임 · 수석으로 오름)", Bracket = City,
                Description = "직함 (선임 · 수석)이 있는 기술자 · 원예가 · 정비공마다 집에서 가장 가까운 일터 (손상 통제실 계통 · 식량 모듈 · 정비 베이 계통)와 그 옆 모듈이 직업 효과를 50% 더 받음 (수리 시간 · 식량 생산 · 노후 속도)", // 글꼴에 U+2014 없음 · 사용자 결정 2026-12-01 = 일터 둘레
                Modifiers = new[] { M(ResearchStat.SpecialistAdjacentShare, 0.5f) },
            },
            // ⑪-1 항로 개설 (2-3 표 "항로 개설 | 건설 (Lv.8) | 모듈: 통신 중계소 3개 가동 | 화물 · 보급 간격 -20 % (화물선 금속 상한 안에서, R11)") — 모듈 가동형 · 가동 수 3
            new Def
            {
                File = "LR_TradeRoute", Name = "항로 개설", Category = ResearchCategory.Construction, Kind = LinkedResearchKind.Module,
                Module = "MD_CommRelay", ModuleCount = 3, Bracket = Planet, Row = 8, // 줄 = Lv.8 (설계 표 · 통신 중계소는 레시피가 없는 기본 모듈 — 줄을 정해 두어야 레벨 조건이 걸림)
                Description = "통신 중계소 3개가 항로를 열어 화물 터미널 화물선 간격 -20% (금속은 그만큼 적게 와서 시간당 그대로 · 보급선은 그대로)", // 글꼴에 U+2014 없음
                Modifiers = new[] { M(ResearchStat.CargoIntervalMultiplier, 0.8f) },
            },
            // ⑪-1 방어 편대 (2-3 표 "방어 편대 | 방어 (Lv.8) | 모듈: 조선소 | 외부 위협 2차 → 빈자리 (준비 중)") — 기능 없음, 빈자리로만 그림
            new Def
            {
                File = "LR_DefenseSquadron", Name = "방어 편대", Category = ResearchCategory.Defense, Kind = LinkedResearchKind.Module,
                Module = "MD_Evo_Shipyard", Bracket = Planet, Row = 8, // 외부 위협 2차 ③ (2026-12-07): 준비 중 풀림
                Description = "가동 중인 조선소 1동마다 방어 편대함 2척 (최대 3동 = 6척) · 습격 때 알아서 공격 · 3D 목표 고리를 눌러 집중 목표 · 잃은 배는 조선소가 다시 만듦",
                Modifiers = new ResearchModifier[0],
            },
            // ⑪-1 근접 방어 (2-3 표 "근접 방어 | 방어 (Lv.8) | 해 봄: 침입 드론 직접 끔 | 반격형 갈래 조건 → 빈자리 (준비 중)") — 기능 없음, 빈자리로만 그림 (기록 키는 이미 남음)
            new Def
            {
                File = "LR_CloseDefense", Name = "근접 방어", Category = ResearchCategory.Defense, Kind = LinkedResearchKind.Experience,
                Key = ExperienceKeys.DroneOff, Condition = "침입 드론을 직접 끄기 1회", Bracket = Planet, ComingSoon = true,
                Description = "방어 갈래 반격형의 조건 (외부 위협 2차와 함께 열림)",
                Modifiers = new ResearchModifier[0],
            },
        };

        /// <summary>⑩ 새 기능 연계 에셋 이름인지 (봇 · 시험).</summary>
        public static bool IsFeature(string assetName)
        {
            foreach (var def in FeatureDefs)
                if (def.File == assetName)
                    return true;
            return false;
        }

        /// <summary>⑨ 자동화 줄 에셋 이름인지 (봇 · 시험).</summary>
        public static bool IsAutomationRow(string assetName)
        {
            foreach (var def in AutomationDefs)
                if (def.File == assetName)
                    return true;
            return false;
        }

        [MenuItem("SpaceStation/Research/Setup Linked")]
        public static void Run()
        {
            var config = AssetDatabase.LoadAssetAtPath<ResearchExpansionConfig>(ConfigPath);
            if (config == null)
            {
                Debug.LogError("[LinkedResearchSetup] ResearchExpansionConfig 없음 — SpaceStation/Research/Setup Expansion 먼저");
                return;
            }
            config.EditorSetLinkedBrackets(CreateBrackets(), ExperienceWaitsForRow);

            var list = new List<LinkedResearchData>();
            foreach (var l in config.Linked)
                if (l != null && !IsFirstBatch(l.name) && !IsAutomationRow(l.name) && !IsFeature(l.name))
                    list.Add(l); // 기존 셋 (Setup Expansion) · 다른 것은 앞에 그대로
            var defs = new List<Def>(Defs);
            defs.AddRange(FeatureDefs); // ⑩ 새 기능 연계 (수리 순서 · 정시 운행 …) — 첫 묶음 다음
            defs.AddRange(AutomationDefs); // ⑨ 자동화 줄 셋은 맨 뒤 (줄 칸 순서 = 이 순서)
            foreach (var def in defs)
            {
                string path = $"{ResearchDir}/{def.File}.asset";
                var asset = AssetDatabase.LoadAssetAtPath<LinkedResearchData>(path);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<LinkedResearchData>();
                    AssetDatabase.CreateAsset(asset, path);
                }
                ModuleData module = null;
                if (!string.IsNullOrEmpty(def.Module)) // 모듈 가동형 · ⑨ 처리 모듈을 정한 해 봄형
                {
                    module = LoadModule(def.Module);
                    if (module == null)
                        Debug.LogWarning($"[LinkedResearchSetup] {def.File}: 필요 모듈 {def.Module} 없음");
                }
                Apply(asset, def, module);
                asset.EditorSetLine(LoadLine(def), LoadAfter(def)); // ⑩-8 계통 · 선행 (없으면 빈 목록 · null — 앞에 만든 에셋을 찾으므로 선행이 먼저 오게)
                EditorUtility.SetDirty(asset);
                list.Add(asset);
            }
            config.EditorSetLinked(list);
            var hub = AssetDatabase.LoadAssetAtPath<ModuleData>($"{EvolvedDir}/{AutomationHub}.asset");
            if (hub == null)
                Debug.LogWarning($"[LinkedResearchSetup] 자동화 정거장 전체 모듈 {AutomationHub} 없음");
            config.EditorSetAutomation(AutomationReach, hub); // ⑨
            config.EditorSetFreeGrades(IdleLabNoticeGrade); // ⑩-1 무료 몫 등급
            config.EditorSetIncidentNotice(IncidentNoticeGrade); // ⑩-2 무료 몫 등급 ("사고 잦음" 칩)
            config.EditorSetRepairList(RepairListGrade); // ⑩-3 무료 몫 등급 (HUD 파손 목록)
            config.EditorSetPowerOrder(PowerOrderGrade); // ⑩-4 무료 몫 등급 (전력이 모자랄 때 끄는 차례 카드)
            config.EditorSetImmigrationForecast(ImmigrationForecastGrade); // ⑩-5 무료 몫 등급 (자원 창 인구 줄 끝 다음 이민선)
            config.EditorSetDefenseTarget(DefenseTargetGrade); // ⑩-7 무료 몫 등급 (포탑 · 방어망이 지금 노리는 대상)
            config.EditorSetLandmarkEvents(LoadVenues(), LoadFestivalPolicy()); // ⑩-8 명소 · 축제 정책 (수치는 설정 기본값)
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            Debug.Log($"[LinkedResearchSetup] 연계 연구 첫 묶음 {Defs.Length}개 + 새 기능 {FeatureDefs.Length}개 + 자동화 줄 {AutomationDefs.Length}개 · 구간 표 {Brackets.Length}줄 · 목록 {list.Count}개 완료");
        }

        /// <summary>모듈 에셋 (진화 모듈 폴더 → 없으면 기본 모듈 폴더 — ⑪-1 항로 개설의 통신 중계소는 기본 모듈). 없으면 null.</summary>
        public static ModuleData LoadModule(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            return AssetDatabase.LoadAssetAtPath<ModuleData>($"{EvolvedDir}/{name}.asset")
                   ?? AssetDatabase.LoadAssetAtPath<ModuleData>($"{ModuleDir}/{name}.asset");
        }

        /// <summary>⑩-8 계통 모듈 에셋 (정의 차례, 없는 것은 경고하고 뺌).</summary>
        public static List<ModuleData> LoadLine(Def def)
        {
            var list = new List<ModuleData>();
            if (def.Line == null)
                return list;
            foreach (var name in def.Line)
            {
                var module = AssetDatabase.LoadAssetAtPath<ModuleData>($"{EvolvedDir}/{name}.asset");
                if (module != null)
                    list.Add(module);
                else
                    Debug.LogWarning($"[LinkedResearchSetup] {def.File}: 계통 모듈 {name} 없음");
            }
            return list;
        }

        /// <summary>⑩-8 선행 연계 연구 에셋 (없으면 null + 경고).</summary>
        public static LinkedResearchData LoadAfter(Def def)
        {
            if (string.IsNullOrEmpty(def.After))
                return null;
            var after = AssetDatabase.LoadAssetAtPath<LinkedResearchData>($"{ResearchDir}/{def.After}.asset");
            if (after == null)
                Debug.LogWarning($"[LinkedResearchSetup] {def.File}: 선행 연계 연구 {def.After} 없음");
            return after;
        }

        /// <summary>⑩-8 명소 모듈 에셋 (<see cref="EventVenues"/> 차례, 없는 것은 경고하고 뺌).</summary>
        public static List<ModuleData> LoadVenues()
        {
            var list = new List<ModuleData>();
            foreach (var name in EventVenues)
            {
                var module = AssetDatabase.LoadAssetAtPath<ModuleData>($"{EvolvedDir}/{name}.asset");
                if (module != null)
                    list.Add(module);
                else
                    Debug.LogWarning($"[LinkedResearchSetup] 정거장 행사 명소 {name} 없음");
            }
            return list;
        }

        /// <summary>⑩-8 축제 정책 에셋 (없으면 경고 · null = 배율 없음).</summary>
        public static PolicyData LoadFestivalPolicy()
        {
            var policy = AssetDatabase.LoadAssetAtPath<PolicyData>(EventFestivalPolicy);
            if (policy == null)
                Debug.LogWarning($"[LinkedResearchSetup] 축제 정책 {EventFestivalPolicy} 없음");
            return policy;
        }

        /// <summary>첫 묶음 에셋 이름인지 (봇 · 시험).</summary>
        public static bool IsFirstBatch(string assetName)
        {
            foreach (var def in Defs)
                if (def.File == assetName)
                    return true;
            return false;
        }

        /// <summary>구간 표 (시험은 저장하지 않은 설정에 같은 값을 넣어 검사).</summary>
        public static List<LinkedBracket> CreateBrackets()
        {
            var list = new List<LinkedBracket>();
            foreach (var b in Brackets)
            {
                list.Add(new LinkedBracket
                {
                    Grade = b.Grade, Row = b.Row, PowerDemand = b.Power, Duration = b.Duration,
                    StartCost = new List<ResourceAmount>
                    {
                        new ResourceAmount(ResourceType.Oxygen, b.Oxygen), new ResourceAmount(ResourceType.Water, b.Water), new ResourceAmount(ResourceType.Metal, b.Metal),
                    },
                });
            }
            return list;
        }

        /// <summary>정의를 에셋에 씀. 비용 · 전력 · 시간은 구간 표라 Level에는 설명 · 효과만 (Level의 비용 칸은 비워 둠).</summary>
        public static void Apply(LinkedResearchData asset, Def def, ModuleData module)
        {
            asset.EditorSet(def.Name, def.Category, module, new ResearchLevel
            {
                StartCost = new List<ResourceAmount>(),
                PowerDemand = 0f,
                Duration = 1f,
                Description = def.Description,
                Modifiers = new List<ResearchModifier>(def.Modifiers),
            });
            bool experience = def.Kind == LinkedResearchKind.Experience;
            asset.EditorSetLinkKind(def.Kind, experience ? def.Key : "", def.Count, experience ? def.Condition : "", def.Row, def.ComingSoon, def.Bracket); // ⑪-1 준비 중 (방어 편대 · 근접 방어)
            asset.EditorSetModuleCount(def.ModuleCount); // ⑪-1 가동 수 (0 · 1 = 하나라도)
        }

        /// <summary>저장하지 않은 첫 묶음 8개 (시험용, 다 쓰면 DestroyImmediate). 모듈 가동형의 모듈은 modules(이름)로 (없으면 null).</summary>
        public static List<LinkedResearchData> CreateInMemory(System.Func<string, ModuleData> modules = null) => CreateInMemory(Defs, modules);

        /// <summary>저장하지 않은 정의 목록 (⑨ 자동화 줄 셋 = <see cref="AutomationDefs"/>). 모듈을 정한 것은 modules(이름)로 (없으면 null).</summary>
        public static List<LinkedResearchData> CreateInMemory(IReadOnlyList<Def> defs, System.Func<string, ModuleData> modules = null)
        {
            var list = new List<LinkedResearchData>();
            foreach (var def in defs)
            {
                var l = ScriptableObject.CreateInstance<LinkedResearchData>();
                l.name = def.File;
                Apply(l, def, !string.IsNullOrEmpty(def.Module) && modules != null ? modules(def.Module) : null); // ⑪-1 가동 수 · 준비 중도 Apply가 씀
                var line = new List<ModuleData>();
                if (def.Line != null && modules != null)
                    foreach (var name in def.Line)
                        if (modules(name) is ModuleData m)
                            line.Add(m);
                var after = string.IsNullOrEmpty(def.After) ? null : list.Find(x => x.name == def.After); // ⑩-8 선행 = 이 목록 안 앞 정의
                l.EditorSetLine(line, after);
                list.Add(l);
            }
            return list;
        }

        private static ResearchModifier M(ResearchStat stat, float value) => new ResearchModifier { Stat = stat, Value = value };
    }
}
