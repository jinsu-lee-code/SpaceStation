using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceStation.Data
{
    /// <summary>연계 연구가 열리는 방식 (연구 화면 ⑧, docs/DESIGN_research_screen.md 2-3). 에셋에 정수로 저장 — 끝에만 덧붙임.</summary>
    public enum LinkedResearchKind
    {
        /// <summary>모듈 가동형 (12-4 그대로): 필요한 상위 모듈이 가동 중일 때만 연구 · 효과.</summary>
        Module = 0,
        /// <summary>해 봄형 (R3 지름길, 사용자 결정 2026-11-29 Q12): 해 보면 무료로 바로 켜짐, 안 해 봤으면 바깥 비용 + 시간. 효과는 켜지면 늘.</summary>
        Experience = 1,
    }

    /// <summary>
    /// 12-4 연계 연구 (사용자 결정 2026-10-14): 필요한 상위(진화) 모듈이 가동 중일 때만 연구할 수 있는 1회 연구.
    /// 효과(<see cref="ResearchLevel.Modifiers"/>)도 그 모듈이 가동 중일 때만 (잃으면 꺼지고, 다시 지으면 켜짐).
    /// 일반 연구 슬롯(연구소)을 쓰고, 비용 · 전력 · 시간은 <see cref="Level"/>.
    /// 연구 화면 ⑧ (2026-11-30, 설계 2-3): 종류 · 해 봄 키 · 줄 · 준비 중 · 구간 칸을 더함 — 옛 에셋 (칸 없음) = 모듈 가동형 · 줄 자동 · 구간 없음 (지금과 같음).
    /// - 해 봄형: 해 봄 기록 (<c>ExperienceLog</c>)의 키가 필요 횟수에 닿으면 무료 · 바로 켜짐 + 알림, 그 전엔 바깥 비용 (구간 표) + 시간 + 일반 연구소 슬롯, 분야가 줄 레벨에 닿아야 시작.
    /// - 구간 (<see cref="Bracket"/>)이 있으면 비용 · 전력 · 시간은 <see cref="ResearchExpansionConfig"/>의 구간 표 (모듈 가동형도 같은 표), 없으면 <see cref="Level"/> 그대로.
    /// - 준비 중 (<see cref="ComingSoon"/>) = 연구 · 효과 없음 (화면은 빈자리로 그림, 시작 불가).
    /// - 연구 화면 ⑩-8: 계통 모듈 (<see cref="LineModules"/> — 필요 모듈 대신 가동 중이어도 됨) · 선행 연계 연구 (<see cref="AfterLinked"/> — 마친 뒤 시작). 옛 에셋 = 비어 있음 (지금과 같음).
    /// - 연구 화면 ⑪-1: 필요 모듈 가동 수 (<see cref="ModuleCount"/> — 필요 모듈 · 계통을 합쳐 그 수만큼 가동 중이어야 연구 · 효과). 옛 에셋 = 1 (지금과 같음).
    /// </summary>
    [CreateAssetMenu(menuName = "SpaceStation/Linked Research", fileName = "LR_New")]
    public sealed class LinkedResearchData : ScriptableObject
    {
        [SerializeField] private string _displayName = "연계 연구";
        [Tooltip("연구 창에서 이 카테고리 카드 아래에 보임")]
        [SerializeField] private ResearchCategory _category;
        [Tooltip("모듈 가동형: 이 모듈이 하나라도 가동 중이어야 연구 · 효과 (해 봄형은 쓰지 않음)")]
        [SerializeField] private ModuleData _requiredModule;
        [Tooltip("효과 (Modifiers) · 설명. 구간이 없으면 비용 · 전력 · 시간도 여기 (구간이 있으면 구간 표)")]
        [SerializeField] private ResearchLevel _level = new ResearchLevel();

        [Header("연구 화면 ⑧ (2026-11-30, 설계 2-3)")]
        [Tooltip("모듈 가동형 (옛 에셋 기본) / 해 봄형")]
        [SerializeField] private LinkedResearchKind _kind = LinkedResearchKind.Module;
        [Tooltip("해 봄형: 해 봄 기록 키 (설계 2-4, 예 field-repair). 쉼표로 여러 개 = 모두 해 봐야 함 (예 incident:leak,incident:fire)")]
        [SerializeField] private string _experienceKey = "";
        [Tooltip("해 봄형: 키마다 필요한 횟수 (Q12 = 1)")]
        [SerializeField, Min(1)] private int _experienceCount = 1;
        [Tooltip("해 봄형: 조건 글 (카드 · 옛 창, 예 \"내부에서 현장 긴급 수리 1회\")")]
        [SerializeField] private string _experienceText = "";
        [Tooltip("기둥 줄 (Lv). 0 = 자동: 모듈 가동형 = 그 모듈 레시피의 공개 레벨, 해 봄형 = 구간 표의 줄")]
        [SerializeField, Min(0)] private int _row;
        [Tooltip("아직 기능이 없는 자리 (빈자리로 그림, 연구 · 효과 없음)")]
        [SerializeField] private bool _comingSoon;
        [Tooltip("구간 = 정거장 등급 인덱스 (2 = 중형 · 4 = 도시급 · 5 = 국가급 · 6 = 대륙급 · 7 = 지구급). 0 = 없음 → 비용 · 전력 · 시간은 Level 그대로 (옛 연계 연구 셋)")]
        [SerializeField, Min(0)] private int _bracket;

        [Header("연구 화면 ⑩-8 (2026-11-30, 설계 2-3 \"정거장 행사 | 모듈: 문화 센터 계통 + 명소 등록\")")]
        [Tooltip("계통: 필요 모듈 대신 이 모듈 가운데 하나가 가동 중이어도 됨 (예 문화 센터 → 시민 회관 — 합성해도 효과가 이어짐). 비면 필요 모듈만 (옛 에셋 = 지금 그대로)")]
        [SerializeField] private List<ModuleData> _lineModules = new List<ModuleData>();
        [Tooltip("선행: 이 연계 연구를 마친 뒤에 시작할 수 있음 (예 정거장 행사 = 명소 등록 뒤). 비면 없음 (옛 에셋 = 지금 그대로)")]
        [SerializeField] private LinkedResearchData _afterLinked;

        [Header("연구 화면 ⑪-1 (2026-12-01, 설계 2-3 \"항로 개설 | 모듈: 통신 중계소 3개 가동\")")]
        [Tooltip("필요 모듈 (계통 포함)이 몇 개 가동 중이어야 하는지. 1 = 하나라도 (옛 에셋 = 지금 그대로)")]
        [SerializeField, Min(1)] private int _moduleCount = 1;

        [NonSerialized] private string _parsedFrom;
        [NonSerialized] private readonly List<string> _parsedKeys = new List<string>();

        public string DisplayName => _displayName;
        public ResearchCategory Category => _category;
        public ModuleData RequiredModule => _requiredModule;
        public ResearchLevel Level => _level;
        public LinkedResearchKind Kind => _kind;
        public bool IsExperience => _kind == LinkedResearchKind.Experience;
        /// <summary>해 봄 기록 키 원문 (쉼표로 여러 개).</summary>
        public string ExperienceKey => _experienceKey ?? "";
        public int ExperienceCount => Math.Max(1, _experienceCount);
        public string ExperienceText => _experienceText ?? "";
        /// <summary>정해 둔 줄 (0 = 자동 — 실제 줄은 <c>ResearchExpansionSystem.RowOf</c>).</summary>
        public int Row => _row;
        public bool ComingSoon => _comingSoon;
        /// <summary>구간 (정거장 등급 인덱스, 0 = 없음).</summary>
        public int Bracket => _bracket;
        /// <summary>⑩-8 계통: 필요 모듈 대신 가동 중이어도 되는 모듈 (비면 필요 모듈만).</summary>
        public IReadOnlyList<ModuleData> LineModules => _lineModules;
        /// <summary>⑩-8 선행 연계 연구 (마친 뒤에 시작, null = 없음).</summary>
        public LinkedResearchData AfterLinked => _afterLinked;
        /// <summary>⑪-1 필요 모듈 (계통 포함) 가동 수 (1 = 하나라도 — 옛 에셋 그대로, 항로 개설 = 통신 중계소 3).</summary>
        public int ModuleCount => Math.Max(1, _moduleCount);

        /// <summary>그 모듈 종류가 필요 모듈 (또는 계통)인지.</summary>
        public bool AcceptsModule(ModuleData data)
        {
            if (data == null)
                return false;
            if (data == _requiredModule)
                return true;
            if (_lineModules != null)
                foreach (var m in _lineModules)
                    if (m == data)
                        return true;
            return false;
        }

        /// <summary>해 봄 기록 키 목록 (원문을 쉼표로 나눔, 빈 칸 · 앞뒤 공백 뺌). 해 봄형이 아니어도 원문대로.</summary>
        public IReadOnlyList<string> ExperienceKeyList
        {
            get
            {
                string source = ExperienceKey;
                if (_parsedFrom != source)
                {
                    _parsedFrom = source;
                    _parsedKeys.Clear();
                    foreach (var part in source.Split(','))
                    {
                        string k = part.Trim();
                        if (k.Length > 0)
                            _parsedKeys.Add(k);
                    }
                }
                return _parsedKeys;
            }
        }

#if UNITY_EDITOR
        public void EditorSet(string displayName, ResearchCategory category, ModuleData required, ResearchLevel level)
        {
            _displayName = displayName;
            _category = category;
            _requiredModule = required;
            _level = level;
        }

        /// <summary>연구 화면 ⑧ 칸 (종류 · 해 봄 키 · 횟수 · 조건 글 · 줄 · 준비 중 · 구간).</summary>
        public void EditorSetLinkKind(LinkedResearchKind kind, string experienceKey, int experienceCount, string experienceText, int row, bool comingSoon, int bracket)
        {
            _kind = kind;
            _experienceKey = experienceKey ?? "";
            _experienceCount = Math.Max(1, experienceCount);
            _experienceText = experienceText ?? "";
            _row = Math.Max(0, row);
            _comingSoon = comingSoon;
            _bracket = Math.Max(0, bracket);
            _parsedFrom = null;
        }

        /// <summary>연구 화면 ⑩-8 칸 (계통 모듈 · 선행 연계 연구, 없으면 빈 목록 · null).</summary>
        public void EditorSetLine(List<ModuleData> lineModules, LinkedResearchData afterLinked)
        {
            _lineModules = lineModules ?? new List<ModuleData>();
            _afterLinked = afterLinked;
        }

        /// <summary>연구 화면 ⑪-1 칸 (필요 모듈 가동 수, 1 아래는 1).</summary>
        public void EditorSetModuleCount(int count)
        {
            _moduleCount = Math.Max(1, count);
        }
#endif
    }
}
