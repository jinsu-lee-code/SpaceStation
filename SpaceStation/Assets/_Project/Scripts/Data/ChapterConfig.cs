using System.Collections.Generic;
using UnityEngine;

namespace SpaceStation.Data
{
    /// <summary>14-6 엔딩 세 갈래 (REDESIGN E1 · P3-3).</summary>
    public enum EndingBranch
    {
        /// <summary>번영한 새 지구</summary>
        Prosperous,
        /// <summary>상처 입은 새 지구</summary>
        Scarred,
        /// <summary>홀로 남은 코어 (마지막 위기에서 주민이 모두 떠남)</summary>
        Alone,
    }

    /// <summary>
    /// 13-1 장 목록 (1장부터 차례로, REDESIGN P1 · P3-2). 마지막 장의 전환이 끝나면 캠페인 끝
    /// (수직 단면은 3장 끝에 "이어질 이야기"). 비어 있으면 장 틀 없음 = 등급이 해금 · 규모를 정하는 이전 방식.
    /// </summary>
    [CreateAssetMenu(menuName = "SpaceStation/Chapter Config", fileName = "Chapters")]
    public sealed class ChapterConfig : ScriptableObject
    {
        [SerializeField] private List<ChapterData> _chapters = new List<ChapterData>();
        [Tooltip("지속형 이벤트(태양 폭풍)가 끝나고 같은 이벤트가 다시 오지 않는 시간(초) · 14-3 플레이: 끝나자마자 또 와서 5분의 75%가 폭풍 중이었음")]
        [SerializeField, Min(0f)] private float _timedEventGap = 120f;

        [Header("14-6 엔딩 (사용자 결정 2026-11-30)")]
        [Tooltip("'번영한 새 지구'가 되는 깔끔한 위기 수 (1장부터 마지막 장까지, 마지막 장이 '홀로 남은 코어'가 아닐 때) · 모자라면 '상처 입은 새 지구'")]
        [SerializeField, Min(0)] private int _endingCleanMin = 4;
        [SerializeField] private string _prosperousTitle = "번영한 새 지구";
        [SerializeField] private string _scarredTitle = "상처 입은 새 지구";
        [SerializeField] private string _aloneTitle = "홀로 남은 코어";
        [Tooltip("엔딩의 마지막 송신 (줄마다 자막 하나 — 인간 미스터리의 답, T8)")]
        [SerializeField, TextArea(3, 8)] private string _finalTransmission = "";

        [Header("14-7c 추모관 (사용자 결정 2026-11-30)")]
        [Tooltip("추모관 모듈 (안에 떠난 주민의 이름 벽 · 꺼지지 않는 등)")]
        [SerializeField] private ModuleData _memorialModule;
        [Tooltip("추모관을 처음 지을 때 한 번 움직이는 코어 축 (상징 — 자원 효과 없음)")]
        [SerializeField] private List<AxisShift> _memorialShifts = new List<AxisShift>();

        public float TimedEventGap => _timedEventGap;
        public ModuleData MemorialModule => _memorialModule;
        public IReadOnlyList<AxisShift> MemorialShifts => _memorialShifts;

        public void EditorSetMemorial(ModuleData module, List<AxisShift> shifts)
        {
            _memorialModule = module;
            _memorialShifts = shifts ?? new List<AxisShift>();
        }

        public int EndingCleanMin => _endingCleanMin;
        public string FinalTransmission => _finalTransmission;

        public string EndingTitle(EndingBranch branch) => branch == EndingBranch.Prosperous ? _prosperousTitle
            : branch == EndingBranch.Scarred ? _scarredTitle : _aloneTitle;

        /// <summary>편집 메뉴 (ChapterSetup)에서 엔딩 값을 채움.</summary>
        public void EditorSetEnding(int cleanMin, string prosperous, string scarred, string alone, string transmission)
        {
            _endingCleanMin = Mathf.Max(0, cleanMin);
            _prosperousTitle = prosperous;
            _scarredTitle = scarred;
            _aloneTitle = alone;
            _finalTransmission = transmission;
        }

        // 난이도 덮어쓰기 (복사본에만, 장 에셋은 공유라 건드리지 않음). 음수 = 장 값 유지
        private List<float> _intervalOverrides;
        private List<float> _gradeUpIntervalOverrides;

        public IReadOnlyList<ChapterData> Chapters => _chapters;
        public int Count => _chapters.Count;

        /// <summary>
        /// 장의 이벤트 간격 배율 (난이도 덮어쓰기가 있으면 그것). gradeUp = 그 장의 등급 목표를 채운 뒤 값
        /// (장에 등급 목표 규모가 없으면 장 시작 값).
        /// </summary>
        public float EventIntervalMultiplier(int chapter, bool gradeUp = false)
        {
            if (chapter < 0 || chapter >= _chapters.Count || _chapters[chapter] == null)
                return 1f;
            var data = _chapters[chapter];
            if (gradeUp && data.HasGradeUpScale)
                return Override(_gradeUpIntervalOverrides, chapter) ?? data.GradeUpEventIntervalMultiplier;
            return Override(_intervalOverrides, chapter) ?? data.EventIntervalMultiplier;
        }

        private static float? Override(List<float> list, int chapter)
            => list != null && chapter < list.Count && list[chapter] >= 0f ? Mathf.Max(0.05f, list[chapter]) : (float?)null;

        /// <summary>난이도 덮어쓰기 — 복사본에만 호출. gradeUp = 등급 목표를 채운 뒤 값의 목록.</summary>
        internal void ApplyEventIntervals(IReadOnlyList<float> multipliers, IReadOnlyList<float> gradeUp = null)
        {
            _intervalOverrides = multipliers != null ? new List<float>(multipliers) : null;
            _gradeUpIntervalOverrides = gradeUp != null ? new List<float>(gradeUp) : null;
        }
    }
}
