using System.Collections.Generic;
using SpaceStation.Building;
using SpaceStation.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 13-1 타이쿤판 해금 선택 설정 (메뉴 SpaceStation/Tycoon/Setup Unlock Choices, TYCOON.md K2-2 · BALANCE 41번):
    /// - UnlockChoiceConfig: 소형 = 정책(자동) / 중형 = 합성 1단계 · 칸 단위 열 / 대형 = 유성우 방향 예보 (13-7 교환) / 도시 = 합성 2단계 · 사회 사건 /
    ///   국가 = 정책 슬롯 확장 / 대륙 = 합성 3단계 · 방문 세력 (방사선 차폐는 시스템이 생기면 국가에 추가)
    /// - 대응 도구 모듈에 규칙 조건 (센서 어레이 = 유성우 · 방열판 = 열 · 통신 중계소 = 방문 세력) + 중형 해금 목록으로 (규칙이 열리면 바로 건설)
    /// - 정책 슬롯: 정책이 열리면 1 + 확장 2
    /// - 씬: SimulationHost 연결 + 해금 선택 창
    /// </summary>
    public static class TycoonSetup
    {
        private const string GameScene = "Assets/_Project/Scenes/Main.unity";
        private const string ConfigPath = "Assets/_Project/Data/Tycoon/UnlockChoiceConfig.asset";
        private const int ToolGrade = 2; // 중형: 가장 이른 선택 등급

        [MenuItem("SpaceStation/Tycoon/Setup Unlock Choices")]
        public static void Setup()
        {
            var config = BuildConfig();
            SetToolModules();
            SetPolicySlots();
            WireScene();
            Debug.Log("[TycoonSetup] 해금 선택: 설정 · 대응 도구 모듈 규칙 · 정책 슬롯 · 씬 연결 완료");
        }

        /// <summary>
        /// 13-2 성장 비례 위협 (BALANCE 42번): 기준점은 지금 등급 표(13 · 24 · 27번)가 그 등급 크기의 정거장에서 내던 값에 맞춤
        /// (노출 면 ≈ 모듈 × 3, 구간 시작 상태 실측 도시급 약 580 · 국가급 약 1,100 · 대륙급 약 1,800). 도시급 뒤로도 넓히면 계속 커짐.
        /// 마지막 열 = 유성우 배율 (사용자 결정 2026-10-15: 중형에 유성우를 고르면 대형 전에 막힘 → 중형 ×1 · 대형 ×2 · 도시급부터 ×3)
        /// </summary>
        [MenuItem("SpaceStation/Tycoon/Setup Growth Threat")]
        public static void SetupGrowthThreat()
        {
            EnsureFolder();
            var config = AssetDatabase.LoadAssetAtPath<GrowthThreatConfig>(GrowthPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<GrowthThreatConfig>();
                AssetDatabase.CreateAsset(config, GrowthPath);
            }
            config.Set(new List<ExposurePoint>
                {
                    new ExposurePoint(24f, 1f, 1f, 1f, 1f),       // 등급 없음 (코어 하나 = 노출 24)
                    new ExposurePoint(50f, 2f, 3f, 0.65f, 1f),    // 소형 (코어 + 모듈 7 × 약 3.5)
                    new ExposurePoint(85f, 3f, 6f, 0.38f, 1f),       // 중형 (모듈 20)
                    new ExposurePoint(150f, 6f, 9f, 0.25f, 2f),   // 대형 (모듈 40)
                    new ExposurePoint(500f, 8f, 11f, 0.21f, 3f),  // 도시급 (지금 등급 표의 마지막 값)
                    new ExposurePoint(1200f, 10f, 13f, 0.19f, 3f),
                    new ExposurePoint(2400f, 12f, 16f, 0.17f, 3f),
                },
                new List<ModulePoint>
                {
                    new ModulePoint(0f, 1f),
                    new ModulePoint(8f, 1.3f),
                    new ModulePoint(20f, 1.6f),
                    new ModulePoint(40f, 2f),
                    new ModulePoint(120f, 2.4f),
                },
                0.8f, 10f);
            config.SetShellModules(ShellModules());
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var host = Object.FindFirstObjectByType<SpaceStation.Simulation.SimulationHost>();
            var hso = new SerializedObject(host);
            hso.FindProperty("_growthThreat").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GrowthThreatConfig>(GrowthPath);
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(host);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[TycoonSetup] 성장 비례 위협: 설정 · 씬 연결 완료");
        }

        /// <summary>
        /// 13-4 합성 단계 앞당기기 (BALANCE 44번): 레시피 그림자 공개 = 담당 연구 Lv.(1 + 단계) — 1단계 Lv.2(소형~) · 2단계 Lv.3(중형~) · 3단계 Lv.4(대형~).
        /// 실제 합성은 해금 선택의 '합성 N단계' 규칙이 열려야 함 (13-1). 레시피 자체는 main의 SpaceStation/Recipes/Setup.
        /// </summary>
        [MenuItem("SpaceStation/Tycoon/Setup Synthesis")]
        public static void SetupSynthesis()
        {
            var ex = AssetDatabase.LoadAssetAtPath<ResearchExpansionConfig>("Assets/_Project/Data/Research/ResearchExpansionConfig.asset");
            var so = new SerializedObject(ex);
            so.FindProperty("_shadowLevelOffset").intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ex);
            AssetDatabase.SaveAssets();
            Debug.Log("[TycoonSetup] 합성: 그림자 공개 = 연구 Lv.(1 + 단계)");
        }

        /// <summary>
        /// 13-6 1인칭 가볍게 (TYCOON.md Q3 '선택형 보너스', BALANCE 46번): 놓친 사고 손실 없음 · 줍지 않은 보급 상자는 다음 보급선 때
        /// 자원 50%로 자동 회수 (특별 상자 그대로) · 등급 첫 도달 연구 포인트 소형 1 · 중형 2 · 대형 2 · 도시 3 · 국가 3 · 대륙 4 · 지구 4 + 씬 연결.
        /// </summary>
        [MenuItem("SpaceStation/Tycoon/Setup Interior Bonus")]
        public static void SetupInteriorBonus()
        {
            EnsureFolder();
            var config = AssetDatabase.LoadAssetAtPath<InteriorBonusConfig>(InteriorBonusPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<InteriorBonusConfig>();
                AssetDatabase.CreateAsset(config, InteriorBonusPath);
            }
            config.Set(0f, 0.5f, new List<int> { 0, 1, 2, 2, 3, 3, 4, 4 });
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var host = Object.FindFirstObjectByType<SpaceStation.Simulation.SimulationHost>();
            var hso = new SerializedObject(host);
            hso.FindProperty("_interiorBonus").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InteriorBonusConfig>(InteriorBonusPath); // 경로로 다시 불러와야 씬에 저장됨
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(host);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[TycoonSetup] 1인칭 가볍게: 사고 손실 없음 · 상자 자동 회수 · 등급 보상 연구 포인트 · 씬 연결 완료");
        }

        /// <summary>
        /// 13-6a 화면 배치 (사용자 결정 2026-10-16): 튜토리얼 카드를 오른쪽 자원 패널 아래로 — 왼쪽 위 [관리] 메뉴와 겹치지 않게.
        /// (서사판은 그 자리에 장 표시가 있어 main 기본값 = 왼쪽 위)
        /// </summary>
        [MenuItem("SpaceStation/Tycoon/Setup Hud Layout")]
        public static void SetupHudLayout()
        {
            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var view = Object.FindFirstObjectByType<SpaceStation.UI.TutorialView>(FindObjectsInactive.Include);
            var so = new SerializedObject(view);
            so.FindProperty("_dockUnderResources").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(view);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[TycoonSetup] 화면 배치: 튜토리얼 카드 = 자원 패널 아래");
        }

        /// <summary>
        /// 13-7 등급 중간 단계 (사용자 결정 2026-10-16, BALANCE 47번): 중형에서 인구 45 · 모듈 30 → '중형 확장'
        /// = 물 추출기 · 단백질 배양실 · 손상 통제실 · 화물 터미널 먼저 열림 + 연구 포인트 1. 대형에 새로 열리는 것은 회전 링만 남음. + 씬 연결.
        /// </summary>
        [MenuItem("SpaceStation/Tycoon/Setup Mid Grade")]
        public static void SetupMidGrade()
        {
            EnsureFolder();
            var config = AssetDatabase.LoadAssetAtPath<MidGradeConfig>(MidGradePath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<MidGradeConfig>();
                AssetDatabase.CreateAsset(config, MidGradePath);
            }
            var modules = new List<ModuleData>();
            foreach (var name in new[] { "MD_WaterExtractor", "MD_ProteinVat", "MD_DamageControl", "MD_CargoTerminal" })
            {
                var m = Module(name);
                if (m != null)
                    modules.Add(m);
            }
            config.Set(new List<MidGradeStep>
            {
                new MidGradeStep { DisplayName = "중형 확장", Grade = 2, MinPopulation = 45, MinModules = 30, Modules = modules, ResearchPoints = 1 },
            });
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var host = Object.FindFirstObjectByType<SpaceStation.Simulation.SimulationHost>();
            var hso = new SerializedObject(host);
            hso.FindProperty("_midGrade").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MidGradeConfig>(MidGradePath); // 경로로 다시 불러와야 씬에 저장됨
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(host);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[TycoonSetup] 등급 중간 단계: 중형 확장 (모듈 {modules.Count}개) · 씬 연결 완료");
        }

        private const string SurvivalGuidePath = "Assets/_Project/Data/Tycoon/SurvivalGuideConfig.asset";

        /// <summary>
        /// 4a 초반 생존 안내 (2026-12-06 4번 검증 뒤 사용자 결정 "안내로 먼저"): 설정 (정비 베이 · 장갑 격벽 · 실드 발생기) + 씬 SimulationHost 연결.
        /// 안내 시점 값은 <see cref="SurvivalGuideConfig"/> 기본값 (게임 수치는 그대로).
        /// </summary>
        [MenuItem("SpaceStation/Tycoon/Setup Survival Guide")]
        public static void SetupSurvivalGuide()
        {
            EnsureFolder();
            var config = AssetDatabase.LoadAssetAtPath<SurvivalGuideConfig>(SurvivalGuidePath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<SurvivalGuideConfig>();
                AssetDatabase.CreateAsset(config, SurvivalGuidePath);
            }
            config.Set(Module("MD_MaintenanceBay"), Module("MD_ArmorBulkhead"), Module("MD_Shield"));
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var host = Object.FindFirstObjectByType<SpaceStation.Simulation.SimulationHost>();
            var hso = new SerializedObject(host);
            hso.FindProperty("_survivalGuide").objectReferenceValue = AssetDatabase.LoadAssetAtPath<SurvivalGuideConfig>(SurvivalGuidePath); // 저장 뒤 다시 불러온 것 (새로 만든 인스턴스를 그대로 넣으면 장면에 빈 값으로 저장됐음)
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(host);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[TycoonSetup] 초반 생존 안내: 설정 · 씬 연결 완료");
        }

        private const string OreVeinPath = "Assets/_Project/Data/Tycoon/OreVeinConfig.asset";
        private const string EndlessExplorationPath = "Assets/_Project/Data/Tycoon/ExplorationConfig_Endless.asset";

        /// <summary>
        /// CONNECT_1121 1번 광맥 (사용자 결정 2026-11-21 · 11-27, BALANCE 50번): 엔드리스용 탐사 설정 (신호 센서 없음 — 위치는 바로 보임 ·
        /// 소행성 고정 금속 0 — 생산은 도킹 배율로) + 광맥 설정 (도킹 = 채굴 도킹 · 매장량 감지 = 센서 어레이) + 씬 SimulationHost 연결.
        /// 값은 <see cref="OreVeinConfig"/> 기본값 (가안, 봇 측정으로 조정).
        /// </summary>
        [MenuItem("SpaceStation/Tycoon/Setup Ore Veins")]
        public static void SetupOreVeins()
        {
            EnsureFolder();
            var explore = AssetDatabase.LoadAssetAtPath<ExplorationConfig>(EndlessExplorationPath);
            if (explore == null)
            {
                explore = ScriptableObject.CreateInstance<ExplorationConfig>();
                AssetDatabase.CreateAsset(explore, EndlessExplorationPath);
            }
            var eso = new SerializedObject(explore);
            eso.FindProperty("_sensor").objectReferenceValue = null;      // 신호는 공짜 (매장량 숫자만 센서 — 광맥 설정 쪽)
            eso.FindProperty("_asteroidMetalPerSecond").floatValue = 0f; // 금속은 맞닿은 도킹이 냄
            eso.FindProperty("_reachRadius").intValue = 1;               // 쓰지 않음 (닿음 = 도킹이 맞닿음)
            eso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(explore);

            var config = AssetDatabase.LoadAssetAtPath<OreVeinConfig>(OreVeinPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<OreVeinConfig>();
                AssetDatabase.CreateAsset(config, OreVeinPath);
            }
            config.EditorSet(explore, Module("MD_MiningDock"), Module("MD_SensorArray"));
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var host = Object.FindFirstObjectByType<SpaceStation.Simulation.SimulationHost>();
            var hso = new SerializedObject(host);
            hso.FindProperty("_oreVeins").objectReferenceValue = AssetDatabase.LoadAssetAtPath<OreVeinConfig>(OreVeinPath);
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(host);
            // 광맥 모습 (공통 탐사 표시 — 소행성 = 바위 + 주황 광맥 줄 + 라벨). 얼음 · 난파선 재질은 엔드리스에 없음 (금속 광맥만)
            var view = Object.FindFirstObjectByType<SpaceStation.UI.ExplorationView>(FindObjectsInactive.Include);
            if (view == null)
                view = new GameObject("ExplorationView").AddComponent<SpaceStation.UI.ExplorationView>();
            var hud = GameObject.Find("HUD");
            var vso = new SerializedObject(view);
            vso.FindProperty("_station").objectReferenceValue = Object.FindFirstObjectByType<StationController>();
            vso.FindProperty("_material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/M_DefenseRange.mat");
            vso.FindProperty("_font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/_Project/Art/Fonts/Maplestory SDF.asset");
            vso.FindProperty("_labelRoot").objectReferenceValue = hud != null ? hud.transform as RectTransform : null;
            vso.FindProperty("_rockMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/FX/M_Rock.mat");
            vso.FindProperty("_glowMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Explore/M_ExploreGlow.mat");
            vso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(view);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[TycoonSetup] 광맥: 도킹 {config.Dock?.name} · 센서 {config.Sensor?.name} · 씬 연결 완료 (탐사 표시 라벨 자리 = {(hud != null ? hud.name : "없음")})");
        }

        private const string HeatPowerPath = "Assets/_Project/Data/Tycoon/HeatPowerConfig.asset";

        /// <summary>
        /// CONNECT_1121 3번 ⑤ 열 온기 (A10) · 과부하 (A11) — 사용자 결정 2026-11-28 (추천안): 온기 구간 열 0.5 ~ 4 · 전력 −20% · 생산 +15% ·
        /// 칸 단위 열이 열릴 때 함께 · 서늘함 한도 = 보통의 절반 · 데이터 센터 발열 1 · 배전 범위 = 발전 · 배터리에서 3칸 · 대전력 = 전력 5 이상.
        /// 설정 에셋(값은 <see cref="HeatPowerConfig"/> 기본값) + 데이터 센터 발열 + 씬 SimulationHost 연결 + 해금 선택 글.
        /// </summary>
        [MenuItem("SpaceStation/Tycoon/Setup Heat Comfort")]
        public static void SetupHeatComfort()
        {
            EnsureFolder();
            var config = AssetDatabase.LoadAssetAtPath<HeatPowerConfig>(HeatPowerPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<HeatPowerConfig>();
                AssetDatabase.CreateAsset(config, HeatPowerPath);
            }
            config.EditorSet(
                new[] { Module("MD_Habitat"), Module("MD_Farm"), Module("MD_ProteinVat"), Module("MD_Recreation"), Module("MD_WaterExtractor"), Module("MD_WaterRecycler") },
                new[] { Module("MD_DataCenter"), Module("MD_ResearchLab"), Module("MD_Storage") });
            EditorUtility.SetDirty(config);

            // 데이터 센터 = 새 발열원 (BALANCE 36번에 예정돼 있던 것) — 엔드리스 값 (캠페인 main은 그대로)
            var dc = Module("MD_DataCenter");
            if (dc != null)
            {
                var dso = new SerializedObject(dc);
                dso.FindProperty("_heatOutput").floatValue = 1f;
                dso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(dc);
            }
            BuildConfig(); // 해금 선택 "칸 단위 열" 설명에 온기 · 데이터 센터
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var host = Object.FindFirstObjectByType<SpaceStation.Simulation.SimulationHost>();
            var hso = new SerializedObject(host);
            hso.FindProperty("_heatPower").objectReferenceValue = AssetDatabase.LoadAssetAtPath<HeatPowerConfig>(HeatPowerPath);
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(host);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[TycoonSetup] 열 온기 · 과부하: 따뜻함 {config.WarmModules.Count} · 서늘함 {config.CoolModules.Count} · 데이터 센터 발열 {(dc != null ? dc.HeatOutput : 0f):0.#} · 씬 연결 완료");
        }

        private const string CorruptionPath = "Assets/_Project/Data/Tycoon/CorruptionConfig.asset";

        /// <summary>
        /// CONNECT_1121 7번 ② 국가급 사회 사건 '비리' · 파업 연결 — 사용자 결정 2026-11-28 (추천안): 행정 부족 → 금속 횡령 · 소비 부족만큼 파업 기준 ↑ (최대 +20) ·
        /// 방치하면 다음 파업 기준 +10 · 국가급 + '사회 사건' 규칙이 열린 뒤. 설정 에셋(값은 <see cref="CorruptionConfig"/> 기본값) + 씬 연결(호스트 · 비리 경고 창).
        /// </summary>
        [MenuItem("SpaceStation/Tycoon/Setup Corruption")]
        public static void SetupCorruption()
        {
            EnsureFolder();
            if (AssetDatabase.LoadAssetAtPath<CorruptionConfig>(CorruptionPath) == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<CorruptionConfig>(), CorruptionPath);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var host = Object.FindFirstObjectByType<SpaceStation.Simulation.SimulationHost>();
            var hso = new SerializedObject(host);
            hso.FindProperty("_corruption").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CorruptionConfig>(CorruptionPath);
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(host);
            AddPanel<SpaceStation.UI.CorruptionPanel>("CorruptionPanel");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[TycoonSetup] 비리: 설정 에셋 · 씬 연결 (호스트 · 비리 경고 창) 완료");
        }

        private const string SupplyChainPath = "Assets/_Project/Data/Tycoon/SupplyChainConfig.asset";

        /// <summary>
        /// CONNECT_1121 7번 ③ 대륙급 공급 사슬 — 사용자 결정 2026-11-28 (추천안): 대륙급 고급 모듈(3단계 진화 7종 + 치안 본부)이 금속 · 식량 · 물을 계속 먹어야 제 성능,
        /// 끊기면 효율만 떨어짐 (공급 비율만큼, 바닥 25%). 공급량은 가안 — 계통 당위성: 냉각수 (발전 · 연산) · 부품 · 탄약 (방어 · 수리 · 항만) · 생활 물자 (도시 · 치안).
        /// 설정 에셋 + 씬 SimulationHost 연결.
        /// </summary>
        [MenuItem("SpaceStation/Tycoon/Setup Supply Chain")]
        public static void SetupSupplyChain()
        {
            EnsureFolder();
            var config = AssetDatabase.LoadAssetAtPath<SupplyChainConfig>(SupplyChainPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<SupplyChainConfig>();
                AssetDatabase.CreateAsset(config, SupplyChainPath);
            }
            ResourceAmount R(ResourceType t, float a) => new ResourceAmount(t, a);
            var table = new (string Module, ResourceAmount[] Supply)[]
            {
                ("MD_Evo_StellarGrid", new[] { R(ResourceType.Water, 2f) }),                               // 항성 발전망: 냉각수
                ("MD_Evo_OrbitalCity", new[] { R(ResourceType.Food, 3f), R(ResourceType.Water, 2f) }),     // 궤도 도시: 생활 물자
                ("MD_Evo_Biosphere", new[] { R(ResourceType.Metal, 1f) }),                                 // 바이오스피어: 설비 교체
                ("MD_Evo_OrbitalDefense", new[] { R(ResourceType.Metal, 3f) }),                            // 궤도 방어망: 탄약 · 장갑
                ("MD_Evo_RepairCommand", new[] { R(ResourceType.Metal, 3f) }),                             // 수리 사령부: 부품
                ("MD_Evo_OrbitalPort", new[] { R(ResourceType.Metal, 2f) }),                               // 궤도 항만: 하역 설비
                ("MD_Evo_AICore", new[] { R(ResourceType.Metal, 1f), R(ResourceType.Water, 2f) }),         // AI 중추: 부품 · 냉각수
                ("MD_Evo_SecurityHQ", new[] { R(ResourceType.Food, 1f) }),                                 // 치안 본부: 대원 생활 물자
            };
            var entries = new List<(ModuleData, ResourceAmount[])>();
            foreach (var (name, supply) in table)
            {
                var data = Module(name);
                if (data != null)
                    entries.Add((data, supply));
                else
                    Debug.LogWarning($"[TycoonSetup] 공급 사슬: {name} 없음");
            }
            config.EditorSet(entries);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var host = Object.FindFirstObjectByType<SpaceStation.Simulation.SimulationHost>();
            var hso = new SerializedObject(host);
            hso.FindProperty("_supplyChain").objectReferenceValue = AssetDatabase.LoadAssetAtPath<SupplyChainConfig>(SupplyChainPath); // 씬을 열면(Single) 앞서 불러 둔 에셋 참조가 내려감 — 다시 불러옴
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(host);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[TycoonSetup] 공급 사슬: 고급 모듈 {entries.Count}종 · 씬 연결 완료");
        }

        private const string SymbolPath = "Assets/_Project/Data/Tycoon/SymbolConfig.asset";

        /// <summary>
        /// CONNECT_1121 7번 ④ 지구급 상징 모듈 '항성 프리즘' — 사용자 결정 2026-11-28 (추천안): 1종 · 3단계 넷 합성 · 가동 중 전체 생산 · 만족도 상한 ↑ + 엔드리스 시작 · 그레이박스 먼저.
        /// 모듈 · 레시피 · 그레이박스 프리팹 (RecipeSetup tycoon 정의, 상징만) + 설정 에셋 + 씬 SimulationHost 연결.
        /// </summary>
        [MenuItem("SpaceStation/Tycoon/Setup Symbol")]
        public static void SetupSymbol()
        {
            EnsureFolder();
            var recipe = RecipeSetup.SetupSymbolOnly(); // 상징 모듈 · 레시피 · 그레이박스 프리팹 (다른 진화 모듈은 그대로)
            var symbol = recipe != null ? recipe.Result : null;
            if (symbol == null)
            {
                Debug.LogError("[TycoonSetup] 상징 모듈을 만들지 못함 (재료 진화 모듈 확인)");
                return;
            }
            var config = AssetDatabase.LoadAssetAtPath<SymbolConfig>(SymbolPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<SymbolConfig>();
                AssetDatabase.CreateAsset(config, SymbolPath);
            }
            config.EditorSetSymbol(symbol);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var host = Object.FindFirstObjectByType<SpaceStation.Simulation.SimulationHost>();
            var hso = new SerializedObject(host);
            hso.FindProperty("_symbol").objectReferenceValue = AssetDatabase.LoadAssetAtPath<SymbolConfig>(SymbolPath); // 씬을 열면(Single) 앞서 불러 둔 에셋 참조가 내려감 — 다시 불러옴
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(host);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[TycoonSetup] 상징 모듈: {symbol.DisplayName} · 씬 연결 완료");
        }

        private const string RaidFleetPath = "Assets/_Project/Data/Tycoon/RaidFleetConfig.asset";

        /// <summary>
        /// 외부 위협 1차 엔드리스 (사용자 결정 2026-11-28): 함대 습격 = 방문 세력 규칙과 함께 · 세부 전투 켬 (호위함 손상 단계 · 기함 6파츠) ·
        /// 함선 모델 (RaidFleetArtSetup) · 씬 연결 (바깥 표시 RaidFleetView · 습격 창 RaidFleetPanel) · 해금 선택 글.
        /// </summary>
        [MenuItem("SpaceStation/Tycoon/Setup Raid Fleet")]
        public static void SetupRaidFleet()
        {
            EnsureFolder();
            if (AssetDatabase.LoadAssetAtPath<RaidFleetConfig>(RaidFleetPath) == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<RaidFleetConfig>(), RaidFleetPath);
            var fleet = AssetDatabase.LoadAssetAtPath<RaidFleetConfig>(RaidFleetPath);
            fleet.EditorSetDetailed(true);
            EditorUtility.SetDirty(fleet);
            var contact = AssetDatabase.LoadAssetAtPath<ContactConfig>("Assets/_Project/Data/Contact/ContactConfig.asset");
            var cso = new SerializedObject(contact);
            cso.FindProperty("_fleet").objectReferenceValue = fleet;
            cso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(contact);
            AssetDatabase.SaveAssets();
            BuildConfig(); // 방문 세력 = 접촉 + 함대 습격
            var models = RaidFleetArtSetup.Setup();
            var smoke = RaidFleetArtSetup.SmokeMaterial();

            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var station = Object.FindFirstObjectByType<StationController>();
            var view = Object.FindFirstObjectByType<SpaceStation.Building.RaidFleetView>(FindObjectsInactive.Include);
            if (view == null)
            {
                var go = new GameObject("RaidFleetView");
                go.transform.SetParent(station.transform, false);
                view = go.AddComponent<SpaceStation.Building.RaidFleetView>();
            }
            var vso = new SerializedObject(view);
            vso.FindProperty("_station").objectReferenceValue = station;
            var list = vso.FindProperty("_models");
            list.arraySize = models.Count;
            for (int i = 0; i < models.Count; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Class").enumValueIndex = (int)models[i].Class;
                e.FindPropertyRelative("Faction").enumValueIndex = (int)models[i].Faction;
                e.FindPropertyRelative("Prefab").objectReferenceValue = models[i].Prefab;
            }
            vso.FindProperty("_flashMaterial").objectReferenceValue = RaidFleetArtSetup.Fx("MeteorFlash");
            vso.FindProperty("_sparkMaterial").objectReferenceValue = RaidFleetArtSetup.Fx("Spark");
            vso.FindProperty("_smokeMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/FX/M_RaidSmoke.mat");
            vso.FindProperty("_trailMaterial").objectReferenceValue = RaidFleetArtSetup.Fx("MeteorTrail");
            vso.FindProperty("_shieldMaterial").objectReferenceValue = RaidFleetArtSetup.Fx("ShieldShell");
            vso.FindProperty("_beamMaterial").objectReferenceValue = RaidFleetArtSetup.Fx("LightShaft"); // ⑥ 항성 프리즘 빛 반격
            vso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(view);
            AddPanel<SpaceStation.UI.RaidFleetPanel>("RaidFleetPanel");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[TycoonSetup] 함대 습격: 세부 전투 켬 · 모델 {models.Count} · 연기 재질 {(smoke != null)} · 씬 연결 (바깥 표시 · 습격 창) 완료");
        }

        /// <summary>외부 위협 2차 ⑥ (사용자 결정 2026-12-22): 바깥 함대 표시에 프리즘 빛줄기 재질만 연결 (함선 모델 · 다른 연결은 그대로).</summary>
        [MenuItem("SpaceStation/Tycoon/Setup Endless Two (Prism Beam)")]
        public static void SetupEndlessTwo()
        {
            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var view = Object.FindFirstObjectByType<SpaceStation.Building.RaidFleetView>(FindObjectsInactive.Include);
            var beam = RaidFleetArtSetup.Fx("LightShaft");
            if (view == null || beam == null)
            {
                Debug.LogError($"[TycoonSetup] 프리즘 빛줄기 연결 실패: 바깥 함대 표시 {(view != null)} · 재질 {(beam != null)}");
                return;
            }
            var vso = new SerializedObject(view);
            vso.FindProperty("_beamMaterial").objectReferenceValue = beam;
            vso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(view);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[TycoonSetup] 프리즘 빛줄기 재질 연결 완료");
        }

        private const string MidGradePath = "Assets/_Project/Data/Tycoon/MidGradeConfig.asset";
        private const string InteriorBonusPath = "Assets/_Project/Data/Tycoon/InteriorBonusConfig.asset";
        private const string GrowthPath = "Assets/_Project/Data/Tycoon/GrowthThreatConfig.asset";

        /// <summary>
        /// 연구 화면 ⑦ 외곽 설계 (다리: 건설 × 방어, docs/DESIGN_research_screen.md 2-2 가안 · 사용자 결정 Q6 2026-11-29): 노출 면을 위협 규모 셈에서 덜 세는 모듈 =
        /// 구조 프레임 · 장갑 격벽 (배율은 다리 에셋 BR_HullDesign의 FrameExposureScale).
        /// </summary>
        private static List<ModuleData> ShellModules()
        {
            var list = new List<ModuleData>();
            foreach (var name in new[] { "MD_StructureFrame", "MD_ArmorBulkhead" })
            {
                var m = AssetDatabase.LoadAssetAtPath<ModuleData>($"Assets/_Project/Data/Modules/{name}.asset");
                if (m != null)
                    list.Add(m);
                else
                    Debug.LogWarning($"[TycoonSetup] 외곽 설계 모듈 없음: {name}");
            }
            return list;
        }

        private const string PlaguePath = "Assets/_Project/Data/Tycoon/PlagueConfig.asset";
        private const int CityGrade = 4;
        private const int NationGrade = 5;
        private const int ContinentGrade = 6;

        /// <summary>
        /// 13-3 등급별 요구 재배치 (BALANCE 43번): 도시급 새 요구 교육 · 검역 (요구 종류 · 학교 · 검역소 서비스 설정은 main) +
        /// 학교 · 검역소 '준비 중' 해제 + 사회 사건 '역병' 설정 + 씬 연결(호스트 · 역병 경고 창).
        /// main의 메뉴 SpaceStation/Modules/Setup New Basic을 다시 돌리면 두 모듈이 다시 '준비 중'이 되므로 이 메뉴를 뒤에 다시 돌린다.
        /// </summary>
        [MenuItem("SpaceStation/Tycoon/Setup Needs")]
        public static void SetupNeeds()
        {
            EnsureFolder();
            var grades = AssetDatabase.LoadAssetAtPath<StationGradeConfig>("Assets/_Project/Data/StationGrades.asset");
            var gso = new SerializedObject(grades);
            // 13-3 도시급 교육 · 검역, 13-5 국가급 소비 · 행정 (요구 종류 · 서비스 설정은 main)
            // 남은 요구 (사용자 결정 2026-10-22): 도시급 식단 다양성 · 대륙급 치안 (보안청 · 치안 본부, 감점 · 식품 종류는 main Needs/Setup Diet and Security)
            var gradeNeeds = new (int Grade, ResidentNeed[] Needs)[]
            {
                (CityGrade, new[] { ResidentNeed.Education, ResidentNeed.Quarantine, ResidentNeed.Diet }),
                (NationGrade, new[] { ResidentNeed.Commerce, ResidentNeed.Administration }),
                (ContinentGrade, new[] { ResidentNeed.Security }),
            };
            foreach (var (grade, list) in gradeNeeds)
            {
                var needs = gso.FindProperty("_grades").GetArrayElementAtIndex(grade).FindPropertyRelative("_newNeeds");
                foreach (var need in list)
                {
                    bool has = false;
                    for (int i = 0; i < needs.arraySize; i++)
                        has |= needs.GetArrayElementAtIndex(i).enumValueIndex == System.Array.IndexOf(needs.GetArrayElementAtIndex(i).enumNames, need.ToString());
                    if (has)
                        continue;
                    needs.arraySize++;
                    var e = needs.GetArrayElementAtIndex(needs.arraySize - 1);
                    e.enumValueIndex = System.Array.IndexOf(e.enumNames, need.ToString());
                }
            }
            gso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(grades);

            foreach (var name in new[] { "MD_School", "MD_Quarantine", "MD_Commerce", "MD_Administration" })
            {
                var data = Module(name);
                if (data == null)
                    continue;
                var so = new SerializedObject(data);
                so.FindProperty("_comingSoon").boolValue = false;
                so.FindProperty("_comingSoonNote").stringValue = "";
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(data);
            }

            if (AssetDatabase.LoadAssetAtPath<PlagueConfig>(PlaguePath) == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<PlagueConfig>(), PlaguePath); // 값은 PlagueConfig 기본값 (BALANCE 43번)
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var host = Object.FindFirstObjectByType<SpaceStation.Simulation.SimulationHost>();
            var hso = new SerializedObject(host);
            hso.FindProperty("_plague").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PlagueConfig>(PlaguePath);
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(host);
            AddPanel<SpaceStation.UI.PlaguePanel>("PlaguePanel");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[TycoonSetup] 요구: 도시급 교육 · 검역 · 식단 · 국가급 소비 · 행정 · 대륙급 치안 · 네 모듈 준비 중 해제 · 역병 설정 · 씬 연결 완료");
        }

        /// <summary>HUD 창 하나를 외부 접촉 창 옆에 새로 만들고 공용 글꼴 · 스프라이트를 연결 (같은 이름이 있으면 바꿈).</summary>
        private static T AddPanel<T>(string objectName) where T : MonoBehaviour
        {
            var station = Object.FindFirstObjectByType<StationController>();
            var research = Object.FindFirstObjectByType<SpaceStation.UI.ResearchPanel>(FindObjectsInactive.Include);
            var contact = Object.FindFirstObjectByType<SpaceStation.UI.ContactPanel>(FindObjectsInactive.Include);
            var anchor = contact != null ? contact.transform : research.transform;
            var old = anchor.parent.Find(objectName);
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(anchor.parent, false);
            go.transform.SetSiblingIndex(anchor.GetSiblingIndex() + 1);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var panel = go.AddComponent<T>();
            var rso = new SerializedObject(research);
            var pso = new SerializedObject(panel);
            pso.FindProperty("_station").objectReferenceValue = station;
            foreach (var f in new[] { "_font", "_fillSprite", "_frameSprite", "_buttonSprite", "_holoArt" })
                pso.FindProperty(f).objectReferenceValue = rso.FindProperty(f).objectReferenceValue;
            pso.ApplyModifiedPropertiesWithoutUndo();
            return panel;
        }

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Data/Tycoon"))
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Tycoon");
        }

        private static UnlockChoiceConfig BuildConfig()
        {
            EnsureFolder();
            var config = AssetDatabase.LoadAssetAtPath<UnlockChoiceConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<UnlockChoiceConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }
            config.SetGrades(new List<UnlockGradeEntry>
            {
                // 주민 추방 (main M-336, 사용자 결정 2026-11-27): 엔드리스는 처음부터 — 정책과 함께 소형에서 (REVIEW_1115 "개별 추방은 늘 가능")
                new UnlockGradeEntry(1, StationRule.Policies | StationRule.Exile),
                new UnlockGradeEntry(2, StationRule.None,
                    new UnlockOption("synthesis1", "합성 1단계",
                        "모듈을 규격 모양으로 빈틈없이 채워 더 강한 진화 모듈로 합칩니다.\n열림: 1단계 레시피 · 합성 창",
                        StationRule.Synthesis),
                    // 13-7 (사용자 결정 2026-10-16): 열 ↔ 유성우 교환 — 핵융합로 · 제련소 · 방열판이 중형에 열리므로 열이 중형과 짝,
                    // 중형 유성우는 봇 7판 중 3판이 쓰러지는 불리한 선택이었음
                    // CONNECT A10 온기 (사용자 결정 2026-11-28): 열이 열리면 과열 위험과 온기 보너스가 같이 — 위기만이 아니라 득실이 있는 선택
                    new UnlockOption("heat", "칸 단위 열",
                        "위기: 발열 모듈(핵융합로 · 제련소 · 연료전지 · 데이터 센터) 주변 과열 → 효율 저하 · 파손\n대응: 방열판 건설 · 열 지도\n온기: 거주 · 농장 · 물 설비는 발열 모듈 가까이에서 전력 -20% · 생산 +15%",
                        StationRule.Heat)),
                new UnlockGradeEntry(3, StationRule.None,
                    new UnlockOption("meteor-shower", "유성우 방향 예보",
                        "위기: 유성우 (한 방향에서 여러 파로 쏟아지는 운석)\n대응: 오는 방향 예보 · 센서 어레이 건설 (예보 시간 +)\n예보된 면을 장갑 격벽으로 미리 덮을 수 있어요.",
                        StationRule.MeteorShower)),
                new UnlockGradeEntry(4, StationRule.None,
                    new UnlockOption("synthesis2", "합성 2단계",
                        "더 큰 진화 모듈을 만드는 2단계 레시피가 열립니다.\n열림: 2단계 레시피",
                        StationRule.SynthesisStage2),
                    new UnlockOption("social-crisis", "사회 사건",
                        "위기: 만족도가 낮게 이어지면 파업 경고 → 파업 중 생산 감소\n대응: 무마 · 강경 대응 · 임금 인상 선택지\n만족도를 잘 지키면 위기 없이 지나가요.",
                        StationRule.SocialCrisis)),
                new UnlockGradeEntry(5, StationRule.None,
                    new UnlockOption("policy-expansion", "정책 슬롯 확장",
                        "정책 슬롯이 늘어납니다.\n상시 정책을 더 많이 동시에 걸 수 있어요.",
                        StationRule.PolicyExpansion),
                    // CONNECT_1121 7번 ① (사용자 결정 2026-11-28): 국가급 해금 선택 "방사선 차폐 vs 정책 슬롯 확장" — main M-120 칸 단위 방사선,
                    // 열리면 방사선 차폐실 · 차폐벽 잠금이 풀림 (_requiredRule = Radiation, 메뉴 Grade Rules/Setup Radiation)
                    new UnlockOption("radiation", "방사선 차폐",
                        "위기: 우주 방사선 · 핵융합로 방출 → 한도를 넘는 집의 주민이 힘듦 (만족도 상한 ↓ · 먼저 떠남)\n대응: 방사선 차폐실 · 장갑 격벽(두께) · 안쪽에 집 · 열 · 방사선 지도\n방사선 민감 주민은 안쪽에, 내성 주민은 핵융합로 옆도 괜찮아요.",
                        StationRule.Radiation)),
                new UnlockGradeEntry(6, StationRule.None,
                    new UnlockOption("synthesis3", "합성 3단계",
                        "가장 큰 진화 모듈을 만드는 3단계 이상 레시피가 열립니다.\n열림: 3단계 이상 레시피 (심우주 통신기지 등)",
                        StationRule.SynthesisStage3),
                    // 외부 위협 1차 (사용자 결정 2026-11-28): 함대 습격은 방문 세력과 함께 — 정찰 → 함대 → 기함 (파츠를 노려 꺾기)
                    new UnlockOption("contact", "방문 세력",
                        "위기: 무법 선단 습격 · 정찰 → 함대 → 기함 (기함은 주포 · 방패 · 격납고 · 엔진 · 함교를 하나씩 꺾음)\n대응: 통신 중계소 · 포탑 · 비장의 카드 · 교역 · 협상 · 평판\n상인 연합 · 학술 함대와 교역할 수 있어요.",
                        StationRule.Contact | StationRule.FleetRaid)),
            });
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<UnlockChoiceConfig>(ConfigPath);
        }

        private static ModuleData Module(string assetName)
        {
            foreach (var guid in AssetDatabase.FindAssets($"{assetName} t:ModuleData"))
            {
                var m = AssetDatabase.LoadAssetAtPath<ModuleData>(AssetDatabase.GUIDToAssetPath(guid));
                if (m != null && m.name == assetName)
                    return m;
            }
            Debug.LogWarning($"[TycoonSetup] 모듈 없음: {assetName}");
            return null;
        }

        private static void SetToolModules()
        {
            var tools = new (string Name, StationRule Rule)[]
            {
                ("MD_SensorArray", StationRule.MeteorShower),
                ("MD_Radiator", StationRule.Heat),
                ("MD_CommRelay", StationRule.Contact),
            };
            var grades = AssetDatabase.LoadAssetAtPath<StationGradeConfig>("Assets/_Project/Data/StationGrades.asset");
            var gso = new SerializedObject(grades);
            var list = gso.FindProperty("_grades");
            foreach (var (name, rule) in tools)
            {
                var data = Module(name);
                if (data == null)
                    continue;
                var so = new SerializedObject(data);
                so.FindProperty("_requiredRule").intValue = (int)rule;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(data);

                MoveUnlock(list, data, ToolGrade); // 규칙이 열리는 순간 지을 수 있게
            }
            gso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(grades);
            AssetDatabase.SaveAssets();
        }

        /// <summary>모듈을 모든 등급 해금 목록에서 빼고 grade 등급에 넣는다 (다시 돌려도 같은 결과).</summary>
        private static void MoveUnlock(SerializedProperty grades, ModuleData data, int grade)
        {
            for (int g = 0; g < grades.arraySize; g++)
            {
                var unlocks = grades.GetArrayElementAtIndex(g).FindPropertyRelative("_unlocks");
                for (int i = unlocks.arraySize - 1; i >= 0; i--)
                    if (unlocks.GetArrayElementAtIndex(i).objectReferenceValue == data)
                        unlocks.DeleteArrayElementAtIndex(i);
            }
            var target = grades.GetArrayElementAtIndex(grade).FindPropertyRelative("_unlocks");
            target.arraySize++;
            target.GetArrayElementAtIndex(target.arraySize - 1).objectReferenceValue = data;
        }

        /// <summary>
        /// 13-5 기본 모듈 배치 (사용자 결정 2026-10-15, BALANCE 45번) — 대형이 비어 있고 중형에 몰리던 것을 고르게:
        /// 중형 = 연결 허브 · 구조 프레임(배치 도구) / 대형 = 물 추출기 · 단백질 배양실 + 손상 통제실 · 화물 터미널(중형에서) /
        /// 도시 = 데이터 센터 · 여객 도킹 포트(국가에서) / 국가 = 상업 구역 · 행정 관제소 · 방사선 차폐실(준비 중) 그대로.
        /// 센서 어레이 · 방열판 · 통신 중계소(중형, 규칙)는 Setup Unlock Choices가 맡는다.
        /// </summary>
        [MenuItem("SpaceStation/Tycoon/Setup Modules")]
        public static void SetupModules()
        {
            var placement = new (string Name, int Grade)[]
            {
                ("MD_ConnectorHub", 2), ("MD_StructureFrame", 2),
                ("MD_WaterExtractor", 3), ("MD_ProteinVat", 3), ("MD_DamageControl", 3), ("MD_CargoTerminal", 3),
                ("MD_DataCenter", CityGrade), ("MD_PassengerPort", CityGrade),
            };
            var grades = AssetDatabase.LoadAssetAtPath<StationGradeConfig>("Assets/_Project/Data/StationGrades.asset");
            var gso = new SerializedObject(grades);
            var list = gso.FindProperty("_grades");
            foreach (var (name, grade) in placement)
            {
                var data = Module(name);
                if (data != null)
                    MoveUnlock(list, data, grade);
            }
            gso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(grades);
            AssetDatabase.SaveAssets();
            Debug.Log("[TycoonSetup] 기본 모듈 배치: 중형 허브 · 프레임 / 대형 물 추출기 · 단백질 · 손상 통제 · 화물 / 도시 데이터 센터 · 여객 포트");
        }

        private static void SetPolicySlots()
        {
            var policies = AssetDatabase.LoadAssetAtPath<PolicyConfig>("Assets/_Project/Data/Policies/PolicyConfig.asset");
            var so = new SerializedObject(policies);
            var slots = so.FindProperty("_slotsByGrade");
            slots.arraySize = 8;
            for (int i = 0; i < slots.arraySize; i++)
                slots.GetArrayElementAtIndex(i).intValue = i == 0 ? 0 : 1; // 정책 규칙이 열리면 1 (소형 자동)
            so.FindProperty("_expansionSlots").intValue = 2;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(policies);
            AssetDatabase.SaveAssets();
        }

        private static void WireScene()
        {
            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var host = Object.FindFirstObjectByType<SpaceStation.Simulation.SimulationHost>();
            var hso = new SerializedObject(host);
            hso.FindProperty("_unlockChoices").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UnlockChoiceConfig>(ConfigPath);
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(host);

            var station = Object.FindFirstObjectByType<StationController>();
            var research = Object.FindFirstObjectByType<SpaceStation.UI.ResearchPanel>(FindObjectsInactive.Include);
            var contact = Object.FindFirstObjectByType<SpaceStation.UI.ContactPanel>(FindObjectsInactive.Include);
            var anchor = contact != null ? contact.transform : research.transform;
            var old = anchor.parent.Find("UnlockChoicePanel");
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("UnlockChoicePanel", typeof(RectTransform));
            go.transform.SetParent(anchor.parent, false);
            go.transform.SetSiblingIndex(anchor.GetSiblingIndex() + 1);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var panel = go.AddComponent<SpaceStation.UI.UnlockChoicePanel>();
            var rso = new SerializedObject(research);
            var pso = new SerializedObject(panel);
            pso.FindProperty("_station").objectReferenceValue = station;
            foreach (var f in new[] { "_font", "_fillSprite", "_frameSprite", "_buttonSprite", "_holoArt" })
                pso.FindProperty(f).objectReferenceValue = rso.FindProperty(f).objectReferenceValue;
            pso.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
