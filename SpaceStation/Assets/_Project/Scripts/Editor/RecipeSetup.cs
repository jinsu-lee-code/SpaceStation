using System.Collections.Generic;
using System.IO;
using SpaceStation.Building;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 12-3 합성 시험 레시피 5종 (사용자 결정 2026-10-12, 관문 C-4) — 그레이박스 진화 모듈 · 레시피 에셋을 만들고 게임 씬에 연결한다.
    /// 수치는 BALANCE.md 32번. 진화 모듈 건설비 = 재료 건설비 합 + 합성 비용, 등급 모듈 수 = 재료 수 (자동 계산).
    /// 모델은 칸마다 상자를 이웃 칸 쪽으로 이어 붙인 한 덩어리 (나중에 고유 모델 · 내부 템플릿으로 교체, C-3).
    /// 다시 실행해도 같은 에셋을 갱신한다.
    /// </summary>
    public static class RecipeSetup
    {
        private const string DataRoot = "Assets/_Project/Data";
        private const string ModuleDir = DataRoot + "/Modules/Evolved";
        private const string RecipeDir = DataRoot + "/Recipes";
        private const string PrefabDir = "Assets/_Project/Prefabs/Modules/Evolved";
        private const string MaterialDir = "Assets/_Project/Art/Materials/Evolved";
        private const string GameScene = "Assets/_Project/Scenes/Main.unity";
        private const int CityGrade = 4; // 도시급 (13-0 7단계) = 1단계 진화

        private sealed class Def
        {
            public string Id;
            public string Name;
            public string RecipeName;
            public ModuleCategory Category;
            public string Color;
            public Vector3Int[] Cells;
            /// <summary>비워 둘 칸 (모델이 지나가는 칸 밖 자리 — 접근로처럼 못 지음).</summary>
            public Vector3Int[] KeepClear;
            /// <summary>합성 틀: 재료가 채울 칸 (없으면 결과 칸). 재료 모양으로 결과 칸을 채울 수 없는 레시피만 (사용자 결정 2026-11-06).</summary>
            public Vector3Int[] Template;
            public (string module, int count)[] Ingredients;
            public float SynthesisMetal;
            public float Duration;
            public string Rationale;
            public System.Action<SerializedObject> Stats;
            /// <summary>해금 등급 (0이면 도시급).</summary>
            public int UnlockGrade;
            /// <summary>12-4 담당 연구 카테고리 (이 카테고리 Lv.(4 + 단계)에서 그림자 공개).</summary>
            public ResearchCategory Research = ResearchCategory.Construction;
            /// <summary>연구 없이 해금 (연구소 계통 1단계만, E2-3-2).</summary>
            public bool AutoUnlock;
            /// <summary>진화 단계 (1 = 도시급 … 4 = 지구급).</summary>
            public int Stage = 1;
            /// <summary>남은 요구 식단: 식량 모듈의 식품 종류.</summary>
            public FoodKind Food;
        }

        private static Vector3Int V(int x, int y, int z) => new Vector3Int(x, y, z);

        /// <summary>w × d 바닥 × h층 상자 칸.</summary>
        private static Vector3Int[] Box(int w, int d, int h = 1)
        {
            var list = new List<Vector3Int>();
            for (int y = 0; y < h; y++)
                for (int z = 0; z < d; z++)
                    for (int x = 0; x < w; x++)
                        list.Add(V(x, y, z));
            return list.ToArray();
        }

        /// <summary>n × n 바닥 둘레 고리 칸.</summary>
        private static Vector3Int[] Ring(int n)
        {
            var list = new List<Vector3Int>();
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                    if (x == 0 || z == 0 || x == n - 1 || z == n - 1)
                        list.Add(V(x, 0, z));
            return list.ToArray();
        }

        private static Vector3Int[] Join(params Vector3Int[][] parts)
        {
            var set = new List<Vector3Int>();
            foreach (var p in parts)
                foreach (var c in p)
                    if (!set.Contains(c))
                        set.Add(c);
            return set.ToArray();
        }

        private static readonly Vector3Int[] L3 = { V(0, 0, 0), V(1, 0, 0), V(0, 0, 1) };

        /// <summary>칸 묶음을 옮김 (합성 틀 = 재료 모양을 놓을 자리).</summary>
        private static Vector3Int[] Shift(Vector3Int[] cells, Vector3Int by)
        {
            var list = new Vector3Int[cells.Length];
            for (int i = 0; i < cells.Length; i++)
                list[i] = cells[i] + by;
            return list;
        }

        // 중력 거주구 = 회전 링 3×3 + 거주 2칸 축 / 대형 토러스 = 5×5 고리 + 가운데 허브 십자 + 허브 한 칸 올림 (합성 틀에서도 씀)
        private static readonly Vector3Int[] GravityCells = Join(Box(3, 3), new[] { V(1, 0, 3), V(1, 0, 4) });
        private static readonly Vector3Int[] TorusCells = Join(Ring(5), new[] { V(2, 0, 1), V(1, 0, 2), V(2, 0, 2), V(3, 0, 2), V(2, 0, 3), V(2, 1, 2) });

        // 상징 모듈 합성 틀이 쓰는 재료 모양 (정적 필드는 선언 순서대로 초기화 — Defs보다 앞에)
        private static readonly Vector3Int[] StellarGridCells = Join(Box(7, 2), new[] { V(1, 1, 0), V(2, 1, 0), V(1, 1, 1), V(2, 1, 1), V(5, 1, 0), V(5, 1, 1) });
        private static readonly Vector3Int[] AICoreCells = Join(Box(2, 2), new[] { V(2, 0, 0), V(3, 0, 0), V(2, 0, 1) });

        private static readonly Def[] Defs =
        {
            new Def
            {
                Id = "ResearchComplex", Name = "연구 단지", RecipeName = "연구 단지", Category = ModuleCategory.Industry, Color = "#9E80FF",
                Cells = new[] { V(0, 0, 0), V(1, 0, 0) },
                Ingredients = new[] { ("MD_ResearchLab", 2) }, SynthesisMetal = 60f, Duration = 45f, AutoUnlock = true,
                Rationale = "관측 장비와 계산 설비를 한 건물에 모아 연구를 더 많이 동시에 돌린다 (연구소 계통 1단계, 도시급에서 자동 해금)",
                Stats = so =>
                {
                    // 12-4 (사용자 결정 2026-10-14): 연구소 계통 = 단계마다 레시피 연구 슬롯 1 → 연구 단지 = 레시피 1 + 일반 2
                    so.FindProperty("_researchSlots").intValue = 2;
                    so.FindProperty("_recipeSlots").intValue = 1;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 3f));
                },
            },
            new Def
            {
                Id = "HabitatTower", Name = "거주 타워", RecipeName = "거주 타워", Category = ModuleCategory.Life, Color = "#7FD8FF",
                Cells = new[] { V(0, 0, 0), V(1, 0, 0), V(0, 0, 1), V(1, 0, 1), V(0, 1, 0), V(1, 1, 0), V(0, 1, 1), V(1, 1, 1) },
                Ingredients = new[] { ("MD_Habitat", 4) }, SynthesisMetal = 120f, Duration = 60f, Research = ResearchCategory.Habitation,
                Rationale = "같은 기능을 쌓아 올려 수용 인원을 늘리고, 공용 설비를 나눠 써서 전력은 덜 든다",
                Stats = so =>
                {
                    so.FindProperty("_housingCapacity").intValue = 30;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 6f));
                },
            },
            new Def
            {
                Id = "EcoModule", Name = "생태 모듈", RecipeName = "생태 모듈", Category = ModuleCategory.Power, // 생산 탭 (재료 = 농장 · 산소 · 물) Color = "#7CFF9A",
                Cells = new[] { V(0, 0, 0), V(1, 0, 0), V(2, 0, 0), V(0, 0, 1) },
                Ingredients = new[] { ("MD_Farm", 1), ("MD_Oxygen", 1), ("MD_WaterRecycler", 1) }, SynthesisMetal = 90f, Duration = 60f, Research = ResearchCategory.Production,
                Food = FoodKind.Vegetable,
                Rationale = "식물 · 산소 · 물 순환이 한 곳에서 닫혀, 따로 둘 때보다 덜 쓰고 더 만든다",
                Stats = so =>
                {
                    Amounts(so.FindProperty("_production"), (ResourceType.Food, 2.5f), (ResourceType.Oxygen, 3.5f), (ResourceType.Water, 2.5f));
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 10f), (ResourceType.Water, 1.5f));
                },
            },
            new Def
            {
                Id = "PowerBank", Name = "축전 뱅크", RecipeName = "축전 뱅크", Category = ModuleCategory.Power, Color = "#FFD24A",
                Cells = new[] { V(0, 0, 0), V(1, 0, 0), V(2, 0, 0) },
                Ingredients = new[] { ("MD_Battery", 3) }, SynthesisMetal = 55f, Duration = 40f, Research = ResearchCategory.Energy,
                Rationale = "셀을 한 묶음으로 관리해 저장량과 충 · 방전 속도가 함께 오른다",
                Stats = so =>
                {
                    so.FindProperty("_batteryCapacity").floatValue = 2200f;
                    so.FindProperty("_batteryRate").floatValue = 40f;
                },
            },
            new Def
            {
                Id = "WelfareCenter", Name = "복지 센터", RecipeName = "복지 센터", Category = ModuleCategory.Life, Color = "#FF9ED8",
                Cells = new[] { V(0, 0, 0), V(1, 0, 0), V(0, 0, 1) },
                Ingredients = new[] { ("MD_Medical", 1), ("MD_Recreation", 1) }, SynthesisMetal = 110f, Duration = 50f, Research = ResearchCategory.Habitation,
                Rationale = "의료와 여가를 한 곳에서 넓은 반경으로, 주민이 몸과 마음을 함께 돌본다",
                Stats = so =>
                {
                    SetEnum(so.FindProperty("_serviceNeed"), nameof(ResidentNeed.Medical));
                    var extra = so.FindProperty("_extraServiceNeeds");
                    extra.arraySize = 1;
                    SetEnum(extra.GetArrayElementAtIndex(0), nameof(ResidentNeed.Recreation));
                    so.FindProperty("_serviceRadius").intValue = 4;
                    so.FindProperty("_serviceCapacity").intValue = 16;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 6f), (ResourceType.Water, 0.2f));
                },
            },
            // 13-4 (사용자 결정 2026-10-15, BALANCE 44번): 계통표에서 지금 있는 1단계로 이어지는 것만 — 1단계 문화 센터 + 2단계 5종 (그레이박스)
            new Def
            {
                Id = "CultureCenter", Name = "문화 센터", RecipeName = "문화 센터", Category = ModuleCategory.Life, Color = "#FFC86B",
                Cells = new[] { V(0, 0, 0), V(1, 0, 0), V(0, 0, 1), V(1, 0, 1) }, // 학교 2칸 + 휴게실 2칸
                Ingredients = new[] { ("MD_School", 1), ("MD_Recreation", 1) }, SynthesisMetal = 120f, Duration = 50f, Research = ResearchCategory.Habitation,
                Rationale = "배우는 곳과 쉬는 곳을 붙여, 수업 뒤 바로 여가로 이어지는 하루를 만든다 (교육 · 여가를 넓게)",
                Stats = so =>
                {
                    SetEnum(so.FindProperty("_serviceNeed"), nameof(ResidentNeed.Education));
                    var extra = so.FindProperty("_extraServiceNeeds");
                    extra.arraySize = 1;
                    SetEnum(extra.GetArrayElementAtIndex(0), nameof(ResidentNeed.Recreation));
                    so.FindProperty("_serviceRadius").intValue = 5;
                    so.FindProperty("_serviceCapacity").intValue = 36;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 5f));
                },
            },
            new Def
            {
                Id = "GridHub", Name = "그리드 허브", RecipeName = "그리드 허브", Category = ModuleCategory.Power, Color = "#FFE07A", Stage = 2, UnlockGrade = 5,
                // 바닥 3×2 + 가운데 위 1×2 (테슬라 탑 자리 — 배터리 둘을 위에 쌓음, 사용자 결정 2026-10-26: 1층 위로 솟는 부분은 재료를 늘려 위 칸으로)
                Cells = new[] { V(0, 0, 0), V(1, 0, 0), V(2, 0, 0), V(0, 0, 1), V(1, 0, 1), V(2, 0, 1), V(1, 1, 0), V(1, 1, 1) },
                Ingredients = new[] { ("Evolved/MD_Evo_PowerBank", 2), ("MD_Battery", 2) }, SynthesisMetal = 180f, Duration = 70f, Research = ResearchCategory.Energy,
                Rationale = "저장 묶음 둘을 한 배전망으로 잇고 가운데 위에 배터리 둘을 쌓아 테슬라 탑으로 · 저장량과 충 · 방전 속도가 크게",
                Stats = so =>
                {
                    so.FindProperty("_batteryCapacity").floatValue = 7000f;
                    so.FindProperty("_batteryRate").floatValue = 130f;
                },
            },
            new Def
            {
                Id = "Arcology", Name = "아콜로지", RecipeName = "아콜로지", Category = ModuleCategory.Life, Color = "#8FD0FF", Stage = 2, UnlockGrade = 5,
                Cells = new[]
                {
                    V(0, 0, 0), V(1, 0, 0), V(0, 0, 1), V(1, 0, 1), V(0, 1, 0), V(1, 1, 0), V(0, 1, 1), V(1, 1, 1),
                    V(0, 2, 0), V(1, 2, 0), V(0, 2, 1), V(1, 2, 1), V(0, 3, 0), V(1, 3, 0), V(0, 3, 1), V(1, 3, 1),
                },
                Ingredients = new[] { ("Evolved/MD_Evo_HabitatTower", 2) }, SynthesisMetal = 330f, Duration = 80f, Research = ResearchCategory.Habitation,
                Rationale = "타워 둘을 하나로 올려 사는 곳 안에 생활 기반까지 넣는다 · 수용이 크게, 공용 설비로 전력은 덜",
                Stats = so =>
                {
                    so.FindProperty("_housingCapacity").intValue = 80;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 10f));
                },
            },
            new Def
            {
                Id = "Biodome", Name = "바이오돔", RecipeName = "바이오돔", Category = ModuleCategory.Power, Color = "#5FE08A", Stage = 2, UnlockGrade = 5, // 생산 탭
                Cells = new[] { V(0, 0, 0), V(1, 0, 0), V(2, 0, 0), V(3, 0, 0), V(0, 0, 1), V(1, 0, 1), V(2, 0, 1), V(3, 0, 1) },
                Ingredients = new[] { ("Evolved/MD_Evo_EcoModule", 2) }, SynthesisMetal = 240f, Duration = 80f, Research = ResearchCategory.Production,
                Food = FoodKind.Vegetable,
                Rationale = "작은 순환 둘을 큰 생태계 하나로 · 순환이 커질수록 덜 쓰고 더 만든다",
                Stats = so =>
                {
                    Amounts(so.FindProperty("_production"), (ResourceType.Food, 6f), (ResourceType.Oxygen, 8f), (ResourceType.Water, 6f));
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 18f), (ResourceType.Water, 2.5f));
                },
            },
            new Def
            {
                Id = "CivicHall", Name = "시민 회관", RecipeName = "시민 회관", Category = ModuleCategory.Life, Color = "#FFB4E0", Stage = 2, UnlockGrade = 5,
                Cells = new[] { V(0, 0, 0), V(1, 0, 0), V(2, 0, 0), V(3, 0, 0), V(0, 0, 1), V(1, 0, 1), V(2, 0, 1) }, // 문화 센터 2×2 + 복지 센터 L 3칸
                Ingredients = new[] { ("Evolved/MD_Evo_WelfareCenter", 1), ("Evolved/MD_Evo_CultureCenter", 1) }, SynthesisMetal = 320f, Duration = 70f, Research = ResearchCategory.Habitation,
                Rationale = "복지와 문화를 한 회관으로 합쳐 의료 · 여가 · 교육을 한곳에서 넓게 맡는다 (합류)",
                Stats = so =>
                {
                    SetEnum(so.FindProperty("_serviceNeed"), nameof(ResidentNeed.Medical));
                    var extra = so.FindProperty("_extraServiceNeeds");
                    extra.arraySize = 2;
                    SetEnum(extra.GetArrayElementAtIndex(0), nameof(ResidentNeed.Recreation));
                    SetEnum(extra.GetArrayElementAtIndex(1), nameof(ResidentNeed.Education));
                    so.FindProperty("_serviceRadius").intValue = 5;
                    so.FindProperty("_serviceCapacity").intValue = 30;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 9f), (ResourceType.Water, 0.3f));
                },
            },
            new Def
            {
                Id = "ResearchInstitute", Name = "연구원", RecipeName = "연구원", Category = ModuleCategory.Industry, Color = "#B79CFF", Stage = 2, UnlockGrade = 5,
                Cells = new[] { V(0, 0, 0), V(1, 0, 0), V(0, 0, 1), V(1, 0, 1) },
                Ingredients = new[] { ("Evolved/MD_Evo_ResearchComplex", 1), ("MD_DataCenter", 1) }, SynthesisMetal = 180f, Duration = 70f,
                Rationale = "연구 단지에 계산 설비를 붙여 데이터와 연구를 한 흐름으로 · 슬롯이 늘고 연구가 빨라진다",
                Stats = so =>
                {
                    // 연구소 계통 2단계 = 레시피 연구 슬롯 2 (단계마다 1, 12-4)
                    so.FindProperty("_researchSlots").intValue = 3;
                    so.FindProperty("_recipeSlots").intValue = 2;
                    so.FindProperty("_researchSpeedBonus").floatValue = 0.15f;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 10f));
                },
            },
            // 남은 요구 치안 (사용자 결정 2026-10-22): 치안 계통 = 치안 + 행정을 함께 맡고 포탑 기능 유지 (재료 행정 관제소를 합성해도 행정이 비지 않게). 대륙급
            new Def
            {
                Id = "SecurityBureau", Name = "보안청", RecipeName = "보안청", Category = ModuleCategory.Life, Color = "#7FA8FF", UnlockGrade = 6,
                Cells = new[] { V(0, 0, 0), V(1, 0, 0), V(0, 0, 1) }, // 행정 관제소 2칸 + 포탑 1칸
                Ingredients = new[] { ("MD_Administration", 1), ("MD_Turret", 1) }, SynthesisMetal = 160f, Duration = 60f, Research = ResearchCategory.Habitation,
                Rationale = "행정과 무력을 한 청사에 묶어 치안을 맡는다 · 행정 창구도 그대로, 주변으로 오는 운석도 막는다",
                Stats = so =>
                {
                    SetEnum(so.FindProperty("_serviceNeed"), nameof(ResidentNeed.Security));
                    var extra = so.FindProperty("_extraServiceNeeds");
                    extra.arraySize = 1;
                    SetEnum(extra.GetArrayElementAtIndex(0), nameof(ResidentNeed.Administration));
                    so.FindProperty("_serviceRadius").intValue = 5;
                    so.FindProperty("_serviceCapacity").intValue = 45;
                    so.FindProperty("_turretRadius").intValue = 2;
                    so.FindProperty("_turretInterceptChance").floatValue = 0.25f;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 10f));
                },
            },
            new Def
            {
                Id = "SecurityHQ", Name = "치안 본부", RecipeName = "치안 본부", Category = ModuleCategory.Life, Color = "#A0B8FF", Stage = 2, UnlockGrade = 6,
                Cells = new[] { V(0, 0, 0), V(1, 0, 0), V(0, 0, 1), V(1, 0, 1) },
                Ingredients = new[] { ("Evolved/MD_Evo_SecurityBureau", 1), ("MD_SensorArray", 1) }, SynthesisMetal = 290f, Duration = 70f, Research = ResearchCategory.Habitation,
                Rationale = "보안청에 감시망(센서)을 이어 치안 반경을 넓히고 위험을 미리 알린다 · 행정 · 방어도 더 넓게",
                Stats = so =>
                {
                    SetEnum(so.FindProperty("_serviceNeed"), nameof(ResidentNeed.Security));
                    var extra = so.FindProperty("_extraServiceNeeds");
                    extra.arraySize = 1;
                    SetEnum(extra.GetArrayElementAtIndex(0), nameof(ResidentNeed.Administration));
                    so.FindProperty("_serviceRadius").intValue = 7;
                    so.FindProperty("_serviceCapacity").intValue = 80;
                    so.FindProperty("_turretRadius").intValue = 3;
                    so.FindProperty("_turretInterceptChance").floatValue = 0.3f;
                    so.FindProperty("_warningBonus").floatValue = 20f;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 14f));
                },
            },
            // 12-3c 지구급 (사용자 결정 2026-10-14: 통신 중계소 상위 모듈 추가, 계통표 47 → 48). 재료 MD_CommRelay는 Grade Rules/Setup Contact가 만듦
            new Def
            {
                Id = "DeepSpaceComm", Name = "심우주 통신기지", RecipeName = "심우주 통신기지", Category = ModuleCategory.Defense, Color = "#8FE3FF",
                Cells = new[] { V(0, 0, 0), V(1, 0, 0), V(2, 0, 0) },
                Ingredients = new[] { ("MD_CommRelay", 3) }, SynthesisMetal = 150f, Duration = 60f, UnlockGrade = 7, Research = ResearchCategory.Defense, Stage = 4,
                Rationale = "안테나를 한 배열로 묶어 깊은 우주의 약한 신호까지 잡는다 · 중계소 셋보다 높은 계급까지 해독",
                Stats = so =>
                {
                    so.FindProperty("_relayPower").intValue = 4;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 5f));
                },
            },

            // ======== 계통표 나머지 34종 (사용자 승인 2026-10-22, 카테고리마다 — 그레이박스 · 가안) ========
            // 규칙: 칸 수 ≈ 재료 칸 합 · 합성 금속 ≥ 재료 건설비 × 0.5 · 효과 = 재료 합보다 15 ~ 25% 나음 · 1단계 도시급 / 2단계 국가급 / 3단계 대륙급

            // ---- 에너지 ----
            new Def
            {
                Id = "SolarArray", Name = "태양광 어레이", RecipeName = "태양광 어레이", Category = ModuleCategory.Power, Color = "#FFD86B",
                Cells = Box(2, 2), Ingredients = new[] { ("MD_Solar", 4) }, SynthesisMetal = 45f, Duration = 40f, Research = ResearchCategory.Energy,
                Rationale = "패널 넷을 한 추적 가대에 올려 해를 따라 돌린다 · 같은 빛에서 더 많이",
                Stats = so =>
                {
                    so.FindProperty("_solarPowered").boolValue = true;
                    Amounts(so.FindProperty("_production"), (ResourceType.Power, 48f));
                },
            },
            new Def
            {
                Id = "FusionStation", Name = "융합 발전소", RecipeName = "융합 발전소", Category = ModuleCategory.Power, Color = "#FF9F5A",
                Cells = Box(3, 1), Ingredients = new[] { ("MD_FusionReactor", 1), ("MD_WaterRecycler", 1) }, SynthesisMetal = 150f, Duration = 70f, Research = ResearchCategory.Energy,
                Rationale = "냉각수를 안에서 돌려 융합로가 물을 쓰지 않고 오히려 남긴다 · 출력도 오른다",
                Stats = so =>
                {
                    Amounts(so.FindProperty("_production"), (ResourceType.Power, 46f), (ResourceType.Water, 1f));
                    so.FindProperty("_heatOutput").floatValue = 2f;
                    so.FindProperty("_spreadTimeMultiplier").floatValue = 0.6f;
                },
            },
            new Def
            {
                Id = "HydrogenPlant", Name = "수소 플랜트", RecipeName = "수소 플랜트", Category = ModuleCategory.Power, Color = "#7FE3FF",
                Cells = L3, Ingredients = new[] { ("MD_FuelCell", 1), ("MD_WaterRecycler", 1), ("MD_Oxygen", 1) }, SynthesisMetal = 70f, Duration = 50f, Research = ResearchCategory.Energy,
                Rationale = "물을 전기분해해 수소와 산소를 만들고 수소로 다시 발전한다 · 늘 켜진 작은 발전 + 산소",
                Stats = so =>
                {
                    // 보조 발전(모자랄 때만)은 모든 생산을 가동 비율로 줄여 산소까지 멈추므로 늘 켜짐 (사용자 승인)
                    Amounts(so.FindProperty("_production"), (ResourceType.Power, 10f), (ResourceType.Oxygen, 3.5f));
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Water, 1f));
                    so.FindProperty("_heatOutput").floatValue = 1f;
                },
            },
            new Def
            {
                Id = "OrbitalMirror", Name = "궤도 미러", RecipeName = "궤도 미러", Category = ModuleCategory.Power, Color = "#FFE89A", Stage = 2, UnlockGrade = 5,
                // 바닥 4×2 + 가운데 위 2×2 (집광탑 자리 — 세 번째 어레이를 두 어레이 사이 위에 올림, 사용자 결정 2026-10-26)
                Cells = Join(Box(4, 2), new[] { V(1, 1, 0), V(2, 1, 0), V(1, 1, 1), V(2, 1, 1) }),
                Ingredients = new[] { ("Evolved/MD_Evo_SolarArray", 3) }, SynthesisMetal = 190f, Duration = 70f, Research = ResearchCategory.Energy,
                Rationale = "두 어레이의 거울 해바라기가 가운데 위 세 번째 어레이(집광탑)로 빛을 모은다 · 같은 면적에서 훨씬 많은 태양광",
                Stats = so =>
                {
                    so.FindProperty("_solarPowered").boolValue = true;
                    Amounts(so.FindProperty("_production"), (ResourceType.Power, 175f));
                },
            },
            new Def
            {
                Id = "FusionPlant", Name = "융합 플랜트", RecipeName = "융합 플랜트", Category = ModuleCategory.Power, Color = "#FFB070", Stage = 2, UnlockGrade = 5,
                Cells = Box(3, 2), Ingredients = new[] { ("Evolved/MD_Evo_FusionStation", 1), ("Evolved/MD_Evo_HydrogenPlant", 1) }, SynthesisMetal = 330f, Duration = 80f, Research = ResearchCategory.Energy,
                // 합성 틀: 발전소 일자 옆에 수소 플랜트 ㄱ자 (일자 + ㄱ자로는 3×2를 못 채움 — 완성 때 ㄱ자 모서리 1칸이 비고 빈 1칸이 채워짐)
                Template = Join(Box(3, 1), Shift(L3, V(0, 0, 1))),
                Rationale = "융합로의 열로 물을 갈라 수소 · 산소까지 한 공정에서 · 전력과 산소를 함께 크게 (합류)",
                Stats = so =>
                {
                    Amounts(so.FindProperty("_production"), (ResourceType.Power, 70f), (ResourceType.Oxygen, 5f), (ResourceType.Water, 1.5f));
                    so.FindProperty("_heatOutput").floatValue = 3f;
                    so.FindProperty("_spreadTimeMultiplier").floatValue = 0.6f;
                },
            },
            new Def
            {
                Id = "StellarGrid", Name = "항성 발전망", RecipeName = "항성 발전망", Category = ModuleCategory.Power, Color = "#FFF0A0", Stage = 3, UnlockGrade = 6,
                // 바닥 7×2 + 위 6칸 (궤도 미러 집광탑 위 2×2 + 그리드 허브 테슬라 탑 위 1×2 — 재료 칸 합 20, 2026-10-26)
                Cells = Join(Box(7, 2), new[] { V(1, 1, 0), V(2, 1, 0), V(1, 1, 1), V(2, 1, 1), V(5, 1, 0), V(5, 1, 1) }),
                Ingredients = new[] { ("Evolved/MD_Evo_OrbitalMirror", 1), ("Evolved/MD_Evo_GridHub", 1) }, SynthesisMetal = 550f, Duration = 100f, Research = ResearchCategory.Energy,
                Rationale = "모은 햇빛을 배전망에 바로 물려 낮에 쌓고 밤에 나눈다 (합류)",
                Stats = so =>
                {
                    so.FindProperty("_solarPowered").boolValue = true;
                    Amounts(so.FindProperty("_production"), (ResourceType.Power, 210f));
                    so.FindProperty("_batteryCapacity").floatValue = 9000f;
                    so.FindProperty("_batteryRate").floatValue = 160f;
                },
            },

            // ---- 거주환경 ----
            new Def
            {
                Id = "GravityHabitat", Name = "중력 거주구", RecipeName = "중력 거주구", Category = ModuleCategory.Life, Color = "#9FD8FF",
                Cells = GravityCells, // 회전 링 3×3 + 거주 2칸 축
                Ingredients = new[] { ("MD_RotatingRing", 1), ("MD_Habitat", 1) }, SynthesisMetal = 180f, Duration = 70f, Research = ResearchCategory.Habitation,
                Rationale = "회전 링 안쪽에 집을 들여 인공 중력 속에서 산다 · 더 많이 살고 더 빨리 는다",
                Stats = so =>
                {
                    so.FindProperty("_housingCapacity").intValue = 44;
                    so.FindProperty("_growthIntervalMultiplier").floatValue = 0.75f;
                    SetEnum(so.FindProperty("_serviceNeed"), nameof(ResidentNeed.Recreation));
                    so.FindProperty("_serviceRadius").intValue = 3;
                    so.FindProperty("_serviceCapacity").intValue = 24;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 11f));
                },
            },
            new Def
            {
                Id = "GrandTorus", Name = "대형 토러스", RecipeName = "대형 토러스", Category = ModuleCategory.Life, Color = "#B0E0FF", Stage = 2, UnlockGrade = 5,
                // 5×5 고리 + 가운데 허브 십자 + 허브 한 칸 올림 = 22 (합성은 재료 칸 합과 정확히 같아야 함 — 사용자 결정 2026-10-22)
                Cells = TorusCells,
                // 고리가 안쪽 대각선 네 칸을 지나감 → 칸은 22 그대로 두고 그 칸만 비워 둠 (사용자 2026-11-06 "채굴 도킹이나 여객포트처럼 해당 칸에 배치를 못하게")
                KeepClear = new[] { V(1, 0, 1), V(3, 0, 1), V(1, 0, 3), V(3, 0, 3) },
                // 합성 틀: 중력 거주구 둘을 나란히 (3×3 몸통이 고리 칸에 안 들어감) — 완성 때 오른쪽 한 줄 · 고리 안쪽 세 칸이 비고 아래쪽 고리 · 허브 위가 채워짐
                Template = Join(GravityCells, Shift(GravityCells, V(3, 0, 0))),
                Ingredients = new[] { ("Evolved/MD_Evo_GravityHabitat", 2) }, SynthesisMetal = 540f, Duration = 90f, Research = ResearchCategory.Habitation,
                Rationale = "작은 링 둘을 큰 바퀴 하나로 · 바퀴가 클수록 중력이 고르고 사는 곳이 넓다",
                Stats = so =>
                {
                    so.FindProperty("_housingCapacity").intValue = 105;
                    so.FindProperty("_growthIntervalMultiplier").floatValue = 0.7f;
                    SetEnum(so.FindProperty("_serviceNeed"), nameof(ResidentNeed.Recreation));
                    so.FindProperty("_serviceRadius").intValue = 4;
                    so.FindProperty("_serviceCapacity").intValue = 60;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 20f));
                },
            },
            new Def
            {
                Id = "OrbitalCity", Name = "궤도 도시", RecipeName = "궤도 도시", Category = ModuleCategory.Life, Color = "#C8E8FF", Stage = 3, UnlockGrade = 6,
                // 계단식 도시: 5×5 바닥 판 + 가운데 3×3 2층 + 가운데 첨탑 4칸 = 38 (아콜로지 16 + 대형 토러스 22, 사용자 결정 2026-10-22)
                Cells = Join(Box(5, 5), CityTerrace()),
                Ingredients = new[] { ("Evolved/MD_Evo_Arcology", 1), ("Evolved/MD_Evo_GrandTorus", 1) }, SynthesisMetal = 1300f, Duration = 120f, Research = ResearchCategory.Habitation,
                // 합성 틀: 대형 토러스 허브 위에 아콜로지 탑 — 완성 때 탑이 첨탑 · 2층 테라스로 바뀌고 고리 안쪽 네 칸이 채워짐
                Template = Join(TorusCells, Shift(Box(2, 2, 4), V(2, 2, 2))),
                Rationale = "토러스 한가운데에 아콜로지 탑을 세워 하나의 도시로 · 사는 곳 · 쉼 · 장보기가 한곳에 (합류)",
                Stats = so =>
                {
                    so.FindProperty("_housingCapacity").intValue = 230;
                    so.FindProperty("_growthIntervalMultiplier").floatValue = 0.65f;
                    SetEnum(so.FindProperty("_serviceNeed"), nameof(ResidentNeed.Recreation));
                    var extra = so.FindProperty("_extraServiceNeeds");
                    extra.arraySize = 1;
                    SetEnum(extra.GetArrayElementAtIndex(0), nameof(ResidentNeed.Commerce));
                    so.FindProperty("_serviceRadius").intValue = 5;
                    so.FindProperty("_serviceCapacity").intValue = 100;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 30f));
                },
            },

            // ---- 생산 ----
            new Def
            {
                Id = "VerticalFarm", Name = "수직 농장", RecipeName = "수직 농장", Category = ModuleCategory.Power, Color = "#8FE07A",
                Cells = new[] { V(0, 0, 0), V(1, 0, 0), V(0, 1, 0), V(1, 1, 0), V(0, 2, 0) }, // 2칸 × 2층 + 꼭대기 1
                Ingredients = new[] { ("MD_Farm", 2), ("MD_ProteinVat", 1) }, SynthesisMetal = 100f, Duration = 50f, Research = ResearchCategory.Production,
                Rationale = "재배 층을 쌓아 올리고 꼭대기에 배양실을 얹어 채소와 단백질을 함께 · 식량 대량 + 식단 다양성",
                Food = FoodKind.Vegetable | FoodKind.Protein,
                Stats = so =>
                {
                    Amounts(so.FindProperty("_production"), (ResourceType.Food, 8f));
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 11f), (ResourceType.Water, 2.5f));
                },
            },
            new Def
            {
                Id = "MineralComplex", Name = "광물 처리 단지", RecipeName = "광물 처리 단지", Category = ModuleCategory.Industry, Color = "#C0A080",
                Cells = Box(3, 1), Ingredients = new[] { ("MD_MiningDock", 1), ("MD_Refinery", 1) }, SynthesisMetal = 100f, Duration = 50f, Research = ResearchCategory.Production,
                Rationale = "캐 온 광석을 내리자마자 제련해 한 번에 금속으로 · 말단 도킹 그대로",
                Stats = so =>
                {
                    so.FindProperty("_terminalOnly").boolValue = true;
                    Amounts(so.FindProperty("_production"), (ResourceType.Metal, 2f));
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 7f), (ResourceType.Water, 0.3f));
                    so.FindProperty("_heatOutput").floatValue = 1.5f;
                },
            },
            new Def
            {
                Id = "FoodFactory", Name = "식량 공장", RecipeName = "식량 공장", Category = ModuleCategory.Power, Color = "#A8E880", Stage = 2, UnlockGrade = 5,
                Cells = Box(5, 1, 2), Ingredients = new[] { ("Evolved/MD_Evo_VerticalFarm", 2) }, SynthesisMetal = 300f, Duration = 70f, Research = ResearchCategory.Production,
                // 합성 틀: 양 끝에 수직 농장 둘 (3층 높이라 2층 칸에 못 섬) — 완성 때 두 꼭대기 배양실이 비고 가운데 가공 줄이 채워짐
                Template = new[] { V(0, 0, 0), V(1, 0, 0), V(0, 1, 0), V(1, 1, 0), V(0, 2, 0), V(4, 0, 0), V(3, 0, 0), V(4, 1, 0), V(3, 1, 0), V(4, 2, 0) },
                Rationale = "재배와 가공을 한 줄로 이어 거둔 것을 바로 식품으로 · 식량을 크게, 식단도 고르게",
                Food = FoodKind.Vegetable | FoodKind.Protein,
                Stats = so =>
                {
                    Amounts(so.FindProperty("_production"), (ResourceType.Food, 20f));
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 20f), (ResourceType.Water, 5f));
                },
            },
            new Def
            {
                Id = "RefineryCombine", Name = "정련 콤비나트", RecipeName = "정련 콤비나트", Category = ModuleCategory.Industry, Color = "#D0B090", Stage = 2, UnlockGrade = 5,
                Cells = Box(3, 2), Ingredients = new[] { ("Evolved/MD_Evo_MineralComplex", 2) }, SynthesisMetal = 300f, Duration = 70f, Research = ResearchCategory.Production,
                Rationale = "처리 단지 둘의 용광로를 하나로 묶어 열을 나눠 쓴다 · 금속이 크게",
                Stats = so =>
                {
                    so.FindProperty("_terminalOnly").boolValue = true;
                    Amounts(so.FindProperty("_production"), (ResourceType.Metal, 5f));
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 13f), (ResourceType.Water, 0.6f));
                    so.FindProperty("_heatOutput").floatValue = 3f;
                },
            },
            new Def
            {
                Id = "Biosphere", Name = "바이오스피어", RecipeName = "바이오스피어", Category = ModuleCategory.Power, Color = "#7FE8A0", Stage = 3, UnlockGrade = 6,
                Cells = Box(3, 3, 2), Ingredients = new[] { ("Evolved/MD_Evo_Biodome", 1), ("Evolved/MD_Evo_FoodFactory", 1) }, SynthesisMetal = 800f, Duration = 120f, Research = ResearchCategory.Production,
                // 합성 틀: 식량 공장(5칸 길이) 둑 앞에 바이오돔 들판 (3×3 바닥에 길이 4 · 5가 안 들어감) — 완성 때 밖으로 나온 6칸이 비고 위층 6칸이 채워짐
                Template = Join(Box(5, 1, 2), Shift(Box(4, 2), V(0, 0, 1))),
                Rationale = "생산과 순환이 하나의 생태계로 · 물은 안에서 돌고 식량 · 산소가 크게 (합류)",
                Food = FoodKind.Vegetable | FoodKind.Protein,
                Stats = so =>
                {
                    Amounts(so.FindProperty("_production"), (ResourceType.Food, 32f), (ResourceType.Oxygen, 10f), (ResourceType.Water, 8f));
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 32f));
                },
            },

            // ---- 방어 ----
            new Def
            {
                Id = "ShieldMatrix", Name = "실드 매트릭스", RecipeName = "실드 매트릭스", Category = ModuleCategory.Defense, Color = "#8FB8FF",
                Cells = L3, Ingredients = new[] { ("MD_Shield", 3) }, SynthesisMetal = 180f, Duration = 60f, Research = ResearchCategory.Defense,
                Rationale = "발생기 셋의 장을 겹쳐 하나의 넓고 두꺼운 막으로",
                Stats = so =>
                {
                    so.FindProperty("_shieldRadius").intValue = 4;
                    so.FindProperty("_shieldReduction").floatValue = 0.8f;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 15f));
                },
            },
            new Def
            {
                Id = "DefenseBattery", Name = "방어 포대", RecipeName = "방어 포대", Category = ModuleCategory.Defense, Color = "#FF8F8F",
                Cells = Box(3, 1), Ingredients = new[] { ("MD_Turret", 2), ("MD_ArmorBulkhead", 1) }, SynthesisMetal = 135f, Duration = 50f, Research = ResearchCategory.Defense,
                Rationale = "포탑 둘을 장갑 뒤에 묶어 한 사격 통제로 · 더 멀리 쏘고 운석을 끌어 대신 맞는다",
                Stats = so =>
                {
                    so.FindProperty("_turretRadius").intValue = 3;
                    so.FindProperty("_turretInterceptChance").floatValue = 0.45f;
                    so.FindProperty("_armored").boolValue = true;
                    so.FindProperty("_meteorWeightMultiplier").floatValue = 2f;
                    so.FindProperty("_decoyRadius").intValue = 2;
                    so.FindProperty("_decoyChance").floatValue = 0.5f;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 11f));
                },
            },
            new Def
            {
                Id = "ArmorWall", Name = "장갑 외벽", RecipeName = "장갑 외벽", Category = ModuleCategory.Defense, Color = "#B0B8C0",
                Cells = Box(3, 1), Ingredients = new[] { ("MD_ArmorBulkhead", 3) }, SynthesisMetal = 40f, Duration = 30f, Research = ResearchCategory.Defense,
                Rationale = "격벽 셋을 이어 붙인 긴 방패벽 · 더 넓은 곳의 운석을 끌어 대신 맞는다",
                Stats = so =>
                {
                    so.FindProperty("_armored").boolValue = true;
                    so.FindProperty("_meteorWeightMultiplier").floatValue = 3f;
                    so.FindProperty("_decoyRadius").intValue = 3;
                    so.FindProperty("_decoyChance").floatValue = 0.7f;
                    so.FindProperty("_repairTimeMultiplier").floatValue = 0.4f;
                },
            },
            new Def
            {
                Id = "ShieldDome", Name = "실드 돔", RecipeName = "실드 돔", Category = ModuleCategory.Defense, Color = "#A0C8FF", Stage = 2, UnlockGrade = 5,
                // 2×2 두 층 (층마다 실드 매트릭스 L자 + 센서 — 등대 · 오로라가 네 칸 위로 솟음, 사용자 결정 2026-10-26: 모델 모양은 그대로 두고 재료를 늘려 위 칸으로)
                Cells = Box(2, 2, 2),
                Ingredients = new[] { ("Evolved/MD_Evo_ShieldMatrix", 2), ("MD_SensorArray", 2) }, SynthesisMetal = 630f, Duration = 70f, Research = ResearchCategory.Defense,
                Rationale = "실드 매트릭스 둘을 두 겹으로 쌓고 층마다 센서를 붙여 높이 멀리 본다 · 오는 방향을 미리 알려 막을 그쪽으로 두껍게 · 넓은 돔 + 이른 예보",
                Stats = so =>
                {
                    so.FindProperty("_shieldRadius").intValue = 8;
                    so.FindProperty("_shieldReduction").floatValue = 0.88f;
                    so.FindProperty("_warningBonus").floatValue = 45f;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 32f));
                },
            },
            new Def
            {
                Id = "Fortress", Name = "요새 포대", RecipeName = "요새 포대", Category = ModuleCategory.Defense, Color = "#FF9F9F", Stage = 2, UnlockGrade = 5,
                Cells = Box(3, 2), Ingredients = new[] { ("Evolved/MD_Evo_DefenseBattery", 2) }, SynthesisMetal = 400f, Duration = 70f, Research = ResearchCategory.Defense,
                Rationale = "포대 둘을 한 요새로 · 사거리와 요격률이 오르고 장갑이 앞을 막는다",
                Stats = so =>
                {
                    so.FindProperty("_turretRadius").intValue = 4;
                    so.FindProperty("_turretInterceptChance").floatValue = 0.6f;
                    so.FindProperty("_armored").boolValue = true;
                    so.FindProperty("_meteorWeightMultiplier").floatValue = 2f;
                    so.FindProperty("_decoyRadius").intValue = 3;
                    so.FindProperty("_decoyChance").floatValue = 0.6f;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 20f));
                },
            },
            new Def
            {
                Id = "RadiationWall", Name = "방사선 차폐벽", RecipeName = "방사선 차폐벽", Category = ModuleCategory.Defense, Color = "#C8D0A0", Stage = 2, UnlockGrade = 5,
                Cells = Join(Box(3, 1), new[] { V(0, 0, 1), V(1, 0, 1) }), // 외벽 3칸 + 차폐실 2칸
                Ingredients = new[] { ("Evolved/MD_Evo_ArmorWall", 1), ("MD_RadiationShelter", 1) }, SynthesisMetal = 170f, Duration = 60f, Research = ResearchCategory.Defense,
                Rationale = "장갑 외벽에 차폐층을 덧대 방사선까지 막는다 (M-120 칸 단위 방사선)",
                Stats = so =>
                {
                    so.FindProperty("_armored").boolValue = true;
                    so.FindProperty("_meteorWeightMultiplier").floatValue = 3f;
                    so.FindProperty("_decoyRadius").intValue = 3;
                    so.FindProperty("_decoyChance").floatValue = 0.7f;
                    GradeRulesSetup.RadiationStats(so, layers: 2, removal: 3f, shelter: 12); // M-120 준비 중을 풀고 규칙으로
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 3f));
                },
            },
            new Def
            {
                Id = "OrbitalDefense", Name = "궤도 방어망", RecipeName = "궤도 방어망", Category = ModuleCategory.Defense, Color = "#B8C8FF", Stage = 3, UnlockGrade = 6,
                // 바닥 5×2 + 실드 돔 위 2×2 (재료 칸 합 14, 2026-10-26)
                Cells = Join(Box(5, 2), new[] { V(0, 1, 0), V(1, 1, 0), V(0, 1, 1), V(1, 1, 1) }), Ingredients = new[] { ("Evolved/MD_Evo_ShieldDome", 1), ("Evolved/MD_Evo_Fortress", 1) }, SynthesisMetal = 1550f, Duration = 120f, Research = ResearchCategory.Defense,
                Rationale = "막과 포를 한 지휘망으로 · 막이 늦춘 운석을 포가 떨어뜨린다 (합류)",
                Stats = so =>
                {
                    so.FindProperty("_shieldRadius").intValue = 9;
                    so.FindProperty("_shieldReduction").floatValue = 0.9f;
                    so.FindProperty("_turretRadius").intValue = 5;
                    so.FindProperty("_turretInterceptChance").floatValue = 0.7f;
                    so.FindProperty("_warningBonus").floatValue = 55f;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 45f));
                },
            },

            // ---- 유지보수 ----
            new Def
            {
                Id = "MaintenanceWorks", Name = "정비 공창", RecipeName = "정비 공창", Category = ModuleCategory.Industry, Color = "#FFC07F",
                Cells = Box(3, 2), Ingredients = new[] { ("MD_MaintenanceBay", 3) }, SynthesisMetal = 150f, Duration = 60f, Research = ResearchCategory.Maintenance,
                Rationale = "정비 베이 셋의 공구와 부품을 한 창고에서 · 동시에 더 많이 고친다",
                Stats = so =>
                {
                    so.FindProperty("_repairSlots").intValue = 4;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 13f));
                },
            },
            new Def
            {
                Id = "EmergencyCenter", Name = "비상 대응 센터", RecipeName = "비상 대응 센터", Category = ModuleCategory.Defense, Color = "#FFB07F",
                Cells = L3, Ingredients = new[] { ("MD_DamageControl", 1), ("MD_MaintenanceBay", 1) }, SynthesisMetal = 110f, Duration = 50f, Research = ResearchCategory.Maintenance,
                Rationale = "번짐을 막는 팀과 고치는 팀이 한 곳에 · 더 넓게 막고 바로 고친다",
                Stats = so =>
                {
                    so.FindProperty("_controlRadius").intValue = 3;
                    so.FindProperty("_controlSpreadMultiplier").floatValue = 2.5f;
                    so.FindProperty("_controlDestroyMultiplier").floatValue = 1.8f;
                    so.FindProperty("_repairSlots").intValue = 1;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 9f));
                },
            },
            new Def
            {
                Id = "MaterialReclaimer", Name = "자재 재생 플랜트", RecipeName = "자재 재생 플랜트", Category = ModuleCategory.Industry, Color = "#D8B080",
                Cells = Box(2, 2), Ingredients = new[] { ("MD_MaintenanceBay", 1), ("MD_Refinery", 1) }, SynthesisMetal = 125f, Duration = 50f, Research = ResearchCategory.Maintenance,
                Rationale = "고치고 남은 폐자재를 다시 녹여 금속으로 · 수리하면서 금속도 조금",
                Stats = so =>
                {
                    so.FindProperty("_repairSlots").intValue = 1;
                    Amounts(so.FindProperty("_production"), (ResourceType.Metal, 0.8f));
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 9f), (ResourceType.Water, 0.3f));
                    so.FindProperty("_heatOutput").floatValue = 1f;
                },
            },
            new Def
            {
                Id = "DroneDepot", Name = "드론 정비창", RecipeName = "드론 정비창", Category = ModuleCategory.Industry, Color = "#FFD09F", Stage = 2, UnlockGrade = 5,
                Cells = Box(3, 2, 2), Ingredients = new[] { ("Evolved/MD_Evo_MaintenanceWorks", 2) }, SynthesisMetal = 450f, Duration = 80f, Research = ResearchCategory.Maintenance,
                Rationale = "수리 드론을 띄워 사람 손이 닿지 않는 곳까지 · 수리 슬롯이 크게",
                Stats = so =>
                {
                    so.FindProperty("_repairSlots").intValue = 9;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 24f));
                },
            },
            new Def
            {
                Id = "RepairCommand", Name = "수리 사령부", RecipeName = "수리 사령부", Category = ModuleCategory.Defense, Color = "#FFE0B0", Stage = 3, UnlockGrade = 6,
                Cells = Join(Box(3, 2, 2), new[] { V(0, 0, 2), V(1, 0, 2), V(2, 0, 2) }), // 정비창 + 대응 센터 3칸
                Ingredients = new[] { ("Evolved/MD_Evo_DroneDepot", 1), ("Evolved/MD_Evo_EmergencyCenter", 1) }, SynthesisMetal = 840f, Duration = 110f, Research = ResearchCategory.Maintenance,
                // 합성 틀: 드론 정비창 앞에 비상 대응 센터 ㄱ자 (정비창 뒤 남는 일자 3칸에 ㄱ자가 안 들어감) — 완성 때 앞으로 나온 1칸이 비고 앞줄 빈 1칸이 채워짐
                Template = Join(Box(3, 2, 2), Shift(L3, V(0, 0, 2))),
                Rationale = "드론과 대응 팀을 한 지휘로 · 번짐을 넓게 막고 한꺼번에 고친다 (합류)",
                Stats = so =>
                {
                    so.FindProperty("_repairSlots").intValue = 11;
                    so.FindProperty("_controlRadius").intValue = 5;
                    so.FindProperty("_controlSpreadMultiplier").floatValue = 3f;
                    so.FindProperty("_controlDestroyMultiplier").floatValue = 2f;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 32f));
                },
            },

            // ---- 건설 ----
            new Def
            {
                Id = "LogisticsHub", Name = "물류 허브", RecipeName = "물류 허브", Category = ModuleCategory.Industry, Color = "#8FE0B0",
                Cells = Box(3, 1), Ingredients = new[] { ("MD_CargoTerminal", 1), ("MD_Storage", 1) }, SynthesisMetal = 75f, Duration = 50f, Research = ResearchCategory.Construction,
                Rationale = "내린 화물을 바로 옆 창고에 쌓아 배가 더 빨리 돈다 · 화물 + 저장",
                Stats = so =>
                {
                    so.FindProperty("_terminalOnly").boolValue = true;
                    so.FindProperty("_cargoInterval").floatValue = 150f;
                    so.FindProperty("_cargoFraction").floatValue = 0.18f;
                    so.FindProperty("_storageBonus").floatValue = 200f;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 4f));
                },
            },
            new Def
            {
                Id = "BigStorage", Name = "대형 창고", RecipeName = "대형 창고", Category = ModuleCategory.Industry, Color = "#B0C0A0",
                Cells = Box(2, 2), Ingredients = new[] { ("MD_Storage", 4) }, SynthesisMetal = 60f, Duration = 40f, Research = ResearchCategory.Construction,
                Rationale = "칸막이를 걷어 한 공간으로 · 같은 자리에 더 많이",
                Stats = so => so.FindProperty("_storageBonus").floatValue = 750f,
            },
            new Def
            {
                Id = "Shipyard", Name = "조선소", RecipeName = "조선소", Category = ModuleCategory.Industry, Color = "#90C8B0",
                Cells = Box(3, 2), Ingredients = new[] { ("MD_CargoTerminal", 1), ("MD_Refinery", 1), ("MD_MaintenanceBay", 1) }, SynthesisMetal = 185f, Duration = 60f, Research = ResearchCategory.Construction,
                Rationale = "화물선을 직접 만들고 고친다 · 배가 더 자주 오고 수리 손도 하나 는다",
                Stats = so =>
                {
                    so.FindProperty("_terminalOnly").boolValue = true;
                    so.FindProperty("_cargoInterval").floatValue = 160f;
                    so.FindProperty("_cargoFraction").floatValue = 0.15f;
                    so.FindProperty("_repairSlots").intValue = 1;
                    so.FindProperty("_heatOutput").floatValue = 1.5f;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 12f), (ResourceType.Water, 0.3f));
                },
            },
            new Def
            {
                Id = "CargoTransfer", Name = "화물 환적장", RecipeName = "화물 환적장", Category = ModuleCategory.Industry, Color = "#A0E8C0", Stage = 2, UnlockGrade = 5,
                Cells = Box(3, 2), Ingredients = new[] { ("Evolved/MD_Evo_LogisticsHub", 2) }, SynthesisMetal = 225f, Duration = 70f, Research = ResearchCategory.Construction,
                Rationale = "허브 둘의 부두를 나란히 · 배가 쉬지 않고 들고 난다",
                Stats = so =>
                {
                    so.FindProperty("_terminalOnly").boolValue = true;
                    so.FindProperty("_cargoInterval").floatValue = 110f;
                    so.FindProperty("_cargoFraction").floatValue = 0.22f;
                    so.FindProperty("_storageBonus").floatValue = 450f;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 8f));
                },
            },
            new Def
            {
                Id = "StorageComplex", Name = "저장 단지", RecipeName = "저장 단지", Category = ModuleCategory.Industry, Color = "#C0D0B0", Stage = 2, UnlockGrade = 5,
                Cells = Box(4, 2), Ingredients = new[] { ("Evolved/MD_Evo_BigStorage", 2) }, SynthesisMetal = 180f, Duration = 60f, Research = ResearchCategory.Construction,
                Rationale = "대형 창고 둘을 자동 선반으로 이어 빈틈없이 쌓는다",
                Stats = so => so.FindProperty("_storageBonus").floatValue = 1800f,
            },
            new Def
            {
                Id = "OrbitalPort", Name = "궤도 항만", RecipeName = "궤도 항만", Category = ModuleCategory.Industry, Color = "#B0F0D0", Stage = 3, UnlockGrade = 6,
                Cells = Box(7, 2), Ingredients = new[] { ("Evolved/MD_Evo_CargoTransfer", 1), ("Evolved/MD_Evo_StorageComplex", 1) }, SynthesisMetal = 610f, Duration = 110f, Research = ResearchCategory.Construction,
                Rationale = "부두와 저장고를 한 항만으로 · 배가 자주 오고 많이 쌓는다 (합류)",
                Stats = so =>
                {
                    so.FindProperty("_terminalOnly").boolValue = true;
                    so.FindProperty("_cargoInterval").floatValue = 80f;
                    so.FindProperty("_cargoFraction").floatValue = 0.3f;
                    so.FindProperty("_storageBonus").floatValue = 2800f;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 14f));
                },
            },

            // ---- 연구소 ----
            new Def
            {
                Id = "AutomationCenter", Name = "자동화 센터", RecipeName = "자동화 센터", Category = ModuleCategory.Industry, Color = "#C8B0FF",
                Cells = L3, Ingredients = new[] { ("MD_MaintenanceBay", 1), ("MD_ResearchLab", 1) }, SynthesisMetal = 75f, Duration = 50f, Research = ResearchCategory.Maintenance, // 계통표 = 유지보수 (정비 자동화는 1레벨뿐이라 공개 레벨에 못 닿았음, 2026-11-29)
                Rationale = "정비 기록을 연구로 돌려 고치는 법을 스스로 익힌다 · 연구 + 레시피 + 수리 슬롯",
                Stats = so =>
                {
                    // 연구소 계통 = 단계마다 레시피 연구 슬롯 1 (12-4)
                    so.FindProperty("_researchSlots").intValue = 1;
                    so.FindProperty("_recipeSlots").intValue = 1;
                    so.FindProperty("_repairSlots").intValue = 1;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 6f));
                },
            },
            new Def
            {
                Id = "AICore", Name = "AI 중추", RecipeName = "AI 중추", Category = ModuleCategory.Industry, Color = "#D8C0FF", Stage = 3, UnlockGrade = 6,
                Cells = Join(Box(2, 2), new[] { V(2, 0, 0), V(3, 0, 0), V(2, 0, 1) }),
                Ingredients = new[] { ("Evolved/MD_Evo_ResearchInstitute", 1), ("Evolved/MD_Evo_AutomationCenter", 1) }, SynthesisMetal = 400f, Duration = 110f, Research = ResearchCategory.Maintenance, // 계통표 = 유지보수 (2026-11-29)
                Rationale = "연구와 자동화를 한 지성으로 · 연구가 크게 빨라지고 정거장을 스스로 돌본다 (합류)",
                Stats = so =>
                {
                    so.FindProperty("_researchSlots").intValue = 5;
                    so.FindProperty("_recipeSlots").intValue = 3;
                    so.FindProperty("_researchSpeedBonus").floatValue = 0.3f;
                    so.FindProperty("_repairSlots").intValue = 2;
                    Amounts(so.FindProperty("_consumption"), (ResourceType.Power, 20f));
                },
            },

            // ---- 지구급 상징 모듈 (tycoon만 — CONNECT_1121 7번 ④, 사용자 결정 2026-11-28: 1종 · 3단계 넷 합성 · 그레이박스 먼저) ----
            new Def
            {
                Id = "StellarPrism", Name = "항성 프리즘", RecipeName = "항성 프리즘", Category = ModuleCategory.Power, Color = "#FFE6B0", Stage = 4, UnlockGrade = 7, AutoUnlock = true,
                // 탑형 연꽃 (사용자 2026-12-05 — 처음 11-28 그레이박스의 계단 피라미드 7×7 + 5×5 + 3×3은 임시 모양이었음): 5×5 3층 (75) + 3층 위 가운데 십자 (5) + 가운데 기둥 3층 (3) = 83칸
                // (재료 칸 합 = 항성 발전망 20 + 궤도 도시 38 + 바이오스피어 18 + AI 중추 7 · 83은 소수라 좌우 대칭엔 가운데 기둥이 필요 · 원점 칸 (0,0,0) 포함 규칙) — 외형 = 성운색 연꽃 + 십자 프리즘 꽃술 + 기둥 꼭대기 작은 해
                Cells = Join(Box(5, 5, 3), new[] { V(2, 3, 2), V(1, 3, 2), V(3, 3, 2), V(2, 3, 1), V(2, 3, 3), V(2, 4, 2), V(2, 5, 2), V(2, 6, 2) }),
                // 합성 틀: 앞줄 항성 발전망 · 뒤 왼쪽 궤도 도시 · 뒤 오른쪽 바이오스피어 · 그 뒤 AI 중추 — 완성 때 틀 밖 칸이 비고 피라미드 위층이 채워짐
                Template = Join(StellarGridCells, Shift(Join(Box(5, 5), CityTerrace()), V(0, 0, 2)), Shift(Box(3, 3, 2), V(5, 0, 2)), Shift(AICoreCells, V(5, 0, 5))),
                Ingredients = new[] { ("Evolved/MD_Evo_StellarGrid", 1), ("Evolved/MD_Evo_OrbitalCity", 1), ("Evolved/MD_Evo_Biosphere", 1), ("Evolved/MD_Evo_AICore", 1) },
                SynthesisMetal = 4600f, Duration = 180f, Research = ResearchCategory.Energy, // 재료 건설비 합 9040의 절반 이상 (A8)
                Rationale = "별빛을 모으는 프리즘 아래 발전 · 도시 · 생태 · 지성을 하나로 · 정거장 전체가 한 단계 빛난다 (상징)",
                Stats = so =>
                {
                    so.FindProperty("_solarPowered").boolValue = true;
                    Amounts(so.FindProperty("_production"), (ResourceType.Power, 120f));
                },
            },
        };

        /// <summary>궤도 도시 위층: 5×5 바닥 판 위 가운데 3×3 (2층) + 가운데 첨탑 4칸 (3 ~ 6층).</summary>
        private static Vector3Int[] CityTerrace()
        {
            var list = new List<Vector3Int>();
            for (int z = 1; z <= 3; z++)
                for (int x = 1; x <= 3; x++)
                    list.Add(V(x, 1, z));
            for (int y = 2; y <= 5; y++)
                list.Add(V(2, y, 2));
            return list.ToArray();
        }

        [MenuItem("SpaceStation/Recipes/Setup")]
        public static void Setup()
        {
            Directory.CreateDirectory(ModuleDir);
            Directory.CreateDirectory(RecipeDir);
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(MaterialDir);
            AssetDatabase.Refresh();

            var grades = AssetDatabase.LoadAssetAtPath<StationGradeConfig>($"{DataRoot}/StationGrades.asset");
            var limited = grades != null ? grades.LimitedModule : null; // 채굴 도킹 — 재료로 들어간 수만큼 한도에 셈
            var recipePaths = new List<string>();
            foreach (var def in Defs)
            {
                var ingredients = new List<(ModuleData module, int count)>();
                float materialCost = 0f;
                int gradeCount = 0;
                int limitedShare = 0;
                foreach (var (name, count) in def.Ingredients)
                {
                    var m = AssetDatabase.LoadAssetAtPath<ModuleData>($"{DataRoot}/Modules/{name}.asset");
                    if (m == null)
                    {
                        Debug.LogError($"[Recipes] 재료 모듈 없음: {name}");
                        return;
                    }
                    ingredients.Add((m, count));
                    materialCost += Metal(m) * count;
                    gradeCount += (m.CountsTowardGrade ? m.GradeModuleCount : 0) * count;
                    limitedShare += (m == limited ? 1 : m.LimitedModuleShare) * count;
                }

                var material = MakeMaterial(def);
                var prefab = MakePrefab(def, material);
                var module = MakeModule(def, prefab, materialCost + def.SynthesisMetal, gradeCount, limitedShare);
                if (AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Art/Models/Modules/SM_Evo_{def.Id}.fbx") != null)
                    ConnectorDepthBaker.Measure(module); // 외형 모델 표면까지 통로 깊이 (그레이박스는 기본 깊이)
                recipePaths.Add(AssetDatabase.GetAssetPath(MakeRecipe(def, module, ingredients)));
            }
            AssetDatabase.SaveAssets();
            WireScene(recipePaths);
            Debug.Log($"[Recipes] 레시피 {recipePaths.Count}개 · 진화 모듈 생성, 게임 씬 연결 완료");
        }

        /// <summary>
        /// CONNECT_1121 7번 ④ (tycoon): 상징 모듈 정의 하나만 만들고 씬 레시피 목록 끝에 더함 — 다른 진화 모듈 (같은 4단계 심우주 통신기지 포함) 에셋 · 프리팹 · 레시피 창은 다시 만들지 않음 (Setup과 같은 순서).
        /// </summary>
        public const string SymbolId = "StellarPrism";

        public static RecipeData SetupSymbolOnly()
        {
            Directory.CreateDirectory(ModuleDir);
            Directory.CreateDirectory(RecipeDir);
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(MaterialDir);
            AssetDatabase.Refresh();
            var grades = AssetDatabase.LoadAssetAtPath<StationGradeConfig>($"{DataRoot}/StationGrades.asset");
            var limited = grades != null ? grades.LimitedModule : null;
            RecipeData made = null;
            foreach (var def in Defs)
            {
                if (def.Id != SymbolId)
                    continue;
                var ingredients = new List<(ModuleData module, int count)>();
                float materialCost = 0f;
                int gradeCount = 0;
                int limitedShare = 0;
                foreach (var (name, count) in def.Ingredients)
                {
                    var m = AssetDatabase.LoadAssetAtPath<ModuleData>($"{DataRoot}/Modules/{name}.asset");
                    if (m == null)
                    {
                        Debug.LogError($"[Recipes] 재료 모듈 없음: {name}");
                        return null;
                    }
                    ingredients.Add((m, count));
                    materialCost += Metal(m) * count;
                    gradeCount += (m.CountsTowardGrade ? m.GradeModuleCount : 0) * count;
                    limitedShare += (m == limited ? 1 : m.LimitedModuleShare) * count;
                }
                var material = MakeMaterial(def);
                var prefab = MakePrefab(def, material);
                var module = MakeModule(def, prefab, materialCost + def.SynthesisMetal, gradeCount, limitedShare);
                made = MakeRecipe(def, module, ingredients);
            }
            AssetDatabase.SaveAssets();
            if (made == null)
                return null;
            string madePath = AssetDatabase.GetAssetPath(made);
            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            made = AssetDatabase.LoadAssetAtPath<RecipeData>(madePath); // 씬을 열면(Single) 앞서 불러 둔 에셋 참조가 내려감 — 다시 불러옴
            var host = Object.FindFirstObjectByType<SimulationHost>();
            var hso = new SerializedObject(host);
            var list = hso.FindProperty("_recipes");
            bool has = false;
            for (int i = 0; i < list.arraySize; i++)
                has |= list.GetArrayElementAtIndex(i).objectReferenceValue == made;
            if (!has)
            {
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = made;
            }
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Recipes] 상징 레시피 {made.DisplayName} · 씬 레시피 {list.arraySize}개");
            return made;
        }

        private static float Metal(ModuleData m)
        {
            float metal = 0f;
            foreach (var a in m.BuildCost)
                if (a.Type == ResourceType.Metal)
                    metal += a.Amount;
            return metal;
        }

        // ---------------- 에셋 ----------------

        private static Material MakeMaterial(Def def)
        {
            string path = $"{MaterialDir}/M_Evo_{def.Id}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            ColorUtility.TryParseHtmlString(def.Color, out var color);
            mat.SetColor("_BaseColor", Color.Lerp(new Color(0.78f, 0.8f, 0.84f), color, 0.55f));
            mat.SetFloat("_Metallic", 0.35f);
            mat.SetFloat("_Smoothness", 0.55f);
            // Unity 6: 문자열 EnableKeyword는 저장되지 않는 경우가 있어 LocalKeyword로 켠다 (StationArtBuilder와 같음)
            mat.SetKeyword(new UnityEngine.Rendering.LocalKeyword(mat.shader, "_EMISSION"), true);
            mat.SetColor("_EmissionColor", color * 0.35f);
            // None이면 URP 재질 검사가 _EMISSION을 꺼 버림 (MODELING.md 6-1 — 거주 타워 발광이 저장 때마다 꺼지던 원인)
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>칸마다 상자: 이웃 칸이 있는 쪽은 칸 경계까지 이어 붙여 한 덩어리로 보이게 (바깥 면은 0.46 — 기본 면 깊이와 같음).</summary>
        private static GameObject MakePrefab(Def def, Material material)
        {
            string path = $"{PrefabDir}/PF_Evo_{def.Id}.prefab";
            var root = new GameObject("PF_Evo_" + def.Id);
            try
            {
                root.AddComponent<ModuleView>();
                var visual = new GameObject("Visual");
                visual.transform.SetParent(root.transform, false);
                // 외형 모델 (Art/Models/Modules/SM_Evo_{Id}.fbx, BlenderWork evo_builder)이 있으면 칸 상자 대신 모델 — 칸 판정 · 선택 콜라이더는 칸마다 그대로
                bool modeled = StationArtBuilder.AttachModel(root.transform, "Evo_" + def.Id, material);
                var model = new GameObject("Model");
                model.transform.SetParent(visual.transform, false);
                var pick = new GameObject(ModulePick.ChildName);
                pick.transform.SetParent(root.transform, false);
                int pickLayer = ModulePick.Layer;
                if (pickLayer >= 0)
                    pick.layer = pickLayer;

                var set = new HashSet<Vector3Int>(def.Cells);
                foreach (var c in def.Cells)
                {
                    var center = (Vector3)c;
                    var box = visual.AddComponent<BoxCollider>(); // 배치 판정용 칸 상자
                    box.center = center;
                    box.size = Vector3.one;
                    var pb = pick.AddComponent<BoxCollider>(); // 선택 판정 (모델 모양 = 칸 상자)
                    pb.center = center;
                    pb.size = Vector3.one * 0.92f;
                    if (modeled)
                        continue;

                    Vector3 min = center - Vector3.one * 0.46f, max = center + Vector3.one * 0.46f;
                    if (set.Contains(c + Vector3Int.left)) min.x = center.x - 0.5f;
                    if (set.Contains(c + Vector3Int.right)) max.x = center.x + 0.5f;
                    if (set.Contains(c + Vector3Int.down)) min.y = center.y - 0.5f;
                    if (set.Contains(c + Vector3Int.up)) max.y = center.y + 0.5f;
                    if (set.Contains(c + new Vector3Int(0, 0, -1))) min.z = center.z - 0.5f;
                    if (set.Contains(c + new Vector3Int(0, 0, 1))) max.z = center.z + 0.5f;
                    var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(cube.GetComponent<Collider>());
                    cube.name = $"Cell_{c.x}_{c.y}_{c.z}";
                    cube.transform.SetParent(model.transform, false);
                    cube.transform.localPosition = (min + max) * 0.5f;
                    cube.transform.localScale = max - min;
                    cube.GetComponent<MeshRenderer>().sharedMaterial = material;
                }
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static ModuleData MakeModule(Def def, GameObject prefab, float buildMetal, int gradeCount, int limitedShare)
        {
            string path = $"{ModuleDir}/MD_Evo_{def.Id}.asset";
            var data = AssetDatabase.LoadAssetAtPath<ModuleData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<ModuleData>();
                AssetDatabase.CreateAsset(data, path);
            }
            var so = new SerializedObject(data);
            // 다시 실행할 때 이전 값이 남지 않게 효과 항목은 비우고 채움
            so.FindProperty("_production").arraySize = 0;
            so.FindProperty("_consumption").arraySize = 0;
            so.FindProperty("_housingCapacity").intValue = 0;
            so.FindProperty("_researchSlots").intValue = 0;
            so.FindProperty("_recipeSlots").intValue = 0;
            so.FindProperty("_batteryCapacity").floatValue = 0f;
            so.FindProperty("_batteryRate").floatValue = 0f;
            so.FindProperty("_serviceCapacity").intValue = 0;
            so.FindProperty("_extraServiceNeeds").arraySize = 0;
            so.FindProperty("_researchSpeedBonus").floatValue = 0f;
            SetEnum(so.FindProperty("_serviceNeed"), nameof(ResidentNeed.None));
            so.FindProperty("_serviceRadius").intValue = 0;
            so.FindProperty("_turretRadius").intValue = 0;
            so.FindProperty("_turretInterceptChance").floatValue = 0f;
            so.FindProperty("_warningBonus").floatValue = 0f;
            so.FindProperty("_foodKinds").enumValueFlag = (int)def.Food;
            so.FindProperty("_relayPower").intValue = 0;
            so.FindProperty("_solarPowered").boolValue = false;
            so.FindProperty("_terminalOnly").boolValue = false;
            so.FindProperty("_armored").boolValue = false;
            so.FindProperty("_meteorWeightMultiplier").floatValue = 1f;
            so.FindProperty("_decoyRadius").intValue = 0;
            so.FindProperty("_decoyChance").floatValue = 0f;
            so.FindProperty("_repairTimeMultiplier").floatValue = 1f;
            so.FindProperty("_shieldRadius").intValue = 0;
            so.FindProperty("_shieldReduction").floatValue = 0f;
            so.FindProperty("_controlRadius").intValue = 0;
            so.FindProperty("_controlSpreadMultiplier").floatValue = 1f;
            so.FindProperty("_controlDestroyMultiplier").floatValue = 1f;
            so.FindProperty("_repairSlots").intValue = 0;
            so.FindProperty("_storageBonus").floatValue = 0f;
            so.FindProperty("_cargoInterval").floatValue = 0f;
            so.FindProperty("_cargoFraction").floatValue = 0f;
            so.FindProperty("_growthIntervalMultiplier").floatValue = 1f;
            so.FindProperty("_heatOutput").floatValue = 0f;
            so.FindProperty("_spreadTimeMultiplier").floatValue = 1f;
            so.FindProperty("_comingSoon").boolValue = false;
            so.FindProperty("_comingSoonNote").stringValue = "";
            so.FindProperty("_faceDepths").arraySize = 0; // 외형 모델이 있으면 Setup이 다시 잼

            so.FindProperty("_displayName").stringValue = def.Name;
            SetEnum(so.FindProperty("_category"), def.Category.ToString());
            var cells = so.FindProperty("_cellOffsets");
            cells.arraySize = def.Cells.Length;
            for (int i = 0; i < def.Cells.Length; i++)
                cells.GetArrayElementAtIndex(i).vector3IntValue = def.Cells[i];
            var keepClear = so.FindProperty("_keepClearCells");
            keepClear.arraySize = def.KeepClear?.Length ?? 0;
            for (int i = 0; i < keepClear.arraySize; i++)
                keepClear.GetArrayElementAtIndex(i).vector3IntValue = def.KeepClear[i];
            so.FindProperty("_prefab").objectReferenceValue = prefab;
            so.FindProperty("_removable").boolValue = true;
            Amounts(so.FindProperty("_buildCost"), (ResourceType.Metal, buildMetal));
            so.FindProperty("_gradeModuleCount").intValue = Mathf.Max(1, gradeCount);
            so.FindProperty("_countsTowardGrade").boolValue = gradeCount > 0;   // 재료가 모두 등급에 안 드는 결과(장갑 외벽 = 장갑 격벽 ×3)도 안 듦
            so.FindProperty("_limitedModuleShare").intValue = limitedShare;
            def.Stats(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            return data;
        }

        private static RecipeData MakeRecipe(Def def, ModuleData result, List<(ModuleData module, int count)> ingredients)
        {
            string path = $"{RecipeDir}/RC_{def.Id}.asset";
            var recipe = AssetDatabase.LoadAssetAtPath<RecipeData>(path);
            if (recipe == null)
            {
                recipe = ScriptableObject.CreateInstance<RecipeData>();
                AssetDatabase.CreateAsset(recipe, path);
            }
            var so = new SerializedObject(recipe);
            so.FindProperty("_displayName").stringValue = def.RecipeName;
            so.FindProperty("_result").objectReferenceValue = result;
            var list = so.FindProperty("_ingredients");
            list.arraySize = ingredients.Count;
            for (int i = 0; i < ingredients.Count; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Module").objectReferenceValue = ingredients[i].module;
                e.FindPropertyRelative("Count").intValue = ingredients[i].count;
            }
            var template = so.FindProperty("_templateCells");
            template.arraySize = def.Template?.Length ?? 0;
            for (int i = 0; i < template.arraySize; i++)
                template.GetArrayElementAtIndex(i).vector3IntValue = def.Template[i];
            Amounts(so.FindProperty("_cost"), (ResourceType.Metal, def.SynthesisMetal));
            so.FindProperty("_duration").floatValue = def.Duration;
            so.FindProperty("_stage").intValue = def.Stage;
            so.FindProperty("_unlockGrade").intValue = def.UnlockGrade > 0 ? def.UnlockGrade : CityGrade;
            so.FindProperty("_unlockedByDefault").boolValue = def.AutoUnlock; // 12-4: 연구소 계통 1단계만 자동, 나머지는 해금 연구
            SetEnum(so.FindProperty("_researchCategory"), def.Research.ToString());
            so.FindProperty("_rationale").stringValue = def.Rationale;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(recipe);
            return recipe;
        }

        // ---------------- 씬 ----------------

        private static void WireScene(List<string> recipePaths)
        {
            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var recipes = new List<RecipeData>();
            foreach (var p in recipePaths)
                recipes.Add(AssetDatabase.LoadAssetAtPath<RecipeData>(p));

            var host = Object.FindFirstObjectByType<SimulationHost>();
            var hso = new SerializedObject(host);
            var list = hso.FindProperty("_recipes");
            list.arraySize = recipes.Count;
            for (int i = 0; i < recipes.Count; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = recipes[i];
            hso.ApplyModifiedPropertiesWithoutUndo();

            var station = Object.FindFirstObjectByType<StationController>();
            var build = Object.FindFirstObjectByType<BuildController>();
            var synthesis = build.GetComponent<SynthesisController>();
            if (synthesis == null)
                synthesis = build.gameObject.AddComponent<SynthesisController>();
            var bso = new SerializedObject(build);
            var sso = new SerializedObject(synthesis);
            sso.FindProperty("_station").objectReferenceValue = station;
            sso.FindProperty("_build").objectReferenceValue = build;
            sso.FindProperty("_camera").objectReferenceValue = bso.FindProperty("_camera").objectReferenceValue;
            sso.FindProperty("_ghostMaterial").objectReferenceValue = bso.FindProperty("_ghostMaterial").objectReferenceValue;
            sso.FindProperty("_moduleMask").intValue = bso.FindProperty("_moduleMask").intValue;
            sso.ApplyModifiedPropertiesWithoutUndo();

            Link<ModuleSelectionController>("_synthesis", synthesis);
            Link<SpaceStation.UI.StatusBar>("_synthesis", synthesis);
            Link<SpaceStation.UI.PauseMenu>("_synthesis", synthesis);

            BuildRecipePanel(station, synthesis);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void Link<T>(string field, Object value) where T : Object
        {
            var target = Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
            if (target == null)
            {
                Debug.LogWarning($"[Recipes] 씬에 {typeof(T).Name} 없음");
                return;
            }
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>HUD에 레시피 창 자리 (연구 창 바로 뒤 순서, 글꼴 · 그림은 연구 창 것을 그대로).</summary>
        private static void BuildRecipePanel(StationController station, SynthesisController synthesis)
        {
            var research = Object.FindFirstObjectByType<SpaceStation.UI.ResearchPanel>(FindObjectsInactive.Include);
            var hud = GameObject.Find("HUD");
            if (hud == null || research == null)
            {
                Debug.LogWarning("[Recipes] HUD 또는 연구 창이 없어 레시피 창을 만들지 않음");
                return;
            }
            var old = hud.transform.Find("RecipePanel");
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("RecipePanel", typeof(RectTransform));
            go.transform.SetParent(research.transform.parent, false);
            go.transform.SetSiblingIndex(research.transform.GetSiblingIndex() + 1);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var panel = go.AddComponent<SpaceStation.UI.RecipePanel>();
            var rso = new SerializedObject(research);
            var so = new SerializedObject(panel);
            so.FindProperty("_station").objectReferenceValue = station;
            so.FindProperty("_synthesis").objectReferenceValue = synthesis;
            so.FindProperty("_research").objectReferenceValue = research;
            foreach (var f in new[] { "_font", "_fillSprite", "_frameSprite", "_buttonSprite", "_holoArt" })
                so.FindProperty(f).objectReferenceValue = rso.FindProperty(f).objectReferenceValue;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------- 도우미 ----------------

        private static void SetEnum(SerializedProperty p, string name)
        {
            int i = System.Array.IndexOf(p.enumNames, name);
            if (i >= 0)
                p.enumValueIndex = i;
        }

        private static void Amounts(SerializedProperty list, params (ResourceType type, float amount)[] values)
        {
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                SetEnum(e.FindPropertyRelative("Type"), values[i].type.ToString());
                e.FindPropertyRelative("Amount").floatValue = values[i].amount;
            }
        }
    }
}
