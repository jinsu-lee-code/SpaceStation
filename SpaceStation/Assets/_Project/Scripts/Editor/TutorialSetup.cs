using SpaceStation.Building;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using SpaceStation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpaceStation.Editor
{
    /// <summary>
    /// Phase 9 튜토리얼 설정 (메뉴 SpaceStation/Tutorial/Setup):
    /// TutorialData 에셋(13단계 — 11-18 내부 4단계 추가) 생성·갱신 → SimulationHost 연결 → HUD에 TutorialView 자리 (내용은 런타임 생성).
    /// 단계 문구는 에셋에서 고칠 수 있다 (다시 실행하면 이 기본값으로 덮어씀).
    /// </summary>
    public static class TutorialSetup
    {
        private const string GameScene = "Assets/_Project/Scenes/Main.unity";
        private const string DataPath = "Assets/_Project/Data/Tutorial/TutorialData.asset";
        private const string ModuleFolder = "Assets/_Project/Data/Modules/";

        /// <summary>11-18: 단계 내용만 다시 씀 (HUD 카드는 그대로 — Setup은 카드를 다시 만들어 나중에 입힌 테마가 풀림).</summary>
        [MenuItem("SpaceStation/Tutorial/Update Steps")]
        public static void UpdateSteps()
        {
            var data = CreateData();
            Debug.Log($"[TutorialSetup] 단계 {data.Steps.Count}개 갱신");
        }

        [MenuItem("SpaceStation/Tutorial/Setup")]
        public static void Setup()
        {
            var data = CreateData();
            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            data = AssetDatabase.LoadAssetAtPath<TutorialData>(DataPath); // 씬을 열면 새로 만든 에셋 참조가 풀릴 수 있어 다시 읽음
            var host = Object.FindFirstObjectByType<SimulationHost>();
            var hso = new SerializedObject(host);
            hso.FindProperty("_tutorial").objectReferenceValue = data;
            hso.ApplyModifiedPropertiesWithoutUndo();
            BuildView();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[TutorialSetup] 단계 {data.Steps.Count}개, HUD 연결 완료");
        }

        private static ModuleData Module(string name)
        {
            var m = AssetDatabase.LoadAssetAtPath<ModuleData>(ModuleFolder + name + ".asset");
            if (m == null)
                Debug.LogError($"[TutorialSetup] 모듈 없음: {name}");
            return m;
        }

        private static TutorialData CreateData()
        {
            var data = AssetDatabase.LoadAssetAtPath<TutorialData>(DataPath);
            if (data == null)
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(DataPath));
                data = ScriptableObject.CreateInstance<TutorialData>();
                AssetDatabase.CreateAsset(data, DataPath);
            }
            data.SetSteps(new[]
            {
                new TutorialStep("정거장 둘러보기",
                    "지휘관님, 환영합니다. 가운데 모듈이 정거장의 심장인 <b>코어</b>입니다.\n" +
                    "모든 모듈은 코어와 면으로 이어져 있어야 작동합니다. 먼저 카메라로 정거장을 둘러보세요.",
                    TutorialGoal.Camera),
                new TutorialStep("금속 확보: 채굴 도킹",
                    "금속은 모든 건설과 수리의 재료입니다. <b>산업</b> 탭에서 채굴 도킹을 골라 정거장 바깥 면에 붙이세요.\n" +
                    "도킹은 뒤쪽이 모듈에 닿아야 하고, 앞쪽 2칸은 채굴선 접근로라 비워 둬야 합니다 (바깥을 향하도록 자동 회전).",
                    TutorialGoal.Build, TutorialHighlight.None, false, Module("MD_MiningDock")),
                // 산소는 시작부터 줄어들어(4명 기준 약 4분) 생명 유지를 일찍 둔다
                new TutorialStep("생명 유지: 산소·물·식량",
                    "거주자는 산소·물·식량을 계속 소비합니다. 깜빡이는 자원 표시에서 줄어드는 양을 확인하세요.\n" +
                    "산소 생성기·물 재활용기·농장을 하나씩 지어 소비를 메우세요. <b>산소가 바닥나면 게임 오버</b>입니다.",
                    TutorialGoal.Build, TutorialHighlight.Resources, false,
                    Module("MD_Oxygen"), Module("MD_WaterRecycler"), Module("MD_Farm")),
                // 11-18: 하나면 낮에도 남는 전력이 없어 배터리가 0에서 안 찼음 → 2개 (같은 모듈을 두 번 = 2개)
                new TutorialStep("전력: 태양광 패널",
                    "채굴 도킹과 생명 유지 모듈은 전력을 씁니다. 전력이 모자라면 모든 모듈의 효율이 함께 떨어집니다.\n" +
                    "<b>전력</b> 탭에서 태양광 패널을 <b>2개</b> 지으세요. 태양광은 낮에만 발전하고, 쓰고 <b>남는 전력</b>이 있어야 배터리를 채울 수 있습니다.",
                    TutorialGoal.Build, TutorialHighlight.Resources, false, Module("MD_Solar"), Module("MD_Solar")),
                new TutorialStep("첫 밤 대비: 배터리",
                    "곧 정거장이 지구 그림자에 들어가 <b>밤</b>이 됩니다. 밤에는 태양광이 멈춥니다.\n" +
                    "배터리는 낮에 남는 전력을 모아 두었다가 밤에 내보냅니다. 밤이 오기 전에 배터리를 지으세요.\n" +
                    "<color=#9AA4B2>배터리 하나로는 밤 내내 버티기 어려워, 밤이 깊어지면 효율이 조금 떨어질 수 있습니다.</color>",
                    TutorialGoal.Build, TutorialHighlight.None, true, Module("MD_Battery")),
                // 11-18: 인구 10명이면 물 재활용기 하나로 모자라 완료 직후 물 고갈 → 산소 생성기 · 농장 정지 (생명 유지도 함께 늘리기)
                new TutorialStep("인구 늘리기: 거주 모듈",
                    "정거장 등급은 <b>거주자 수와 모듈 수</b>로 오릅니다. 거주 모듈을 지어 수용 인원을 늘리면, 만족도가 충분할 때 거주자가 천천히 늘어납니다.\n" +
                    "사람이 늘면 소비도 늘어납니다. <b>물 재활용기</b>도 하나 더 지으세요 (물이 모자라면 산소 생성기 · 농장도 멈춥니다).",
                    TutorialGoal.Build, TutorialHighlight.Resources, false, Module("MD_Habitat"), Module("MD_WaterRecycler"), Module("MD_WaterRecycler")), // 총 2개 (생명 유지 단계의 1개 + 1)
                new TutorialStep("시간 빨리 감기",
                    "깜빡이는 시간 조절 버튼으로 배속을 올리거나 일시정지할 수 있습니다.\n" +
                    "배속을 올려 밤을 한 번 넘겨 보세요. 밤에는 배터리가 모아 둔 전력을 내보내고, 다 쓰면 효율이 떨어집니다 (자원 표시의 배터리 줄).",
                    TutorialGoal.SurviveNight, TutorialHighlight.TimeControl),
                // 11-18: 튜토리얼 동안은 노후화가 멈춰 있고, 이 단계에서 모듈 하나를 일부러 낡게 해 정비를 가르침
                new TutorialStep("노후화: 정비",
                    "모듈은 시간이 지나며 낡습니다 (<b>내구도</b>). 내구도가 절반 아래로 내려가면 효율이 떨어집니다.\n" +
                    "낡은 모듈을 클릭하고 <b>정비</b>를 누르세요. 정비할 때마다 최대 내구도가 조금 줄어, 많이 낡으면 <b>재건축</b>합니다.",
                    TutorialGoal.Maintain, TutorialHighlight.Maintain),
                new TutorialStep("운석 대응: 수리",
                    "운석이 다가옵니다! 맞은 모듈은 <b>파손</b>되어 멈추고, 오래 두면 옆으로 번지거나 파괴됩니다.\n" +
                    "파손된 모듈(빨간 표시)을 클릭하고 <b>수리</b>를 누르세요. 수리에는 금속이 듭니다.",
                    TutorialGoal.Repair, TutorialHighlight.Repair),
                // 11-18: 튜토리얼 · 완료 문구에 1인칭 내부 안내가 없어 처음 플레이어가 모르고 지나칠 수 있었음 → 내부 4단계
                new TutorialStep("내부 둘러보기",
                    "정거장 안에는 주민들이 살고 있습니다. 모듈을 클릭하고 <b>[들어가기]</b>를 누르면 1인칭으로 내부를 걸어 다닐 수 있습니다.\n" +
                    "안에서는 이동 키와 마우스로 움직이고, <b>Esc</b>로 밖에 나옵니다.",
                    TutorialGoal.EnterInterior, TutorialHighlight.Enter),
                new TutorialStep("휴대 패드",
                    // 2026-12-07 4b ① (검증 판 4 · 6): "바로 이동"만 적혀 지도를 눌러도 안 가는 줄 알았음 — 이동은 확대한 지도에서 방을 고른 뒤 버튼
                    "패드에는 정거장 지도가 있습니다. 주민 부탁이나 사고가 생긴 방이 지도에 표시됩니다. <b>Tab</b>으로 지도를 확대하면 방을 골라 <b>[이 방으로 이동]</b>하거나 모듈을 관리할 수 있습니다.\n" +
                    "패드를 들어 보세요.",
                    TutorialGoal.InteriorPad),
                new TutorialStep("주민 부탁",
                    "주민이 부탁을 했습니다. 누가 어느 방에서 부탁했는지 화면 위쪽 방 이름 아래에 표시됩니다.\n" + // M-17: 방 이름 줄은 상단 가운데
                    "찾아가서 말풍선의 부탁을 들어주면 <b>만족도</b>가 오릅니다.",
                    TutorialGoal.InteriorRequest),
                new TutorialStep("사고 대응",
                    "방에 사고가 났습니다! 평소에는 <b>제한 시간</b> 안에 처리하지 못하거나 밖으로 나가면 자원 손실이 생깁니다.\n" +
                    "<color=#9AA4B2>이번은 연습이라 시간 제한이 없습니다.</color> 말풍선 안내대로 처리하세요.",
                    TutorialGoal.InteriorIncident),
            });
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            return data;
        }

        /// <summary>HUD에 튜토리얼 카드 자리. 조기 경보 위, 연구 창·일시정지·결과 화면 아래.</summary>
        private static void BuildView()
        {
            var hud = GameObject.Find("HUD");
            if (hud == null)
            {
                Debug.LogError("[TutorialSetup] HUD 없음");
                return;
            }
            var old = hud.transform.Find("Tutorial");
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("Tutorial", typeof(RectTransform));
            go.transform.SetParent(hud.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var research = hud.transform.Find("ResearchPanel");
            if (research != null)
                go.transform.SetSiblingIndex(research.GetSiblingIndex());

            var view = go.AddComponent<TutorialView>();
            var so = new SerializedObject(view);
            so.FindProperty("_station").objectReferenceValue = Object.FindFirstObjectByType<StationController>();
            so.FindProperty("_build").objectReferenceValue = Object.FindFirstObjectByType<BuildController>();
            so.FindProperty("_buildMenu").objectReferenceValue = Object.FindFirstObjectByType<BuildMenu>();
            so.FindProperty("_selectionPanel").objectReferenceValue = Object.FindFirstObjectByType<SelectionActionsPanel>();
            so.FindProperty("_clock").objectReferenceValue = Object.FindFirstObjectByType<SimulationClock>();
            so.FindProperty("_camera").objectReferenceValue = Object.FindFirstObjectByType<OrbitCameraController>();
            var resources = Object.FindFirstObjectByType<ResourcePanel>();
            so.FindProperty("_resourcePanel").objectReferenceValue = resources != null ? resources.transform as RectTransform : null;
            var time = Object.FindFirstObjectByType<TimeControlPanel>();
            so.FindProperty("_timePanel").objectReferenceValue = time != null ? time.transform as RectTransform : null;
            so.FindProperty("_font").objectReferenceValue = hud.GetComponentInChildren<TMPro.TMP_Text>(true).font;
            so.FindProperty("_fillSprite").objectReferenceValue = HudArtBuilder.Fill;
            so.FindProperty("_frameSprite").objectReferenceValue = HudArtBuilder.Frame;
            so.FindProperty("_buttonSprite").objectReferenceValue = HudArtBuilder.Button;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
