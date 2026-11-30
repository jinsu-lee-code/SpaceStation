using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceStation.Data
{
    /// <summary>진화 단계 하나의 레시피 해금 연구 비용 (12-4).</summary>
    [Serializable]
    public sealed class RecipeResearchCost
    {
        [Tooltip("연구 시작 때 1회 (환급 없음)")]
        public List<ResourceAmount> StartCost = new List<ResourceAmount>();
        [Tooltip("연구 시작 때 쓰는 연구 포인트 (내부 보급 특별 상자)")]
        [Min(0)] public int ResearchPoints = 1;
        [Tooltip("연구 중 전력 수요 추가")]
        [Min(0f)] public float PowerDemand = 10f;
        [Tooltip("전력 100% 기준 소요 시간(초)")]
        [Min(1f)] public float Duration = 120f;
    }

    /// <summary>
    /// 연구 화면 ⑧ 연계 연구 구간 하나 (docs/DESIGN_research_screen.md 2-3 "구간 → 줄" · "바깥 비용 가안 (구간별 고정)", 사용자 결정 2026-11-29 Q12):
    /// 해 봄형을 해 보기 전에 시작할 때의 바깥 비용 (모듈 가동형도 구간이 있으면 같은 표) + 해 봄형이 서는 줄.
    /// </summary>
    [Serializable]
    public sealed class LinkedBracket
    {
        [Tooltip("구간 = 정거장 등급 인덱스 (2 = 중형 · 4 = 도시급 · 5 = 국가급 · 6 = 대륙급 · 7 = 지구급)")]
        [Min(0)] public int Grade;
        [Tooltip("해 봄형이 서는 기둥 줄 (Lv) = 레벨 상한 표에서 그 등급이 처음 필요한 레벨 (중형 3 · 도시 5 · 국가 6 · 대륙 7 · 지구 8)")]
        [Min(1)] public int Row = 3;
        [Tooltip("연구 시작 때 1회 (환급 없음 — 해 봄으로 켜지면 돌려받음)")]
        public List<ResourceAmount> StartCost = new List<ResourceAmount>();
        [Tooltip("연구 중 전력 수요 추가")]
        [Min(0f)] public float PowerDemand = 10f;
        [Tooltip("전력 100% 기준 소요 시간(초)")]
        [Min(1f)] public float Duration = 150f;
    }

    /// <summary>
    /// 12-4 연구 확장 (사용자 결정 2026-10-14, PHASESET E2, RESEARCH.md 10번, BALANCE 38번):
    /// - 카테고리 Lv.5~8(<see cref="ResearchCategoryData"/>에 레벨 추가)을 연구하면 그 분야 진화 레시피가 그림자로 공개 (Lv.(4 + 단계)).
    /// - 그림자 레시피는 레시피 연구 슬롯(연구소 계통 진화 모듈 <see cref="ModuleData.RecipeSlots"/>)에서 자원 + 연구 포인트로 해금.
    /// - 연계 연구(<see cref="LinkedResearchData"/>): 특정 상위 모듈이 가동 중일 때만 연구 · 효과 (일반 연구 슬롯을 씀).
    /// - 통합 연구(<see cref="BridgeResearchData"/>, 연구 화면 ①): 이웃 두 분야가 Lv.3 · Lv.6이면 1차 · 2차 (일반 연구 슬롯을 씀).
    /// - 연구 화면 ⑧ 연계 연구 구간 표 (<see cref="LinkedBracket"/>): 구간이 있는 연계 연구의 바깥 비용 · 해 봄형 줄. 비면 구간 없음 (지금과 같음).
    /// - 연구 화면 ⑨ 자동화 줄 닿는 거리 (<see cref="AutomationReach"/>, 0 = 정거장 전체) · 정거장 전체 모듈 (<see cref="AutomationHub"/>, AI 중추) — 읽는 곳 = AutomationSystem.
    /// - 연구 화면 ⑩ 새 기능 무료 몫이 생기는 등급 (U1 "틀 공통 · 얻는 법은 판마다"): ⑩-1 연구소가 쉬면 알림 칩 (<see cref="IdleLabNoticeGrade"/>, 기본 -1 = 없음 — 판의 Setup Linked 메뉴가 정함),
    ///   ⑩-2 방 상태 화면 "사고 잦음" 칩 (<see cref="IncidentNoticeGrade"/>, 기본 -1 = 없음) + 그 기준 무게 (<see cref="IncidentFrequentWeight"/>) · 다음 사고 예고 칩이 깜빡이는 남은 초
    ///   (<see cref="IncidentForecastBlinkSeconds"/>, 예고 = 사고 대응 훈련 연구) — 읽는 곳 = InteriorIncidentRules · InteriorStatusScreens.
    ///   ⑩-3 HUD 파손 목록 (<see cref="RepairListGrade"/>, 기본 -1 = 없음) + 깜빡이는 남은 초 (<see cref="RepairListBlinkSeconds"/>) · 보이는 줄 수 (<see cref="RepairListRows"/>)
    ///   — 읽는 곳 = RepairPriority · DamageListView (수리 순서 규칙 = 수리 순서 연구).
    /// 메뉴 SpaceStation/Research/Setup Expansion이 만든다 (구간 표 · 새 연계 연구는 판의 Setup Linked 메뉴).
    /// </summary>
    [CreateAssetMenu(menuName = "SpaceStation/Research Expansion Config", fileName = "ResearchExpansionConfig")]
    public sealed class ResearchExpansionConfig : ScriptableObject
    {
        [Tooltip("진화 단계(1부터)별 레시피 해금 연구 비용")]
        [SerializeField] private List<RecipeResearchCost> _stageCosts = new List<RecipeResearchCost>();
        [Tooltip("연계 연구 목록")]
        [SerializeField] private List<LinkedResearchData> _linked = new List<LinkedResearchData>();
        [Tooltip("통합 연구 (다리) 목록. 메뉴 SpaceStation/Research/Setup Bridges가 채움, 비면 다리 없음 (지금과 같음)")]
        [SerializeField] private List<BridgeResearchData> _bridges = new List<BridgeResearchData>();
        [Tooltip("카테고리 레벨이 (이 값 + 단계) 이상이면 그 분야 레시피가 그림자로 공개 (4 → 1단계 = Lv.5)")]
        [SerializeField, Min(0)] private int _shadowLevelOffset = 4;
        [Tooltip("연구 화면 ⑧ 연계 연구 구간 표 (등급마다 바깥 비용 · 해 봄형 줄, 설계 2-3). 판의 Setup Linked 메뉴가 채움")]
        [SerializeField] private List<LinkedBracket> _linkedBrackets = new List<LinkedBracket>();
        [Tooltip("연구 화면 ⑧ 해 봄으로 무료로 켜지는 것도 그 분야가 줄 레벨에 닿을 때까지 기다림 (끔 = 해 보면 레벨과 상관없이 바로 켜짐 — 기본, 숙제가 되지 않게 R12 조건 2)")]
        [SerializeField] private bool _experienceWaitsForRow;

        [Header("연구 화면 ⑨ 자동화 줄 (2026-11-30, 설계 2-5 · SPLIT 3-1 U3 \"범위 = 반경 / 정거장 전체\")")]
        [Tooltip("정비 규칙 확장 (분류 규칙) · 자동 수리가 닿는 거리 (칸, 그 연구의 필요 모듈 둘레 — 가로 · 세로 · 높이 각각). 0 = 정거장 전체 (기본, 정비 규칙 1과 같음)")]
        [SerializeField, Min(0)] private int _automationReach;
        [Tooltip("이 모듈이 가동 중이면 닿는 거리와 상관없이 정거장 전체 (AI 중추). 비면 없음")]
        [SerializeField] private ModuleData _automationHub;

        [Header("연구 화면 ⑩ 새 기능 무료 몫 (등급, 2026-11-30 설계 2-6 · SPLIT 3-1 U1 \"얻는 법은 판마다\")")]
        [Tooltip("⑩-1 연구소가 쉬면 알림 칩 (HUD)이 생기는 등급 인덱스 (한 번 닿은 가장 높은 등급 기준 — 1 = 소형). -1 = 없음 (기본 — 지금처럼 추적기 \"시작 가능 N\" 줄만)")]
        [SerializeField, Min(-1)] private int _idleLabNoticeGrade = -1;
        [Tooltip("⑩-2 방 상태 화면 \"사고 잦음\" 칩이 생기는 등급 인덱스 (한 번 닿은 가장 높은 등급 기준 — 2 = 중형). -1 = 없음 (기본 — 지금 칩 그대로)")]
        [SerializeField, Min(-1)] private int _incidentNoticeGrade = -1;
        [Tooltip("⑩-3 HUD 파손 목록 (왼쪽 위 추적기 아래 칩 → 펼치면 모듈 · 파괴까지 · 수리 중 / 대기 순번 · [우선] [수리])이 생기는 등급 인덱스 (한 번 닿은 가장 높은 등급 기준 — 2 = 중형). -1 = 없음 (기본 — 지금 그대로)")]
        [SerializeField, Min(-1)] private int _repairListGrade = -1;

        [Header("연구 화면 ⑩-2 다음 위험 예고 (2026-11-30, 설계 2-6 · 2-3 사고 대응 훈련)")]
        [Tooltip("\"사고 잦음\" 기준: 그 방에서 사고 종류가 뽑힐 무게가 이 값 이상인 종류가 있으면 칩 (보통 = 1, 환기 경보가 잦은 방 · 과열 방 화재 · 배전 범위 밖 차단기 = 2)")]
        [SerializeField, Min(1f)] private float _incidentFrequentWeight = 2f;
        [Tooltip("다음 사고 예고 칩 (사고 대응 훈련)이 깜빡이기 시작하는 남은 초 (밝기 깜빡임 — 색이 아니라). 0 = 깜빡이지 않음")]
        [SerializeField, Min(0f)] private float _incidentForecastBlinkSeconds = 10f;

        [Header("연구 화면 ⑩-3 수리 자동 우선순위 (2026-11-30, 설계 2-6 · 2-3 수리 순서)")]
        [Tooltip("파손 목록에서 파괴까지 남은 초가 이 값 이하인 줄은 깜빡임 + 경고 아이콘 + 굵게 (밝기 — 색이 아니라). 0 = 깜빡이지 않음")]
        [SerializeField, Min(0f)] private float _repairListBlinkSeconds = 30f;
        [Tooltip("파손 목록에 보이는 줄 수 (넘치면 \"외 N곳\" 한 줄)")]
        [SerializeField, Min(1)] private int _repairListRows = 6;

        public IReadOnlyList<LinkedResearchData> Linked => _linked;
        public IReadOnlyList<BridgeResearchData> Bridges => _bridges;
        public int ShadowLevelOffset => _shadowLevelOffset;
        public IReadOnlyList<LinkedBracket> LinkedBrackets => _linkedBrackets;
        public bool ExperienceWaitsForRow => _experienceWaitsForRow;
        /// <summary>⑨ 분류 규칙 · 자동 수리가 닿는 거리 (칸, 0 = 정거장 전체).</summary>
        public int AutomationReach => _automationReach;
        /// <summary>⑨ 가동 중이면 정거장 전체로 닿게 하는 모듈 (AI 중추, null = 없음).</summary>
        public ModuleData AutomationHub => _automationHub;
        /// <summary>⑩-1 연구소가 쉬면 알림 칩이 생기는 등급 인덱스 (-1 = 없음).</summary>
        public int IdleLabNoticeGrade => _idleLabNoticeGrade;
        /// <summary>⑩-2 방 상태 화면 "사고 잦음" 칩이 생기는 등급 인덱스 (-1 = 없음).</summary>
        public int IncidentNoticeGrade => _incidentNoticeGrade;
        /// <summary>⑩-2 "사고 잦음" 기준 무게 (그 방에서 뽑힐 무게가 이 값 이상인 종류, 보통 = 1).</summary>
        public float IncidentFrequentWeight => _incidentFrequentWeight;
        /// <summary>⑩-2 다음 사고 예고 칩이 깜빡이기 시작하는 남은 초 (0 = 깜빡이지 않음).</summary>
        public float IncidentForecastBlinkSeconds => _incidentForecastBlinkSeconds;
        /// <summary>⑩-3 HUD 파손 목록이 생기는 등급 인덱스 (-1 = 없음).</summary>
        public int RepairListGrade => _repairListGrade;
        /// <summary>⑩-3 파손 목록 줄이 깜빡이기 시작하는 파괴까지 남은 초 (0 = 깜빡이지 않음).</summary>
        public float RepairListBlinkSeconds => _repairListBlinkSeconds;
        /// <summary>⑩-3 파손 목록에 보이는 줄 수 (1 이상).</summary>
        public int RepairListRows => Mathf.Max(1, _repairListRows);

        /// <summary>그 구간 (정거장 등급 인덱스)의 표 한 줄. 없거나 0이면 null.</summary>
        public LinkedBracket BracketFor(int grade)
        {
            if (grade <= 0)
                return null;
            foreach (var b in _linkedBrackets)
                if (b != null && b.Grade == grade)
                    return b;
            return null;
        }

        public RecipeResearchCost CostFor(int stage)
        {
            if (_stageCosts.Count == 0)
                return new RecipeResearchCost();
            return _stageCosts[Mathf.Clamp(stage - 1, 0, _stageCosts.Count - 1)];
        }

#if UNITY_EDITOR
        public void EditorSet(List<RecipeResearchCost> costs, List<LinkedResearchData> linked)
        {
            _stageCosts = costs;
            _linked = linked;
        }

        /// <summary>통합 연구 목록만 바꿈 (Setup Expansion을 다시 실행해도 다리는 그대로).</summary>
        public void EditorSetBridges(List<BridgeResearchData> bridges)
        {
            _bridges = bridges;
        }

        /// <summary>연구 화면 ⑧ 연계 연구 목록만 바꿈 (Setup Linked가 기존 셋 뒤에 새 연계 연구를 붙일 때).</summary>
        public void EditorSetLinked(List<LinkedResearchData> linked)
        {
            _linked = linked;
        }

        /// <summary>연구 화면 ⑧ 연계 연구 구간 표 · 해 봄 대기 여부만 바꿈.</summary>
        public void EditorSetLinkedBrackets(List<LinkedBracket> brackets, bool experienceWaitsForRow)
        {
            _linkedBrackets = brackets;
            _experienceWaitsForRow = experienceWaitsForRow;
        }

        /// <summary>연구 화면 ⑨ 자동화 줄 닿는 거리 · 정거장 전체 모듈만 바꿈.</summary>
        public void EditorSetAutomation(int reach, ModuleData hub)
        {
            _automationReach = Mathf.Max(0, reach);
            _automationHub = hub;
        }

        /// <summary>연구 화면 ⑩ 새 기능 무료 몫 등급만 바꿈 (⑩-1 연구소가 쉬면 알림 칩, -1 = 없음).</summary>
        public void EditorSetFreeGrades(int idleLabNotice)
        {
            _idleLabNoticeGrade = Mathf.Max(-1, idleLabNotice);
        }

        /// <summary>연구 화면 ⑩-2 "사고 잦음" 칩 등급만 바꿈 (-1 = 없음). 기준 무게 · 깜빡임 초는 그대로 (기본값 = 두 판 공통).</summary>
        public void EditorSetIncidentNotice(int grade)
        {
            _incidentNoticeGrade = Mathf.Max(-1, grade);
        }

        /// <summary>연구 화면 ⑩-2 "사고 잦음" 기준 무게 · 예고 깜빡임 초 (시험 · 판 메뉴용).</summary>
        public void EditorSetIncidentForecast(float frequentWeight, float blinkSeconds)
        {
            _incidentFrequentWeight = Mathf.Max(1f, frequentWeight);
            _incidentForecastBlinkSeconds = Mathf.Max(0f, blinkSeconds);
        }

        /// <summary>연구 화면 ⑩-3 HUD 파손 목록 등급만 바꿈 (-1 = 없음). 깜빡임 초 · 줄 수는 그대로 (기본값 = 두 판 공통).</summary>
        public void EditorSetRepairList(int grade)
        {
            _repairListGrade = Mathf.Max(-1, grade);
        }

        /// <summary>연구 화면 ⑩-3 파손 목록 깜빡임 초 · 줄 수 (시험 · 판 메뉴용).</summary>
        public void EditorSetRepairListLook(float blinkSeconds, int rows)
        {
            _repairListBlinkSeconds = Mathf.Max(0f, blinkSeconds);
            _repairListRows = Mathf.Max(1, rows);
        }
#endif
    }
}
