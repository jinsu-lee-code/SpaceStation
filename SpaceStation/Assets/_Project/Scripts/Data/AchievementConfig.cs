using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceStation.Data
{
    /// <summary>12-13 도전 과제 묶음 (사용자 승인 2026-11-29, docs/achievements.md).</summary>
    public enum AchievementGroup
    {
        Growth,
        Build,
        Crisis,
        Life,
        Hidden,
    }

    public static class AchievementGroupExtensions
    {
        public static string DisplayName(this AchievementGroup group)
        {
            switch (group)
            {
                case AchievementGroup.Growth: return "성장";
                case AchievementGroup.Build: return "건설";
                case AchievementGroup.Crisis: return "위기";
                case AchievementGroup.Life: return "삶";
                default: return "숨은 과제";
            }
        }
    }

    /// <summary>도전 과제 하나: 이름 · 조건 글 · 숨김 (달성 전엔 "???") · 목표 수 (진행형만, 0 = 한 번에).</summary>
    [Serializable]
    public sealed class AchievementDef
    {
        public string Id;
        public AchievementGroup Group;
        public string Name;
        public string Condition;
        public bool Hidden;
        public int Target;
    }

    /// <summary>
    /// 12-13 타이쿤판 도전 과제 목록 (사용자 결정 2026-11-29: 약 40개 · 숨은 과제 포함 · 메인 메뉴 화면 + 달성 알림 · 판을 넘어 누적 · 보상 없음 · 자유 건설 판에서는 꺼짐).
    /// 조건 판정은 <see cref="SpaceStation.Simulation.AchievementTracker"/>가 Id로. 에셋 = Resources/AchievementConfig (메뉴 SpaceStation/Tycoon/Setup Achievements, 씬 연결 없음).
    /// </summary>
    [CreateAssetMenu(menuName = "SpaceStation/Achievement Config", fileName = "AchievementConfig")]
    public sealed class AchievementConfig : ScriptableObject
    {
        public const string ResourcePath = "AchievementConfig";

        [SerializeField] private List<AchievementDef> _achievements = new List<AchievementDef>();

        public IReadOnlyList<AchievementDef> Achievements => _achievements;

        public AchievementDef Find(string id)
        {
            foreach (var a in _achievements)
                if (a != null && a.Id == id)
                    return a;
            return null;
        }

#if UNITY_EDITOR
        public void EditorSet(List<AchievementDef> list) => _achievements = list;
#endif
    }
}
