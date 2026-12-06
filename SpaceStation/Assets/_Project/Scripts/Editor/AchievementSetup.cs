using System.Collections.Generic;
using SpaceStation.Data;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 12-13 도전 과제 40 (사용자 승인 2026-11-29, docs/achievements.md) → Resources/AchievementConfig.asset (씬 연결 없음 — 게임 · 메인 메뉴가 Resources로 읽음).
    /// 메뉴 SpaceStation/Tycoon/Setup Achievements. 이름 · 조건 글을 고치면 이 표와 문서를 함께.
    /// </summary>
    public static class AchievementSetup
    {
        private const string Folder = "Assets/_Project/Resources";
        private const string AssetPath = Folder + "/" + AchievementConfig.ResourcePath + ".asset";

        private static readonly (string Id, AchievementGroup Group, string Name, string Condition, int Target)[] Table =
        {
            ("G1", AchievementGroup.Growth, "첫 등급", "소형 등급에 오름", 0),
            ("G2", AchievementGroup.Growth, "중형 정거장", "중형 등급에 오름", 0),
            ("G3", AchievementGroup.Growth, "대형 정거장", "대형 등급에 오름", 0),
            ("G4", AchievementGroup.Growth, "도시의 불빛", "도시급에 오름", 0),
            ("G5", AchievementGroup.Growth, "한 나라의 궤도", "국가급에 오름", 0),
            ("G6", AchievementGroup.Growth, "대륙을 품다", "대륙급에 오름", 0),
            ("G7", AchievementGroup.Growth, "지구급", "지구급에 오름", 0),
            ("G8", AchievementGroup.Growth, "끝없는 궤도", "엔드리스 시작 (항성 프리즘 첫 가동)", 0),
            ("B1", AchievementGroup.Build, "첫 합성", "진화 1단계 모듈을 합성함", 0),
            ("B2", AchievementGroup.Build, "두 번째 진화", "진화 2단계 모듈을 합성함", 0),
            ("B3", AchievementGroup.Build, "세 번째 진화", "진화 3단계 모듈을 합성함", 0),
            ("B4", AchievementGroup.Build, "별을 쌓다", "상징 모듈 항성 프리즘을 합성함", 0),
            ("B5", AchievementGroup.Build, "백 개의 모듈", "한 판에 모듈 100개", 100),
            ("B6", AchievementGroup.Build, "오백 개의 모듈", "한 판에 모듈 500개", 500),
            ("B7", AchievementGroup.Build, "진화 수집가", "서로 다른 진화 모듈 10종을 한 정거장에", 10),
            ("B8", AchievementGroup.Build, "이웃 사촌", "인접 효과 20개가 동시에 켜짐", 20),
            ("C1", AchievementGroup.Crisis, "무손실", "유성우 한 번을 모듈 손상 없이 넘김", 0),
            ("C2", AchievementGroup.Crisis, "협상가", "사회 사건을 선택지로 끝냄", 0),
            ("C3", AchievementGroup.Crisis, "정찰 격퇴", "정찰선을 모두 부숨", 0),
            ("C4", AchievementGroup.Crisis, "함대 격퇴", "함대 습격을 물리침", 0),
            ("C5", AchievementGroup.Crisis, "기함 격침", "기함을 꺾음", 0),
            ("C6", AchievementGroup.Crisis, "명사수", "포수석에서 쏜 탄으로 기함 파츠를 꺾음", 0),
            ("C7", AchievementGroup.Crisis, "역병을 넘어", "역병을 진정시킴", 0),
            ("C8", AchievementGroup.Crisis, "깨끗한 행정", "비리를 감사로 바로잡음", 0),
            ("L1", AchievementGroup.Life, "만족한 주민들", "만족도 90 이상을 게임 시간 10분 유지", 0),
            ("L2", AchievementGroup.Life, "백 명의 집", "인구 100", 100),
            ("L3", AchievementGroup.Life, "천 명의 도시", "인구 1000", 1000),
            ("L4", AchievementGroup.Life, "첫 승진", "주민이 선임으로 승진", 0),
            ("L5", AchievementGroup.Life, "안으로", "처음 정거장 안에 들어가 봄", 0),
            ("L6", AchievementGroup.Life, "체험가", "서로 다른 내부 체험 10가지", 10),
            ("L7", AchievementGroup.Life, "고마운 손", "주민 부탁 20번을 들어줌", 20),
            ("L8", AchievementGroup.Life, "동맹", "방문 세력 하나와 동맹이 됨", 0),
            ("H1", AchievementGroup.Hidden, "별 사냥꾼", "별똥별 막기에서 한 판 30개", 0),
            ("H2", AchievementGroup.Hidden, "엔진부터", "기함 파츠 중 엔진을 가장 먼저 꺾음", 0),
            ("H3", AchievementGroup.Hidden, "맨손 방어", "포탑 없이 함대 습격을 물리침", 0),
            ("H4", AchievementGroup.Hidden, "고요한 궤도", "도시급 이상에서 위기 없이 게임 시간 30분", 0),
            ("H5", AchievementGroup.Hidden, "불꽃 구경", "요새 포대 폭죽놀이를 끝까지 봄", 0),
            ("H6", AchievementGroup.Hidden, "마지막 한 방", "기함 함교를 포수석에서 쏜 탄으로 부숨", 0),
            ("H7", AchievementGroup.Hidden, "정전의 밤", "전력 0인 채로 게임 시간 1분을 버팀", 0),
            ("H8", AchievementGroup.Hidden, "아무도 떠나지 않았다", "국가급에 오를 때까지 추방 0", 0),
        };

        [MenuItem("SpaceStation/Tycoon/Setup Achievements")]
        public static void Setup()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/_Project", "Resources");
            var config = AssetDatabase.LoadAssetAtPath<AchievementConfig>(AssetPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<AchievementConfig>();
                AssetDatabase.CreateAsset(config, AssetPath);
            }
            var list = new List<AchievementDef>();
            foreach (var t in Table)
                list.Add(new AchievementDef { Id = t.Id, Group = t.Group, Name = t.Name, Condition = t.Condition, Hidden = t.Group == AchievementGroup.Hidden, Target = t.Target });
            config.EditorSet(list);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            Debug.Log($"[AchievementSetup] 도전 과제 {list.Count}개");
        }
    }
}
