using System.Collections.Generic;
using System.IO;
using SpaceStation.Building;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 13-1 장 틀 그레이박스 설정 (SpaceStation/Chapters/...).
    /// 장 3개를 만든다 — 장 N의 해금 · 새 요구 · 이벤트 규모 = 등급 N-1의 값 (그 등급에서 다음 등급으로 크던 구간이 한 장),
    /// 필수 목표 = 다음 등급 도달 (1장 소형 · 2장 중형 · 3장 대형, D-2). 선택 목표 · 절정(운석 연타) · 방향 선택지는 틀 확인용 임시 값
    /// (실제 내용은 13-4 · 13-6 · 13-8에서). 난이도 프리셋의 등급별 간격 배율을 장별 값으로 옮기고, 게임 씬에 연결 + 장 화면을 붙인다.
    /// </summary>
    public static class ChapterSetup
    {
        private const string GameScene = "Assets/_Project/Scenes/Main.unity";
        private const string Folder = "Assets/_Project/Data/Chapters";
        private const string GradesPath = "Assets/_Project/Data/StationGrades.asset";

        [MenuItem("SpaceStation/Chapters/Setup Greybox")]
        public static void Setup()
        {
            var grades = AssetDatabase.LoadAssetAtPath<StationGradeConfig>(GradesPath);
            if (grades == null || grades.Grades.Count < 4)
            {
                Debug.LogError("[ChapterSetup] 등급 설정을 찾지 못함: " + GradesPath);
                return;
            }
            Directory.CreateDirectory(Folder);

            var ch1 = Chapter(1, grades, "깨어남", "",
                optional: (ChapterGoalKind.Population, 8, ResourceType.Metal, 0f, metalReward: 40f, research: 0, repairs: 0),
                waves: 2, hits: 1, warning: 90f,
                ("remember", "지구 쪽 창을 열어 둔다", "꺼져 가는 불빛을 계속 지켜본다"), ("forget", "항로만 본다", "뒤돌아보지 않고 앞으로 간다"));
            var ch2 = Chapter(2, grades, "배치", "중형 정거장으로 커지며, 어디에 무엇을 둘지가 생존을 가른다.",
                optional: (ChapterGoalKind.Stock, 0, ResourceType.Metal, 150f, metalReward: 0f, research: 1, repairs: 0),
                waves: 3, hits: 2, warning: 180f,
                ("reach", "멀리 뻗는다", "새 신호 쪽으로 정거장을 넓힌다"), ("shield", "안쪽을 다진다", "중심부를 겹겹이 감싼다"));
            var ch3 = Chapter(3, grades, "무리 합류", "대형 정거장에 닿으며, 여러 무리가 한 지붕 아래 모인다.",
                optional: (ChapterGoalKind.Population, 50, ResourceType.Metal, 0f, metalReward: 0f, research: 0, repairs: 1),
                waves: 4, hits: 3, warning: 180f,
                ("open", "문을 연다", "오는 무리를 되도록 받는다"), ("order", "질서를 세운다", "받기 전에 규칙부터 세운다"));

            // 13-2 방향 선택 → 코어 성격 축 (장 전환 방향 = 크게, 곁가지 축 = 작게 · 보통 — 임시 값)
            Shifts(ch1, 0, (CoreAxis.Memory, CorePole.First, ShiftSize.Large)); // 13-4: 1장 = 기억 축 (지구를 볼까)
            Shifts(ch1, 1, (CoreAxis.Memory, CorePole.Second, ShiftSize.Large));
            Shifts(ch2, 0, (CoreAxis.Scope, CorePole.Second, ShiftSize.Large), (CoreAxis.Memory, CorePole.Second, ShiftSize.Small));
            Shifts(ch2, 1, (CoreAxis.Control, CorePole.First, ShiftSize.Medium), (CoreAxis.Scope, CorePole.First, ShiftSize.Medium));
            Shifts(ch3, 0, (CoreAxis.Care, CorePole.Second, ShiftSize.Large), (CoreAxis.Control, CorePole.Second, ShiftSize.Small));
            Shifts(ch3, 1, (CoreAxis.Control, CorePole.First, ShiftSize.Large), (CoreAxis.Care, CorePole.First, ShiftSize.Small));
            CoreLines();

            // 13-3 이민선 시계 + 종족 (사용자 결정 2026-10-18: 시작 토끼 → 3장 곰, 2장부터 약 4분 · 4~6명 · 1분 전 예보, 2장부터 자연 증가 느리게)
            var ark = ArkShips(out var rabbit, out var bear, out var fox, out var penguin, out var dog, out var cat);
            Ships(ch1, false, null, 1f);
            Ships(ch2, true, null, 3f);
            Ships(ch3, true, bear, 3f);

            // 13-4 1장 튜토리얼 (사용자 결정 2026-10-18): 코어 기동 9단계 · 내부 안내 · 컷신 · 목표 · 첫 긴 밤
            var boot = CoreBootTutorial();
            var interior = InteriorGuide();
            ChapterOne(ch1, interior);

            // 13-5a 탐사 (사용자 결정 2026-10-18 D-6): 2장 신호 = 소행성 · 난파선 · 파편 지대, 센서 어레이 · 구조 프레임을 2장에서 엶
            Exploration();
            Signals(ch2, SiteKind.Asteroid, SiteKind.Wreck, SiteKind.DebrisField);
            AddUnlocks(ch2, M("MD_SensorArray"), M("MD_StructureFrame"));

            // 13-5b 기록 복원 (사용자 결정 2026-10-18 D-7): 4갈래 × 3단계 · 3단계 봉인(기록 조각) · 2장부터 (연구소도 2장에서 엶)
            var recordResearch = Records();
            MoveUnlock(ch1, ch2, M("MD_ResearchLab"));
            CleanFragments(ch1, 1); // 절정을 깔끔히 버티면 조각 (1장 몫은 2장에서 씀)
            CleanFragments(ch2, 1);
            CleanFragments(ch3, 1); // 14-3 보완: 3 · 4장 깔끔 보상에도 — 4장 중반부터 연구소가 놀았음

            // 13-5c 2장 구성 (사용자 결정 2026-10-18): 평소 유성우 = 시작 3분 뒤 1파 · 이후 7~10분마다 3파, 절정 = 큰 유성우(두 방향 연속 · 파당 2개 · 막은 비율 + 파괴),
            // 목표 = 필수 3(중형 · 유성우 버티기 · 신호 밝히기) + 선택 2(지점 닿기 · 기록 하나 되살리기), 연결 허브도 2장에서
            ChapterTwo(ch2);
            AddUnlocks(ch2, M("MD_ConnectorHub"));

            // 13-6a 3장 정책 · 종족 반응 · 긴장도 (사용자 결정 2026-10-18): 정책 규칙 3장부터 · 1칸 → 대형 도달 때 2칸 · 4종 · 적용 30초 · 교체 3분
            ChapterThreePolicies(ch3);
            Society();

            // 13-6c 3장 구성 (사용자 결정 2026-10-18 · 19): 목표 = 필수 3(대형 · 첫 이민선 맞이하기 · 정책 하나 시행) + 선택 2(휴게실 가동 · 여객 도킹 포트 짓기),
            // 절정 = 대이주(예고 3분 · 배 3척 · 45초 간격 · 척당 5~7명 · 정리 90초), 여객 도킹 포트를 3장에서 엶 (D-11)
            ChapterThree(ch3);
            AddUnlocks(ch3, M("MD_PassengerPort"), Memorial()); // 14-7c 추모관 (첫 '떠남'이 생기는 장)

            // 13-7a 꺼져 가는 지구의 불빛 (사용자 결정 2026-10-19: 장 안에서 서서히 + 장 전환 때 크게, 1장 100% → 3장 끝 약 48%)
            SetEarthLights(ch1, 1f, 0.92f, 900f);
            SetEarthLights(ch2, 0.8f, 0.7f, 1800f);
            SetEarthLights(ch3, 0.6f, 0.48f, 1800f); // 14-0: 마지막 장이 아니게 됨 → 4장 시작 때 크게 꺼짐 (마지막 한 번 더 꺼지는 값은 7장)

            // 13-7b 장 전환 연출의 옛 녹음 조각 (사용자 결정 2026-10-19: 방주에 남은 인간의 기록, T8 — 확인용 초안)
            Transmission(ch1, "기록 07. 시험 운항은 성공이다. 생명 유지 장치는 우리가 아니라 저 아이들에게 맞췄다.");
            Transmission(ch2, "기록 12. 마지막 회의가 끝났다. 남는 쪽이 우리라는 데, 아무도 반대하지 않았다.");
            Transmission(ch3, "기록 19. 판단은 코어에게 맡긴다. 우리보다 나은 선택을 하기를.");

            // 14-0 4~7장 틀 (그레이박스 — 실제 내용은 14-1 · 14-2 · 14-4 · 14-5)
            var chapters = new List<ChapterData> { ch1, ch2, ch3 };
            chapters.AddRange(LaterChapters(grades, fox, penguin, dog, cat));

            var configPath = Folder + "/Chapters.asset";
            var config = AssetDatabase.LoadAssetAtPath<ChapterConfig>(configPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<ChapterConfig>();
                AssetDatabase.CreateAsset(config, configPath);
            }
            SetChapterList(config, chapters);
            MemorialConfig(config);
            AssetDatabase.SaveAssets();

            // 씬: 호스트 연결 + 장 화면
            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var host = Object.FindFirstObjectByType<SpaceStation.Simulation.SimulationHost>();
            var hso = new SerializedObject(host);
            hso.FindProperty("_chapters").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ChapterConfig>(configPath);
            hso.FindProperty("_core").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CoreConfig>(CorePath);
            hso.FindProperty("_arkShips").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ArkShipConfig>(ArkPath);
            hso.FindProperty("_campaignTutorial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TutorialData>(BootPath); // 합본: 캠페인 칸 (엔드리스 = _tutorial 그대로)
            hso.FindProperty("_exploration").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ExplorationConfig>(ExplorePath); // 서사판 = 코어 기동 (메뉴 Tutorial/Setup을 다시 돌리면 공통 튜토리얼로 바뀜 → 이 메뉴를 뒤에 다시)
            hso.FindProperty("_records").objectReferenceValue = AssetDatabase.LoadAssetAtPath<RecordConfig>(RecordPath);
            hso.FindProperty("_society").objectReferenceValue = AssetDatabase.LoadAssetAtPath<SocietyConfig>(SocietyPath);
            // 13-5b 연구 목록 = 기록 4갈래 + 정비 자동화 (메뉴 Research/Setup을 다시 돌리면 공통 6분야로 바뀜 → 이 메뉴를 뒤에 다시)
            var researchList = hso.FindProperty("_campaignResearchCategories"); // 합본: 캠페인 칸 (엔드리스 = _researchCategories 그대로)
            researchList.arraySize = recordResearch.Count;
            for (int i = 0; i < recordResearch.Count; i++)
                researchList.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<ResearchCategoryData>(recordResearch[i]); // 경로로 다시 (막 만든 에셋을 그대로 넣으면 null로 저장됐음)
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(host);

            var station = Object.FindFirstObjectByType<StationController>();
            var clock = Object.FindFirstObjectByType<SimulationClock>();
            var research = Object.FindFirstObjectByType<SpaceStation.UI.ResearchPanel>(FindObjectsInactive.Include);
            var result = Object.FindFirstObjectByType<SpaceStation.UI.ResultScreen>(FindObjectsInactive.Include);
            var parent = research.transform.parent;
            var old = parent.Find("ChapterView");
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("ChapterView", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            // 결과 화면(게임 오버)보다 아래, 다른 HUD 창보다 위
            if (result != null && result.transform.parent == parent)
                go.transform.SetSiblingIndex(result.transform.GetSiblingIndex());
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var view = go.AddComponent<SpaceStation.UI.ChapterView>();
            var rso = new SerializedObject(research);
            var vso = new SerializedObject(view);
            vso.FindProperty("_station").objectReferenceValue = station;
            vso.FindProperty("_clock").objectReferenceValue = clock;
            foreach (var f in new[] { "_font", "_fillSprite", "_frameSprite", "_buttonSprite", "_holoArt" })
                vso.FindProperty(f).objectReferenceValue = rso.FindProperty(f).objectReferenceValue;
            // 정거장 패널 = 튜토리얼 화면이 쓰는 자원 패널 (카드를 그 아래에 붙임)
            var tutorial = Object.FindFirstObjectByType<SpaceStation.UI.TutorialView>(FindObjectsInactive.Include);
            if (tutorial != null)
                vso.FindProperty("_stationPanel").objectReferenceValue = new SerializedObject(tutorial).FindProperty("_resourcePanel").objectReferenceValue;
            vso.ApplyModifiedPropertiesWithoutUndo();

            // 13-2 코어 로그 창 (장 화면 바로 앞 — 장 결과 창이 그 위를 덮음)
            var oldLog = parent.Find("CoreLogPanel");
            if (oldLog != null)
                Object.DestroyImmediate(oldLog.gameObject);
            var logGo = new GameObject("CoreLogPanel", typeof(RectTransform));
            logGo.transform.SetParent(parent, false);
            logGo.transform.SetSiblingIndex(go.transform.GetSiblingIndex());
            var lrt = (RectTransform)logGo.transform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;
            var logPanel = logGo.AddComponent<SpaceStation.UI.CoreLogPanel>();
            var lso = new SerializedObject(logPanel);
            lso.FindProperty("_station").objectReferenceValue = station;
            foreach (var f in new[] { "_font", "_fillSprite", "_frameSprite", "_buttonSprite", "_holoArt" })
                lso.FindProperty(f).objectReferenceValue = rso.FindProperty(f).objectReferenceValue;
            lso.ApplyModifiedPropertiesWithoutUndo();

            // 13-5a 탐사 창 ([관리] 메뉴 '탐사') + 정거장 바깥 지점 표시
            var oldExplore = parent.Find("ExplorationPanel");
            if (oldExplore != null)
                Object.DestroyImmediate(oldExplore.gameObject);
            var exploreGo = new GameObject("ExplorationPanel", typeof(RectTransform));
            exploreGo.transform.SetParent(parent, false);
            exploreGo.transform.SetSiblingIndex(logGo.transform.GetSiblingIndex());
            var ert = (RectTransform)exploreGo.transform;
            ert.anchorMin = Vector2.zero;
            ert.anchorMax = Vector2.one;
            ert.offsetMin = Vector2.zero;
            ert.offsetMax = Vector2.zero;
            var explorePanel = exploreGo.AddComponent<SpaceStation.UI.ExplorationPanel>();
            var eso = new SerializedObject(explorePanel);
            eso.FindProperty("_station").objectReferenceValue = station;
            foreach (var f in new[] { "_font", "_fillSprite", "_frameSprite", "_buttonSprite", "_holoArt" })
                eso.FindProperty(f).objectReferenceValue = rso.FindProperty(f).objectReferenceValue;
            eso.ApplyModifiedPropertiesWithoutUndo();
            var oldView = GameObject.Find("ExplorationView");
            if (oldView != null)
                Object.DestroyImmediate(oldView);
            var viewGo = new GameObject("ExplorationView");
            var exploreView = viewGo.AddComponent<SpaceStation.UI.ExplorationView>();
            var xso = new SerializedObject(exploreView);
            xso.FindProperty("_station").objectReferenceValue = station;
            xso.FindProperty("_material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/M_DefenseRange.mat");
            xso.FindProperty("_font").objectReferenceValue = rso.FindProperty("_font").objectReferenceValue;
            xso.FindProperty("_labelRoot").objectReferenceValue = parent as RectTransform;
            // 지점 모습 (바위는 배경 소행성 재질 + 새 재질 3개, 난파선은 Blender 모델 — 사용자 결정 2026-10-18)
            var ambient = Object.FindFirstObjectByType<SpaceStation.Building.AmbientSpace>(FindObjectsInactive.Include);
            var aso = ambient != null ? new SerializedObject(ambient) : null;
            xso.FindProperty("_rockMaterial").objectReferenceValue = aso?.FindProperty("_rockMaterial").objectReferenceValue;
            xso.FindProperty("_wreckModel").objectReferenceValue = WreckModel();
            xso.FindProperty("_iceMaterial").objectReferenceValue = ExploreMaterial("M_ExploreIce", new Color(0.62f, 0.84f, 0.98f), 0.85f, 0.05f, new Color(0.04f, 0.12f, 0.2f));
            xso.FindProperty("_hullMaterial").objectReferenceValue = ExploreMaterial("M_ExploreHull", new Color(0.42f, 0.43f, 0.46f), 0.45f, 0.65f, Color.black);
            xso.FindProperty("_glowMaterial").objectReferenceValue = ExploreMaterial("M_ExploreGlow", Color.white, 0.5f, 0f, Color.white);
            xso.ApplyModifiedPropertiesWithoutUndo();

            // 13-4 장 직전 컷신 (다른 HUD 위 — 재생할 때 맨 앞으로 옮김)
            var oldIntro = parent.Find("ChapterIntroView");
            if (oldIntro != null)
                Object.DestroyImmediate(oldIntro.gameObject);
            var introGo = new GameObject("ChapterIntroView", typeof(RectTransform));
            introGo.transform.SetParent(parent, false);
            var irt = (RectTransform)introGo.transform;
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = Vector2.zero;
            irt.offsetMax = Vector2.zero;
            var intro = introGo.AddComponent<SpaceStation.UI.ChapterIntroView>();
            var iso = new SerializedObject(intro);
            iso.FindProperty("_station").objectReferenceValue = station;
            iso.FindProperty("_clock").objectReferenceValue = clock;
            foreach (var f in new[] { "_font", "_fillSprite", "_frameSprite", "_buttonSprite", "_holoArt" })
                iso.FindProperty(f).objectReferenceValue = rso.FindProperty(f).objectReferenceValue;
            iso.ApplyModifiedPropertiesWithoutUndo();

            // 13-6b 이민선 모습 + 처음 만나는 종족 도킹 연출 (재생할 때 HUD 맨 앞으로 옮기고 다른 HUD는 감춤)
            var oldArk = parent.Find("ArkShipView");
            if (oldArk != null)
                Object.DestroyImmediate(oldArk.gameObject);
            var arkGo = new GameObject("ArkShipView", typeof(RectTransform));
            arkGo.transform.SetParent(parent, false);
            var art = (RectTransform)arkGo.transform;
            art.anchorMin = Vector2.zero;
            art.anchorMax = Vector2.one;
            art.offsetMin = Vector2.zero;
            art.offsetMax = Vector2.zero;
            var arkView = arkGo.AddComponent<SpaceStation.UI.ArkShipView>();
            var avo = new SerializedObject(arkView);
            avo.FindProperty("_station").objectReferenceValue = station;
            avo.FindProperty("_clock").objectReferenceValue = clock;
            foreach (var f in new[] { "_font", "_fillSprite", "_frameSprite", "_buttonSprite", "_holoArt" })
                avo.FindProperty(f).objectReferenceValue = rso.FindProperty(f).objectReferenceValue;
            avo.FindProperty("_shipModel").objectReferenceValue = ArkShipModel();
            avo.FindProperty("_flameMaterial").objectReferenceValue = ArkFlameMaterial();
            avo.ApplyModifiedPropertiesWithoutUndo();

            // 13-7b 장 전환 연출 (재생할 때 HUD 맨 앞으로 옮기고 다른 HUD는 감춤 — 이민선 연출과 같은 무대)
            var oldTransition = parent.Find("ChapterTransitionView");
            if (oldTransition != null)
                Object.DestroyImmediate(oldTransition.gameObject);
            var transitionGo = new GameObject("ChapterTransitionView", typeof(RectTransform));
            transitionGo.transform.SetParent(parent, false);
            var trt = (RectTransform)transitionGo.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            var transitionView = transitionGo.AddComponent<SpaceStation.UI.ChapterTransitionView>();
            var tso = new SerializedObject(transitionView);
            tso.FindProperty("_station").objectReferenceValue = station;
            tso.FindProperty("_clock").objectReferenceValue = clock;
            foreach (var f in new[] { "_font", "_fillSprite", "_frameSprite", "_buttonSprite", "_holoArt" })
                tso.FindProperty(f).objectReferenceValue = rso.FindProperty(f).objectReferenceValue;
            tso.ApplyModifiedPropertiesWithoutUndo();

            // 13-7c 주민 한마디 (왼쪽 아래 한 줄 — 연출이 HUD를 감추는 동안엔 시간이 멈춰 기다림)
            var oldRemarks = parent.Find("ResidentRemarksView");
            if (oldRemarks != null)
                Object.DestroyImmediate(oldRemarks.gameObject);
            var remarksGo = new GameObject("ResidentRemarksView", typeof(RectTransform));
            remarksGo.transform.SetParent(parent, false);
            var rrt = (RectTransform)remarksGo.transform;
            rrt.anchorMin = Vector2.zero;
            rrt.anchorMax = Vector2.one;
            rrt.offsetMin = Vector2.zero;
            rrt.offsetMax = Vector2.zero;
            var remarksView = remarksGo.AddComponent<SpaceStation.UI.ResidentRemarksView>();
            var mso = new SerializedObject(remarksView);
            mso.FindProperty("_station").objectReferenceValue = station;
            mso.FindProperty("_clock").objectReferenceValue = clock;
            foreach (var f in new[] { "_font", "_fillSprite", "_frameSprite", "_buttonSprite", "_holoArt" })
                mso.FindProperty(f).objectReferenceValue = rso.FindProperty(f).objectReferenceValue;
            mso.ApplyModifiedPropertiesWithoutUndo();

            // 13-7a 꺼져 가는 지구 (정거장 바깥 배경 — HUD가 아니라 씬 맨 위)
            foreach (var oldEarth in Object.FindObjectsByType<SpaceStation.UI.EarthView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(oldEarth.gameObject);
            var earthGo = new GameObject("EarthView");
            var earthView = earthGo.AddComponent<SpaceStation.UI.EarthView>();
            var earthSo = new SerializedObject(earthView);
            earthSo.FindProperty("_station").objectReferenceValue = station;
            earthSo.FindProperty("_clock").objectReferenceValue = clock;
            earthSo.FindProperty("_model").objectReferenceValue = EarthModel(out var earthMaterial);
            earthSo.FindProperty("_material").objectReferenceValue = earthMaterial;
            earthSo.ApplyModifiedPropertiesWithoutUndo();

            AddCampaignCheckpoints(station);
            AddDebrisBandView(station);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[ChapterSetup] 장 3개 · 코어 성격 · 이민선 · 종족 · 난이도 장별 간격 · 게임 씬 연결 · 장 화면 · 코어 로그 창 완료");
        }

        /// <summary>13-7d 캠페인 실패 안전망 (장 시작 · 절정 예고 체크포인트 + 게임 오버 다시 시작 지점) — 씬 맨 위 빈 오브젝트.</summary>
        public static void AddCampaignCheckpoints(StationController station)
        {
            foreach (var old in Object.FindObjectsByType<SpaceStation.UI.CampaignCheckpoints>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("CampaignCheckpoints");
            var checkpoints = go.AddComponent<SpaceStation.UI.CampaignCheckpoints>();
            var so = new SerializedObject(checkpoints);
            so.FindProperty("_station").objectReferenceValue = station;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// 14-1d 4장 위기 '파편 띠' 고리 (씬 맨 위 빈 오브젝트) — 바위 = 배경 소행성 재질, 조각 = 탐사 선체 재질.
        /// 열려 있는 씬에서 부름 (에셋은 씬을 연 뒤 경로로 — 먼저 잡은 참조는 씬을 열면 끊김).
        /// </summary>
        public static void AddDebrisBandView(StationController station)
        {
            foreach (var old in Object.FindObjectsByType<SpaceStation.UI.DebrisBandView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("DebrisBandView");
            var view = go.AddComponent<SpaceStation.UI.DebrisBandView>();
            var so = new SerializedObject(view);
            so.FindProperty("_station").objectReferenceValue = station;
            var ambient = Object.FindFirstObjectByType<SpaceStation.Building.AmbientSpace>(FindObjectsInactive.Include);
            so.FindProperty("_rockMaterial").objectReferenceValue = ambient != null ? new SerializedObject(ambient).FindProperty("_rockMaterial").objectReferenceValue : null;
            so.FindProperty("_hullMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Explore/M_ExploreHull.mat");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>14-1d: 지금 열린 게임 씬에 파편 띠 고리만 붙임 (Setup Greybox 전체를 다시 돌리지 않을 때).</summary>
        [MenuItem("SpaceStation/Chapters/Setup Debris Band View (4장 파편 띠)")]
        public static void SetupDebrisBandView()
        {
            var scene = EditorSceneManager.GetActiveScene();
            var station = Object.FindFirstObjectByType<StationController>();
            if (scene.path != GameScene || station == null)
            {
                Debug.LogError("[ChapterSetup] 게임 씬(Main)을 열고 다시 — StationController가 없음");
                return;
            }
            AddDebrisBandView(station);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[ChapterSetup] 파편 띠 고리 (DebrisBandView)");
        }

        private const string CorePath = "Assets/_Project/Data/Chapters/CoreConfig.asset";
        private const string ArkPath = "Assets/_Project/Data/Chapters/ArkShipConfig.asset";

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        /// <summary>
        /// 13-3 종족 2종 + 이민선 설정 (사용자 결정 2026-10-18 D-8: 기본값 = 사회 1 + 기술 1 + 견딤 1, 값은 그레이박스 초안).
        /// 토끼: 의료 중시 · 통제에 순응 · 식량 생산 + / 곰: 여가 중시 · 통제에 반발 · 수리 속도 + · 열에 강함.
        /// </summary>
        private static ArkShipConfig ArkShips(out SpeciesData rabbit, out SpeciesData bear, out SpeciesData fox, out SpeciesData penguin, out SpeciesData dog, out SpeciesData cat)
        {
            rabbit = LoadOrCreate<SpeciesData>(Folder + "/SP_Rabbit.asset");
            rabbit.EditorSet("rabbit", "토끼", "겁이 많지만 부지런한 무리. 아플 때 돌봐 줄 곳을 먼저 찾고, 텃밭을 잘 가꾼다.",
                ResidentNeed.Medical, 0.5f, 0.5f, ResidentTrait.Gardener, 0.02f, 0.1f, 0f, 0f);
            EditorUtility.SetDirty(rabbit);
            bear = LoadOrCreate<SpeciesData>(Folder + "/SP_Bear.asset");
            bear.EditorSet("bear", "곰", "힘이 세고 얽매이기 싫어하는 무리. 쉬고 노는 자리를 중시하고, 고치는 손이 빠르다.",
                ResidentNeed.Recreation, 0.5f, -0.5f, ResidentTrait.Technician, 0.02f, 0.1f, 0.5f, 0f);
            // 13-6b 이민선 띠 색 · 처음 맞을 때 코어 독백 (사용자 피드백 2026-10-19: 말투가 어색함 → 1장 코어 기동처럼 짧은 관찰 · 혼잣말로, 확인용 초안)
            rabbit.EditorSetShip(new Color(0.95f, 0.62f, 0.72f), "토끼들이 탄 배다. 낯익은 얼굴들이다.");
            bear.EditorSetShip(new Color(0.62f, 0.4f, 0.22f),
                "배 한 척이 방주에 닿았다. 선체가 온통 그을렸다.", // 독백은 도킹을 마친 뒤에 나옴
                "곰들이 타고 있다. 지구에서 여기까지, 쉽지 않은 길이었을 거다.",
                "들일지 돌려보낼지, 이번엔 내가 정해야 한다.");
            // 13-7c 주민 한마디 (사용자 결정 2026-10-19: 종족마다 말투 — 토끼 = 조심스럽고 다정한 존댓말, 곰 = 짧고 투박한 말, 확인용 초안)
            // 장 시작 = 지난 절정 결과(Clean · Hurt · Lost)가 붙은 키 먼저 → 결과 반응을 겸함. 곰은 3장 첫 배로 오므로 그 뒤 사건만
            rabbit.EditorSetRemarks(
                ("chapter.start.1", "불이 들어왔어요! 이제 여기서 살 수 있는 거죠?"),
                ("chapter.start.2.Clean", "긴 밤을 아무도 안 다치고 넘겼어요. 코어 덕분이에요."),
                ("chapter.start.2.Hurt", "밤새 무서웠어요. 그래도 다들 살아 있어요."),
                ("chapter.start.2.Lost", "어젯밤 일은 아직 생각하기 싫어요."),
                ("chapter.start.2", "정거장이 조금씩 커지고 있어요."),
                ("chapter.start.3.Clean", "별똥비가 다 비켜 갔어요! 정말 다행이에요."),
                ("chapter.start.3.Hurt", "여기저기 긁혔지만, 그래도 버텼어요."),
                ("chapter.start.3.Lost", "부서진 방을 볼 때마다 마음이 아파요."),
                ("chapter.start.3", "다른 무리도 온다는 소문이 있어요. 조금 떨려요."),
                ("climax.warning.1", "밤이 길어진대요. 불이 꺼지면 어떡하죠?"),
                ("climax.warning.2", "큰 별똥비가 온대요. 방 안쪽에 있을게요."),
                ("climax.warning.3", "배가 여러 척 온대요. 다들 들어올 자리가 있을까요?"),
                // 14-1d 4장 (장 시작 = 3장 대이주 결과 반응 · 파편 띠 예고)
                ("chapter.start.4.Clean", "새 이웃이 많이 늘었어요. 복도가 북적북적해요."),
                ("chapter.start.4.Hurt", "다 함께 오지는 못했지만, 온 분들은 잘 지내요."),
                ("chapter.start.4.Lost", "떠난 분들 방이 아직 비어 있어요."),
                ("chapter.start.4", "하늘에 반짝이는 조각이 늘었대요. 별똥별일까요?"),
                ("climax.warning.4", "파편이 하늘을 덮는대요. 그동안은 방을 나눠 써야겠어요."),
                // 14-2d 5장 (장 시작 = 4장 파편 띠 결과 반응 · 폭풍 예고) · 6장 시작 = 폭풍 결과 반응
                ("chapter.start.5.Clean", "좁아도 다 같이 들어왔어요. 복도에서 인사할 이웃이 늘었어요."),
                ("chapter.start.5.Hurt", "방이 모자랐지만, 온 분들과는 잘 나눠 쓰고 있어요."),
                ("chapter.start.5.Lost", "떠난 분들 자리에 아직 아무도 안 들어가요."),
                ("chapter.start.5", "공기가 따끔따끔해요. 창가 방은 조금 무서워요."),
                ("climax.warning.5", "뜨거운 바람이 온대요. 안쪽 방으로 옮겨도 될까요?"),
                ("chapter.start.6.Clean", "바람이 지나갔어요. 아무도 안 다쳤대요."),
                ("chapter.start.6.Hurt", "바깥쪽 벽이 그을렸어요. 그래도 다들 있어요."),
                ("chapter.start.6.Lost", "바깥쪽에 살던 분들이 안 보여요."),
                // 14-4 6장 (장 시작 = 폭풍 결과 반응 · 물음의 시간 예고) · 7장 시작 = 물음의 시간 결과 반응
                ("chapter.start.6", "복도에서 언성이 높아졌어요. 다들 지친 것 같아요."),
                ("climax.warning.6", "다들 코어에게 물어보러 간대요. 저도 궁금한 게 있어요."),
                ("chapter.start.7.Clean", "코어가 다 들어 줬어요. 조금 마음이 놓여요."),
                ("chapter.start.7.Hurt", "대답은 들었는데, 아직 마음이 복잡해요."),
                ("chapter.start.7.Lost", "복도가 조용해요. 인사할 이웃이 많이 줄었어요."),
                // 14-5d 7장 (대함대 예고 · 고양이 맞이)
                ("climax.warning.7", "큰 함대가 온대요. 무서워도 코어 곁에 있을게요."),
                ("ship.new.cat", "고양이들이에요! 말없이 창가에만 앉아 있어요."),
                // 14-7 엔딩 뒤 (계속 플레이) — 번영 · 상처 (홀로 남은 코어는 주민이 없음)
                ("ending.Prosperous", "여기가 우리 새 집이에요. 이제 무섭지 않아요."),
                ("ending.Scarred", "많이 다쳤지만, 그래도 우리 집이에요."),
                ("ship.new.dog", "강아지들이에요! 인사를 정말 씩씩하게 해요."),
                ("ship.new.bear", "곰이라니, 덩치가 커서 조금 무서워요. 그래도 잘 지내 볼게요."),
                ("ship.new.fox", "여우들이에요! 손재주가 좋다던데, 고장 난 것도 고쳐 줄까요?"),
                ("ship.new.penguin", "펭귄들이에요! 더위를 많이 탄대요. 시원한 방을 봐 줘야겠어요."),
                ("ship.accept", "새 이웃이 왔어요! 방을 같이 꾸며야겠어요."),
                ("ship.partial", "다 같이 오지는 못했네요. 남은 분들도 무사하면 좋겠어요."),
                ("ship.refuse", "배가 돌아가요. 저 안에도 누군가 있었을 텐데."));
            bear.EditorSetRemarks(
                ("climax.warning.3", "배가 더 온다고. 자리는 만들면 된다."),
                ("chapter.start.4.Clean", "많이 왔군. 좁아도 괜찮다."),
                ("chapter.start.4", "밖이 시끄럽다. 조각들이 떠다닌다."),
                ("climax.warning.4", "밖으로는 못 넓힌다. 안에서 버틴다."),
                ("chapter.start.5", "공기가 달라졌다. 벽을 더 세워야 한다."),
                ("climax.warning.5", "더운 건 괜찮다. 약한 애들부터 안으로 보내라."),
                ("chapter.start.6.Clean", "버텼군. 벽이 제 몫을 했다."),
                ("chapter.start.6.Hurt", "그을렸다. 고치면 된다."),
                ("chapter.start.6.Lost", "바깥 칸이 비었다. 말은 안 하겠다."),
                ("chapter.start.6", "복도가 시끄럽다. 말이 거칠어졌다."),
                ("climax.warning.6", "물을 게 있다. 코어가 답해야 한다."),
                ("chapter.start.7.Clean", "답은 들었다. 일단 믿어 본다."),
                ("chapter.start.7.Hurt", "답이 마음에 안 든다. 그래도 남는다."),
                ("chapter.start.7.Lost", "많이 떠났다. 우리는 일단 남았다."),
                ("climax.warning.7", "함대가 온다. 포대 옆은 우리가 맡는다."),
                ("ship.new.cat", "고양이군. 제멋대로겠지. 우리랑 비슷하다."),
                ("ending.Prosperous", "다 지켰다. 이제 좀 쉬어도 된다."),
                ("ending.Scarred", "상처는 많다. 그래도 서 있다."),
                ("ship.new.dog", "강아지군. 말은 잘 듣겠지. 그게 걱정이다."),
                ("ship.accept", "또 왔군. 좁으면 붙어 자면 된다."),
                ("ship.partial", "다 못 태웠다고. 그래, 할 수 있는 만큼 한 거다."),
                ("ship.refuse", "돌려보냈군. 우리도 저럴 뻔했다."),
                ("ship.new.fox", "여우군. 손은 빠르겠지. 말은 많겠고."),
                ("ship.new.penguin", "펭귄이군. 더위에 약하다지. 안쪽을 내주면 된다."));
            EditorUtility.SetDirty(rabbit);
            EditorUtility.SetDirty(bear);

            // 14-1b 4장 여우 (사용자 결정 2026-10-26): 손재주 · 호기심 — 여가 중시 · 통제 반응 중간 · 합성 속도 +2%/명(최대 +10%) · 방사선 강함 · 열 보통,
            // 한마디 = 능청스러운 반말 ('~네?' '~지!', 곰의 짧은 '~다.'와 다르게). 문장은 확인용 초안
            fox = LoadOrCreate<SpeciesData>(Folder + "/SP_Fox.asset");
            fox.EditorSet("fox", "여우", "손재주 좋고 호기심 많은 무리. 쉬고 노는 자리를 중시하고, 무엇이든 녹여 새로 만드는 손이 빠르다.",
                ResidentNeed.Recreation, 0.5f, 0f, ResidentTrait.Artisan, 0.02f, 0.1f, 0f, 0.5f);
            fox.EditorSetShip(new Color(0.95f, 0.52f, 0.2f),
                "배 한 척이 방주에 닿았다. 선체가 덧댄 판으로 누덕누덕하다.",
                "여우들이다. 고친 데를 또 고쳐 가며 여기까지 왔다.",
                "좁아진 하늘에, 손 하나가 더 늘지도 모르겠다.");
            fox.EditorSetRemarks(
                ("climax.warning.4", "파편 띠가 온대. 밖으로 못 넓히면 안을 뜯어고치면 되지!"),
                ("chapter.start.5.Clean", "다 받아 냈네? 그 좁은 데서 용케도 말이야."),
                ("chapter.start.5.Hurt", "빠듯했지? 그래도 그만하면 솜씨 좋았어."),
                ("chapter.start.5.Lost", "많이들 떠났네. 다음엔 칸을 더 잘 합쳐 보자고."),
                ("climax.warning.5", "바람이 뜨겁다네? 방사선이야 우리가 맡지, 바깥 자리 줘!"),
                ("chapter.start.6.Clean", "봤지? 바깥도 살 만하다니까!"),
                ("chapter.start.6.Hurt", "살짝 탔네? 덧대면 되지!"),
                ("chapter.start.6.Lost", "바깥이 너무 비었네. 다음엔 벽부터 쌓자고."),
                ("chapter.start.6", "복도가 시끌시끌하네? 구경은 공짜지!"),
                ("climax.warning.6", "다들 코어한테 따지러 간다네? 나도 하나 물어볼까!"),
                ("chapter.start.7.Clean", "말이 통하네? 코어도 제법인걸!"),
                ("chapter.start.7.Hurt", "대답이 좀 빡빡했지? 뭐, 듣기는 들었네!"),
                ("chapter.start.7.Lost", "다들 짐 싸서 나갔네. 말 한마디가 그렇게 비싸다니까."),
                ("climax.warning.7", "기함이 온다네? 떨어진 조각은 내가 다 주워 쓸 거야!"),
                ("ship.new.cat", "고양이네? 눈만 좋고 손은 까딱 안 하겠는걸!"),
                ("ending.Prosperous", "봐, 결국 해냈잖아! 이 정도면 지구보다 낫지?"),
                ("ending.Scarred", "여기저기 덧댔지만, 우리 솜씨가 어디 가겠어?"),
                ("ship.new.dog", "강아지네? 코어 말이라면 뭐든 믿겠는걸!"),
                ("ship.accept", "또 손님이네? 자리야 뭐, 합치고 쌓으면 나오지!"),
                ("ship.partial", "다 못 들였네. 칸만 넉넉했어도 말이야."),
                ("ship.refuse", "돌려보냈어? 저 배에도 쓸 만한 손이 있었을 텐데."),
                ("ship.new.penguin", "펭귄이네? 식히는 일은 저 친구들한테 맡기면 되겠는걸!"));
            EditorUtility.SetDirty(fox);

            // 14-2b 5장 펭귄 (사용자 결정 2026-11-01): 서로 붙어 사는 차분한 무리 — 의료 중시 · 통제 반응 중간 · 방열판 효율 +2%/명(최대 +10%) · 열 약함 · 방사선 보통,
            // 한마디 = 늘 '우리'로 말하는 차분한 존댓말 ('~지요'). 문장은 확인용 초안 (4 · 5장 문구 검수 때)
            penguin = LoadOrCreate<SpeciesData>(Folder + "/SP_Penguin.asset");
            penguin.EditorSet("penguin", "펭귄", "서로 몸을 맞대고 사는 차분한 무리. 아픈 이를 먼저 챙기고, 뜨거운 것을 식히는 법을 잘 안다.",
                ResidentNeed.Medical, 0.5f, 0f, ResidentTrait.Cooler, 0.02f, 0.1f, -0.5f, 0f);
            penguin.EditorSetShip(new Color(0.55f, 0.75f, 0.95f),
                "배 한 척이 방주에 닿았다. 선체에 아직 서리가 남아 있다.",
                "펭귄들이다. 좁은 칸에 서로 붙어 여기까지 왔다.",
                "더운 자리에는 오래 못 있을 거다. 어디에 살게 할지 봐 둬야 한다.");
            penguin.EditorSetRemarks(
                ("climax.warning.5", "더운 바람이 온다지요. 우리는 안쪽으로 모입니다."),
                ("chapter.start.6.Clean", "우리는 모두 여기 있습니다. 벽 덕분이지요."),
                ("chapter.start.6.Hurt", "우리 중 몇은 아직 열이 있지요. 곧 나을 겁니다."),
                ("chapter.start.6.Lost", "우리 자리가 많이 비었습니다. 서로 더 붙어 앉지요."),
                ("chapter.start.6", "복도가 어수선하지요. 우리는 차분히 있겠습니다."),
                ("climax.warning.6", "우리도 묻고 싶은 것이 있지요. 차례를 기다립니다."),
                ("chapter.start.7.Clean", "우리의 물음에 답을 들었지요. 그것으로 됐습니다."),
                ("chapter.start.7.Hurt", "우리 마음에는 아직 물음이 남았지요. 천천히 풀어 가지요."),
                ("chapter.start.7.Lost", "우리 곁이 많이 비었지요. 떠난 이들의 자리는 비워 두겠습니다."),
                ("climax.warning.7", "큰 배들이 온다지요. 우리는 아픈 이들 곁을 지키겠습니다."),
                ("ship.new.cat", "고양이들이군요. 우리와는 조금 떨어져 앉겠다지요."),
                ("ending.Prosperous", "우리는 끝까지 함께 왔지요. 이곳이 우리 자리입니다."),
                ("ending.Scarred", "우리 곁이 많이 비었지요. 그래도 우리는 여기 있습니다."),
                ("ship.new.dog", "강아지들이군요. 우리 곁에도 자리를 내주지요."),
                ("ship.accept", "우리를 받아 주셨군요. 우리도 손을 보태지요."),
                ("ship.partial", "일부만 오른다지요. 우리는 남은 이들을 기억합니다."),
                ("ship.refuse", "돌아가라 하시는군요. 우리는 다른 곳을 찾아보지요."));
            EditorUtility.SetDirty(penguin);

            // 14-4 6장 강아지 (사용자 결정 2026-11-02): 충직한 경비 — 치안 중시 · 통제 순응 · 긴장도 가라앉음 +2%/명(최대 +10%) · 열 보통 · 방사선 보통,
            // 한마디 = 씩씩한 '~습니다!', 무리 가운데 코어를 가장 믿음. 문장은 확인용 초안
            dog = LoadOrCreate<SpeciesData>(Folder + "/SP_Dog.asset");
            dog.EditorSet("dog", "강아지", "코어를 믿고 따르는 무리. 복도를 지키는 일을 중시하고, 곁에 있으면 다른 무리도 한결 차분해진다.",
                ResidentNeed.Security, 0.5f, 0.5f, ResidentTrait.Peacemaker, 0.02f, 0.1f, 0f, 0f);
            dog.EditorSetShip(new Color(0.88f, 0.72f, 0.5f),
                "배 한 척이 방주에 닿았다. 선체가 말끔하게 닦여 있다.",
                "강아지들이다. 내리자마자 줄부터 맞춘다.",
                "나를 믿는다고 한다. 왜 믿는지는 묻지 않는다.");
            dog.EditorSetRemarks(
                ("climax.warning.6", "다들 코어께 묻겠답니다! 저희는 코어를 믿습니다!"),
                ("chapter.start.7.Clean", "다 같이 남았습니다! 코어를 믿길 잘했습니다!"),
                ("chapter.start.7.Hurt", "몇몇이 아직 화가 나 있습니다! 저희가 곁을 지키겠습니다!"),
                ("chapter.start.7.Lost", "많이들 떠났습니다! 저희는 남겠습니다!"),
                ("climax.warning.7", "함대가 옵니다! 저희가 복도를 지키겠습니다!"),
                ("ship.new.cat", "고양이들입니다! 인사를 안 받아 줍니다! 그래도 반갑습니다!"),
                ("ending.Prosperous", "끝까지 지켰습니다! 코어를 믿길 잘했습니다!"),
                ("ending.Scarred", "다 지키진 못했습니다! 남은 자리는 저희가 지키겠습니다!"),
                ("ship.accept", "새로 오신 분들 자리, 저희가 안내하겠습니다!"),
                ("ship.partial", "전부 못 모신 건 아쉽습니다! 다음엔 더 모시겠습니다!"),
                ("ship.refuse", "코어 판단을 믿습니다! 그래도 저 배가 무사하면 좋겠습니다!"));
            EditorUtility.SetDirty(dog);

            // 14-5a 7장 고양이 (사용자 결정 2026-11-30): 제 갈 길을 가는 무리 — 여가 중시 · 통제에 반발 · 요격 눈 (포탑 격추 확률 +2%/명, 최대 +10%) · 더위에 강함 · 방사선 보통,
            // 한마디 = 느긋하고 도도한 반말 ('~거든.' '~려나.', 관심 없는 척하다 한마디씩 정곡). 문장은 확인용 초안 (14-5d)
            cat = LoadOrCreate<SpeciesData>(Folder + "/SP_Cat.asset");
            cat.EditorSet("cat", "고양이", "제 갈 길을 가는 무리. 느긋하게 쉴 자리를 중시하고, 멀리서 다가오는 것을 누구보다 먼저 알아챈다.",
                ResidentNeed.Recreation, 0.5f, -0.5f, ResidentTrait.Spotter, 0.02f, 0.1f, 0.5f, 0f);
            cat.EditorSetShip(new Color(0.72f, 0.68f, 0.86f),
                "배 한 척이 방주에 닿았다. 어느 세력의 표시도 달려 있지 않다.",
                "고양이들이다. 세력 사이를 떠돌다 여기까지 왔다고 한다.",
                "멀리서 오는 것을 먼저 본다고 한다. 지금은 그 눈이 필요하다.");
            cat.EditorSetRemarks( // 7장 첫 배로 오므로 대함대 예고 · 그 뒤 이민선만 (장 시작 반응은 엔딩 14-6에서)
                ("climax.warning.7", "저 배들, 아까부터 보였거든. 이제야 다들 알았으려나."),
                ("ship.accept", "또 손님이네. 저쪽 창가는 내 자리거든."),
                ("ship.partial", "다 못 들였구나. 뭐, 다 들일 수는 없으려나."),
                ("ship.refuse", "돌려보냈네. 우리도 그렇게 떠돌았거든."),
                ("ending.Prosperous", "나쁘지 않은 곳이거든. 여기서 오래 머물러 보려나."),
                ("ending.Scarred", "흠집투성이지만, 이 창가는 아직 따뜻하거든."));
            EditorUtility.SetDirty(cat);

            var ark = LoadOrCreate<ArkShipConfig>(ArkPath);
            ark.EditorSet(rabbit, new List<SpeciesData> { rabbit, bear, fox, penguin, dog, cat },
                new List<AxisShift> { new AxisShift(CoreAxis.Care, CorePole.Second, ShiftSize.Medium), new AxisShift(CoreAxis.Scope, CorePole.Second, ShiftSize.Small) },
                new List<AxisShift> { new AxisShift(CoreAxis.Care, CorePole.First, ShiftSize.Small) },
                new List<AxisShift> { new AxisShift(CoreAxis.Care, CorePole.First, ShiftSize.Medium), new AxisShift(CoreAxis.Scope, CorePole.First, ShiftSize.Small) });
            EditorUtility.SetDirty(ark);
            return ark;
        }

        // ---------------- 13-4 1장 ----------------

        private const string BootPath = "Assets/_Project/Data/Chapters/TUT_CoreBoot.asset";
        private const string InteriorPath = "Assets/_Project/Data/Chapters/TUT_ArkInterior.asset";
        private const string ModuleFolder = "Assets/_Project/Data/Modules/";
        private const string CoreHex = "#9FE8FF"; // ChapterView.CoreTint

        private static ModuleData M(string name)
        {
            var m = AssetDatabase.LoadAssetAtPath<ModuleData>(ModuleFolder + name + ".asset");
            if (m == null)
                Debug.LogError("[ChapterSetup] 모듈 없음: " + name);
            return m;
        }

        /// <summary>본문 = 코어의 짧은 로그 (코어 색) + 조작 안내.</summary>
        private static string Body(string coreLog, string guide) => $"<color={CoreHex}>코어 · {coreLog}</color>\n{guide}";

        /// <summary>
        /// 13-4 코어 기동 (사용자 결정 2026-10-18: 기존 Phase 9 바깥 9단계를 깨어나는 코어의 시점으로 — 코어 로그 한두 줄 + 조작 안내).
        /// 단계 · 목표 · 강조 · 첫 밤 정지는 공통 튜토리얼(TutorialSetup)과 같고 문구만 다름. 문장은 확인용 초안.
        /// </summary>
        private static TutorialData CoreBootTutorial()
        {
            var data = LoadOrCreate<TutorialData>(BootPath);
            data.SetSteps(new[]
            {
                new TutorialStep("감각 연결",
                    Body("빛이 들어온다. 이것이 나를 둘러싼 몸인가.", "외부 센서를 하나씩 이어 정거장을 둘러보세요. 가운데가 코어, 모든 모듈은 코어와 면으로 이어져야 움직입니다."),
                    TutorialGoal.Camera),
                new TutorialStep("금속 확보",
                    Body("몸을 고치고 늘리려면 금속이 필요하다. 가까운 소행성에서 캐 오자.", "<b>산업</b> 탭에서 채굴 도킹을 골라 바깥 면에 붙이세요. 앞쪽 2칸은 채굴선이 드나드는 길이라 비워 둡니다."),
                    TutorialGoal.Build, TutorialHighlight.None, false, M("MD_MiningDock")),
                new TutorialStep("생명 유지 계통",
                    Body("작은 숨소리가 들린다. 토끼 넷. 이들은 숨 쉬고, 마시고, 먹어야 한다.", "산소 생성기 · 물 재활용기 · 농장을 하나씩 지으세요. <b>산소가 바닥나면 방주가 끝납니다.</b>"),
                    TutorialGoal.Build, TutorialHighlight.Resources, false, M("MD_Oxygen"), M("MD_WaterRecycler"), M("MD_Farm")),
                new TutorialStep("전력 계통",
                    Body("모든 계통이 전기를 원한다. 멀리서 오는 햇빛을 받아 두자.", "태양광 패널을 <b>2개</b> 지으세요. 태양광은 낮에만 돌고, 쓰고 <b>남는 전력</b>이 있어야 배터리가 찹니다."),
                    TutorialGoal.Build, TutorialHighlight.Resources, false, M("MD_Solar"), M("MD_Solar")),
                new TutorialStep("축전",
                    Body("곧 지구의 그림자 속으로 들어간다. 빛이 끊겨도 버틸 힘을 모아 두어야 한다.", "밤이 오기 전에 배터리를 지으세요. 배터리는 낮에 남은 전력을 모았다가 밤에 내보냅니다."),
                    TutorialGoal.Build, TutorialHighlight.None, true, M("MD_Battery")),
                new TutorialStep("거주 구역",
                    Body("토끼들이 좁은 코어 안에 웅크리고 있다. 머물 자리를 넓혀 주자.", "거주 모듈을 지으면 수용 인원이 늘고, 만족도가 충분하면 무리가 늘어납니다. 늘어난 만큼 마실 물도 필요하니 물 재활용기를 하나 더 지으세요."),
                    TutorialGoal.Build, TutorialHighlight.Resources, false, M("MD_Habitat"), M("MD_WaterRecycler"), M("MD_WaterRecycler")),
                new TutorialStep("시간 감각",
                    Body("밤은 길다. 하지만 내 시간은 원하는 만큼 빠르게 흐를 수 있다.", "배속을 올려 밤을 한 번 넘겨 보세요. 밤에는 배터리가 모아 둔 전력을 내보내고, 다 쓰면 효율이 떨어집니다."),
                    TutorialGoal.SurviveNight, TutorialHighlight.TimeControl),
                new TutorialStep("자가 정비",
                    Body("몸 한쪽이 삐걱인다. 낡은 곳은 스스로 손봐야 한다.", "모듈은 시간이 지나며 낡습니다. 낡은 모듈을 클릭하고 <b>정비</b>를 누르세요. 정비할수록 최대 내구도가 조금씩 줄어, 많이 낡으면 재건축합니다."),
                    TutorialGoal.Maintain, TutorialHighlight.Maintain),
                new TutorialStep("손상 대응",
                    Body("무언가 다가온다. 돌덩이다. 피할 수 없다면 고친다.", "운석에 맞은 모듈은 <b>파손</b>되어 멈추고, 오래 두면 옆으로 번지거나 부서집니다. 파손된 모듈을 클릭하고 <b>수리</b>를 누르세요."),
                    TutorialGoal.Repair, TutorialHighlight.Repair),
            });
            data.SetTexts("코어 기동", "코어 기동 완료",
                $"<color={CoreHex}>코어 · 모든 계통이 깨어났다. 이 방주를 어디로 데려갈지는 이제 나에게 달렸다.</color>\n" +
                "지금부터 운석 같은 사건이 찾아오고 모듈도 낡습니다. 1장 목표는 오른쪽 장 카드에 있습니다.\n" +
                "<color=#9AA4B2>방주 안은 모듈을 클릭하고 [들어가기]로 드론을 보내 둘러볼 수 있습니다 (선택 목표).</color>",
                transient: false, postTutorialGrace: 180f);
            EditorUtility.SetDirty(data);
            return data;
        }

        /// <summary>13-4 내부 안내 (사용자 결정 2026-10-18: 1장 선택 목표 '방주 안 둘러보기' — 들어가면 시작, 드론 시점 T4). 저장하지 않음.</summary>
        private static TutorialData InteriorGuide()
        {
            var data = LoadOrCreate<TutorialData>(InteriorPath);
            data.SetSteps(new[]
            {
                new TutorialStep("드론 연결",
                    Body("몸 안쪽은 작은 드론의 눈으로 본다.", "이동 키와 마우스로 움직이고, ESC로 밖에 나옵니다. 나오면 이 안내는 멈추고 다음에 들어올 때 처음부터 합니다."),
                    TutorialGoal.EnterInterior),
                new TutorialStep("방주 지도",
                    Body("드론의 패드에 방주 지도가 떠 있다.", "패드를 들어 보세요. 부탁이나 사고가 생긴 방이 지도에 표시되고, 다른 방으로 바로 갈 수 있습니다."),
                    TutorialGoal.InteriorPad),
                new TutorialStep("작은 부탁",
                    Body("토끼 하나가 무언가 부탁한다. 작은 일이지만, 들어주면 무리가 편해진다.", "부탁한 주민은 화면 위쪽 방 이름 아래에 표시됩니다. 찾아가 들어주면 <b>만족도</b>가 오릅니다."),
                    TutorialGoal.InteriorRequest),
                new TutorialStep("경보",
                    Body("어딘가에서 경보가 울린다. 드론으로 직접 막아 보자.", "평소에는 제한 시간 안에 막지 못하면 자원을 잃습니다. <color=#9AA4B2>이번은 연습이라 시간 제한이 없습니다.</color>"),
                    TutorialGoal.InteriorIncident),
            });
            data.SetTexts("방주 안", "방주 안 둘러보기 완료",
                $"<color={CoreHex}>코어 · 이들의 목소리는 밖에서는 들리지 않았다.</color>\nESC로 밖에 나옵니다.",
                transient: true, postTutorialGrace: 0f);
            EditorUtility.SetDirty(data);
            return data;
        }

        private const string SynthesisGuidePath = "Assets/_Project/Data/Chapters/TUT_Synthesis.asset";

        /// <summary>
        /// 14-1c 4장 합성 안내 (사용자 결정 2026-10-26: 따라 하는 짧은 안내 — 건너뛸 수 있고 조작을 막지 않음, main M-51 막지 않는 안내).
        /// 창 열기 → 레시피 고르고 위치 지정 → 합성 시작. 저장하지 않음. 문장은 확인용 초안 (코어 줄 = 반말, 안내 = 합니다체).
        /// </summary>
        private static TutorialData SynthesisGuide()
        {
            var data = LoadOrCreate<TutorialData>(SynthesisGuidePath);
            data.SetSteps(new[]
            {
                new TutorialStep("합성 창",
                    Body("모듈을 녹여 하나로 잇는 법이 기록에 남아 있다.", "합성은 이미 지은 모듈 여러 개를 더 큰 <b>진화 모듈</b> 하나로 바꿉니다. 합성 창에서 이번 장에 열린 레시피를 봅니다."),
                    TutorialGoal.OpenRecipes),
                new TutorialStep("레시피",
                    Body("칸은 그대로 두고, 쓰임은 더 크게.", "레시피마다 재료와 규격 모양이 정해져 있습니다. 하나를 골라 [위치 지정]을 누르면 정거장 위에 규격이 표시됩니다."),
                    TutorialGoal.PlaceSynthesis),
                new TutorialStep("합성 시작",
                    Body("옛 모양이 사라지고 새 모양이 남는다.", "재료 모듈이 규격 칸을 빈틈없이 채운 자리를 클릭하면 비용을 내고 합성이 시작됩니다. 그동안 재료는 멈추고, 끝나면 같은 칸에 진화 모듈이 생깁니다."),
                    TutorialGoal.StartSynthesis),
            });
            data.SetTexts("합성", "첫 합성 시작",
                $"<color={CoreHex}>코어 · 좁은 하늘에서는 칸을 아끼는 쪽이 오래 버틴다.</color>\n합성이 끝나면 같은 칸에 진화 모듈이 생깁니다 · 진행은 왼쪽 위 추적기에 표시",
                transient: true, postTutorialGrace: 0f);
            data.SetFree(true);
            EditorUtility.SetDirty(data);
            return data;
        }

        /// <summary>
        /// 13-4 1장 '깨어남' (사용자 결정 2026-10-18): 직전 컷신(인간이 남긴 방주 시스템 음성 → 코어의 첫 말) · 목표(필수 코어 기동 + 소형,
        /// 선택 방주 안 둘러보기 + 인구 8) · 절정 '첫 긴 밤'(밤 180초 + 운석 2개, 판정 = 생명 유지 바닥 시간 · 파괴). 컷신 · 문장은 확인용 초안.
        /// </summary>
        // ---------------- 13-6a 3장 정책 · 사회 ----------------

        private const string SocietyPath = "Assets/_Project/Data/Chapters/SocietyConfig.asset";
        private const string PolicyFolder = "Assets/_Project/Data/Policies/";

        /// <summary>13-6a 3장 정책 (사용자 결정 2026-10-18): 규칙 Policies(누적) · 1칸 + 대형 도달 때 1칸 · 배급제 · 야간 근무(통제형) · 이민 개방 · 축제 문화(자율형) · 30초 · 3분.</summary>
        private static void ChapterThreePolicies(ChapterData chapter)
        {
            var so = new SerializedObject(chapter);
            so.FindProperty("_rules").intValue = (int)StationRule.Policies;
            so.FindProperty("_policySlots").intValue = 1;
            so.FindProperty("_gradeUpPolicySlots").intValue = 1;
            so.FindProperty("_policyApplyDelay").floatValue = 30f;
            so.FindProperty("_policySwapCooldown").floatValue = 180f;
            var names = new[] { "PO_Rationing", "PO_NightShift", "PO_OpenImmigration", "PO_FestivalCulture" };
            var list = so.FindProperty("_policies");
            list.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                var p = AssetDatabase.LoadAssetAtPath<PolicyData>(PolicyFolder + names[i] + ".asset");
                if (p == null)
                    Debug.LogError("[ChapterSetup] 정책 없음: " + names[i]);
                list.GetArrayElementAtIndex(i).objectReferenceValue = p;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(chapter);
        }

        /// <summary>13-6a 종족 정책 반응 배율 · 긴장도 (값은 SocietyConfig 기본값 = 그레이박스 초안).</summary>
        private static void Society()
        {
            var society = LoadOrCreate<SocietyConfig>(SocietyPath);
            EditorUtility.SetDirty(society);
        }

        /// <summary>13-5c 2장 '배치': 유성우 규칙 · 첫 유성우 · 목표 5개 · 절정 '큰 유성우' (값은 그레이박스 초안 — BALANCE · 측정 때 조정).</summary>
        private static void ChapterTwo(ChapterData chapter)
        {
            var so = new SerializedObject(chapter);
            so.FindProperty("_rules").intValue = (int)StationRule.MeteorShower; // 장 규칙은 지금 장까지 누적 → 3장도 유성우
            so.FindProperty("_firstShowerDelay").floatValue = 180f;
            so.FindProperty("_firstShowerWaves").intValue = 1;

            var goals = so.FindProperty("_goals");
            goals.arraySize = 5;
            var grade = goals.GetArrayElementAtIndex(0);
            Clear(grade);
            grade.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.ReachGrade;
            grade.FindPropertyRelative("_grade").intValue = 2;
            FlagGoal(goals.GetArrayElementAtIndex(1), SpaceStation.Simulation.ChapterShowerSystem.ShowerFlag, "유성우 한 번 버티기 (파괴 없이)", false);
            FlagGoal(goals.GetArrayElementAtIndex(2), SpaceStation.Simulation.ExplorationSystem.ProbeFlag, "탐사선으로 신호 하나 밝히기", false);
            var reach = goals.GetArrayElementAtIndex(3);
            FlagGoal(reach, SpaceStation.Simulation.ExplorationSystem.ReachFlag, "탐사 지점에 닿기", true);
            var reward = reach.FindPropertyRelative("_rewardResources");
            reward.arraySize = 1;
            reward.GetArrayElementAtIndex(0).FindPropertyRelative("Type").enumValueIndex = (int)ResourceType.Metal;
            reward.GetArrayElementAtIndex(0).FindPropertyRelative("Amount").floatValue = 100f;
            var record = goals.GetArrayElementAtIndex(4);
            FlagGoal(record, SpaceStation.Simulation.RecordArchiveSystem.RecordFlag, "기록 하나 되살리기", true);
            record.FindPropertyRelative("_rewardResearchPoints").intValue = 1;

            var climax = so.FindProperty("_climax");
            climax.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterClimaxKind.DirectionalShower;
            climax.FindPropertyRelative("_title").stringValue = "큰 유성우";
            climax.FindPropertyRelative("_description").stringValue = "두 방향에서 차례로 쏟아집니다 · 방향마다 3파 × 2개 · 예보를 보고 앞면을 가리세요";
            climax.FindPropertyRelative("_warningSeconds").floatValue = 180f;
            climax.FindPropertyRelative("_waves").intValue = 3;
            climax.FindPropertyRelative("_hitsPerWave").intValue = 2;
            climax.FindPropertyRelative("_settleSeconds").floatValue = 120f; // 남은 파손을 기다리는 최대 시간 (파괴 유예와 같게)
            climax.FindPropertyRelative("_hurtMaxDestroyed").intValue = 1;
            climax.FindPropertyRelative("_showerDirections").intValue = 2;
            climax.FindPropertyRelative("_showerFirstWarning").floatValue = 120f;
            climax.FindPropertyRelative("_showerNextWarning").floatValue = 40f;
            climax.FindPropertyRelative("_cleanMinBlocked").floatValue = 0.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(chapter);
        }

        /// <summary>13-6c 3장 '무리 합류': 목표 5개 · 절정 '대이주' (값은 그레이박스 초안 — 측정 · 플레이 확인 때 조정).</summary>
        private static void ChapterThree(ChapterData chapter)
        {
            var so = new SerializedObject(chapter);
            var goals = so.FindProperty("_goals");
            goals.arraySize = 5;
            var grade = goals.GetArrayElementAtIndex(0);
            Clear(grade);
            grade.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.ReachGrade;
            grade.FindPropertyRelative("_grade").intValue = 3;
            FlagGoal(goals.GetArrayElementAtIndex(1), SpaceStation.Simulation.ArkShipSystem.NewSpeciesFlag, "첫 이민선 맞이하기 (모두 받기 · 빈 집만큼 · 거부 무엇이든)", false);
            FlagGoal(goals.GetArrayElementAtIndex(2), SpaceStation.Simulation.ChapterPolicySystem.PolicyFlag, "정책 하나 시행", false);
            var lounge = goals.GetArrayElementAtIndex(3);
            ModuleGoal(lounge, M("MD_Recreation"), "휴게실 가동 (곰의 여가)");
            var reward = lounge.FindPropertyRelative("_rewardResources");
            reward.arraySize = 1;
            reward.GetArrayElementAtIndex(0).FindPropertyRelative("Type").enumValueIndex = (int)ResourceType.Metal;
            reward.GetArrayElementAtIndex(0).FindPropertyRelative("Amount").floatValue = 100f;
            var port = goals.GetArrayElementAtIndex(4);
            ModuleGoal(port, M("MD_PassengerPort"), "여객 도킹 포트 짓기");
            port.FindPropertyRelative("_rewardResearchPoints").intValue = 1;

            var climax = so.FindProperty("_climax");
            climax.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterClimaxKind.GreatMigration;
            climax.FindPropertyRelative("_title").stringValue = "대이주";
            climax.FindPropertyRelative("_description").stringValue = "섞인 무리를 태운 이민선 3척이 잇달아 옵니다 · 척당 5~7명, 여객 포트마다 +2 · 빈 집과 생명 유지를 미리 넉넉히";
            climax.FindPropertyRelative("_warningSeconds").floatValue = 180f;
            climax.FindPropertyRelative("_migrationShips").intValue = 3;
            climax.FindPropertyRelative("_migrationFirstLead").floatValue = 20f;
            climax.FindPropertyRelative("_migrationInterval").floatValue = 45f;
            climax.FindPropertyRelative("_migrationSizeMin").intValue = 5;
            climax.FindPropertyRelative("_migrationSizeMax").intValue = 7;
            climax.FindPropertyRelative("_settleSeconds").floatValue = 90f; // 마지막 배에 답한 뒤 지켜보는 시간
            climax.FindPropertyRelative("_cleanMinAccepted").floatValue = 0.6f;
            climax.FindPropertyRelative("_cleanMaxDeparted").intValue = 0;
            climax.FindPropertyRelative("_cleanMaxShortageSeconds").floatValue = 0f;
            climax.FindPropertyRelative("_hurtMinAccepted").floatValue = 0.3f;
            climax.FindPropertyRelative("_hurtMaxDeparted").intValue = 3;
            climax.FindPropertyRelative("_hurtMaxShortageSeconds").floatValue = 60f;
            // 결과 이름: 피해를 입는 사건이 아니라 이주민을 맞이하는 사건 (사용자 요청 2026-10-19)
            climax.FindPropertyRelative("_cleanLabel").stringValue = "넉넉히 맞이함";
            climax.FindPropertyRelative("_hurtLabel").stringValue = "빠듯하게 맞이함";
            climax.FindPropertyRelative("_lostLabel").stringValue = "많은 이를 놓침";
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(chapter);
        }

        private const string RecipeFolder = "Assets/_Project/Data/Recipes/";

        private static RecipeData R(string name)
        {
            var r = AssetDatabase.LoadAssetAtPath<RecipeData>(RecipeFolder + name + ".asset");
            if (r == null)
                Debug.LogError("[ChapterSetup] 레시피 없음: " + name);
            return r;
        }

        /// <summary>
        /// 14-1c 4장 '좁아진 하늘' (사용자 결정 2026-10-26): 합성 규칙 · 레시피 6종을 장이 바로 엶(연구 없이) ·
        /// 목표 = 필수 3(도시급 · 진화 모듈 하나 만들기 · 여우 무리 맞이하기) + 선택 2(진화 모듈 세 가지 가동 = 금속 +150 · 기록 하나 더 되살리기 = 연구 포인트 +1).
        /// 14-1c 합성 안내 · 14-1d 위기 '파편 띠' · 방향(옛 모양 / 새 모양) · 옛 녹음.
        /// </summary>
        private static void ChapterFour(ChapterData chapter)
        {
            var guide = SynthesisGuide(); // 14-1c 합성 안내 (SerializedObject 전에 — 에셋을 만들 수 있음)
            var so = new SerializedObject(chapter);
            so.FindProperty("_subtitle").stringValue = "좁아진 하늘";
            so.FindProperty("_rules").intValue = (int)StationRule.Synthesis;
            so.FindProperty("_guide").objectReferenceValue = guide;
            var recipes = so.FindProperty("_recipes");
            var names = new[] { "RC_HabitatTower", "RC_EcoModule", "RC_PowerBank", "RC_SolarArray", "RC_WelfareCenter", "RC_ShieldMatrix" };
            recipes.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
                recipes.GetArrayElementAtIndex(i).objectReferenceValue = R(names[i]);

            var goals = so.FindProperty("_goals");
            goals.arraySize = 5;
            var grade = goals.GetArrayElementAtIndex(0);
            Clear(grade);
            grade.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.ReachGrade;
            grade.FindPropertyRelative("_grade").intValue = 4;
            var make = goals.GetArrayElementAtIndex(1);
            Clear(make);
            make.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.Synthesize;
            make.FindPropertyRelative("_count").intValue = 1;
            FlagGoal(goals.GetArrayElementAtIndex(2), SpaceStation.Simulation.ArkShipSystem.MetFlag("fox"), "여우 무리 맞이하기 (답은 무엇이든)", false);
            var kinds = goals.GetArrayElementAtIndex(3);
            Clear(kinds);
            kinds.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.EvolvedKinds;
            kinds.FindPropertyRelative("_count").intValue = 3;
            kinds.FindPropertyRelative("_text").stringValue = "진화 모듈 세 가지 가동";
            kinds.FindPropertyRelative("_optional").boolValue = true;
            var reward = kinds.FindPropertyRelative("_rewardResources");
            reward.arraySize = 1;
            reward.GetArrayElementAtIndex(0).FindPropertyRelative("Type").enumValueIndex = (int)ResourceType.Metal;
            reward.GetArrayElementAtIndex(0).FindPropertyRelative("Amount").floatValue = 150f;
            var record = goals.GetArrayElementAtIndex(4);
            FlagGoal(record, SpaceStation.Simulation.ChapterSystem.ScopedFlag(SpaceStation.Simulation.RecordArchiveSystem.RecordFlag, 4), "기록 하나 더 되살리기", true);
            record.FindPropertyRelative("_rewardResearchPoints").intValue = 1;

            // 14-1d 위기 '파편 띠' (사용자 결정 2026-10-26): 예고 3분 → 띠 6분 · 그동안 위기 시작 때 비어 있던 칸에 짓기 · 옮기기 불가 ·
            // 이민선 4척(첫 배 30초 · 앞 배에 답하고 90초 · 척당 5~7명) · 판정 = 대이주 기준 · 결과 이름 = 넉넉한 수용 / 빠듯한 수용 / 많은 이의 이탈
            var climax = so.FindProperty("_climax");
            climax.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterClimaxKind.DebrisBand;
            climax.FindPropertyRelative("_title").stringValue = "파편 띠";
            climax.FindPropertyRelative("_description").stringValue = "부서진 위성의 파편 띠가 6분 동안 정거장을 감쌉니다 · 그동안 새 칸에는 지을 수 없고, 이민선 4척이 잇달아 옵니다 (척당 5~7명, 여객 포트마다 +2) · 합성으로 칸을 아껴 빈 집을 미리";
            climax.FindPropertyRelative("_warningSeconds").floatValue = 180f;
            climax.FindPropertyRelative("_bandSeconds").floatValue = 360f;
            climax.FindPropertyRelative("_migrationShips").intValue = 4;
            climax.FindPropertyRelative("_migrationFirstLead").floatValue = 30f;
            climax.FindPropertyRelative("_migrationInterval").floatValue = 90f;
            climax.FindPropertyRelative("_migrationSizeMin").intValue = 5;
            climax.FindPropertyRelative("_migrationSizeMax").intValue = 7;
            climax.FindPropertyRelative("_cleanMinAccepted").floatValue = 0.6f;
            climax.FindPropertyRelative("_cleanMaxDeparted").intValue = 3; // 14-3 보완: 200명 넘는 정거장에서 3명 이탈이 최악이던 것을 5장 방식에 맞춤
            climax.FindPropertyRelative("_cleanMaxShortageSeconds").floatValue = 0f;
            climax.FindPropertyRelative("_hurtMinAccepted").floatValue = 0.3f;
            climax.FindPropertyRelative("_hurtMaxDeparted").intValue = 15;
            climax.FindPropertyRelative("_hurtMaxShortageSeconds").floatValue = 60f;
            climax.FindPropertyRelative("_cleanLabel").stringValue = "넉넉한 수용";
            climax.FindPropertyRelative("_hurtLabel").stringValue = "빠듯한 수용";
            climax.FindPropertyRelative("_lostLabel").stringValue = "많은 이의 이탈";

            // 14-1d 방향 (사용자 결정 2026-10-26): 옛 모양을 남겨 둔다 = 기억 쪽 / 새 모양으로 바꿔 간다 = 망각 · 효율 쪽 (합성 = 옛 것을 녹여 새것을 만드는 일)
            var choices = so.FindProperty("_choices");
            choices.arraySize = 2;
            SetChoice(choices.GetArrayElementAtIndex(0), "keep", "옛 모양을 남겨 둔다", "합쳐서 사라진 모듈의 이름과 모양을 기록에 남긴다");
            SetChoice(choices.GetArrayElementAtIndex(1), "reshape", "새 모양으로 바꿔 간다", "쓸모를 따라 거침없이 녹이고 다시 짓는다");
            so.ApplyModifiedPropertiesWithoutUndo();
            Shifts(chapter, 0, (CoreAxis.Memory, CorePole.First, ShiftSize.Large));
            Shifts(chapter, 1, (CoreAxis.Memory, CorePole.Second, ShiftSize.Large), (CoreAxis.Care, CorePole.First, ShiftSize.Small));
            // 14-1d 장 전환 연출의 옛 녹음 (확인용 초안)
            Transmission(chapter, "기록 23. 고쳐 쓰고 또 고쳐 썼다. 처음 설계도와 닮은 곳은 이제 거의 없다. 그래도 우리는 이것을 방주라 부른다.");
            EditorUtility.SetDirty(chapter);
        }

        /// <summary>
        /// 14-2c 5장 '타오르는 바람' (사용자 결정 2026-11-01): 규칙 = 칸 단위 열 + 방사선 + 합성 2단계(차폐벽 몫, 장이 연 레시피만) · 레시피 7종 · 환경 안내 ·
        /// 목표 = 필수 3(국가급 · 펭귄 맞이하기 · 방열판) + 선택 2(방사선 차폐실 = 금속 +150 · 힘든 주민 0명으로 1분 = 기록 조각 +1, 14-3 보완) · 방열판 · 차폐실을 5장에서 엶.
        /// </summary>
        private static void ChapterFive(ChapterData chapter)
        {
            var guide = EnvironmentGuide(); // SerializedObject 전에 — 에셋을 만들 수 있음
            var so = new SerializedObject(chapter);
            so.FindProperty("_subtitle").stringValue = "타오르는 바람"; // 이 이름으로 정함 (사용자 결정 2026-11-02)
            so.FindProperty("_rules").intValue = (int)(StationRule.Heat | StationRule.Radiation | StationRule.SynthesisStage2);
            so.FindProperty("_guide").objectReferenceValue = guide;
            var recipes = so.FindProperty("_recipes");
            var names = new[] { "RC_FusionStation", "RC_HydrogenPlant", "RC_ArmorWall", "RC_GravityHabitat", "RC_EmergencyCenter", "RC_MaintenanceWorks", "RC_RadiationWall" };
            recipes.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
                recipes.GetArrayElementAtIndex(i).objectReferenceValue = R(names[i]);

            var goals = so.FindProperty("_goals");
            goals.arraySize = 5;
            var grade = goals.GetArrayElementAtIndex(0);
            Clear(grade);
            grade.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.ReachGrade;
            grade.FindPropertyRelative("_grade").intValue = 5;
            FlagGoal(goals.GetArrayElementAtIndex(1), SpaceStation.Simulation.ArkShipSystem.MetFlag("penguin"), "펭귄 무리 맞이하기 (답은 무엇이든)", false);
            var radiator = goals.GetArrayElementAtIndex(2);
            ModuleGoal(radiator, M("MD_Radiator"), "방열판 하나 짓기");
            radiator.FindPropertyRelative("_optional").boolValue = false;
            var shelter = goals.GetArrayElementAtIndex(3);
            ModuleGoal(shelter, M("MD_RadiationShelter"), "방사선 차폐실 짓기");
            var reward = shelter.FindPropertyRelative("_rewardResources");
            reward.arraySize = 1;
            reward.GetArrayElementAtIndex(0).FindPropertyRelative("Type").enumValueIndex = (int)ResourceType.Metal;
            reward.GetArrayElementAtIndex(0).FindPropertyRelative("Amount").floatValue = 150f;
            var calm = goals.GetArrayElementAtIndex(4);
            FlagGoal(calm, SpaceStation.Simulation.ChapterSystem.ScopedFlag(SpaceStation.Simulation.HomeComfortSystem.CalmFlag, 5), "힘든 주민 0명으로 1분 버티기", true);
            calm.FindPropertyRelative("_rewardFragments").intValue = 1; // 14-3 보완 (사용자 결정 2026-11-02): 4장이 깔끔이 아니면 5장에 할 연구가 없어 연구 포인트는 쓸 곳이 없었음

            // 14-2d 위기 '항성 폭풍' (사용자 결정 2026-11-01): 예고 3분 → 6분 · 바깥 칸 방사선 ×3 · 발열 ×1.5 · 방열판 ×0.5 · 힘든 주민이 30초마다 떠남 (1 + 힘든 ÷ 50) ·
            // 판정 = 떠난 주민 · 과열 파손 · 바닥 (깔끔 3명 · 0개 · 0초 / 빠듯 30명 · 5개 · 60초, 측정 뒤 사용자 결정 11-01 BALANCE 서사판 4번) · 결과 이름 = 무사한 안쪽 / 그을린 바깥 / 타 버린 자리
            // 2026-12-05 사용자 결정 (BALANCE 서사판 9번 — 5장이 벽, 넷 다): 예고 3 → 5분 · 발열 ×1.5 → ×1.3 · 방열판 ×0.5 → ×0.7 · 떠나는 간격 30 → 45초 · 빠듯 떠난 주민 30 → 45명
            var climax = so.FindProperty("_climax");
            climax.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterClimaxKind.StellarStorm;
            climax.FindPropertyRelative("_title").stringValue = "항성 폭풍";
            climax.FindPropertyRelative("_description").stringValue = StormDescription;
            climax.FindPropertyRelative("_warningSeconds").floatValue = 300f;
            climax.FindPropertyRelative("_stormSeconds").floatValue = 360f;
            climax.FindPropertyRelative("_stormSpaceMultiplier").floatValue = 3f;
            climax.FindPropertyRelative("_stormHeatOutput").floatValue = 1.3f;
            climax.FindPropertyRelative("_stormHeatRemoval").floatValue = 0.7f;
            climax.FindPropertyRelative("_stormLeaveInterval").floatValue = 45f;
            climax.FindPropertyRelative("_stormLeavePer").intValue = 50;
            climax.FindPropertyRelative("_cleanMaxDeparted").intValue = 3;
            climax.FindPropertyRelative("_cleanMaxDamaged").intValue = 0;
            climax.FindPropertyRelative("_cleanMaxShortageSeconds").floatValue = 0f;
            climax.FindPropertyRelative("_hurtMaxDeparted").intValue = 45;
            climax.FindPropertyRelative("_hurtMaxDamaged").intValue = 5;
            climax.FindPropertyRelative("_hurtMaxShortageSeconds").floatValue = 60f;
            climax.FindPropertyRelative("_cleanLabel").stringValue = "무사한 안쪽";
            climax.FindPropertyRelative("_hurtLabel").stringValue = "그을린 바깥";
            climax.FindPropertyRelative("_lostLabel").stringValue = "타 버린 자리";

            // 방향 (사용자 결정 2026-11-01, 축 점검 — 자율이 가장 부족 · 다음이 보존): 자리는 무리가 고른다 = 자율 크게 / 자리는 코어가 정한다 = 통제 보통 + 보존 작게
            var choices = so.FindProperty("_choices");
            choices.arraySize = 2;
            SetChoice(choices.GetArrayElementAtIndex(0), "choose", "자리는 무리가 고른다", "어디가 뜨거운지만 알려 주고, 어디에 살지는 각 무리가 정하게 둔다");
            SetChoice(choices.GetArrayElementAtIndex(1), "assign", "자리는 코어가 정한다", "누가 얼마나 견디는지 재어 두고, 코어가 자리를 나눈다");
            so.ApplyModifiedPropertiesWithoutUndo();
            Shifts(chapter, 0, (CoreAxis.Control, CorePole.Second, ShiftSize.Large));
            Shifts(chapter, 1, (CoreAxis.Control, CorePole.First, ShiftSize.Medium), (CoreAxis.Scope, CorePole.First, ShiftSize.Small));
            // 장 전환 연출의 옛 녹음 (확인용 초안)
            Transmission(chapter, "기록 27. 차폐 계산은 끝났다. 바깥 칸에 누가 살지는 끝내 정하지 못했다. 그 일은 코어에게 넘긴다.");
            AddUnlocks(chapter, M("MD_Radiator"), M("MD_RadiationShelter"));
            EditorUtility.SetDirty(chapter);
        }

        /// <summary>
        /// 14-4 6장 '갈라진 목소리' (사용자 결정 2026-11-02): 사회 사건 · 새 요구 치안(대륙급 도달 때) · 정책 3칸 + 남은 4종 · 레시피 6종 · 강아지 ·
        /// 목표 = 필수 3(대륙급 · 강아지 맞이하기 · 보안청) + 선택 2(긴장도 잔잔함으로 1분 = 기록 조각 +1 · 치안 80% = 금속 +150) · 위기 '물음의 시간'.
        /// </summary>
        private static void ChapterSix(ChapterData chapter)
        {
            var so = new SerializedObject(chapter);
            so.FindProperty("_subtitle").stringValue = "갈라진 목소리";
            SetNeeds(so.FindProperty("_gradeUpNeeds"), new List<ResidentNeed> { ResidentNeed.Security });

            so.FindProperty("_policySlots").intValue = 3;
            so.FindProperty("_gradeUpPolicySlots").intValue = 0;
            so.FindProperty("_policyApplyDelay").floatValue = 30f;
            so.FindProperty("_policySwapCooldown").floatValue = 180f;
            // 14-4g 주민 추방 (REVIEW_1115 5번, 사용자 결정 2026-11-24): 6장부터 열림 + 주민 관리 정책 4종
            so.FindProperty("_rules").intValue = (int)StationRule.Exile;
            var policyNames = new[] { "PO_Surveillance", "PO_EmergencyDrill", "PO_MandatoryUpkeep", "PO_ResearchFirst", "PO_ExileDecree", "PO_Amnesty", "PO_ResettlementAid", "PO_ReturnPermit" };
            var policies = so.FindProperty("_policies");
            policies.arraySize = policyNames.Length;
            for (int i = 0; i < policyNames.Length; i++)
                policies.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<PolicyData>(PolicyFolder + policyNames[i] + ".asset");

            var names = new[] { "RC_SecurityBureau", "RC_SecurityHQ", "RC_Arcology", "RC_Biodome", "RC_VerticalFarm", "RC_MaterialReclaimer" };
            var recipes = so.FindProperty("_recipes");
            recipes.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
                recipes.GetArrayElementAtIndex(i).objectReferenceValue = R(names[i]);

            var goals = so.FindProperty("_goals");
            goals.arraySize = 5;
            var grade = goals.GetArrayElementAtIndex(0);
            Clear(grade);
            grade.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.ReachGrade;
            grade.FindPropertyRelative("_grade").intValue = 6;
            FlagGoal(goals.GetArrayElementAtIndex(1), SpaceStation.Simulation.ArkShipSystem.MetFlag("dog"), "강아지 무리 맞이하기 (답은 무엇이든)", false);
            var bureau = goals.GetArrayElementAtIndex(2);
            ModuleGoal(bureau, M("Evolved/MD_Evo_SecurityBureau"), "보안청 만들기 (대륙급부터 치안 요구)");
            bureau.FindPropertyRelative("_optional").boolValue = false;
            var calm = goals.GetArrayElementAtIndex(3);
            FlagGoal(calm, SpaceStation.Simulation.ChapterSystem.ScopedFlag(SpaceStation.Simulation.TensionSystem.CalmGoalFlag, 6), "긴장도 '잔잔함'으로 1분 버티기", true);
            calm.FindPropertyRelative("_rewardFragments").intValue = 1;
            var security = goals.GetArrayElementAtIndex(4);
            FlagGoal(security, SpaceStation.Simulation.ChapterSystem.ScopedFlag(SpaceStation.Simulation.TensionSystem.SecurityFlag, 6), "치안을 주민 80%까지 채우기", true);
            var reward = security.FindPropertyRelative("_rewardResources");
            reward.arraySize = 1;
            reward.GetArrayElementAtIndex(0).FindPropertyRelative("Type").enumValueIndex = (int)ResourceType.Metal;
            reward.GetArrayElementAtIndex(0).FindPropertyRelative("Amount").floatValue = 150f;

            var climax = so.FindProperty("_climax");
            climax.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterClimaxKind.Inquiry;
            climax.FindPropertyRelative("_title").stringValue = "물음의 시간";
            climax.FindPropertyRelative("_description").stringValue = "여러 무리가 코어에게 물으러 옵니다 · 6분 동안 청원 4건이 앞서 내린 결정을 근거로 묻고, 답마다 대가가 다릅니다 · 긴장도가 '팽팽함' 이상이면 주민이 떠납니다 · 긴장도를 미리 낮춰 두세요";
            climax.FindPropertyRelative("_warningSeconds").floatValue = 180f;
            climax.FindPropertyRelative("_inquirySeconds").floatValue = 360f;
            climax.FindPropertyRelative("_inquiryPetitions").intValue = 4;
            climax.FindPropertyRelative("_inquiryFirstLead").floatValue = 30f;
            climax.FindPropertyRelative("_inquiryInterval").floatValue = 90f;
            climax.FindPropertyRelative("_inquiryLeaveInterval").floatValue = 30f;
            climax.FindPropertyRelative("_inquiryLeaveTense").intValue = 1;
            climax.FindPropertyRelative("_inquiryLeaveCritical").intValue = 3;
            climax.FindPropertyRelative("_cleanMaxDeparted").intValue = 3;
            climax.FindPropertyRelative("_cleanMaxTension").floatValue = 50f;
            climax.FindPropertyRelative("_cleanMaxShortageSeconds").floatValue = 0f;
            climax.FindPropertyRelative("_hurtMaxDeparted").intValue = 30;
            climax.FindPropertyRelative("_hurtMaxTension").floatValue = 75f;
            climax.FindPropertyRelative("_hurtMaxShortageSeconds").floatValue = 60f;
            climax.FindPropertyRelative("_cleanLabel").stringValue = "이어진 믿음";
            climax.FindPropertyRelative("_hurtLabel").stringValue = "금 간 믿음";
            climax.FindPropertyRelative("_lostLabel").stringValue = "등 돌린 무리";

            // 방향 (사용자 결정 2026-11-02, 축 점검 — 효율이 가장 적음): 숫자로 답한다 = 효율 크게 / 사정부터 듣는다 = 연민 보통 + 보존 작게
            var choices = so.FindProperty("_choices");
            choices.arraySize = 2;
            SetChoice(choices.GetArrayElementAtIndex(0), "numbers", "숫자로 답한다", "왜 그렇게 정했는지 계산을 그대로 내보인다");
            SetChoice(choices.GetArrayElementAtIndex(1), "listen", "사정부터 듣는다", "계산을 덮어 두고 남은 이들의 사정부터 듣는다");
            so.ApplyModifiedPropertiesWithoutUndo();
            Shifts(chapter, 0, (CoreAxis.Care, CorePole.First, ShiftSize.Large));
            Shifts(chapter, 1, (CoreAxis.Care, CorePole.Second, ShiftSize.Medium), (CoreAxis.Scope, CorePole.First, ShiftSize.Small));
            // 장 전환 연출의 옛 녹음 (확인용 초안)
            Transmission(chapter, "기록 31. 방주를 띄우기 전에 우리도 모여 물었다. 누가 타고 누가 남는가. 아무도 대답하지 못했다. 그래서 코어를 만들었다.");
            AddUnlocks(chapter, M("MD_Administration"));
            EditorUtility.SetDirty(chapter);
        }

        /// <summary>
        /// 14-5a 7장 '마지막 항로' (사용자 결정 2026-11-30): 방문 세력 + 함대 습격을 함께 엶 (준비 동안 평판이 낮은 세력이 정찰 → 함대로 옴) ·
        /// 합성 3단계 · 방어 계통 진화 모듈 6종 (포수석 넷 모두) · 통신 중계소 · 고양이 첫 배.
        /// 목표 = 필수 지구급 · 고양이 · 방어 포대 + 선택 '우호' 세력 (금속 +150) · 습격 함대 막아 내기 (기록 조각 +1).
        /// 방향 = 보존 ↔ 확장 (축 점검 2026-11-30 — 1~6장 합 보존 20 · 확장 20 · 자율 25가 가장 적음).
        /// 위기 '대함대' (14-5b, <see cref="ChapterClimaxKind.Armada"/>) = 평판 가장 낮은 세력의 기함 단계 · 세부 전투는 캠페인 함대 설정 (14-5c).
        /// </summary>
        private static void ChapterSeven(ChapterData chapter)
        {
            var so = new SerializedObject(chapter);
            so.FindProperty("_subtitle").stringValue = "마지막 항로";
            so.FindProperty("_rules").intValue = (int)(StationRule.Contact | StationRule.FleetRaid | StationRule.SynthesisStage3);

            var names = new[] { "RC_DefenseBattery", "RC_Fortress", "RC_ShieldDome", "RC_OrbitalDefense", "RC_DroneDepot", "RC_DeepSpaceComm" };
            var recipes = so.FindProperty("_recipes");
            recipes.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
                recipes.GetArrayElementAtIndex(i).objectReferenceValue = R(names[i]);

            var goals = so.FindProperty("_goals");
            goals.arraySize = 5;
            var grade = goals.GetArrayElementAtIndex(0);
            Clear(grade);
            grade.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.ReachGrade;
            grade.FindPropertyRelative("_grade").intValue = 7;
            FlagGoal(goals.GetArrayElementAtIndex(1), SpaceStation.Simulation.ArkShipSystem.MetFlag("cat"), "고양이 무리 맞이하기 (답은 무엇이든)", false);
            var battery = goals.GetArrayElementAtIndex(2);
            ModuleGoal(battery, M("Evolved/MD_Evo_DefenseBattery"), "방어 포대 만들기 (합성)");
            battery.FindPropertyRelative("_optional").boolValue = false;
            var friendly = goals.GetArrayElementAtIndex(3);
            FlagGoal(friendly, SpaceStation.Simulation.ChapterSystem.ScopedFlag(SpaceStation.Simulation.ChapterRaid.FriendlyFlag, 7), "방문 세력 하나와 '우호' 쌓기", true);
            var reward = friendly.FindPropertyRelative("_rewardResources");
            reward.arraySize = 1;
            reward.GetArrayElementAtIndex(0).FindPropertyRelative("Type").enumValueIndex = (int)ResourceType.Metal;
            reward.GetArrayElementAtIndex(0).FindPropertyRelative("Amount").floatValue = 150f;
            var held = goals.GetArrayElementAtIndex(4);
            FlagGoal(held, SpaceStation.Simulation.ChapterSystem.ScopedFlag(SpaceStation.Simulation.ChapterRaid.FleetHeldFlag, 7), "습격 함대를 한 번 막아 내기", true);
            held.FindPropertyRelative("_rewardFragments").intValue = 1;

            // 14-5b 위기 '대함대' (사용자 결정 2026-11-30): 평판 가장 낮은 세력의 기함 단계 · 판정 = 기함 결과 + 주민 (깔끔 = 꺾음 + 떠난 주민 10명 이하 가안 · 잃음 = 주민 0명)
            var climax = so.FindProperty("_climax");
            climax.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterClimaxKind.Armada;
            climax.FindPropertyRelative("_title").stringValue = "대함대";
            climax.FindPropertyRelative("_description").stringValue = "평판이 가장 낮은 세력이 기함을 앞세워 몰려옵니다 · 주포 · 방패 발생기 · 격납고 · 엔진 · 함교를 하나씩 꺾으세요 · 시간 안에 못 꺾으면 큰 포격을 남기고 물러갑니다 · 떠나는 주민이 많으면 상처가 남습니다 · 포수석에서 직접 쏠 수 있습니다";
            climax.FindPropertyRelative("_warningSeconds").floatValue = 180f;
            climax.FindPropertyRelative("_settleSeconds").floatValue = 60f;
            climax.FindPropertyRelative("_cleanMaxDeparted").intValue = 10;
            climax.FindPropertyRelative("_cleanLabel").stringValue = "지켜 낸 항로";
            climax.FindPropertyRelative("_hurtLabel").stringValue = "긁힌 항로";
            climax.FindPropertyRelative("_lostLabel").stringValue = "홀로 남은 코어";

            // 방향 (보존 ↔ 확장): 지킨다 = 보존 크게 / 넓힌다 = 확장 크게 + 자율 작게
            var choices = so.FindProperty("_choices");
            choices.arraySize = 2;
            SetChoice(choices.GetArrayElementAtIndex(0), "guard", "문을 닫고 지금을 지킨다", "남은 이들과 지금의 방주를 지키는 데 모든 것을 쓴다");
            SetChoice(choices.GetArrayElementAtIndex(1), "reach", "손을 내밀어 더 넓힌다", "세력들과 손을 잡고, 갈 길은 주민들이 정하게 둔다");
            so.ApplyModifiedPropertiesWithoutUndo();
            Shifts(chapter, 0, (CoreAxis.Scope, CorePole.First, ShiftSize.Large));
            Shifts(chapter, 1, (CoreAxis.Scope, CorePole.Second, ShiftSize.Large), (CoreAxis.Control, CorePole.Second, ShiftSize.Small));
            // 장 전환 연출의 옛 녹음 (확인용 초안 — 14-5d 검수, TONE_REVIEW_7)
            Transmission(chapter, "기록 35. 바깥에도 배들이 있을 거라고 다들 짐작했다. 그들이 우리를 반길지는 아무도 몰랐다. 그래서 방주에 포대를 실었다.");
            AddUnlocks(chapter, M("MD_CommRelay"));
            EditorUtility.SetDirty(chapter);
        }

        private const string SocialEventsPath = "Assets/_Project/Data/Chapters/SocialEvents.asset";

        /// <summary>
        /// 14-4 사회 사건 (사용자 결정 2026-11-02): 다툼 → 열병 → 떠남, '곧 터질 듯'이면 소란 + 위기 청원. 답마다 축을 작게 움직이고 연민 · 효율 · 보존 쪽을 하나씩 둠
        /// (축 점검: 효율 · 보존이 가장 적음). 효율 쪽 답은 '곧 터질 듯'이면 고를 수 없음. 문구 = 안내 합니다체 · 코어 기록 반말 · 청원은 종족 말투 (확인용 초안).
        /// </summary>
        private static void SocialEvents()
        {
            AxisShift Lean(CoreAxis axis, CorePole pole) => new AxisShift(axis, pole, ShiftSize.Small);
            var care = Lean(CoreAxis.Care, CorePole.Second);
            var efficient = Lean(CoreAxis.Care, CorePole.First);
            var preserve = Lean(CoreAxis.Scope, CorePole.First);
            var metal = ResourceType.Metal;
            var noTrust = "지금은 아무도 이 말을 듣지 않습니다";

            var events = new List<SocialEvent>
            {
                new SocialEvent("quarrel", 6, "무리 간 다툼", "{a} 무리와 {b} 무리가 복도 자리를 두고 다툽니다. 서로 먼저 왔다고 합니다.", 300f, SocialEventSubject.BiggestTwo,
                    new SocialAnswer("자리를 나눠 준다", "복도를 넓혀 양쪽에 내줍니다", -6f, "{a} 무리와 {b} 무리에게 자리를 나눠 줬다. 금속은 줄었다.", care).WithCost(new ResourceAmount(metal, 120f)),
                    new SocialAnswer("수가 많은 쪽 손을 든다", "빠르지만 다른 쪽이 서운해합니다", 4f, "수가 많은 {a} 쪽 손을 들었다. 계산은 맞다.", efficient).WithSatisfaction(-3f).LockedFrom(3, noTrust),
                    new SocialAnswer("지금 자리를 그대로 둔다", "아무것도 바꾸지 않습니다", 2f, "자리는 그대로 뒀다. 다툼도 그대로다.", preserve)),
                new SocialEvent("fever", 6, "열병", "복도를 따라 열병이 돕니다. 아픈 주민 {n}명 · 의료가 모자랄수록 많아집니다.", 660f, SocialEventSubject.Sick,
                    new SocialAnswer("모두 돌본다", "식량과 물을 더 씁니다", -4f, "아픈 이 {n}명을 모두 돌보기로 했다.", care).WithCost(new ResourceAmount(ResourceType.Food, 80f), new ResourceAmount(ResourceType.Water, 80f)),
                    new SocialAnswer("아픈 칸을 막는다", "2분 동안 생산이 10% 줄어듭니다", 2f, "아픈 칸을 막았다. 더 옮지는 않겠지.", efficient)
                        .WithTemporary("열병 격리", 120f, new PolicyModifier { Stat = PolicyStat.Production, Value = 0.9f }).LockedFrom(3, noTrust),
                    new SocialAnswer("하던 일을 계속한다", "일부가 떠납니다", 5f, "하던 일을 계속했다. 몇은 떠났다.", preserve).WithLeave(0, 0.3f)),
                new SocialEvent("leaving", 6, "자리를 떠나는 무리", "{a} 무리 {n}명이 배 한 척을 내어 달라고 합니다. 여기서는 더 못 살겠다고 합니다.", 1020f, SocialEventSubject.MostDiscontent,
                    new SocialAnswer("사정을 듣고 붙잡는다", "모자란 것을 채워 주기로 합니다", -6f, "{a} 무리의 사정을 들었다. 남겠다고 했다.", care).WithCost(new ResourceAmount(metal, 200f)),
                    new SocialAnswer("필요한 손만 남긴다", "절반이 떠납니다", 4f, "손이 필요한 이들만 남겼다. 나머지는 떠났다.", efficient).WithLeave(0, 0.5f).LockedFrom(3, noTrust),
                    new SocialAnswer("배를 내주고 문을 닫는다", "모두 떠나지만 말썽은 줄어듭니다", -2f, "배를 내줬다. 남은 이들을 지키는 쪽을 골랐다.", preserve).WithLeave(0, 1f)),
            };
            var riot = new SocialEvent("riot", 6, "복도의 소란", "쌓인 불만이 터졌습니다. 주민들이 복도에 모여 코어의 답을 기다립니다.", 0f, SocialEventSubject.None,
                new SocialAnswer("달랜다", "식량을 풀어 모두를 먹입니다", -10f, "먹을 것을 풀었다. 소란이 가라앉았다.", care).WithCost(new ResourceAmount(ResourceType.Food, 120f)),
                new SocialAnswer("일을 먼저 돌린다", "1분 동안 생산이 15% 줄어듭니다", 3f, "일부터 돌리라고 했다. 불만은 그대로 남았다.", efficient)
                    .WithTemporary("복도의 소란", 60f, new PolicyModifier { Stat = PolicyStat.Production, Value = 0.85f }),
                new SocialAnswer("자리로 돌려보낸다", "만족도가 떨어집니다", -4f, "각자 자리로 돌려보냈다. 조용해졌다.", preserve).WithSatisfaction(-5f));
            var petitions = new List<SocialPetition>
            {
                new SocialPetition("refused", "rabbit", PetitionCause.RefusedShips, "돌려보낸 배에 {n}명이 타고 있었대요. 그 배들은 어디로 갔나요?"),
                new SocialPetition("exiled", "rabbit", PetitionCause.Exiled, "{name} 씨가 내보내졌대요. 다음은 누구 차례인가요?"), // 14-4g
                new SocialPetition("exiled2", "bear", PetitionCause.Exiled, "{name}, 왜 내보냈나. 우리도 내보낼 건가."),
                new SocialPetition("control", "bear", PetitionCause.ControlPolicy, "명령이 늘었다. 우리한테 묻지도 않았다. 왜 코어가 정하나."),
                new SocialPetition("departed", "penguin", PetitionCause.Departed, "우리 곁을 떠난 이가 {n}명이지요. 다음은 누구인지, 우리는 알고 싶습니다."),
                new SocialPetition("overwrote", "fox", PetitionCause.OverwroteRecord, "기록을 덮어썼다며? 뭘 지웠는지 말해 줄 수 있지?"),
                new SocialPetition("earth", "rabbit", PetitionCause.ForgotEarth, "지구 불빛이 또 꺼졌어요. 코어는 이제 저쪽을 안 보나요?"),
                new SocialPetition("lost", "bear", PetitionCause.LostOutcome, "지난번에 많이 잃었다. 다음엔 안 잃는다고 말할 수 있나."),
                new SocialPetition("seat", "fox", PetitionCause.Always, "우리 자리는 누가 정한 거야? 계산이 있으면 보여 줘 봐!"),
                new SocialPetition("road", "penguin", PetitionCause.Always, "우리는 묻기만 합니다. 이 길이 어디로 가는지요."),
                new SocialPetition("who", "bear", PetitionCause.Always, "누가 코어한테 정하라고 했나."),
                new SocialPetition("trust", "dog", PetitionCause.Always, "저희는 코어를 믿습니다! 다만 다들 듣고 싶어 합니다!"),
                new SocialPetition("listen", "rabbit", PetitionCause.Always, "저희 말도 들어 주실 건가요? 그것만 알고 싶어요."),
            };
            var answers = new List<SocialAnswer>
            {
                new SocialAnswer("들어준다", "자원을 내어 약속을 지킵니다", -8f, "청원을 들어줬다. 약속한 만큼 내줬다.", care).WithCost(new ResourceAmount(metal, 150f), new ResourceAmount(ResourceType.Food, 60f)),
                new SocialAnswer("계산을 보여 준다", "왜 그렇게 정했는지 내보입니다", -3f, "계산을 그대로 보여 줬다.", efficient).LockedFrom(3, "지금은 아무도 숫자를 듣지 않습니다"),
                new SocialAnswer("지킬 것부터 지킨다", "지금은 답을 미룹니다", 6f, "지킬 것부터 지키겠다고 했다. 몇은 떠났다.", preserve).WithLeave(2, 0f),
            };
            var config = LoadOrCreate<SocialEventConfig>(SocialEventsPath);
            config.EditorSet(events, riot, petitions, answers);
            // 14-4g 주민 추방 (사용자 결정 2026-11-24): 이유 없음 = 긴장도 6 · 통제 작게 + 효율 작게 / 문제 주민 = 긴장도 1 · 효율 작게
            config.EditorSetExile(6f, 1f,
                new List<AxisShift> { Lean(CoreAxis.Control, CorePole.First), efficient },
                new List<AxisShift> { efficient },
                "내보낸 이름을 적어 둔다. {name}.",
                "{name}. 여기서는 맞지 않는다고 보고 내보냈다.",
                "돌아온 이름이 있다. {name}.");
            EditorUtility.SetDirty(config);
            var society = LoadOrCreate<SocietyConfig>(SocietyPath);
            var so = new SerializedObject(society);
            so.FindProperty("_events").objectReferenceValue = config;
            so.ApplyModifiedPropertiesWithoutUndo();
            // 14-4g (사용자 결정 2026-11-24, CONNECT_1121 P5): 추방이 통제 · 효율에만 쌓이지 않게 — 정책이 처음 발효될 때 한 번
            society.EditorSetPolicyShifts(new List<PolicyAxisShift>
            {
                new PolicyAxisShift { Policy = AssetDatabase.LoadAssetAtPath<PolicyData>(PolicyFolder + "PO_Amnesty.asset"), Shifts = new List<AxisShift> { Lean(CoreAxis.Control, CorePole.Second) } },
                new PolicyAxisShift { Policy = AssetDatabase.LoadAssetAtPath<PolicyData>(PolicyFolder + "PO_ResettlementAid.asset"), Shifts = new List<AxisShift> { care } },
            });
            EditorUtility.SetDirty(society);
            NeighborResearch();
        }

        /// <summary>14-4 서사판 연계 연구 '이웃 모임' (아콜로지 → 긴장도 가라앉음 분당 +1, main M-127 값). 공통 설정 목록에 없으면 더함.</summary>
        private static void NeighborResearch()
        {
            var lr = LoadOrCreate<LinkedResearchData>("Assets/_Project/Data/Research/LR_NeighborMeet.asset");
            var level = new ResearchLevel { PowerDemand = 14f, Duration = 180f, Description = "아콜로지 층마다 모임을 열어 긴장도가 분당 1 더 가라앉음" };
            level.StartCost.Add(new ResourceAmount(ResourceType.Oxygen, 80f));
            level.StartCost.Add(new ResourceAmount(ResourceType.Water, 80f));
            level.StartCost.Add(new ResourceAmount(ResourceType.Metal, 220f));
            level.Modifiers.Add(new ResearchModifier { Stat = ResearchStat.TensionCalmBonus, Value = 1f });
            lr.EditorSet("이웃 모임", ResearchCategory.Habitation, M("Evolved/MD_Evo_Arcology"), level);
            EditorUtility.SetDirty(lr);
            var config = AssetDatabase.LoadAssetAtPath<ResearchExpansionConfig>("Assets/_Project/Data/Research/ResearchExpansionConfig.asset");
            if (config == null)
                return;
            var so = new SerializedObject(config);
            var list = so.FindProperty("_linked");
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == lr)
                    return;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = lr;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private const string EnvironmentGuidePath = "Assets/_Project/Data/Chapters/TUT_Environment.asset";

        /// <summary>14-2c 5장 환경 안내 (4장 합성 안내와 같은 방식 — 건너뛸 수 있고 조작을 막지 않음): 지도 열기 → 방열판. 문장은 확인용 초안 (코어 줄 = 반말, 안내 = 합니다체).</summary>
        private static TutorialData EnvironmentGuide()
        {
            var data = LoadOrCreate<TutorialData>(EnvironmentGuidePath);
            data.SetSteps(new[]
            {
                new TutorialStep("열 · 방사선 지도",
                    Body("별이 거칠어지고 있다. 어느 칸이 위험한지부터 본다.", "집의 열과 방사선이 높으면 주민이 힘들어합니다. 바깥 칸과 핵융합로 옆 집일수록 방사선이 높고, 종족마다 견디는 정도가 다릅니다."),
                    TutorialGoal.OpenEnvironmentMap),
                new TutorialStep("방열판",
                    Body("열은 바깥으로 내보낸다.", "방열판은 맞닿은 모듈의 열을 줄입니다. 우주로 노출된 면이 있어야 동작합니다."),
                    TutorialGoal.Build, TutorialHighlight.None, false, M("MD_Radiator")),
            });
            data.SetTexts("환경", "방열판 가동",
                $"<color={CoreHex}>코어 · 바깥이 안쪽을 지킨다. 그럼 바깥에는 누가 사나.</color>\n힘든 주민은 덜 힘든 빈집으로 저절로 옮겨 갑니다 · 집의 방사선은 위 · 아래 · 옆 중 가장 얇은 쪽으로 정해집니다 · 장갑 격벽(2겹) · 차폐실로 낮춥니다",
                transient: true, postTutorialGrace: 0f);
            data.SetFree(true);
            EditorUtility.SetDirty(data);
            return data;
        }

        private static void SetChoice(SerializedProperty c, string id, string title, string description)
        {
            c.FindPropertyRelative("_id").stringValue = id;
            c.FindPropertyRelative("_title").stringValue = title;
            c.FindPropertyRelative("_description").stringValue = description;
        }

        private static void ModuleGoal(SerializedProperty goal, ModuleData module, string text)
        {
            Clear(goal);
            goal.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.BuildModule;
            goal.FindPropertyRelative("_module").objectReferenceValue = module;
            goal.FindPropertyRelative("_count").intValue = 1;
            goal.FindPropertyRelative("_text").stringValue = text;
            goal.FindPropertyRelative("_optional").boolValue = true;
        }

        private static void FlagGoal(SerializedProperty goal, string flag, string text, bool optional)
        {
            Clear(goal);
            goal.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.Flag;
            goal.FindPropertyRelative("_flag").stringValue = flag;
            goal.FindPropertyRelative("_text").stringValue = text;
            goal.FindPropertyRelative("_optional").boolValue = optional;
        }

        private static void ChapterOne(ChapterData chapter, TutorialData interior)
        {
            var so = new SerializedObject(chapter);
            so.FindProperty("_introSpeaker").stringValue = "방주 시스템 음성 · 녹음";
            var lines = new[]
            {
                "전원 복구를 확인했습니다.",
                "방주 운영 지능 '코어'. 기동 절차를 시작합니다.",
                "승선 확인. 토끼 4. 인간 승선자 0.",
                "출발지 지구 저궤도. 도착지는 지정되지 않았습니다.",
                "남겨진 지시를 재생합니다. \"이들을 살려 줘. 우리가 하지 못한 방식으로.\"",
                "재생 끝. 이후의 모든 판단은 코어에게 맡깁니다.",
                "코어: ...빛이 들어온다. 여기는 어디지. 아니, 나는 무엇이지.",
            };
            var intro = so.FindProperty("_introLines");
            intro.arraySize = lines.Length;
            for (int i = 0; i < lines.Length; i++)
                intro.GetArrayElementAtIndex(i).stringValue = lines[i];
            so.FindProperty("_interiorGuide").objectReferenceValue = interior;

            var goals = so.FindProperty("_goals");
            var population = goals.GetArrayElementAtIndex(1); // Chapter()가 만든 선택 목표 (인구 8 · 금속 40)를 맨 뒤로
            int popCount = population.FindPropertyRelative("_count").intValue;
            goals.arraySize = 4;
            var boot = goals.GetArrayElementAtIndex(0);
            Clear(boot);
            boot.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.Flag;
            boot.FindPropertyRelative("_flag").stringValue = SpaceStation.Simulation.ChapterSystem.TutorialFlag;
            boot.FindPropertyRelative("_text").stringValue = "코어 기동 (모든 계통 깨우기)";
            var reach = goals.GetArrayElementAtIndex(1);
            Clear(reach);
            reach.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.ReachGrade;
            reach.FindPropertyRelative("_grade").intValue = 1;
            var look = goals.GetArrayElementAtIndex(2);
            Clear(look);
            look.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.Flag;
            look.FindPropertyRelative("_optional").boolValue = true;
            look.FindPropertyRelative("_flag").stringValue = SpaceStation.Simulation.ChapterSystem.InteriorFlag;
            look.FindPropertyRelative("_text").stringValue = "방주 안 둘러보기 (드론)";
            look.FindPropertyRelative("_rewardResearchPoints").intValue = 1;
            var pop = goals.GetArrayElementAtIndex(3);
            Clear(pop);
            pop.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.Population;
            pop.FindPropertyRelative("_optional").boolValue = true;
            pop.FindPropertyRelative("_count").intValue = Mathf.Max(1, popCount);
            var reward = pop.FindPropertyRelative("_rewardResources");
            reward.arraySize = 1;
            reward.GetArrayElementAtIndex(0).FindPropertyRelative("Type").enumValueIndex = (int)ResourceType.Metal;
            reward.GetArrayElementAtIndex(0).FindPropertyRelative("Amount").floatValue = 40f;

            var climax = so.FindProperty("_climax");
            climax.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterClimaxKind.LongNight;
            climax.FindPropertyRelative("_title").stringValue = "첫 긴 밤";
            climax.FindPropertyRelative("_description").stringValue = "지구 그림자가 평소보다 길게 드리웁니다 · 밤 3분 · 운석 2개";
            climax.FindPropertyRelative("_warningSeconds").floatValue = 90f;
            climax.FindPropertyRelative("_waves").intValue = 2;
            climax.FindPropertyRelative("_hitsPerWave").intValue = 1;
            climax.FindPropertyRelative("_settleSeconds").floatValue = 10f;
            climax.FindPropertyRelative("_nightSeconds").floatValue = 180f;
            climax.FindPropertyRelative("_cleanMaxShortageSeconds").floatValue = 0f;
            climax.FindPropertyRelative("_hurtMaxShortageSeconds").floatValue = 60f;
            climax.FindPropertyRelative("_hurtMaxDestroyed").intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(chapter);
        }

        // ---------------- 13-5a 탐사 ----------------

        private const string ExplorePath = "Assets/_Project/Data/Chapters/ExplorationConfig.asset";

        /// <summary>13-5a 탐사 설정: 센서 = 센서 어레이, 난파선 기록 조각(인간 미스터리 T8, 확인용 초안). 수치는 데이터 기본값.</summary>
        private static ExplorationConfig Exploration()
        {
            var cfg = LoadOrCreate<ExplorationConfig>(ExplorePath);
            cfg.EditorSet(M("MD_SensorArray"), new List<string>
            {
                "화물선 '노아 7호' 항해 일지. 3호 방주 출항 확인. 승선 명단에 우리 이름은 없다.",
                "남은 연료로는 한 척만 띄울 수 있다. 회의는 길지 않았다.",
                "우리가 망친 것을 그들에게 넘기는 게 아니기를. 그들이 우리보다 낫기를.",
            });
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        // ---------------- 13-5b 기록 복원 ----------------

        private const string RecordPath = "Assets/_Project/Data/Chapters/RecordConfig.asset";
        private const string RecordFolder = "Assets/_Project/Data/Research/Records";
        private const string ResearchFolder = "Assets/_Project/Data/Research";

        /// <summary>
        /// 13-5b 기록 복원 (사용자 결정 2026-10-18 D-7): 서사판 전용 연구 분야 4갈래 × 3단계 (기존 6분야 효과를 다시 묶음,
        /// 비용 · 전력 · 시간 = RESEARCH.md 2번 Lv.1 ~ 3), 3단계는 봉인 — 덮어쓰기 효과 = 레벨 표의 효과 × 1.5 (기본값에서 늘어난 만큼).
        /// 문장(지구의 기억 · 인간 미스터리)은 확인용 초안. 돌려줌 = 씬 연구 목록의 에셋 경로 (4갈래 + 정비 자동화 — 씬을 열면 막 만든 에셋 참조가 끊겨 경로로 넘김).
        /// </summary>
        private static List<string> Records()
        {
            Directory.CreateDirectory(RecordFolder);
            var balance = AssetDatabase.LoadAssetAtPath<BalanceConfig>("Assets/_Project/Data/BalanceConfig.asset");
            string Icon(string rc) => AssetDatabase.LoadAssetAtPath<ResearchCategoryData>($"{ResearchFolder}/{rc}.asset")?.Icon ?? "event";

            var survival = RecordCategory("RC_RecordSurvival", ResearchCategory.Production, "생존 기록", Icon("RC_Production"),
                RecordLevel(1, "산소 · 물 · 식량 생산 +10%", (ResearchStat.LifeSupportProductionMultiplier, 1.1f)),
                RecordLevel(2, "태양광 발전 +15% · 전력 최소 효율 30%", (ResearchStat.SolarMultiplier, 1.15f), (ResearchStat.MinPowerEfficiency, 0.3f)),
                RecordLevel(3, "산소 · 물 · 식량 생산 +20% · 좋은 인접 효과 +10%p", (ResearchStat.LifeSupportProductionMultiplier, 1.2f), (ResearchStat.AdjacencyBonusBoost, 0.1f)),
                // 14-1c (D-22) 4단계 = 4장부터 · 봉인 없음 · 공통 Lv.4 수준 — 봉인 단계(덮어쓰기 × 1.5)와 겹치지 않는 효과로 (높은 레벨 값이 덮어쓰므로)
                RecordLevel(4, "태양광 발전 +30% · 전력 최소 효율 50%", (ResearchStat.SolarMultiplier, 1.3f), (ResearchStat.MinPowerEfficiency, 0.5f)));
            var structure = RecordCategory("RC_RecordStructure", ResearchCategory.Maintenance, "구조 기록", Icon("RC_Maintenance"),
                RecordLevel(1, "수리 비용 25% · 수리 시간 25초", (ResearchStat.RepairCostRate, 0.25f), (ResearchStat.RepairDuration, 25f)),
                RecordLevel(2, "건설 비용 -5% · 철거 환급 60%", (ResearchStat.BuildCostMultiplier, 0.95f), (ResearchStat.DemolishRefundRate, 0.6f)),
                RecordLevel(3, "노후 속도 20% 완화 · 수리 비용 20% · 수리 시간 20초", (ResearchStat.DecayMultiplier, 0.8f), (ResearchStat.RepairCostRate, 0.2f), (ResearchStat.RepairDuration, 20f)),
                RecordLevel(4, "재건축 비용 50% 할인 · 노후 효율 최저 30%", (ResearchStat.RebuildCostMultiplier, 0.5f), (ResearchStat.DurabilityEfficiencyFloor, 0.3f)));
            float ricochet = balance != null ? balance.ShieldRicochetChance : 0.7f;
            float turretCap = balance != null ? balance.TurretMaxIntercept : 0.6f;
            var defense = RecordCategory("RC_RecordDefense", ResearchCategory.Defense, "방어 기록", Icon("RC_Defense"),
                RecordLevel(1, "운석 · 태양 폭풍 15초 전 경보 · 실드 · 포탑 반경 +1칸", (ResearchStat.EarlyWarningSeconds, 15f), (ResearchStat.DefenseRadiusBonus, 1f)),
                RecordLevel(2, "운석 명중 시 파손 면역 20% · 경보 중 운석 대상 표시", (ResearchStat.HitImmunityChance, 0.2f), (ResearchStat.MeteorTargetPreview, 1f)),
                RecordLevel(3, $"실드 튕김 명중 {ricochet * 100f:0}% → 45% · 파손 면역 30%", (ResearchStat.RicochetChance, 0.45f), (ResearchStat.HitImmunityChance, 0.3f)),
                RecordLevel(4, $"포탑 격추 확률 +30% · 격추 합산 상한 {turretCap * 100f:0}% → 75%", (ResearchStat.TurretInterceptMultiplier, 1.3f), (ResearchStat.TurretMaxIntercept, 0.75f)));
            var life = RecordCategory("RC_RecordLife", ResearchCategory.Habitation, "생활 기록", Icon("RC_Habitation"),
                RecordLevel(1, "만족도 상한 +5", (ResearchStat.SatisfactionCapBonus, 5f)),
                RecordLevel(2, "의료실 · 휴게실 반경 +1칸", (ResearchStat.ServiceRadiusBonus, 1f)),
                RecordLevel(3, "거주 모듈 수용 인원 +1 · 만족도 상한 +8", (ResearchStat.HousingBonus, 1f), (ResearchStat.SatisfactionCapBonus, 8f)),
                RecordLevel(4, "만족도 상한 +15 · 의료실 · 휴게실 반경 +2칸", (ResearchStat.SatisfactionCapBonus, 15f), (ResearchStat.ServiceRadiusBonus, 2f)));

            var tracks = new List<RecordTrack>
            {
                Track(survival, balance, "생산 +{0} · 좋은 인접 효과 +{1}",
                    "지구의 온실 기록. 유리 지붕 아래 토마토가 한겨울에도 붉게 익었다.",
                    "해가 지지 않는 여름의 북쪽 마을. 지붕마다 검은 판이 해를 따라 돌았다.",
                    "마지막 종자 은행의 목록. 씨앗 4만 종, 봉투마다 누군가의 손글씨 이름표.",
                    "목록 끝의 메모: '방주에는 씨앗보다 먼저 이것을 실어라.' 무엇을 가리키는지는 지워져 있다.",
                    "사막에 깔린 거울 밭의 운영 기록. 해가 지면 도시는 낮에 모아 둔 빛으로 밤을 건넜다."),
                Track(structure, balance, "노후 {0} 완화 · 수리 비용 {1} · 수리 시간 {2}",
                    "다리를 고치는 사람들의 작업 일지. 볼트 하나에도 날짜가 적혀 있다.",
                    "무너진 도시를 다시 쌓은 기록. 그들은 남은 벽돌부터 세었다.",
                    "방주 설계 회의록 첫 장: '백 년을 버틸 것. 누구든 고칠 수 있을 것.'",
                    "회의록 서명란은 열두 칸, 이름은 열한 개. 마지막 칸은 비어 있다.",
                    "백 년 된 다리의 보수 기록. 부재를 하나씩 갈아 끼운 끝에, 처음 놓은 쇠는 하나도 남지 않았다. 그래도 사람들은 같은 이름으로 불렀다."),
                Track(defense, balance, "튕김 명중 {0} · 파손 면역 {1}",
                    "유성우 관측 일지. 아이들이 별똥별에 소원을 빌었다고 적혀 있다.",
                    "옛 정거장의 피격 보고서. 벽에 덧댄 얇은 판 하나가 사람을 살렸다.",
                    "하늘을 지키던 망원경들의 마지막 경보 기록.",
                    "경보는 정확했다. 다만 너무 늦게 받아들여졌다. 보고서 아래에 누군가 '우리는 알고 있었다'라고 적었다.",
                    "마지막 방공 기지의 교대 일지. 날마다 이어지던 서명이 어느 날 한 사람의 이름으로만 채워진다."),
                Track(life, balance, "수용 인원 +{0} · 만족도 상한 +{1}",
                    "어느 집 저녁 식탁 사진. 의자가 하나 남는다.",
                    "병원 복도에 걸린 그림들. 아이들이 그린 해는 모두 웃고 있다.",
                    "이웃끼리 나눈 쪽지 묶음: '불 꺼지면 우리 집으로 와요.'",
                    "쪽지 하나는 방주 앞으로 쓰였다: '우리 대신 누군가 살아 주기를.' 보낸 이의 이름은 없다.",
                    "골목 축제의 사진첩. 서로 이름도 모르는 이웃들이 한 식탁에 모여 웃고 있다."),
            };
            var cfg = LoadOrCreate<RecordConfig>(RecordPath);
            cfg.EditorSet(tracks,
                new List<AxisShift> { new AxisShift(CoreAxis.Memory, CorePole.First, ShiftSize.Small) },
                new List<AxisShift> { new AxisShift(CoreAxis.Memory, CorePole.First, ShiftSize.Medium) },
                new List<AxisShift> { new AxisShift(CoreAxis.Memory, CorePole.Second, ShiftSize.Medium) });
            EditorUtility.SetDirty(cfg);

            var list = new List<string>();
            foreach (var c in new[] { survival, structure, defense, life })
                list.Add(AssetDatabase.GetAssetPath(c));
            list.Add($"{ResearchFolder}/RC_Automation.asset"); // 정비 자동화는 그대로 (단일 연구)
            return list;
        }

        private static ResearchCategoryData RecordCategory(string file, ResearchCategory kind, string name, string icon, params ResearchLevel[] levels)
        {
            var c = LoadOrCreate<ResearchCategoryData>($"{RecordFolder}/{file}.asset");
            c.EditorSet(kind, name, icon, new List<ResearchLevel>(levels));
            EditorUtility.SetDirty(c);
            return c;
        }

        /// <summary>단계 하나 (비용 · 전력 · 시간 = RESEARCH.md 2-1 · 2-2 표 Lv.1 ~ 4).</summary>
        private static ResearchLevel RecordLevel(int level, string description, params (ResearchStat stat, float value)[] modifiers)
        {
            float[] lifeCost = { 20f, 40f, 70f, 110f }, metalCost = { 30f, 60f, 100f, 150f }, power = { 5f, 8f, 12f, 18f }, seconds = { 60f, 120f, 180f, 240f };
            int i = level - 1;
            var l = new ResearchLevel { PowerDemand = power[i], Duration = seconds[i], Description = description };
            l.StartCost.Add(new ResourceAmount(ResourceType.Oxygen, lifeCost[i]));
            l.StartCost.Add(new ResourceAmount(ResourceType.Water, lifeCost[i]));
            l.StartCost.Add(new ResourceAmount(ResourceType.Metal, metalCost[i]));
            foreach (var (stat, value) in modifiers)
                l.Modifiers.Add(new ResearchModifier { Stat = stat, Value = value });
            return l;
        }

        /// <summary>갈래 하나: 봉인 단계(3) 효과를 기본값에서 늘어난 만큼 × 1.5 → 덮어쓰기 효과 + 설명({0}, {1} … = 덮어쓴 값).</summary>
        private static RecordTrack Track(ResearchCategoryData category, BalanceConfig balance, string overwriteFormat, string memory1, string memory2, string memory3, string human, string memory4)
        {
            var sealedLevel = category.GetLevel(3);
            var overwrite = new List<ResearchModifier>();
            var shown = new List<object>();
            foreach (var m in sealedLevel.Modifiers)
            {
                float b = BaseOf(m.Stat, balance);
                float v = b + (m.Value - b) * 1.5f;
                if (m.Stat == ResearchStat.HousingBonus || m.Stat == ResearchStat.ServiceRadiusBonus || m.Stat == ResearchStat.DefenseRadiusBonus)
                    v = Mathf.Ceil(v - 0.01f); // 칸 · 명 단위는 올림 (+1 → +2)
                v = Mathf.Max(0f, v);
                overwrite.Add(new ResearchModifier { Stat = m.Stat, Value = v });
                shown.Add(Shown(m.Stat, v));
            }
            return new RecordTrack(category, new List<string> { memory1, memory2, memory3, memory4 }, human, overwrite, string.Format(overwriteFormat, shown.ToArray()));
        }

        /// <summary>연구가 없을 때의 값 (ResearchEffects의 기본값과 같게).</summary>
        private static float BaseOf(ResearchStat stat, BalanceConfig balance)
        {
            switch (stat)
            {
                case ResearchStat.RepairCostRate: return balance != null ? balance.RepairCostRate : 0.3f;
                case ResearchStat.RepairDuration: return balance != null ? balance.RepairDuration : 30f;
                case ResearchStat.RicochetChance: return balance != null ? balance.ShieldRicochetChance : 0.7f;
                case ResearchStat.MinPowerEfficiency: return balance != null ? balance.MinPowerEfficiency : 0.25f;
                case ResearchStat.DemolishRefundRate: return balance != null ? balance.DemolishRefundRate : 0.5f;
                case ResearchStat.LifeSupportProductionMultiplier:
                case ResearchStat.DecayMultiplier:
                case ResearchStat.SolarMultiplier:
                case ResearchStat.BatteryMultiplier:
                case ResearchStat.BuildCostMultiplier:
                case ResearchStat.RebuildCostMultiplier:
                case ResearchStat.TurretInterceptMultiplier:
                    return 1f;
                default:
                    return 0f;
            }
        }

        /// <summary>덮어쓴 값의 화면 표기 (배율 → 늘어난 %, 비율 → %, 초 → 초, 그 밖 = 수).</summary>
        private static string Shown(ResearchStat stat, float v)
        {
            switch (stat)
            {
                case ResearchStat.LifeSupportProductionMultiplier: return $"{(v - 1f) * 100f:0}%";
                case ResearchStat.DecayMultiplier: return $"{(1f - v) * 100f:0}%";
                case ResearchStat.AdjacencyBonusBoost: return $"{v * 100f:0}%p";
                case ResearchStat.RepairCostRate:
                case ResearchStat.RicochetChance:
                case ResearchStat.HitImmunityChance:
                    return $"{v * 100f:0}%";
                case ResearchStat.RepairDuration: return $"{v:0}초";
                default: return $"{v:0.#}";
            }
        }

        /// <summary>모듈 해금을 앞 장에서 빼고 뒤 장에 넣음 (13-5b: 연구소 1장 → 2장).</summary>
        private static void MoveUnlock(ChapterData from, ChapterData to, ModuleData module)
        {
            if (module == null)
                return;
            var so = new SerializedObject(from);
            var list = so.FindProperty("_unlocks");
            for (int i = list.arraySize - 1; i >= 0; i--)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == module)
                {
                    list.GetArrayElementAtIndex(i).objectReferenceValue = null;
                    list.DeleteArrayElementAtIndex(i);
                }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(from);
            AddUnlocks(to, module);
        }

        private static void CleanFragments(ChapterData chapter, int count)
        {
            var so = new SerializedObject(chapter);
            so.FindProperty("_cleanFragments").intValue = count;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(chapter);
        }

        private const string WreckPath = "Assets/_Project/Art/Models/Explore/SM_Wreck.fbx";

        /// <summary>
        /// 13-5a 난파선 모델 (BlenderWork/Explore/wreck_builder.py → SM_Wreck.fbx): 재질 칸을 이름(M_Wreck*)으로 URP Lit 재질에 연결.
        /// 게임 조명이 따뜻해 중립 회색은 갈색으로 보이므로 선체 색은 푸른 쪽으로 (MODELING.md 7-7). 신호등 칸은 ExplorationView가 깜박임.
        /// </summary>
        private static GameObject WreckModel()
        {
            var importer = AssetImporter.GetAtPath(WreckPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning("[ChapterSetup] 난파선 모델 없음: " + WreckPath);
                return null;
            }
            var slots = new (string slot, Color color, float smooth, float metal, Color emission)[]
            {
                ("Hull", new Color(0.6f, 0.66f, 0.76f), 0.35f, 0.2f, Color.black),
                ("Hull2", new Color(0.5f, 0.56f, 0.66f), 0.35f, 0.2f, Color.black),
                ("Stripe", new Color(0.85f, 0.42f, 0.14f), 0.3f, 0.1f, Color.black),
                ("Frame", new Color(0.3f, 0.33f, 0.4f), 0.45f, 0.3f, Color.black),
                ("Torn", new Color(0.72f, 0.74f, 0.78f), 0.6f, 0.6f, Color.black),
                ("Dark", new Color(0.06f, 0.065f, 0.08f), 0.2f, 0f, Color.black),
                ("Burn", new Color(0.07f, 0.065f, 0.065f), 0.05f, 0f, Color.black),
                ("BurnM", new Color(0.2f, 0.2f, 0.22f), 0.08f, 0f, Color.black),
                ("BurnL", new Color(0.38f, 0.41f, 0.48f), 0.12f, 0.1f, Color.black),
                ("Glass", new Color(0.08f, 0.14f, 0.2f), 0.92f, 0f, Color.black),
                ("GlassDark", new Color(0.04f, 0.05f, 0.065f), 0.85f, 0f, Color.black),
                ("Lit", new Color(1f, 0.8f, 0.55f), 0.4f, 0f, new Color(1.4f, 1f, 0.55f)),
                ("Vent", new Color(0.08f, 0.085f, 0.1f), 0.3f, 0.2f, Color.black),
                ("CableR", new Color(0.7f, 0.12f, 0.08f), 0.3f, 0f, Color.black),
                ("CableY", new Color(0.9f, 0.72f, 0.15f), 0.3f, 0f, Color.black),
                ("Beacon", new Color(1f, 0.2f, 0.15f), 0.4f, 0f, new Color(0.3f, 0.04f, 0.03f)),
            };
            foreach (var s in slots)
            {
                var mat = ExploreMaterial("M_Wreck" + s.slot, s.color, s.smooth, s.metal, s.emission);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "M_Wreck" + s.slot), mat);
            }
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<GameObject>(WreckPath);
        }

        private const string ArkModelPath = "Assets/_Project/Art/Models/Ships/SM_ArkShip.fbx";
        private const string ArkHullTexture = "Assets/_Project/Art/Models/Ships/T_ArkHull.png";

        /// <summary>
        /// 13-6b 이민선 모델 (BlenderWork/ArkShip/arkship_builder.py → SM_ArkShip.fbx + T_ArkHull.png): 재질 칸을 이름(M_Ark*)으로 URP Lit 재질에 연결.
        /// 선체 = 흰 바탕에 구운 그을음 얼룩 텍스처, 띠(Band) = 흰색 → ArkShipView가 종족 색으로 물들임, 창 · 노즐 · 항법등 = 발광.
        /// </summary>
        private static GameObject ArkShipModel()
        {
            var importer = AssetImporter.GetAtPath(ArkModelPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning("[ChapterSetup] 이민선 모델 없음: " + ArkModelPath);
                return null;
            }
            var hullTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ArkHullTexture);
            var slots = new (string slot, Color color, float smooth, float metal, Color emission)[]
            {
                ("Hull", new Color(0.78f, 0.86f, 1f), 0.5f, 0.1f, Color.black), // 게임 조명이 따뜻해 흰색이 크림색으로 보임 → 푸른 쪽으로 (MODELING 7-7)
                ("Frame", new Color(0.3f, 0.33f, 0.4f), 0.45f, 0.3f, Color.black),
                ("Dark", new Color(0.06f, 0.065f, 0.08f), 0.2f, 0f, Color.black),
                ("Band", Color.white, 0.35f, 0.05f, Color.black),
                ("Glass", new Color(0.08f, 0.14f, 0.2f), 0.92f, 0f, Color.black),
                ("Lit", new Color(1f, 0.8f, 0.55f), 0.4f, 0f, new Color(1.4f, 1f, 0.55f)),
                ("Burn", new Color(0.07f, 0.065f, 0.065f), 0.05f, 0f, Color.black),
                ("BurnM", new Color(0.2f, 0.2f, 0.22f), 0.08f, 0f, Color.black),
                ("Vent", new Color(0.08f, 0.085f, 0.1f), 0.3f, 0.2f, Color.black),
                ("Glow", new Color(0.4f, 0.8f, 1f), 0.5f, 0f, new Color(1.5f, 3.2f, 5f)), // 노즐 안쪽 (불꽃이 약해 보인다는 피드백으로 더 밝게)
                ("NavR", new Color(1f, 0.2f, 0.15f), 0.4f, 0f, new Color(1.6f, 0.2f, 0.12f)),
                ("NavG", new Color(0.2f, 1f, 0.35f), 0.4f, 0f, new Color(0.2f, 1.6f, 0.4f)),
            };
            foreach (var s in slots)
            {
                var mat = ExploreMaterial("M_Ark" + s.slot, s.color, s.smooth, s.metal, s.emission, "Assets/_Project/Art/Materials/Ships");
                if (s.slot == "Hull")
                {
                    mat.SetTexture("_BaseMap", hullTex);
                    EditorUtility.SetDirty(mat);
                }
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "M_Ark" + s.slot), mat);
            }
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.SaveAndReimport();
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<GameObject>(ArkModelPath);
        }

        /// <summary>장 목록 + 난이도의 장별 간격 배율 (장 N 시작 = 등급 N-1의 간격 배율, 등급 목표를 채운 뒤 = 등급 N의 간격 배율).</summary>
        private static void SetChapterList(ChapterConfig config, List<ChapterData> chapters)
        {
            var cso = new SerializedObject(config);
            var list = cso.FindProperty("_chapters");
            list.arraySize = chapters.Count;
            for (int i = 0; i < chapters.Count; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = chapters[i];
            cso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);

            foreach (var guid in AssetDatabase.FindAssets("t:DifficultyPreset"))
            {
                var preset = AssetDatabase.LoadAssetAtPath<DifficultyPreset>(AssetDatabase.GUIDToAssetPath(guid));
                var pso = new SerializedObject(preset);
                var from = pso.FindProperty("_eventIntervalMultipliers");
                var to = pso.FindProperty("_chapterEventIntervalMultipliers");
                var up = pso.FindProperty("_chapterGradeUpEventIntervalMultipliers");
                to.arraySize = chapters.Count;
                up.arraySize = chapters.Count;
                for (int i = 0; i < chapters.Count; i++)
                {
                    to.GetArrayElementAtIndex(i).floatValue = i < from.arraySize ? from.GetArrayElementAtIndex(i).floatValue : -1f;
                    up.GetArrayElementAtIndex(i).floatValue = i + 1 < from.arraySize ? from.GetArrayElementAtIndex(i + 1).floatValue : -1f;
                }
                pso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(preset);
            }
        }

        /// <summary>
        /// 14-0 4~7장 틀 (사용자 결정 2026-10-26): 그레이박스 장 4개 — 1~3장과 같은 틀(장 N = 등급 N-1 → N 구간, 필수 = 다음 등급 도달, 위기 = 임시 운석 연타),
        /// 이름은 임시 "(가제) …"(실제 이름은 장마다 착수 때 D-14), 방향 선택 없음, 이민선은 이어서 (새 종족은 D-15).
        /// 지구 불빛 = 7장 끝에 완전히 꺼짐: 4장 36 → 30% · 5장 26 → 20% · 6장 16 → 10% · 7장 7 → 2%, 마지막 연출에서 0%.
        /// </summary>
        private static List<ChapterData> LaterChapters(StationGradeConfig grades, SpeciesData fox, SpeciesData penguin, SpeciesData dog, SpeciesData cat)
        {
            SocialEvents(); // 14-4 사회 사건 · 연계 연구 '이웃 모임'
            var specs = new (string subtitle, int population, int waves, int hits, float start, float end, float final)[]
            {
                ("(가제) 합성", 110, 4, 3, 0.36f, 0.30f, -1f),
                ("(가제) 환경", 160, 5, 3, 0.26f, 0.20f, -1f),
                ("(가제) 사회", 240, 5, 4, 0.16f, 0.10f, -1f),
                ("(가제) 방문 세력", 360, 6, 4, 0.07f, 0.02f, 0f),
            };
            var list = new List<ChapterData>();
            for (int i = 0; i < specs.Length; i++)
            {
                int number = 4 + i;
                if (grades.Grades.Count <= number)
                {
                    Debug.LogError($"[ChapterSetup] {number}장 등급 목표가 등급 표에 없음 (등급 {grades.Grades.Count}개)");
                    break;
                }
                var s = specs[i];
                var ch = Chapter(number, grades, s.subtitle, "장 내용은 만드는 중",
                    optional: (ChapterGoalKind.Population, s.population, ResourceType.Metal, 0f, metalReward: 100f, research: 0, repairs: 0),
                    waves: s.waves, hits: s.hits, warning: 180f);
                Ships(ch, true, number == 4 ? fox : number == 5 ? penguin : number == 6 ? dog : cat, 3f); // 14-1b 4장 첫 배 = 여우 · 14-2b 5장 = 펭귄 · 14-4 6장 = 강아지 · 14-5a 7장 = 고양이
                SetEarthLights(ch, s.start, s.end, 1800f, s.final);
                if (number == 4)
                {
                    ChapterFour(ch);
                    CleanFragments(ch, 1); // 14-3 보완: 깔끔 보상 기록 조각 (3장과 같이)
                }
                if (number == 5)
                    ChapterFive(ch);
                if (number == 6)
                    ChapterSix(ch);
                if (number == 7)
                    ChapterSeven(ch);
                list.Add(ch);
            }
            return list;
        }

        /// <summary>14-0: 1~3장 · 씬은 그대로 두고 4~7장만 만들어 붙임 (Setup Greybox 전체를 다시 돌리지 않을 때) — 14-1부터 4장은 실제 내용 · 종족 · 코어 문장도 같이.</summary>
        [MenuItem("SpaceStation/Chapters/Setup Later Chapters (4~7장)")]
        public static void SetupLaterChapters()
        {
            var grades = AssetDatabase.LoadAssetAtPath<StationGradeConfig>(GradesPath);
            var config = AssetDatabase.LoadAssetAtPath<ChapterConfig>(Folder + "/Chapters.asset");
            if (grades == null || config == null || config.Count < 3)
            {
                Debug.LogError("[ChapterSetup] 1~3장이 없음 — SpaceStation/Chapters/Setup Greybox 먼저");
                return;
            }
            var chapters = new List<ChapterData> { config.Chapters[0], config.Chapters[1], config.Chapters[2] };
            var ch3 = chapters[2];
            SetEarthLights(ch3, ch3.EarthLightsStart, ch3.EarthLightsEnd, ch3.EarthDimSeconds); // 마지막 장이 아니게 됨
            ArkShips(out _, out _, out var fox, out var penguin, out var dog, out var cat); // 14-1b 종족 (여우 · 펭귄 · 강아지 · 고양이) · 주민 한마디
            CoreLines(); // 14-1d 4장 코어 문장
            chapters.AddRange(LaterChapters(grades, fox, penguin, dog, cat));
            SetChapterList(config, chapters);
            Ending(config);
            AssetDatabase.SaveAssets();
            Debug.Log($"[ChapterSetup] 장 {chapters.Count}개 (4장 좁아진 하늘 · 5~7장 그레이박스)");
        }

        /// <summary>
        /// 14-6 엔딩 (사용자 결정 2026-11-30): 갈래 = 캠페인 전체 기록 (마지막 위기 '잃음' = 홀로 남은 코어 · 깔끔 4개 이상 = 번영 · 그 밖 = 상처, 4는 가안) ·
        /// 마지막 송신 = 비어 있던 열두 번째 서명 칸 (기록 19 · 31의 '코어에게 맡긴다' · 구조 기록의 '서명란 열두 칸, 이름은 열한 개'를 맺음). 문장은 확인용 초안.
        /// </summary>
        private static void Ending(ChapterConfig config)
        {
            config.EditorSetEnding(4, "번영한 새 지구", "상처 입은 새 지구", "홀로 남은 코어",
                "마지막 기록. 우리는 알고 있었다. 지구를 이렇게 만든 것이 우리라는 것을.\n" +
                "그래서 방주에 우리 자리는 두지 않았다. 동물들과, 그들을 지킬 코어만 태웠다.\n" +
                "설계도의 서명란은 열두 칸. 열한 칸에 우리 이름을 적었다.\n" +
                "마지막 칸은 비워 둔다. 그 칸에 누가 이름을 적든, 이 방주의 선택은 결국 사람의 것이다.");
            EditorUtility.SetDirty(config);
        }

        /// <summary>서사판 전용 모듈이라 장 데이터 곁에 (Data/Modules는 공통 기본 36종 · 진화 모듈 — 공통 시험이 그 폴더를 훑음).</summary>
        private const string MemorialPath = Folder + "/MD_Memorial.asset";

        /// <summary>
        /// 14-7c 추모관 (사용자 결정 2026-11-30): 3장부터 짓는 1칸 생활 모듈 — 자원 효과 없음 (상징), 처음 지을 때 한 번 코어 기억 쪽 작게 (<see cref="MemorialConfig"/>),
        /// 안에 떠난 주민 이름 벽 · 꺼지지 않는 등 (<c>Interior.MemorialRoom</c>). 값은 가안 (금속 60 · 전력 0.5). 외형 = 시안 C (기본 모듈 키트 · 색 굽기),
        /// 내부 = 템플릿 '기억의 불 광장' (<see cref="MemorialInterior"/>).
        /// </summary>
        private static ModuleData Memorial()
        {
            var m = LoadOrCreate<ModuleData>(MemorialPath);
            var so = new SerializedObject(m);
            so.FindProperty("_displayName").stringValue = "추모관";
            so.FindProperty("_category").enumValueIndex = (int)ModuleCategory.Life;
            var cells = so.FindProperty("_cellOffsets");
            cells.arraySize = 1;
            cells.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            so.FindProperty("_removable").boolValue = true;
            so.FindProperty("_countsTowardGrade").boolValue = true;
            var cost = so.FindProperty("_buildCost");
            cost.arraySize = 1;
            cost.GetArrayElementAtIndex(0).FindPropertyRelative("Type").enumValueIndex = (int)ResourceType.Metal;
            cost.GetArrayElementAtIndex(0).FindPropertyRelative("Amount").floatValue = 60f;
            var use = so.FindProperty("_consumption");
            use.arraySize = 1;
            use.GetArrayElementAtIndex(0).FindPropertyRelative("Type").enumValueIndex = (int)ResourceType.Power;
            use.GetArrayElementAtIndex(0).FindPropertyRelative("Amount").floatValue = 0.5f;
            // 인접 태그 (기본 모듈은 하나 이상 — CONNECT A3): 정숙 (의료실 · 학교 · 연구소처럼 조용해야 하는 곳)
            var tags = so.FindProperty("_adjacencyTags");
            tags.arraySize = 1;
            tags.GetArrayElementAtIndex(0).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AdjacencyTag>("Assets/_Project/Data/Adjacency/Tags/AT_Quiet.asset");
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>14-7c 장 설정에 추모관 · 처음 지을 때 축 (기억 쪽 작게 — 축 점검 2026-11-30: 기억 55 · 망각 55 안팎).</summary>
        private static void MemorialConfig(ChapterConfig config)
        {
            config.EditorSetMemorial(AssetDatabase.LoadAssetAtPath<ModuleData>(MemorialPath),
                new List<AxisShift> { new AxisShift(CoreAxis.Memory, CorePole.First, ShiftSize.Small) });
            EditorUtility.SetDirty(config);
        }

        /// <summary>5장 위기 '항성 폭풍' 설명 (2026-12-05 값 바꿈 — 방열판 ×0.7).</summary>
        private const string StormDescription = "항성 폭풍이 6분 동안 정거장을 덮칩니다 · 바깥 칸 방사선이 3배로 오르고, 모듈은 더 뜨거워지며 방열판은 70%만 듣습니다 · 힘든 주민은 떠납니다 · 차폐실은 12명이 대피하고 맞닿은 집의 방사선도 낮춥니다 · 장갑 격벽(2겹)은 가장 얇은 쪽까지 막아야 듣고 방열판 자리를 차지합니다";

        /// <summary>5장 위기 값만 따로 (BALANCE 서사판 9번, 사용자 결정 2026-12-05) — 4 ~ 7장을 다시 만들지 않고.</summary>
        [MenuItem("SpaceStation/Chapters/Setup Storm Tuning (5장 폭풍 12-05)")]
        public static void SetupStormTuning()
        {
            var data = AssetDatabase.LoadAssetAtPath<ChapterData>($"{Folder}/CH_5.asset");
            var climax = new SerializedObject(data).FindProperty("_climax");
            var so = climax.serializedObject;
            climax.FindPropertyRelative("_description").stringValue = StormDescription;
            climax.FindPropertyRelative("_warningSeconds").floatValue = 300f;
            climax.FindPropertyRelative("_stormHeatOutput").floatValue = 1.3f;
            climax.FindPropertyRelative("_stormHeatRemoval").floatValue = 0.7f;
            climax.FindPropertyRelative("_stormLeaveInterval").floatValue = 45f;
            climax.FindPropertyRelative("_hurtMaxDeparted").intValue = 45;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log("[Chapters] 5장 폭풍 값: 예고 300초 · 발열 1.3 · 방열판 0.7 · 떠나는 간격 45초 · 빠듯 45명");
        }

        // ---------------- D-21 코어가 배운다 (사용자 결정 2026-12-05 — 장마다 앞 장 위기에서 배운 편의) ----------------

        /// <summary>D-21 장 시작 코어 혼잣말 (반말, 확인용 초안 — TONE_REVIEW_7 5절). 장 N = 앞 장 위기에서 배운 것.</summary>
        private static readonly (string key, CorePole pole, CoreAxis axis, string text)[] LearnLines =
        {
            ("learn.2", CorePole.Neutral, CoreAxis.Care, "긴 밤에 전력을 고르게 낮췄더니 다 같이 어두웠어. 이제 무엇부터 끌지 정해 두자."),
            ("learn.3", CorePole.Neutral, CoreAxis.Care, "파손이 한꺼번에 몰리니 손이 모자랐어. 이제 고칠 차례는 내가 세워 둘게."),
            ("learn.4", CorePole.Neutral, CoreAxis.Care, "배가 몰려왔을 때 누가 왜 힘든지 몰랐어. 이제 명단에 불만의 까닭을 적어 둘게."),
            ("learn.5", CorePole.Neutral, CoreAxis.Care, "띠가 감싼 동안 손이 닿지 않는 방이 많았어. 이제 바깥에서도 고칠 수 있어. 사고가 잦은 방도 먼저 알려 줄게."),
            ("learn.6", CorePole.Neutral, CoreAxis.Care, "폭풍 속에서 연구소가 놀고 있었어. 이제 할 연구를 줄 세워 둘게. 정비 기준도 갈래마다 따로 정하자."),
            ("learn.7", CorePole.Neutral, CoreAxis.Care, "물음이 끝나자 함대가 온다는 소식이야. 무엇부터 막을지 미리 정해 두자."),
        };

        private static ResearchModifier Fx(ResearchStat stat, float value) => new ResearchModifier { Stat = stat, Value = value };

        /// <summary>D-21만 따로: 2 ~ 7장 데이터의 '배우는 것' + 코어 혼잣말 (learn.N만 바꿈 — 다른 문장은 그대로).</summary>
        [MenuItem("SpaceStation/Chapters/Setup Core Learning (D-21 코어가 배운다)")]
        public static void SetupCoreLearning() => Debug.Log("[Chapters] " + CoreLearning());

        internal static string CoreLearning()
        {
            int n = 0;
            n += Learn(2, new[] { ConvenienceFeature.PowerOrder }, new[] { Fx(ResearchStat.PowerPriorityAuto, 1f) },
                "전력 끄는 차례 · 미리 끄기", "자원 창 전력 줄을 누르면 정할 수 있습니다");
            n += Learn(3, new[] { ConvenienceFeature.RepairList }, new[] { Fx(ResearchStat.RepairPriorityRules, 1f) },
                "파손 목록 · 수리 순서", "왼쪽 위 파손 칩을 누르면 목록과 순서가 보입니다");
            n += Learn(4, new ConvenienceFeature[0], new[] { Fx(ResearchStat.ResidentComplaintCause, 1f) },
                "주민 불만 원인 표시", "주민 명단에 불만의 까닭이 보입니다");
            n += Learn(5, new[] { ConvenienceFeature.IncidentNotice }, new[] { Fx(ResearchStat.RemoteFieldRepair, 1f), Fx(ResearchStat.IncidentForecast, 1f) },
                "원격 현장 수리 · 사고 예고", "파손 모듈 정보 창에서 바로 고칠 수 있고, 방 상태 화면에 다음 사고가 보입니다");
            n += Learn(6, new[] { ConvenienceFeature.IdleLabNotice }, new[] { Fx(ResearchStat.ResearchQueueSlots, 3f), Fx(ResearchStat.AutomationRuleSlots, 2f) },
                "연구 대기열 · 정비 규칙 칸", "연구 카드에서 대기열에 넣고, 자동화 카드에서 갈래마다 정비 기준을 정할 수 있습니다");
            n += Learn(7, new[] { ConvenienceFeature.DefenseTargets }, new[] { Fx(ResearchStat.DefensePriorityRules, 1f) },
                "방어 목표 규칙", "습격 창 · 포탑 정보 창에 노리는 대상이 보이고, 습격 창에서 규칙을 바꿀 수 있습니다");
            var core = AssetDatabase.LoadAssetAtPath<CoreConfig>(CorePath);
            int lines = core != null ? UpsertLines(core, LearnLines, "learn.") : 0;
            AssetDatabase.SaveAssets();
            return $"D-21 코어가 배운다: 장 {n}개에 배우는 것 · 코어 혼잣말 {lines}줄";
        }

        private static int Learn(int number, ConvenienceFeature[] features, ResearchModifier[] effects, string name, string hint)
        {
            var data = AssetDatabase.LoadAssetAtPath<ChapterData>($"{Folder}/CH_{number}.asset");
            if (data == null)
            {
                Debug.LogWarning($"[Chapters] CH_{number} 없음 (D-21)");
                return 0;
            }
            data.EditorSetLearning(features, effects, name, hint);
            EditorUtility.SetDirty(data);
            return 1;
        }

        /// <summary>코어 문장 표에서 그 머리 (예 "learn.")로 시작하는 줄을 지우고 새 줄을 끝에 붙임.</summary>
        private static int UpsertLines(CoreConfig config, IReadOnlyList<(string key, CorePole pole, CoreAxis axis, string text)> lines, string prefix)
        {
            var so = new SerializedObject(config);
            var list = so.FindProperty("_lines");
            for (int i = list.arraySize - 1; i >= 0; i--)
                if (list.GetArrayElementAtIndex(i).FindPropertyRelative("Key").stringValue.StartsWith(prefix))
                    list.DeleteArrayElementAtIndex(i);
            foreach (var l in lines)
            {
                int i = list.arraySize;
                list.arraySize = i + 1;
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Key").stringValue = l.key;
                e.FindPropertyRelative("Pole").enumValueIndex = (int)l.pole;
                e.FindPropertyRelative("Axis").enumValueIndex = (int)l.axis;
                e.FindPropertyRelative("Text").stringValue = l.text;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            return lines.Count;
        }

        /// <summary>14-7c 추모관만 따로 (1 ~ 3장을 다시 만들지 않고): 모듈 데이터 · 3장 해금 · 장 설정 · 코어 문장.</summary>
        [MenuItem("SpaceStation/Chapters/Setup Memorial (14-7c 추모관)")]
        public static void SetupMemorial()
        {
            var config = AssetDatabase.LoadAssetAtPath<ChapterConfig>(Folder + "/Chapters.asset");
            var ch3 = AssetDatabase.LoadAssetAtPath<ChapterData>(Folder + "/CH_3.asset");
            if (config == null || ch3 == null)
            {
                Debug.LogError("[ChapterSetup] 장 데이터가 없음 — SpaceStation/Chapters/Setup Greybox 먼저");
                return;
            }
            var memorial = Memorial();
            AddUnlocks(ch3, memorial);
            MemorialConfig(config);
            CoreLines();
            bool modeled = MemorialPrefab(memorial);
            string inside = MemorialInterior();
            AssetDatabase.SaveAssets();
            Debug.Log("[ChapterSetup] 추모관: MD_Memorial · 3장 해금 · 장 설정 · 프리팹 " + (modeled ? "(모델)" : "(그레이박스)") + " · 내부 " + inside);
        }

        /// <summary>14-7c 추모관 내부만 다시 (모델을 다시 내보낸 뒤): 템플릿 · 위아래 장치 자리 · 씬 연결.</summary>
        [MenuItem("SpaceStation/Chapters/Build Memorial Interior (14-7c 추모관 내부)")]
        public static void BuildMemorialInterior()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[ChapterSetup] 플레이 모드를 끈 뒤 실행하세요.");
                return;
            }
            Debug.Log("[ChapterSetup] 추모관 내부 " + MemorialInterior());
        }

        private const string MemorialTemplatePath = "Assets/_Project/Data/Interior/IT_Memorial.asset";

        /// <summary>
        /// 14-7c 추모관 내부 템플릿 '기억의 불 광장' (사용자 결정 2026-11-30, 기본 방 템플릿과 같은 틀 — <c>InteriorTemplateBuilder.Build</c>):
        /// 모델 = `Art/Models/Interior/SM_Interior_Memorial.fbx` (BlenderWork/Memorial/memorial_interior_builder.py). 정문 = 앞 (+z),
        /// 뒤 (−z) = 이름 벽이라 문 없는 닫힌 면, 들어오는 자리 = 앞 문 안에서 불 · 이름 벽을 봄. 글자 · 꺼지지 않는 빛 자리 = 빌더 ANCHORS
        /// (<see cref="Interior.MemorialWallAnchors"/> — <c>Interior.MemorialRoom</c>이 채움). 위아래 이동 장치 자리는 이 템플릿만 찾음
        /// (Set Transit Spots 전체를 돌리면 다른 방 자리도 다시 잡힘). 끝으로 씬 InteriorMode 템플릿 목록에 없으면 더함.
        /// </summary>
        private static string MemorialInterior()
        {
            const float F = InteriorTemplateBuilder.F;
            var warm = new Color(1f, 0.9f, 0.78f);
            var cool = new Color(0.92f, 0.94f, 1f);
            var lights = new List<InteriorTemplateBuilder.LightSpec>
            {
                InteriorTemplateBuilder.LightSpec.Point(new Vector3(0f, F + 3.0f, -0.2f), 6f, 1.5f, warm),                    // 천창 둘레 등
                InteriorTemplateBuilder.LightSpec.Point(new Vector3(0f, F + 2.6f, -2.1f), 4.5f, 0.9f, new Color(1f, 0.86f, 0.68f)), // 이름 벽 비춤
                InteriorTemplateBuilder.LightSpec.Point(new Vector3(2.2f, F + 2.8f, 2.2f), 3.5f, 0.6f, cool),                  // 앞 구석 (위아래 장치)
                InteriorTemplateBuilder.LightSpec.Point(new Vector3(-2.2f, F + 2.8f, 2.2f), 3.5f, 0.6f, cool),                 // 앞 구석 (방명록)
            };
            // memorial_interior_builder ANCHORS (돌린 뒤): 이름 판 다섯 (보는 쪽 왼쪽 = +x부터) · 머리 판 제목 · 총 수 · 불
            var centers = new[]
            {
                new Vector3(2.1042f, 0.42f, -2.1446f), new Vector3(1.1517f, 0.42f, -2.8367f), new Vector3(0f, 0.42f, -3.0815f),
                new Vector3(-1.1517f, 0.42f, -2.8367f), new Vector3(-2.1042f, 0.42f, -2.1446f),
            };
            var normals = new[]
            {
                new Vector3(-0.7431f, 0f, 0.6691f), new Vector3(-0.4067f, 0f, 0.9135f), new Vector3(0f, 0f, 1f),
                new Vector3(0.4067f, 0f, 0.9135f), new Vector3(0.7431f, 0f, 0.6691f),
            };
            InteriorTemplateBuilder.Build("Memorial", "MD_Memorial",
                InteriorTemplateBuilder.OneCellSockets(InteriorTemplateBuilder.Socket, new Vector3(2.25f, 0f, 2.25f), nz: false),
                new Vector3(0f, F, 1.9f), 180f, lights,
                configure: root => root.AddComponent<Interior.MemorialWallAnchors>().Configure(centers, normals, new Vector2(0.9f, 1.26f),
                    new Vector3(0f, 1.9f, -2.9655f), new Vector3(0f, 1.765f, -2.9655f), Vector3.forward, new Vector2(2.3f, 0.14f), new Vector2(2.3f, 0.1f),
                    new Vector3(0f, 0.01f, -0.2f)),
                modulePath: MemorialPath);
            var template = AssetDatabase.LoadAssetAtPath<InteriorTemplate>(MemorialTemplatePath);
            if (template == null)
                return "실패 (템플릿 없음, SM_Interior_Memorial.fbx 확인)";
            var kit = AssetDatabase.LoadAssetAtPath<InteriorKit>("Assets/_Project/Data/Interior/InteriorKit.asset");
            string transit;
            if (InteriorTransitSpots.TryFind(template, kit, out var spot, out float yaw, out float scale, out bool wall, out string why))
            {
                template.EditorSetTransitSpot(true, spot, yaw, scale, wall);
                transit = $"장치 {spot.x:0.00}, {spot.y:0.00}, {spot.z:0.00} · {yaw:0}° · ×{scale:0.00}{(wall ? " (벽)" : "")} ({why})";
            }
            else
            {
                template.EditorSetTransitSpot(false, Vector3.zero);
                transit = "[장치 자리 없음] " + why;
            }
            EditorUtility.SetDirty(template);
            AssetDatabase.SaveAssets();
            return transit + " · " + RegisterTemplate();
        }

        /// <summary>게임 씬 InteriorMode 템플릿 목록에 IT_Memorial (없으면). 씬을 연 뒤에 에셋을 다시 읽음 (연 뒤엔 앞서 잡은 참조가 null로 저장됨).</summary>
        private static string RegisterTemplate()
        {
            if (Object.FindFirstObjectByType<Interior.InteriorMode>() == null)
                EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var mode = Object.FindFirstObjectByType<Interior.InteriorMode>();
            var template = AssetDatabase.LoadAssetAtPath<InteriorTemplate>(MemorialTemplatePath);
            if (mode == null || template == null)
                return "씬 연결 실패";
            var so = new SerializedObject(mode);
            var list = so.FindProperty("_templates");
            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == template)
                    return "씬 연결 그대로";
            }
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = template;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(mode.gameObject.scene);
            EditorSceneManager.SaveScene(mode.gameObject.scene);
            return "씬 템플릿 목록에 더함";
        }

        private const string MemorialPrefabPath = "Assets/_Project/Prefabs/Modules/PF_Memorial.prefab";
        private const string MemorialAccentPath = "Assets/_Project/Art/Materials/M_Accent_Memorial.mat";

        /// <summary>
        /// 14-7c 추모관 프리팹 (진화 모듈 `RecipeSetup.MakePrefab`과 같은 틀): 칸 상자 (배치 판정) · 선택 상자 + 외형 모델
        /// (`Art/Models/Modules/SM_Memorial.fbx` — BlenderWork/Memorial/memorial_builder.py, 없으면 강조 재질 상자).
        /// 기본 모듈 조립 (`StationArtBuilder.RebuildModules`)은 `Data/Modules`만 훑어 따로 만듦 — 다른 모듈 프리팹은 건드리지 않음.
        /// 강조 재질 = 연보라 (통신 중계소 강조 재질을 복사해 색만). 통로 깊이는 모델 표면까지 다시 잼.
        /// </summary>
        private static bool MemorialPrefab(ModuleData module)
        {
            var accent = AssetDatabase.LoadAssetAtPath<Material>(MemorialAccentPath);
            if (accent == null && AssetDatabase.CopyAsset("Assets/_Project/Art/Materials/M_Accent_CommRelay.mat", MemorialAccentPath))
            {
                accent = AssetDatabase.LoadAssetAtPath<Material>(MemorialAccentPath);
                var c = new Color(0.62f, 0.5f, 0.86f);
                accent.SetColor("_BaseColor", c);
                if (accent.HasProperty("_EmissionColor"))
                    accent.SetColor("_EmissionColor", c * 0.25f);
                EditorUtility.SetDirty(accent);
            }
            var root = new GameObject("PF_Memorial");
            bool modeled;
            try
            {
                root.AddComponent<ModuleView>();
                var visual = new GameObject("Visual");
                visual.transform.SetParent(root.transform, false);
                var box = visual.AddComponent<BoxCollider>(); // 배치 판정용 칸 상자
                box.size = Vector3.one;
                modeled = StationArtBuilder.AttachModel(root.transform, "Memorial", accent);
                var pick = new GameObject(ModulePick.ChildName);
                pick.transform.SetParent(root.transform, false);
                if (ModulePick.Layer >= 0)
                    pick.layer = ModulePick.Layer;
                pick.AddComponent<BoxCollider>().size = Vector3.one * 0.92f;
                if (!modeled)
                {
                    var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(cube.GetComponent<Collider>());
                    cube.name = "Greybox";
                    cube.transform.SetParent(visual.transform, false);
                    cube.transform.localScale = Vector3.one * 0.92f;
                    cube.GetComponent<MeshRenderer>().sharedMaterial = accent;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(MemorialPrefabPath));
                PrefabUtility.SaveAsPrefabAsset(root, MemorialPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            var so = new SerializedObject(module);
            so.FindProperty("_prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(MemorialPrefabPath);
            so.ApplyModifiedPropertiesWithoutUndo();
            ConnectorDepthBaker.Measure(module); // 모델 표면까지 통로 깊이
            EditorUtility.SetDirty(module);
            return modeled;
        }

        private const string RaidFleetPath = Folder + "/RaidFleetCampaign.asset";
        /// <summary>방어 연구에 없는 레벨 = 방어 갈래가 열리지 않음 (공통 설정에 끄는 칸이 없어 값으로 닫음).</summary>
        public const int BranchClosedLevel = 99;
        private const string ContactConfigPath = "Assets/_Project/Data/Contact/ContactConfig.asset";

        /// <summary>
        /// 14-5c 7장 함대 습격 (사용자 결정 2026-11-30 — 세부 전투 켬): 캠페인 함대 설정 (`RaidFleetCampaign` — 값은 공통 가안 그대로 + 세부 전투) ·
        /// 방문 세력 설정에 연결 (`ContactConfig._fleet` → 함대 습격 시스템이 붙음) · 함선 모델 · 재질 (`RaidFleetArtSetup`) ·
        /// 씬 연결 (정거장 아래 바깥 표시 `RaidFleetView` · 외부 접촉 창 옆 습격 창 `RaidFleetPanel`). 엔드리스 `TycoonSetup.SetupRaidFleet`과 같은 일.
        /// 씬을 먼저 연 뒤 에셋을 잡음 (편집 메뉴에서 OpenScene 뒤 앞서 잡은 에셋 참조가 null로 저장되던 것).
        /// </summary>
        [MenuItem("SpaceStation/Chapters/Setup Raid Fleet (7장)")]
        public static void SetupRaidFleet()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != GameScene)
                scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);

            var fleet = AssetDatabase.LoadAssetAtPath<RaidFleetConfig>(RaidFleetPath);
            if (fleet == null)
            {
                fleet = ScriptableObject.CreateInstance<RaidFleetConfig>();
                AssetDatabase.CreateAsset(fleet, RaidFleetPath);
            }
            fleet.EditorSetDetailed(true);
            var fso = new SerializedObject(fleet);
            fso.FindProperty("_branchLevel").intValue = BranchClosedLevel; // 7장은 외부 위협 1차까지만 (사용자 2026-12-25): 방어 갈래 카드 · 고르기 닫음. 편대 · 근접 방어는 연구를 비워 두면 꺼짐
            fso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(fleet);
            var contact = AssetDatabase.LoadAssetAtPath<ContactConfig>(ContactConfigPath);
            if (contact == null)
            {
                Debug.LogError("[ChapterSetup] 방문 세력 설정 없음: " + ContactConfigPath);
                return;
            }
            var cso = new SerializedObject(contact);
            cso.FindProperty("_fleet").objectReferenceValue = fleet;
            cso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(contact);
            AssetDatabase.SaveAssets();

            var models = RaidFleetArtSetup.Setup();
            var smoke = RaidFleetArtSetup.SmokeMaterial();
            var station = Object.FindFirstObjectByType<StationController>();
            if (station == null)
            {
                Debug.LogError("[ChapterSetup] 게임 씬에 StationController 없음");
                return;
            }
            var view = Object.FindFirstObjectByType<RaidFleetView>(FindObjectsInactive.Include);
            if (view == null)
            {
                var go = new GameObject("RaidFleetView");
                go.transform.SetParent(station.transform, false);
                view = go.AddComponent<RaidFleetView>();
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
            vso.FindProperty("_smokeMaterial").objectReferenceValue = smoke;
            vso.FindProperty("_trailMaterial").objectReferenceValue = RaidFleetArtSetup.Fx("MeteorTrail");
            vso.FindProperty("_shieldMaterial").objectReferenceValue = RaidFleetArtSetup.Fx("ShieldShell");
            vso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(view);
            AddHudPanel<SpaceStation.UI.RaidFleetPanel>("RaidFleetPanel", station);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[ChapterSetup] 7장 함대 습격: 세부 전투 켬 · 모델 {models.Count} · 연기 재질 {(smoke != null)} · 씬 연결 (바깥 표시 · 습격 창)");
        }

        /// <summary>HUD 창 하나를 외부 접촉 창 옆에 새로 만들고 공용 글꼴 · 스프라이트를 연구 창에서 가져와 연결 (같은 이름이 있으면 바꿈).</summary>
        private static T AddHudPanel<T>(string objectName, StationController station) where T : MonoBehaviour
        {
            var research = Object.FindFirstObjectByType<SpaceStation.UI.ResearchPanel>(FindObjectsInactive.Include);
            var contactPanel = Object.FindFirstObjectByType<SpaceStation.UI.ContactPanel>(FindObjectsInactive.Include);
            var anchor = contactPanel != null ? contactPanel.transform : research.transform;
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

        /// <summary>14-1c: 기록 복원 갈래 · 단계 에셋만 다시 (씬 연구 목록은 같은 에셋을 가리키므로 그대로).</summary>
        [MenuItem("SpaceStation/Chapters/Setup Records (기록 복원)")]
        public static void SetupRecords()
        {
            Records();
            AssetDatabase.SaveAssets();
            Debug.Log("[ChapterSetup] 기록 복원 4갈래 × 4단계");
        }

        private static void SetEarthLights(ChapterData chapter, float start, float end, float seconds, float final = -1f)
        {
            var so = new SerializedObject(chapter);
            so.FindProperty("_earthLightsStart").floatValue = start;
            so.FindProperty("_earthLightsEnd").floatValue = end;
            so.FindProperty("_earthDimSeconds").floatValue = seconds;
            so.FindProperty("_earthLightsFinal").floatValue = final;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(chapter);
        }

        private static void Transmission(ChapterData chapter, string text)
        {
            var so = new SerializedObject(chapter);
            so.FindProperty("_transmission").stringValue = text;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(chapter);
        }

        private const string EarthFolder = "Assets/_Project/Art/Models/Earth";

        /// <summary>
        /// 13-7a 지구 (BlenderWork/Earth/earth_builder.py → SM_Earth.fbx + T_EarthColor · T_EarthLights · T_EarthClouds): 그림 가져오기 설정
        /// (색 = sRGB, 불빛 · 구름 = 데이터(선형) · 가로 반복 · 세로 고정) + 재질 M_Earth (셰이더 SpaceStation/Earth).
        /// </summary>
        internal static GameObject EarthModel(out Material material)
        {
            material = null;
            var importer = AssetImporter.GetAtPath(EarthFolder + "/SM_Earth.fbx") as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning("[ChapterSetup] 지구 모델 없음: " + EarthFolder);
                return null;
            }
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.SaveAndReimport();
            foreach (var (file, srgb) in new[] { ("T_EarthColor", true), ("T_EarthLights", false), ("T_EarthClouds", false) })
            {
                var ti = AssetImporter.GetAtPath($"{EarthFolder}/{file}.png") as TextureImporter;
                if (ti == null)
                    continue;
                ti.sRGBTexture = srgb;
                ti.wrapModeU = TextureWrapMode.Repeat; // 경도는 이어짐 (구름이 흐름)
                ti.wrapModeV = TextureWrapMode.Clamp;
                ti.maxTextureSize = 2048;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 4;
                ti.SaveAndReimport();
            }
            string path = EarthFolder + "/M_Earth.mat";
            material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("SpaceStation/Earth"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find("SpaceStation/Earth");
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(EarthFolder + "/T_EarthColor.png"));
            material.SetTexture("_LightsMap", AssetDatabase.LoadAssetAtPath<Texture2D>(EarthFolder + "/T_EarthLights.png"));
            material.SetTexture("_CloudMap", AssetDatabase.LoadAssetAtPath<Texture2D>(EarthFolder + "/T_EarthClouds.png"));
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<GameObject>(EarthFolder + "/SM_Earth.fbx");
        }

        private const string ShipEngineMaterial = "Assets/_Project/Art/Materials/FX/M_ShipEngine.mat";
        private const string ArkFlamePath = "Assets/_Project/Art/Materials/Ships/M_ArkFlame.mat";

        /// <summary>
        /// 13-6b 이민선 추진 불꽃 재질: 운송선 엔진 꼬리(M_ShipEngine, URP Particles/Unlit 가산)를 복사해 무늬를 빼고 HDR 색만 둔다.
        /// 불꽃 원뿔 메시의 꼭짓점 색(뿌리 흰색 → 끝 투명)이 모양을 만들고, 앞뒤 면을 모두 그린다.
        /// </summary>
        private static Material ArkFlameMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(ArkFlamePath);
            if (mat == null)
            {
                if (!AssetDatabase.CopyAsset(ShipEngineMaterial, ArkFlamePath))
                {
                    Debug.LogWarning("[ChapterSetup] 불꽃 재질 원본 없음: " + ShipEngineMaterial);
                    return null;
                }
                mat = AssetDatabase.LoadAssetAtPath<Material>(ArkFlamePath);
            }
            mat.SetTexture("_BaseMap", null);
            mat.SetColor("_BaseColor", new Color(1.4f, 2.4f, 4f, 1f));
            mat.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        /// <summary>탐사 지점 모습 재질 (URP Lit, 발광은 _EMISSION을 켜 두고 색은 지점마다 MaterialPropertyBlock).</summary>
        private static Material ExploreMaterial(string name, Color baseColor, float smoothness, float metallic, Color emission, string dir = "Assets/_Project/Art/Materials/Explore")
        {
            Directory.CreateDirectory(dir);
            string path = $"{dir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (emission.maxColorComponent > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
                mat.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        private static void Signals(ChapterData chapter, params SiteKind[] kinds)
        {
            var so = new SerializedObject(chapter);
            var list = so.FindProperty("_signals");
            list.arraySize = kinds.Length;
            for (int i = 0; i < kinds.Length; i++)
                list.GetArrayElementAtIndex(i).enumValueIndex = (int)kinds[i];
            so.FindProperty("_signalDistanceMin").intValue = 6;
            so.FindProperty("_signalDistanceMax").intValue = 10;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(chapter);
        }

        /// <summary>장 해금 목록 뒤에 더함 (이미 있으면 건너뜀).</summary>
        private static void AddUnlocks(ChapterData chapter, params ModuleData[] modules)
        {
            var so = new SerializedObject(chapter);
            var list = so.FindProperty("_unlocks");
            foreach (var m in modules)
            {
                if (m == null)
                    continue;
                bool has = false;
                for (int i = 0; i < list.arraySize; i++)
                    has |= list.GetArrayElementAtIndex(i).objectReferenceValue == m;
                if (has)
                    continue;
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = m;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(chapter);
        }

        /// <summary>13-3: 장의 이민선 칸 (간격 240초 · 4~6명 · 60초 전 예보는 데이터 기본값).</summary>
        private static void Ships(ChapterData chapter, bool on, SpeciesData newSpecies, float growthScale)
        {
            var so = new SerializedObject(chapter);
            so.FindProperty("_ships").boolValue = on;
            so.FindProperty("_shipInterval").floatValue = 240f;
            so.FindProperty("_shipSizeMin").intValue = 4;
            so.FindProperty("_shipSizeMax").intValue = 6;
            so.FindProperty("_shipForecast").floatValue = 60f;
            so.FindProperty("_newSpecies").objectReferenceValue = newSpecies;
            so.FindProperty("_growthIntervalScale").floatValue = growthScale;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(chapter);
        }

        /// <summary>13-2: 장 전환 선택지 하나의 축 이동.</summary>
        private static void Shifts(ChapterData chapter, int choice, params (CoreAxis axis, CorePole toward, ShiftSize size)[] shifts)
        {
            var so = new SerializedObject(chapter);
            var list = so.FindProperty("_choices").GetArrayElementAtIndex(choice).FindPropertyRelative("_shifts");
            list.arraySize = shifts.Length;
            for (int i = 0; i < shifts.Length; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Axis").enumValueIndex = (int)shifts[i].axis;
                e.FindPropertyRelative("Toward").enumValueIndex = (int)shifts[i].toward;
                e.FindPropertyRelative("Size").enumValueIndex = (int)shifts[i].size;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(chapter);
        }

        /// <summary>
        /// 13-2 코어 문장 표 — 틀 확인용 임시 문장 (사용자 결정 2026-10-15: 실제 문장은 13-4 ~ 13-7에서 톤에 맞춰).
        /// 계기마다 기본(Neutral) + 성향 문장 몇 개. {0} · {1}은 부르는 쪽 값.
        /// </summary>
        private static CoreConfig CoreLines()
        {
            var config = AssetDatabase.LoadAssetAtPath<CoreConfig>(CorePath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<CoreConfig>();
                AssetDatabase.CreateAsset(config, CorePath);
            }
            var lines = new List<(string key, CorePole pole, CoreAxis axis, string text)>
            {
                ("goal.done", CorePole.Neutral, CoreAxis.Care, "장 목표 완료: {0}{1}"),
                ("goal.done", CorePole.First, CoreAxis.Care, "목표 처리 완료: {0}{1} · 다음 작업으로"),
                ("goal.done", CorePole.Second, CoreAxis.Care, "장 목표 완료: {0}{1} · 모두 조금 더 편해질 겁니다"),
                ("climax.warning", CorePole.Neutral, CoreAxis.Care, "위기가 다가옵니다: {0} · {1}분 뒤"),
                ("climax.warning", CorePole.First, CoreAxis.Control, "위기가 다가옵니다: {0} · {1}분 뒤 · 배치를 점검합니다"),
                ("climax.warning", CorePole.Second, CoreAxis.Care, "위기가 다가옵니다: {0} · {1}분 뒤 · 다들 안쪽으로 모여 주세요"),
                ("chapter.start", CorePole.Neutral, CoreAxis.Care, "{0} 시작{1}"),
                ("chapter.start", CorePole.Second, CoreAxis.Scope, "{0} 시작 · 더 멀리 갈 수 있습니다{1}"),
                ("chapter.start", CorePole.First, CoreAxis.Scope, "{0} 시작 · 지킬 것부터 지킵니다{1}"),
                ("gradeup", CorePole.Neutral, CoreAxis.Care, "{0}"),
                // 결과 창 독백 = 코어 혼잣말 반말 (사용자 결정 2026-10-25, 13-8 준비 ② — 대이주 · 장 전환 독백과 같은 목소리)
                ("outcome.Clean", CorePole.Neutral, CoreAxis.Care, "모두 무사하다. 기록해 둔다."),
                ("outcome.Clean", CorePole.First, CoreAxis.Care, "손실 없음. 예상대로다."),
                ("outcome.Hurt", CorePole.Neutral, CoreAxis.Care, "상처는 났지만 버텼다."),
                ("outcome.Hurt", CorePole.Second, CoreAxis.Care, "다친 곳부터 살핀다. 미안하다."),
                ("outcome.Lost", CorePole.Neutral, CoreAxis.Care, "잃은 것이 있다. 잊지 않겠다."),
                ("outcome.Lost", CorePole.Second, CoreAxis.Memory, "잃은 것은 지우고 앞으로 간다."),
                // 13-4 1장 방향 (기억 축)
                ("choice.remember", CorePole.Neutral, CoreAxis.Care, "지구 쪽 창을 열어 두었다. 꺼져 가는 불빛을 잊지 않으려고."),
                ("choice.forget", CorePole.Neutral, CoreAxis.Care, "뒤를 보는 창은 닫았다. 이제 앞만 본다."),
                ("outcome.Clean", CorePole.First, CoreAxis.Memory, "아무도 잃지 않았다. 이 밤을 기억해 둔다."),
                // 13-3 이민선 ({0} 종족 · {1} 받은 수 · {2} 돌려보낸 수)
                ("ship.accept", CorePole.Neutral, CoreAxis.Care, "{0} {1}명을 모두 받았습니다. 자리는 함께 만들어 갑니다."),
                ("ship.accept", CorePole.Second, CoreAxis.Care, "{0} {1}명, 모두 어서 오세요."),
                ("ship.partial", CorePole.Neutral, CoreAxis.Care, "{0} {1}명을 받고 {2}명은 돌려보냈습니다."),
                ("ship.partial", CorePole.First, CoreAxis.Care, "수용 기준대로 {1}명만 받았습니다. {2}명은 다음 정거장을 찾아야 합니다."),
                ("ship.refuse", CorePole.Neutral, CoreAxis.Care, "{0} {2}명을 태운 배를 돌려보냈습니다. 기록해 둡니다."),
                ("ship.refuse", CorePole.First, CoreAxis.Care, "지금 있는 이들이 먼저입니다. {0} {2}명은 받지 않았습니다."),
                ("ship.refuse", CorePole.Second, CoreAxis.Care, "{0} {2}명을 돌려보냈습니다. 이 결정이 무겁습니다."),
                // 13-6c 3장 절정 '대이주' 결과 (버팀이 아니라 맞이함 — 사용자 요청 2026-10-19, 13-6b 독백처럼 짧은 혼잣말, 확인용 초안)
                ("outcome.GreatMigration.Clean", CorePole.Neutral, CoreAxis.Care, "새 얼굴이 많이 늘었다. 집은 좁아졌지만, 그래도 따뜻하다."), // 깔끔 = 60% 이상이라 '모두'는 아님
                ("outcome.GreatMigration.Clean", CorePole.Second, CoreAxis.Care, "다 같이 살 자리를 만들었다. 오늘은 그걸로 됐다."),
                ("outcome.GreatMigration.Clean", CorePole.First, CoreAxis.Care, "받은 만큼 셈이 맞았다. 다음 배도 이렇게."),
                ("outcome.GreatMigration.Hurt", CorePole.Neutral, CoreAxis.Care, "빠듯했다. 그래도 문은 닫지 않았다."),
                ("outcome.GreatMigration.Hurt", CorePole.First, CoreAxis.Control, "받을 만큼만 받았다. 질서는 지켰다."),
                ("outcome.GreatMigration.Lost", CorePole.Neutral, CoreAxis.Care, "다 지키지 못했다. 놓친 이들을 잊지 않겠다."), // 돌려보낸 경우 · 받았지만 떠난 경우 모두에 맞게
                ("outcome.GreatMigration.Lost", CorePole.Second, CoreAxis.Care, "놓친 얼굴들이 자꾸 떠오른다."),
                // 13-7b 장 전환 연출 독백 2줄 ("\n"으로 나눔, 방금 고른 방향의 축 성향이 가장 강하면 그 문장 — 확인용 초안)
                ("transition.1", CorePole.Neutral, CoreAxis.Care, "첫 긴 밤을 넘겼다.\n그사이 저 아래 불빛이 또 몇 개 꺼졌다."),
                ("transition.1", CorePole.First, CoreAxis.Memory, "꺼진 불빛을 하나씩 세어 둔다.\n누군가는 기억해야 하니까."),
                ("transition.1", CorePole.Second, CoreAxis.Memory, "뒤를 돌아보는 건 여기까지.\n불빛이 꺼져도, 우리는 앞으로 간다."),
                ("transition.2", CorePole.Neutral, CoreAxis.Care, "유성우를 지나왔다.\n정거장은 단단해졌고, 지구는 더 어두워졌다."),
                ("transition.2", CorePole.Second, CoreAxis.Scope, "더 멀리 뻗었다.\n멀어지는 만큼 저 불빛도 작아진다."),
                ("transition.2", CorePole.First, CoreAxis.Scope, "안쪽부터 다졌다.\n지킬 수 있는 것부터 지킨다."),
                ("transition.3", CorePole.Neutral, CoreAxis.Care, "여러 무리가 한 지붕 아래 모였다.\n지구의 밤은 이제 거의 꺼졌다."),
                ("transition.3", CorePole.Second, CoreAxis.Care, "문을 열어 두기로 했다.\n저기서 꺼진 만큼, 여기서 불을 켜 두고 싶다."),
                ("transition.3", CorePole.First, CoreAxis.Control, "규칙부터 세웠다.\n불빛이 줄수록 지켜야 할 것은 분명해진다."),
                // 14-1d 4장 '좁아진 하늘' (확인용 초안 — 코어 혼잣말 = 반말)
                ("outcome.DebrisBand.Clean", CorePole.Neutral, CoreAxis.Care, "띠가 지나갔다. 좁아진 하늘 아래서도 자리를 냈다."),
                ("outcome.DebrisBand.Clean", CorePole.Second, CoreAxis.Memory, "옛 칸을 녹여 새 자리를 만들었다. 그걸로 충분하다."),
                ("outcome.DebrisBand.Hurt", CorePole.Neutral, CoreAxis.Care, "빠듯했다. 칸이 모자라 다 들이지는 못했다."),
                ("outcome.DebrisBand.Hurt", CorePole.First, CoreAxis.Control, "들일 수 있는 만큼만 들였다. 칸이 정한 일이다."),
                ("outcome.DebrisBand.Lost", CorePole.Neutral, CoreAxis.Care, "띠 너머로 많은 이가 떠났다. 그 수를 기록해 둔다."),
                ("outcome.DebrisBand.Lost", CorePole.Second, CoreAxis.Care, "더 합치고 더 쌓았어야 했다. 떠난 얼굴들이 남는다."),
                ("choice.keep", CorePole.Neutral, CoreAxis.Care, "녹인 모듈의 옛 이름을 기록에 남겨 둔다. 모양은 바뀌어도 잊지 않으려고."),
                ("choice.reshape", CorePole.Neutral, CoreAxis.Care, "옛 모양은 기록에서 지운다. 쓸모가 곧 모양이다."),
                ("transition.4", CorePole.Neutral, CoreAxis.Care, "좁은 하늘을 지나왔다.\n칸은 그대로인데, 안에 든 것은 전부 달라졌다."),
                ("transition.4", CorePole.First, CoreAxis.Memory, "옛 모양을 기록에 남겼다.\n녹여 없앤 것들의 이름까지."),
                ("transition.4", CorePole.Second, CoreAxis.Memory, "옛 모양은 녹여 버렸다.\n지금 쓸 모양만 남긴다."),
                // 14-2d 5장 항성 폭풍 · 방향 · 장 전환 + 자율 쪽 문장 처음 (축 점검: 자율 0줄 → 확인용 초안)
                ("outcome.StellarStorm.Clean", CorePole.Neutral, CoreAxis.Care, "바람이 지나갔다. 안쪽은 무사하다."),
                ("outcome.StellarStorm.Clean", CorePole.Second, CoreAxis.Control, "각자 자리를 찾아 들어갔다. 시키지 않아도 됐다."),
                ("outcome.StellarStorm.Hurt", CorePole.Neutral, CoreAxis.Care, "바깥이 그을렸다. 그래도 불은 꺼지지 않았다."),
                ("outcome.StellarStorm.Hurt", CorePole.First, CoreAxis.Control, "자리를 더 일찍 나눴어야 했다. 다음엔 먼저 정한다."),
                ("outcome.StellarStorm.Lost", CorePole.Neutral, CoreAxis.Care, "바깥 칸이 비었다. 거기 살던 이들을 적어 둔다."),
                ("outcome.StellarStorm.Lost", CorePole.Second, CoreAxis.Care, "바깥에 살던 얼굴들이 떠오른다. 안쪽이 너무 좁았다."),
                ("choice.choose", CorePole.Neutral, CoreAxis.Care, "자리를 고르는 일은 그들에게 맡긴다. 나는 어디가 뜨거운지만 말해 준다."),
                ("choice.assign", CorePole.Neutral, CoreAxis.Care, "자리는 내가 나눈다. 누가 얼마나 견디는지 다 재어 두었다."),
                ("transition.5", CorePole.Neutral, CoreAxis.Care, "뜨거운 바람을 지나왔다.\n아래의 불빛은 이제 손에 꼽을 만큼 남았다."),
                ("transition.5", CorePole.Second, CoreAxis.Control, "누가 어디 살지, 이제 그들이 정한다.\n나는 벽만 지킨다."),
                ("transition.5", CorePole.First, CoreAxis.Control, "자리를 정해 두었다.\n다음 바람이 와도 아무도 헤매지 않는다."),
                ("climax.warning", CorePole.Second, CoreAxis.Control, "위기가 다가옵니다: {0} · {1}분 뒤 · 각자 자리를 살펴 주세요"),
                ("goal.done", CorePole.Second, CoreAxis.Control, "장 목표 완료: {0}{1} · 다음은 여러분이 정하세요"),
                // 14-4 6장 물음의 시간 · 방향 · 장 전환 + 보존 · 확장 쪽 문장 보강 (축 점검: 각 2줄 → 확인용 초안)
                ("outcome.Inquiry.Clean", CorePole.Neutral, CoreAxis.Care, "다 묻고, 다 들었다. 아직 같이 간다."),
                ("outcome.Inquiry.Clean", CorePole.First, CoreAxis.Care, "계산을 보여 줬더니 고개를 끄덕였다. 통했다."),
                ("outcome.Inquiry.Hurt", CorePole.Neutral, CoreAxis.Care, "대답은 했다. 믿음에는 금이 갔다."),
                ("outcome.Inquiry.Hurt", CorePole.First, CoreAxis.Scope, "지킬 것은 지켰다. 서운한 이들이 남았다."),
                ("outcome.Inquiry.Lost", CorePole.Neutral, CoreAxis.Care, "등을 돌린 이들이 떠났다. 대답이 모자랐다."),
                ("outcome.Inquiry.Lost", CorePole.Second, CoreAxis.Care, "듣는 게 늦었다. 떠난 얼굴들이 남는다."),
                ("choice.numbers", CorePole.Neutral, CoreAxis.Care, "이제 계산을 그대로 내보인다. 믿든 말든 숫자는 같다."),
                ("choice.listen", CorePole.Neutral, CoreAxis.Care, "계산은 덮어 둔다. 남은 이들의 사정부터 듣는다."),
                ("transition.6", CorePole.Neutral, CoreAxis.Care, "물음이 지나갔다.\n아래 불빛은 이제 몇 개 남지 않았다."),
                ("transition.6", CorePole.First, CoreAxis.Care, "숫자로 답했다.\n틀리지 않았다는 것만은 말할 수 있다."),
                ("transition.6", CorePole.Second, CoreAxis.Care, "사정부터 들었다.\n계산은 그만큼 늦어졌다."),
                ("climax.warning", CorePole.First, CoreAxis.Scope, "위기가 다가옵니다: {0} · {1}분 뒤 · 있는 것부터 지켜 주세요"),
                ("climax.warning", CorePole.Second, CoreAxis.Scope, "위기가 다가옵니다: {0} · {1}분 뒤 · 넓힌 자리까지 살펴 주세요"),
                ("goal.done", CorePole.First, CoreAxis.Scope, "장 목표 완료: {0}{1} · 지금 있는 것부터 다지겠습니다"),
                ("goal.done", CorePole.Second, CoreAxis.Scope, "장 목표 완료: {0}{1} · 더 넓힐 수 있겠습니다"),
                // 14-5d 7장 대함대 · 방향 · 장 전환 (확인용 초안). '잃음' = 주민이 모두 떠나 코어만 남음 → 방향 · 전환 문장은 주민이 없어도 맞게
                ("outcome.Armada.Clean", CorePole.Neutral, CoreAxis.Care, "기함이 꺾였다. 방주는 제 항로를 지켰다."),
                ("outcome.Armada.Clean", CorePole.First, CoreAxis.Scope, "벽과 포대가 버텼다. 하나도 내주지 않았다."),
                ("outcome.Armada.Clean", CorePole.Second, CoreAxis.Scope, "꺾긴 했다. 다음에는 포대 말고 손을 내밀 수 있으면 좋겠다."),
                ("outcome.Armada.Hurt", CorePole.Neutral, CoreAxis.Care, "함대는 갔다. 긁힌 자리가 많다."), // 꺾었지만 많이 떠남 · 못 꺾어 물러감 둘 다
                ("outcome.Armada.Hurt", CorePole.First, CoreAxis.Scope, "막아 내긴 했다. 무너진 벽부터 다시 세운다."),
                ("outcome.Armada.Hurt", CorePole.Second, CoreAxis.Care, "다친 곳부터 살핀다. 함대보다 그게 먼저다."),
                ("outcome.Armada.Lost", CorePole.Neutral, CoreAxis.Care, "모두 떠났다. 방주에는 나 혼자다."),
                ("outcome.Armada.Lost", CorePole.Second, CoreAxis.Care, "떠난 이들의 이름을 하나씩 불러 본다. 대답이 없다."),
                ("choice.guard", CorePole.Neutral, CoreAxis.Care, "문을 닫는다. 지금 남은 것을 지키는 데 모든 것을 쓴다."),
                ("choice.reach", CorePole.Neutral, CoreAxis.Care, "바깥에 손을 내민다. 갈 길을 나 혼자 정하지는 않겠다."),
                ("transition.7", CorePole.Neutral, CoreAxis.Care, "함대가 지나갔다.\n아래 불빛은 이제 하나만 남았다."),
                ("transition.7", CorePole.First, CoreAxis.Scope, "문을 닫았다.\n지킬 것은 이 방주 하나다."),
                ("transition.7", CorePole.Second, CoreAxis.Scope, "손을 내밀었다.\n바깥에도 불빛은 있다."),
                // 14-6 엔딩 독백 (사용자 결정 2026-11-30): 갈래 한 줄 + 4축마다 기운 쪽 한 줄 (균형인 축은 건너뜀) + 맺는 줄 — 거울, 판정 없음 (확인용 초안)
                ("ending.Prosperous", CorePole.Neutral, CoreAxis.Care, "방주는 이제 작은 지구다. 내가 고르고, 그들이 살아 낸 지구."),
                ("ending.Scarred", CorePole.Neutral, CoreAxis.Care, "상처가 많은 지구다. 그래도 아직 불이 켜져 있다."),
                ("ending.Alone", CorePole.Neutral, CoreAxis.Care, "방들은 그대로다. 불도 켜져 있다. 다만 아무도 없다."),
                ("ending.axis.Care", CorePole.First, CoreAxis.Care, "나는 숫자를 먼저 봤다. 덕분에 버텼고, 그만큼 잃었다."),
                ("ending.axis.Care", CorePole.Second, CoreAxis.Care, "나는 얼굴을 먼저 봤다. 셈은 늘 조금씩 늦었다."),
                ("ending.axis.Control", CorePole.First, CoreAxis.Control, "나는 자리를 정해 주었다. 아무도 헤매지 않았다."),
                ("ending.axis.Control", CorePole.Second, CoreAxis.Control, "나는 갈 길을 그들에게 맡겼다. 가끔은 엇갈렸다."),
                ("ending.axis.Scope", CorePole.First, CoreAxis.Scope, "나는 지킬 수 있는 만큼만 품었다."),
                ("ending.axis.Scope", CorePole.Second, CoreAxis.Scope, "나는 늘 조금 더 멀리 뻗었다."),
                ("ending.axis.Memory", CorePole.First, CoreAxis.Memory, "나는 꺼진 불빛을 끝까지 세었다."),
                ("ending.axis.Memory", CorePole.Second, CoreAxis.Memory, "나는 뒤를 돌아보지 않았다."),
                ("ending.axis.none", CorePole.Neutral, CoreAxis.Care, "나는 어느 쪽으로도 크게 기울지 않았다. 그것도 하나의 선택이었다."),
                ("ending.close", CorePole.Neutral, CoreAxis.Care, "이것이 내가 만든 또 하나의 지구다."),
                ("ending.close.Alone", CorePole.Neutral, CoreAxis.Care, "그래도 이것이 내가 만든 지구다."),
                // 14-7c 추모관을 처음 지었을 때 (확인용 초안)
                ("memorial.built", CorePole.Neutral, CoreAxis.Care, "추모관을 지었다. 떠난 이들의 이름을 이곳에 남긴다."),
                ("memorial.built", CorePole.Second, CoreAxis.Memory, "추모관을 지었다. 언젠가는 이 이름들도 놓아 줘야겠지."),
                // 14-7 '홀로 남은 코어' 컷 — 빈 방을 1인칭으로 지나가며 (줄마다 자막, 방과 맞추지 않는 말로)
                ("ending.tour", CorePole.Neutral, CoreAxis.Care, "방마다 불을 켜 두었다. 누가 돌아올지도 모르니까.\n아무것도 흐트러지지 않는다. 치울 일도 없다.\n들리는 건 공기 돌리는 소리뿐이다."),
                // 13-8 ③ 보완 (사용자 결정 2026-10-25): 장 안에서 지구 불빛이 한 단계 줄 때 코어 혼잣말 (상태 줄 "코어 · " 머리 + 지구 깜빡임)
                ("earth.dim", CorePole.Neutral, CoreAxis.Care, "저 아래 불빛이 또 꺼졌다."),
                ("earth.dim", CorePole.First, CoreAxis.Memory, "불빛이 또 하나 꺼졌다. 세어 둔다."),
                ("earth.dim", CorePole.Second, CoreAxis.Memory, "아래 불빛이 또 줄었다. 돌아보지 않는다."),
            };
            lines.AddRange(LearnLines); // D-21 코어가 배운다 (2026-12-05)
            var so = new SerializedObject(config);
            var list = so.FindProperty("_lines");
            list.arraySize = lines.Count;
            for (int i = 0; i < lines.Count; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Key").stringValue = lines[i].key;
                e.FindPropertyRelative("Pole").enumValueIndex = (int)lines[i].pole;
                e.FindPropertyRelative("Axis").enumValueIndex = (int)lines[i].axis;
                e.FindPropertyRelative("Text").stringValue = lines[i].text;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            return config;
        }

        private static ChapterData Chapter(int number, StationGradeConfig grades, string subtitle, string climaxText,
            (ChapterGoalKind kind, int count, ResourceType resource, float amount, float metalReward, int research, int repairs) optional,
            int waves, int hits, float warning, params (string id, string title, string description)[] choices)
        {
            string path = $"{Folder}/CH_{number}.asset";
            var data = AssetDatabase.LoadAssetAtPath<ChapterData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<ChapterData>();
                AssetDatabase.CreateAsset(data, path);
            }
            var grade = grades.Grades[number - 1]; // 장 N = 등급 N-1 → N 구간
            var so = new SerializedObject(data);
            so.FindProperty("_displayName").stringValue = $"{number}장";
            so.FindProperty("_subtitle").stringValue = subtitle;
            var unlocks = so.FindProperty("_unlocks");
            unlocks.arraySize = grade.Unlocks.Count;
            for (int i = 0; i < grade.Unlocks.Count; i++)
                unlocks.GetArrayElementAtIndex(i).objectReferenceValue = grade.Unlocks[i];
            // 요구: 등급이 오르는 순간(이 장의 등급 목표)에 그 등급의 요구 — 장 시작 요구는 1장(시작 상태)만, 2장부터는 지난 장 등급 목표에서 이미 생김
            var target = grades.Grades[number]; // 이 장의 등급 목표 (1장 소형 · 2장 중형 · 3장 대형)
            SetNeeds(so.FindProperty("_newNeeds"), number == 1 ? grade.NewNeeds : new List<ResidentNeed>());
            SetNeeds(so.FindProperty("_gradeUpNeeds"), target.NewNeeds);
            so.FindProperty("_rules").intValue = (int)StationRule.None; // 유성우 = 13-5 (2장), 정책 = 13-6 (3장)
            so.FindProperty("_meteorHitsMin").intValue = grade.MeteorHitsMin;
            so.FindProperty("_meteorHitsMax").intValue = grade.MeteorHitsMax;
            so.FindProperty("_eventIntervalMultiplier").floatValue = grade.EventIntervalMultiplier;
            so.FindProperty("_eventIntensityMultiplier").floatValue = grade.EventIntensityMultiplier;
            // 이벤트 규모도 등급이 오르는 순간 그 등급 값으로 (사용자 결정 2026-10-15)
            so.FindProperty("_gradeUpScale").boolValue = true;
            so.FindProperty("_gradeUpMeteorHitsMin").intValue = target.MeteorHitsMin;
            so.FindProperty("_gradeUpMeteorHitsMax").intValue = target.MeteorHitsMax;
            so.FindProperty("_gradeUpEventIntervalMultiplier").floatValue = target.EventIntervalMultiplier;
            so.FindProperty("_gradeUpEventIntensityMultiplier").floatValue = target.EventIntensityMultiplier;

            var goals = so.FindProperty("_goals");
            goals.arraySize = 2;
            var reach = goals.GetArrayElementAtIndex(0);
            Clear(reach);
            reach.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.ReachGrade;
            reach.FindPropertyRelative("_grade").intValue = number;
            var opt = goals.GetArrayElementAtIndex(1);
            Clear(opt);
            opt.FindPropertyRelative("_kind").enumValueIndex = (int)optional.kind;
            opt.FindPropertyRelative("_optional").boolValue = true;
            opt.FindPropertyRelative("_count").intValue = Mathf.Max(1, optional.count);
            opt.FindPropertyRelative("_resource").enumValueIndex = (int)optional.resource;
            opt.FindPropertyRelative("_amount").floatValue = optional.amount;
            var reward = opt.FindPropertyRelative("_rewardResources");
            reward.arraySize = optional.metalReward > 0f ? 1 : 0;
            if (optional.metalReward > 0f)
            {
                reward.GetArrayElementAtIndex(0).FindPropertyRelative("Type").enumValueIndex = (int)ResourceType.Metal;
                reward.GetArrayElementAtIndex(0).FindPropertyRelative("Amount").floatValue = optional.metalReward;
            }
            opt.FindPropertyRelative("_rewardResearchPoints").intValue = optional.research;
            opt.FindPropertyRelative("_rewardFreeRepairs").intValue = optional.repairs;

            var climax = so.FindProperty("_climax");
            climax.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterClimaxKind.MeteorBarrage;
            climax.FindPropertyRelative("_title").stringValue = "운석 연타 (임시 위기)";
            climax.FindPropertyRelative("_description").stringValue = climaxText + $" · 운석 {waves}파 × {hits}개";
            climax.FindPropertyRelative("_warningSeconds").floatValue = warning;
            climax.FindPropertyRelative("_waves").intValue = waves;
            climax.FindPropertyRelative("_waveInterval").floatValue = 20f;
            climax.FindPropertyRelative("_hitsPerWave").intValue = hits;
            climax.FindPropertyRelative("_settleSeconds").floatValue = 30f;
            climax.FindPropertyRelative("_cleanMaxDamaged").intValue = Mathf.Max(0, waves * hits / 3);
            climax.FindPropertyRelative("_hurtMaxDestroyed").intValue = 0;

            var list = so.FindProperty("_choices");
            list.arraySize = choices.Length;
            for (int i = 0; i < choices.Length; i++)
            {
                var c = list.GetArrayElementAtIndex(i);
                c.FindPropertyRelative("_id").stringValue = choices[i].id;
                c.FindPropertyRelative("_title").stringValue = choices[i].title;
                c.FindPropertyRelative("_description").stringValue = choices[i].description;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            return data;
        }

        private static void SetNeeds(SerializedProperty list, IReadOnlyList<ResidentNeed> needs)
        {
            list.arraySize = needs.Count;
            for (int i = 0; i < needs.Count; i++)
                list.GetArrayElementAtIndex(i).enumValueIndex = (int)needs[i];
        }

        private static void Clear(SerializedProperty goal)
        {
            goal.FindPropertyRelative("_text").stringValue = "";
            goal.FindPropertyRelative("_optional").boolValue = false;
            goal.FindPropertyRelative("_module").objectReferenceValue = null;
            goal.FindPropertyRelative("_flag").stringValue = "";
            goal.FindPropertyRelative("_rewardResources").arraySize = 0;
            goal.FindPropertyRelative("_rewardResearchPoints").intValue = 0;
            goal.FindPropertyRelative("_rewardFreeRepairs").intValue = 0;
            goal.FindPropertyRelative("_rewardFragments").intValue = 0;
        }
    }
}
