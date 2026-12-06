using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Editor;
using SpaceStation.Simulation;
using SpaceStation.UI;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 연구 화면 ⑦ 다리 효과 (공통 셋 — docs/DESIGN_research_screen.md 2-2, 사용자 결정 Q5 "2차 = 같은 규칙 값을 키움" · Q6 "가안 그대로"):
    /// 부하 분산 (배전 범위 3 → 4 → 5, 효과 규칙 = 칸 단위 열) · 대피 훈련 (예보 중 맞을 집 주민 절반 / 모두 → 그 집이 파괴돼도 수용 초과 이탈에서 빠짐) ·
    /// 구역 계획 (서비스 반경이 연결 허브 1단계 / 2단계를 타고 이어짐). 효과마다 다리 없음 = 지금 값 그대로.
    /// 값은 다리 데이터 (<see cref="BridgeResearchSetup.CreateInMemory"/> = 메뉴가 굽는 BR_* 와 같은 값). 외곽 설계 (성장 위협, 타이쿤 전용)는 ResearchBridgeHullTests.
    /// </summary>
    public class ResearchBridgeEffectTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private List<BridgeResearchData> _bridges;
        private ResearchExpansionConfig _expansion;
        private StationGradeConfig _grades;

        [SetUp]
        public void SetUp()
        {
            _bridges = BridgeResearchSetup.CreateInMemory();
            _created.AddRange(_bridges);
            _expansion = Create<ResearchExpansionConfig>();
            _expansion.EditorSet(new List<RecipeResearchCost>(), new List<LinkedResearchData>());
            _expansion.EditorSetBridges(new List<BridgeResearchData>(_bridges));
            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minPopulation").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minModules").intValue = 0;
            g.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null)
                    Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- 부하 분산 (에너지 × 유지보수) ----------------

        [Test]
        public void LoadBalancing_GridRange3To4To5_NoRuleNeeded()
        {
            var bridge = Bridge("BR_LoadBalancing");
            Assert.AreEqual(StationRule.None, bridge.RequiredRule, "규칙 없이 늘 효과 (과부하는 열 규칙과 상관없이 돎 — 사용자 결정 2026-11-30)");
            var config = Balance(4);
            var core = Module("MD_TestCore", removable: false);
            var plain = Module("MD_TestPlain");
            var battery = Module("MD_TestBattery");
            var bso = new SerializedObject(battery);
            bso.FindProperty("_batteryCapacity").floatValue = 50f;
            bso.ApplyModifiedPropertiesWithoutUndo();
            var heavy = Module("MD_TestHeavy");
            var hso = new SerializedObject(heavy);
            var cons = hso.FindProperty("_consumption");
            cons.arraySize = 1;
            cons.GetArrayElementAtIndex(0).FindPropertyRelative("Type").enumValueIndex = (int)ResourceType.Power;
            cons.GetArrayElementAtIndex(0).FindPropertyRelative("Amount").floatValue = 6f; // 대전력 (기준 5 이상)
            hso.ApplyModifiedPropertiesWithoutUndo();

            var sim = Sim(config, core);
            var rules = new Rules();
            sim.SetRules(rules);
            sim.Heat.Comfort = Comfort();
            Assert.AreEqual(3, sim.Heat.Comfort.GridRange, "판 설정 (타이쿤 3칸과 같은 기본값)");
            Place(sim, battery, 1, 0, 0); // 배전 기준점
            for (int x = 2; x <= 7; x++)
                Place(sim, plain, x, 0, 0);
            var at4 = Place(sim, heavy, 5, 0, 1); // 배터리에서 4칸
            var at5 = Place(sim, heavy, 6, 0, 1); // 5칸
            var at6 = Place(sim, heavy, 7, 0, 1); // 6칸
            sim.Tick(1f);

            Assert.AreEqual(3, sim.Heat.GridRange, "다리 없음 = 판 설정값 그대로");
            Assert.IsTrue(sim.Heat.IsOverloaded(at4) && sim.Heat.IsOverloaded(at5) && sim.Heat.IsOverloaded(at6));
            StringAssert.Contains("3칸 넘음", sim.Heat.OverloadText(at4));
            StringAssert.DoesNotContain("부하 분산", sim.Heat.OverloadText(at4), "다리 없음 = 글도 그대로");
            Assert.AreEqual(string.Empty, sim.Heat.GridRangeNote);
            Assert.IsFalse(sim.Effects.PowerPriorityAuto);

            sim.ResearchExpansion.SetStage(bridge, 1);
            Assert.AreEqual(4, sim.Heat.GridRange, "1차 = +1 (4칸) — 칸 단위 열 규칙이 닫혀 있어도");
            Assert.IsFalse(sim.Heat.IsOverloaded(at4), "4칸 = 범위 안");
            Assert.IsTrue(sim.Heat.IsOverloaded(at5));
            StringAssert.Contains("4칸 넘음 · 부하 분산 +1", sim.Heat.OverloadText(at5), "정보 창에 늘어난 칸");
            StringAssert.Contains("부하 분산 +1", sim.Heat.OverloadPreviewText(heavy, new[] { new Vector3Int(6, 0, -1) }, null), "배치 안내도 같은 값");
            Assert.IsNull(sim.Heat.OverloadPreviewText(heavy, new[] { new Vector3Int(5, 0, -1) }, null), "4칸 자리 = 범위 안 (안내 없음)");
            Assert.IsTrue(sim.Effects.PowerPriorityAuto, "전력 배분 자동은 값만 (기능은 ⑩)");

            sim.ResearchExpansion.SetStage(bridge, 2);
            Assert.AreEqual(5, sim.Heat.GridRange, "2차 = +2 (5칸)");
            Assert.IsFalse(sim.Heat.IsOverloaded(at5));
            Assert.IsTrue(sim.Heat.IsOverloaded(at6));
            var lines = new List<string>();
            sim.Heat.AppendRoomLines(lines, at6);
            Assert.That(lines, Has.Some.EndsWith("5칸 밖"), "방 칩도 같은 값");

            sim.Heat.Comfort = null;
            Assert.AreEqual(0, sim.Heat.GridRange, "설정이 없으면 (캠페인) 배전 범위 없음");
            Assert.IsFalse(sim.Heat.IsOverloaded(at6));
        }

        // ---------------- 대피 훈련 (방어 × 거주환경) ----------------

        [Test]
        public void EvacuationDrill_NoBridge_ResidentsLeaveAsBefore()
        {
            Assert.AreEqual(4, EvacuationCase(0, out var sim, out int evacuated, out int sheltered), "다리 없음 = 집 10명 수용이 사라진 만큼 떠남 (14 → 4)");
            Assert.AreEqual(0, evacuated);
            Assert.AreEqual(0, sheltered);
            Assert.AreEqual(0, sim.Population.OvercrowdingAllowance);
            Assert.AreEqual(0, sim.Evacuation.EvacuatedTotal);
            Assert.IsFalse(HasSystemState(sim), "세이브에도 새 칸 없음 (예전 그대로)");
        }

        [Test]
        public void EvacuationDrill_Tier1Half_Tier2All_KeptThroughDestroyedHome()
        {
            Assert.AreEqual(9, EvacuationCase(1, out var first, out int evacuated1, out int sheltered1), "1차 = 절반 (5명) 은 집이 파괴돼도 남음");
            Assert.AreEqual(5, evacuated1, "예보 중 맞을 집 10명 × 0.5");
            Assert.AreEqual(5, sheltered1);
            Assert.AreEqual(5, first.Evacuation.ShelteredTotal, "막은 이탈 (측정용)");
            Assert.IsTrue(HasSystemState(first), "임시 거처는 세이브에 남음");

            Assert.AreEqual(14, EvacuationCase(2, out var second, out int evacuated2, out int sheltered2), "2차 = 모두 남음");
            Assert.AreEqual(10, evacuated2);
            Assert.AreEqual(10, sheltered2);

            // 새 집을 지으면 임시 거처가 그만큼 줄어듦 (집으로 들어감)
            var home = Module("MD_TestHome2");
            var h = new SerializedObject(home);
            h.FindProperty("_housingCapacity").intValue = 6;
            h.ApplyModifiedPropertiesWithoutUndo();
            Place(second, home, 0, 0, 1);
            second.Tick(1f);
            Assert.AreEqual(4, second.Evacuation.Sheltered, "넘치는 인원 14 − 10 = 4만 임시 거처");
            Assert.AreEqual(14, second.Resources.Population);
        }

        /// <summary>
        /// 코어 (수용 4) + 집 (수용 10, 유일한 운석 후보) · 인구 14. 방어 연구 (경보 15초 + 맞을 곳 표시) → 예보 → 운석이 집에 맞음 → 2초 뒤 파괴 → 30초.
        /// 돌려주는 값 = 끝 인구. evacuated = 예보 중 대피한 수, sheltered = 파괴 직후 임시 거처.
        /// </summary>
        private int EvacuationCase(int stage, out StationSimulation sim, out int evacuated, out int sheltered)
        {
            var config = Balance(14);
            var so = new SerializedObject(config);
            so.FindProperty("_eventGracePeriod").floatValue = 0f;
            so.FindProperty("_eventIntervalMin").floatValue = 30f;
            so.FindProperty("_eventIntervalMax").floatValue = 30f;
            so.FindProperty("_destroyAfterSeconds").floatValue = 2f;
            so.FindProperty("_overcrowdedLossInterval").floatValue = 1f;
            so.FindProperty("_meteorDurabilityDamage").floatValue = 0f;
            so.ApplyModifiedPropertiesWithoutUndo();
            var core = Module("MD_TestCore", removable: false);
            var cso = new SerializedObject(core);
            cso.FindProperty("_housingCapacity").intValue = 4;
            cso.ApplyModifiedPropertiesWithoutUndo();
            var home = Module("MD_TestHome");
            var hso = new SerializedObject(home);
            hso.FindProperty("_housingCapacity").intValue = 10;
            hso.ApplyModifiedPropertiesWithoutUndo();
            var defense = Create<ResearchCategoryData>();
            var lv1 = new ResearchLevel { StartCost = new List<ResourceAmount>(), PowerDemand = 0f, Duration = 10f, Description = "Lv1" };
            lv1.Modifiers.Add(new ResearchModifier { Stat = ResearchStat.EarlyWarningSeconds, Value = 15f });
            lv1.Modifiers.Add(new ResearchModifier { Stat = ResearchStat.MeteorTargetPreview, Value = 1f });
            defense.EditorSet(ResearchCategory.Defense, "방어", "shield", new List<ResearchLevel> { lv1 });
            var meteor = Create<MeteorEventData>();

            sim = new StationSimulation(new StationSimulationSettings
            {
                Balance = config,
                Grades = _grades,
                CoreModule = core,
                Events = new List<GameEventData> { meteor },
                Random01 = () => 0f,
                HazardRandom01 = () => 0.5f,
                ResearchCategories = new List<ResearchCategoryData> { defense },
                ResearchExpansion = _expansion,
            });
            var house = Place(sim, home, 1, 0, 0);
            sim.Research.SetLevel(defense, 1);
            if (stage > 0)
                sim.ResearchExpansion.SetStage(Bridge("BR_EvacuationDrill"), stage);
            Assert.AreEqual(stage == 0 ? 0f : stage == 1 ? 0.5f : 1f, sim.Effects.EvacuationShare, Eps, "다리 데이터 값");
            Assert.IsNotNull(sim.Evacuation);

            for (int i = 0; i < 60 && sim.PlannedMeteorTargets.Count == 0; i++)
                sim.Tick(1f);
            Assert.AreSame(house, sim.PlannedMeteorTargets[0], "예보 중 맞을 집");
            sim.Tick(1f);
            evacuated = sim.Evacuation.EvacuatedNow;
            Assert.AreEqual(evacuated, sim.Evacuation.EvacuatedFrom(house));
            for (int i = 0; i < 60 && !sim.Damage.IsDamaged(house); i++)
                sim.Tick(1f);
            Assert.IsTrue(sim.Damage.IsDamaged(house), "예정 대상이 맞음");
            Assert.AreEqual(evacuated, sim.Evacuation.EvacuatedNow, "파손 동안 대피한 채");
            Assert.AreEqual(14, sim.Resources.Population, "파손만으로는 아무도 안 떠남 (지금 코드 그대로)");
            for (int i = 0; i < 10 && OnGrid(sim, house); i++)
                sim.Tick(1f);
            Assert.IsFalse(OnGrid(sim, house), "방치 → 파괴");
            sheltered = sim.Evacuation.Sheltered;
            for (int i = 0; i < 30; i++)
                sim.Tick(1f);
            return sim.Resources.Population;
        }

        private static bool OnGrid(StationSimulation sim, ModuleInstance m) => sim.Grid.TryGetModule(m.Origin, out var placed) && placed == m;

        private static bool HasSystemState(StationSimulation sim)
        {
            var state = StationStateSerializer.Capture(sim);
            foreach (var s in state.Systems)
                if (s.Key == EvacuationSystem.SystemKey)
                    return true;
            return false;
        }

        // ---------------- 구역 계획 (거주환경 × 건설) ----------------

        [Test]
        public void ZonePlanning_ServiceRadiusRelaysThroughHubs_1Then2()
        {
            var config = Create<BalanceConfig>();
            var so = new SerializedObject(config);
            so.FindProperty("_needSatisfactionCapPenalty").floatValue = 30f;
            so.ApplyModifiedPropertiesWithoutUndo();
            var habitat = Module("MD_TestHabitat");
            var h = new SerializedObject(habitat);
            h.FindProperty("_housingCapacity").intValue = 10;
            h.ApplyModifiedPropertiesWithoutUndo();
            var medical = Module("MD_TestMedical");
            var m = new SerializedObject(medical);
            m.FindProperty("_serviceNeed").enumValueIndex = (int)ResidentNeed.Medical;
            m.FindProperty("_serviceRadius").intValue = 3;
            m.FindProperty("_serviceCapacity").intValue = 100;
            m.ApplyModifiedPropertiesWithoutUndo();
            var hub = Module("MD_TestHub");
            var hb = new SerializedObject(hub);
            hb.FindProperty("_adjacencyRelay").boolValue = true;
            hb.ApplyModifiedPropertiesWithoutUndo();

            var grid = new StationGrid();
            var strength = new Dictionary<ModuleInstance, float>();
            var needs = new NeedsSystem(config, s => strength.TryGetValue(s, out var v) ? v : 1f, null);
            var med = GridPlace(grid, medical, 0, 0);
            var near = GridPlace(grid, habitat, 2, 0);  // 의료에서 2칸
            GridPlace(grid, hub, 3, 0);                 // 의료에서 3칸 = 반경 안 허브 (1단계)
            var a = GridPlace(grid, habitat, 6, 0);     // 의료에서 6칸 · 허브 1에서 3칸
            var hub2 = GridPlace(grid, hub, 6, 1);      // 허브 1에서 3칸 (2단계), 의료에서 6칸
            var b = GridPlace(grid, habitat, 9, 0);     // 허브 2에서 3칸 · 허브 1에서 6칸
            var medicalNeed = new[] { ResidentNeed.Medical };

            needs.Evaluate(grid, 30, medicalNeed);
            Assert.AreEqual(1f, needs.GetHabitatCoverage(near, ResidentNeed.Medical), Eps);
            Assert.AreEqual(0f, needs.GetHabitatCoverage(a, ResidentNeed.Medical), Eps, "다리 없음 = 반경 밖은 그대로 못 받음");
            Assert.AreEqual(0f, needs.GetHabitatCoverage(b, ResidentNeed.Medical), Eps);
            Assert.AreEqual(0, needs.RelayedHabitats);
            Assert.AreEqual(1, needs.CountHabitatsInRange(grid, medical, med.Cells, 30, out _, out int relayed0));
            Assert.AreEqual(0, relayed0);
            StringAssert.DoesNotContain("허브 중계", HudText.ModuleTooltip(medical, needs.Effects));

            var bridge = Bridge("BR_ZonePlanning");
            needs.Effects.SetBridges(bridge.GetTier(1).Modifiers);
            Assert.AreEqual(1, needs.Effects.ServiceHubRelay, "1차 = 허브 1개 (다리 데이터)");
            needs.Evaluate(grid, 30, medicalNeed);
            Assert.AreEqual(1f, needs.GetHabitatCoverage(a, ResidentNeed.Medical), Eps, "반경 안 허브에서 반경을 다시 셈");
            Assert.AreEqual(0f, needs.GetHabitatCoverage(b, ResidentNeed.Medical), Eps, "1차는 허브 하나만 탐");
            Assert.AreEqual(1, needs.RelayedHabitats);
            Assert.IsTrue(needs.IsRelayed(a) && !needs.IsRelayed(near), "직접 닿는 집은 중계로 안 셈 (한 번만 맡음)");
            Assert.AreEqual(10f, needs.RelayedServed, Eps);
            Assert.AreEqual(20f, needs.Statuses[0].Served, Eps);
            Assert.AreEqual(2, needs.CountHabitatsInRange(grid, medical, med.Cells, 30, out _, out int relayed1), "배치 미리보기도 같은 판정");
            Assert.AreEqual(1, relayed1);
            StringAssert.Contains("허브 중계 1", HudText.ModuleTooltip(medical, needs.Effects), "서비스 모듈 칩");
            StringAssert.Contains("서비스 반경", HudText.ModuleTooltip(hub, needs.Effects), "허브 칩");

            var both = new List<ResearchModifier>(bridge.GetTier(1).Modifiers);
            both.AddRange(bridge.GetTier(2).Modifiers);
            needs.Effects.SetBridges(both); // 다리 층과 같은 순서 (1차 → 2차, 뒤가 덮어씀)
            Assert.AreEqual(2, needs.Effects.ServiceHubRelay, "2차 = 허브 2개까지");
            needs.Evaluate(grid, 30, medicalNeed);
            Assert.AreEqual(1f, needs.GetHabitatCoverage(b, ResidentNeed.Medical), Eps, "허브 → 허브 → 집");
            Assert.AreEqual(2, needs.RelayedHabitats);

            strength[hub2] = 0f; // 파손 · 끊김 · 전력 0 = 가동 안 함
            needs.Evaluate(grid, 30, medicalNeed);
            Assert.AreEqual(0f, needs.GetHabitatCoverage(b, ResidentNeed.Medical), Eps, "가동하지 않는 허브는 중계하지 않음");
            Assert.AreEqual(1f, needs.GetHabitatCoverage(a, ResidentNeed.Medical), Eps);
        }

        // ---------------- 도우미 ----------------

        private sealed class Rules : IStationRules
        {
            public StationRule Open = StationRule.None;
            public bool Allows(StationRule rule) => (Open & rule) == rule;
        }

        private BridgeResearchData Bridge(string file)
        {
            foreach (var b in _bridges)
                if (b.name == file)
                    return b;
            Assert.Fail(file + " 없음");
            return null;
        }

        private StationSimulation Sim(BalanceConfig config, ModuleData core) => new StationSimulation(new StationSimulationSettings
        {
            Balance = config,
            Grades = _grades,
            CoreModule = core,
            Events = new List<GameEventData>(),
            Random01 = () => 0.5f,
            HazardRandom01 = () => 0.5f,
            ResearchCategories = new List<ResearchCategoryData>(),
            ResearchExpansion = _expansion,
        });

        private HeatPowerConfig Comfort()
        {
            var c = HeatPowerConfig.CreateForTest(new ModuleData[0], new ModuleData[0]);
            _created.Add(c);
            return c;
        }

        /// <summary>이벤트 없음 · 자원 넉넉 · 주민 소비 없음 (고갈 · 만족도로 떠나지 않게).</summary>
        private BalanceConfig Balance(int population)
        {
            var config = Create<BalanceConfig>();
            var b = new SerializedObject(config);
            b.FindProperty("_startingPopulation").intValue = population;
            b.FindProperty("_startingSatisfaction").floatValue = 70f;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 5000), R(ResourceType.Metal, 900), R(ResourceType.Food, 5000), R(ResourceType.Water, 5000));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 5000), R(ResourceType.Metal, 1000), R(ResourceType.Food, 5000), R(ResourceType.Water, 5000));
            b.FindProperty("_consumptionPerResident").arraySize = 0;
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.FindProperty("_heatMinGrade").intValue = 99;
            b.FindProperty("_destroyAfterSeconds").floatValue = 100000f;
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0f;
            b.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private ModuleData Module(string name, bool removable = true)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
            so.FindProperty("_displayName").stringValue = name.Replace("MD_Test", "시험 ");
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            so.ApplyModifiedPropertiesWithoutUndo();
            return m;
        }

        private static ModuleInstance Place(StationSimulation sim, ModuleData data, int x, int y, int z)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, new Vector3Int(x, y, z), 0, out var m), $"{data.name} @ {x},{y},{z}");
            return m;
        }

        private static ModuleInstance GridPlace(StationGrid grid, ModuleData data, int x, int y)
        {
            Assert.IsTrue(grid.TryPlace(data, new Vector3Int(x, y, 0), 0, out var m), $"{data.name} @ {x},{y}");
            return m;
        }

        private static ResourceAmount R(ResourceType t, float a) => new ResourceAmount(t, a);

        private static void Fill(SerializedProperty list, params ResourceAmount[] values)
        {
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Type").enumValueIndex = (int)values[i].Type;
                e.FindPropertyRelative("Amount").floatValue = values[i].Amount;
            }
        }

        private T Create<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _created.Add(o);
            return o;
        }
    }
}
