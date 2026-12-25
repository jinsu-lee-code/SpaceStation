using System.IO;
using SpaceStation.Data;
using SpaceStation.Simulation;
using SpaceStation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 합본(combined 브랜치, 사용자 2026-10-30 "하나의 합본으로") — 한 게임 두 모드 (SPLIT.md 6번 고리에 값만 채움):
    /// 엔드리스 모드 <c>GM_Endless</c> (이지 · 노멀 · 하드 · 공통 튜토리얼 줄) + 서사판 캠페인 모드 <c>GM_Campaign</c>(CampaignMenuSetup),
    /// 메인 메뉴 모드 목록 = [캠페인, 엔드리스] · 버전 줄, 게임 씬 <see cref="SimulationHost"/> 모드 목록 · 씬 단독 실행 기본 = 엔드리스, 제품 이름 하나.
    /// 순서: 서사판 메뉴 SpaceStation/Chapters/Setup Greybox (게임 씬 캠페인 장치) → 이 메뉴.
    /// </summary>
    public static class CombinedSetup
    {
        public const string EndlessPath = "Assets/_Project/Data/Modes/GM_Endless.asset";
        private const string MenuScene = "Assets/_Project/Scenes/MainMenu.unity";
        private const string GameScene = "Assets/_Project/Scenes/Main.unity";

        /// <summary>배치 모드 입구 (-executeMethod SpaceStation.Editor.CombinedSetup.SetupAll): 게임 씬 캠페인 장치 → 모드 · 메뉴.</summary>
        public static void SetupAll()
        {
            ChapterSetup.Setup();
            Setup();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("SpaceStation/Combined/Setup Modes")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[CombinedSetup] 플레이 중에는 돌리지 않음");
                return;
            }
            CampaignMenuSetup.Setup(); // GM_Campaign · 메인 메뉴 배경 지구 (모드 목록은 아래에서 둘로)
            CreateEndless();
            string previous = EditorSceneManager.GetActiveScene().path;

            // 메인 메뉴: [캠페인, 엔드리스] · 버전 줄 (씬을 연 뒤 경로로 다시 — 연 씬이 앞서 잡은 참조를 비움)
            var menuScene = EditorSceneManager.OpenScene(MenuScene, OpenSceneMode.Single);
            var modes = Modes();
            var menu = Object.FindFirstObjectByType<MainMenuController>();
            if (menu == null)
            {
                Debug.LogError("[CombinedSetup] 메인 메뉴 씬에 MainMenuController 없음");
                return;
            }
            var mso = new SerializedObject(menu);
            SetArray(mso.FindProperty("_modes"), modes);
            mso.FindProperty("_versionLabel").stringValue = BuildSetup.VersionLabel;
            mso.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(menuScene);
            EditorSceneManager.SaveScene(menuScene);

            // 게임 씬: 저장 모드 Id → 모드 · 씬 단독 실행 = 엔드리스
            var gameScene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            modes = Modes();
            var host = Object.FindFirstObjectByType<SimulationHost>();
            var hso = new SerializedObject(host);
            SetArray(hso.FindProperty("_modes"), modes);
            hso.FindProperty("_defaultMode").objectReferenceValue = modes[1];
            // 2026-12-06 캠페인 전용 데이터 (서사판 사본 Data/Campaign — 엔드리스는 공통 칸 = 타이쿤판 값 그대로)
            hso.FindProperty("_campaignAdjacencyRules").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AdjacencyRuleSet>(CampaignFolder + "AdjacencyRules_Campaign.asset");
            hso.FindProperty("_campaignPolicies").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PolicyConfig>(CampaignFolder + "PolicyConfig_Campaign.asset");
            hso.FindProperty("_campaignContact").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ContactConfig>(CampaignFolder + "ContactConfig_Campaign.asset");
            hso.FindProperty("_campaignResearchExpansion").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ResearchExpansionConfig>(CampaignFolder + "ResearchExpansionConfig_Campaign.asset");
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(host);
            string sceneValues = ModeSceneValues(host);
            string memorial = RegisterMemorialTemplate();
            int tagless = IgnoreEvolvedTagsInCampaign();
            EditorSceneManager.MarkSceneDirty(gameScene);
            EditorSceneManager.SaveScene(gameScene);

            BuildSetup.ApplyPlayerSettings(); // 제품 이름 "Another Earth" · 버전
            if (!string.IsNullOrEmpty(previous) && previous != GameScene)
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            Debug.Log($"[CombinedSetup] 모드 [캠페인, 엔드리스] · 메인 메뉴 · 게임 씬 모드 목록 · 캠페인 데이터 · {sceneValues} · 추모관 내부 {memorial} · 캠페인이 태그를 보지 않는 진화 모듈 {tagless}종 · 제품 이름 완료");
        }

        private const string CampaignFolder = "Assets/_Project/Data/Campaign/";
        private const string MemorialTemplatePath = "Assets/_Project/Data/Interior/IT_Memorial.asset";

        /// <summary>
        /// SPLIT.md 6번 "모드별로 나눔" 게임 씬 값 (튜토리얼 카드 자리 · 합성 창 위치 · 정전의 밤) → <see cref="CombinedModeScene"/> 하나에.
        /// 값은 컴포넌트 기본값 (캠페인 = 서사판 씬 · 엔드리스 = 타이쿤판 씬).
        /// </summary>
        private static string ModeSceneValues(SimulationHost host)
        {
            var values = Object.FindFirstObjectByType<CombinedModeScene>(FindObjectsInactive.Include);
            if (values == null)
                values = host.gameObject.AddComponent<CombinedModeScene>();
            var so = new SerializedObject(values);
            so.FindProperty("_host").objectReferenceValue = host;
            so.FindProperty("_tutorial").objectReferenceValue = Object.FindFirstObjectByType<TutorialView>(FindObjectsInactive.Include);
            so.FindProperty("_recipes").objectReferenceValue = Object.FindFirstObjectByType<RecipePanel>(FindObjectsInactive.Include);
            so.FindProperty("_interior").objectReferenceValue = Object.FindFirstObjectByType<SpaceStation.Interior.InteriorMode>(FindObjectsInactive.Include);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(values);
            bool ok = so.FindProperty("_tutorial").objectReferenceValue != null && so.FindProperty("_recipes").objectReferenceValue != null
                && so.FindProperty("_interior").objectReferenceValue != null;
            return ok ? "모드별 씬 값" : "모드별 씬 값 (일부 못 찾음)";
        }

        /// <summary>
        /// 2026-12-25: 타이쿤판 진화 태그 표 (CONNECT 11번)가 공통 모듈 데이터에 태그를 붙임 → 서사판 진화 모듈에는 태그가 없으므로 캠페인 규칙 묶음은 그 태그를 보지 않게
        /// (안 그러면 합본 캠페인에서만 진화 모듈 23종에 이웃 효과가 새로 걸림). 목록 = 공통 규칙 묶음의 진화 목록.
        /// </summary>
        private static int IgnoreEvolvedTagsInCampaign()
        {
            var shared = AssetDatabase.LoadAssetAtPath<AdjacencyRuleSet>("Assets/_Project/Data/AdjacencyRules.asset");
            var campaign = AssetDatabase.LoadAssetAtPath<AdjacencyRuleSet>(CampaignFolder + "AdjacencyRules_Campaign.asset");
            if (shared == null || campaign == null)
                return 0;
            var modules = new System.Collections.Generic.List<ModuleData>();
            foreach (var p in shared.Evolved)
                if (p != null && p.Module != null)
                    modules.Add(p.Module);
            campaign.EditorSetIgnoreTagsOf(modules);
            EditorUtility.SetDirty(campaign);
            return modules.Count;
        }

        /// <summary>서사판 14-7c 추모관 내부 템플릿을 게임 씬 InteriorMode 목록에 (서사판 메뉴 Chapters/Setup Memorial이 서사판 씬에 넣던 것 — 합본 씬은 타이쿤판이라 없음).</summary>
        private static string RegisterMemorialTemplate()
        {
            var mode = Object.FindFirstObjectByType<SpaceStation.Interior.InteriorMode>(FindObjectsInactive.Include);
            var template = AssetDatabase.LoadAssetAtPath<InteriorTemplate>(MemorialTemplatePath);
            if (mode == null || template == null)
                return "(못 찾음)";
            var so = new SerializedObject(mode);
            var list = so.FindProperty("_templates");
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == template)
                    return "그대로";
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = template;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(mode);
            return "더함";
        }

        private static GameModeData[] Modes() => new[]
        {
            AssetDatabase.LoadAssetAtPath<GameModeData>(CampaignMenuSetup.ModePath),
            AssetDatabase.LoadAssetAtPath<GameModeData>(EndlessPath),
        };

        private static void CreateEndless()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(EndlessPath));
            var mode = AssetDatabase.LoadAssetAtPath<GameModeData>(EndlessPath);
            if (mode == null)
            {
                mode = ScriptableObject.CreateInstance<GameModeData>();
                AssetDatabase.CreateAsset(mode, EndlessPath);
            }
            mode.EditorSet("endless", "엔드리스", "끝없이 키우는 경영 · 등급마다 해금 선택 · 커질수록 위협도 커짐",
                null, true, "튜토리얼 받기", "새 정거장", "");
            EditorUtility.SetDirty(mode);
            AssetDatabase.SaveAssets();
        }

        private static void SetArray(SerializedProperty list, GameModeData[] values)
        {
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
