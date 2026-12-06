using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 연구 화면 ⑪-2 (R6-10 연구 포인트 수입 측정 준비): 얻기 · 쓰기 길이 출처 · 쓴 곳을 알리고, 보유 값 · Changed는 예전 SetCounts와 같음.
    /// 게임 안 공통 자리 (상자 줍기 · 자동 회수 · 주민 부탁 · 난파선 · 레벨 할인 · 레시피 해금)가 제 출처로 기록되고, 기록을 안 보는 판의 결과는 그대로.
    /// 타이쿤판 자리 (등급 보상 · 중간 등급)는 ResearchPointLedgerTests.Tycoon.cs (main에는 이 파일만).
    /// </summary>
    public partial class ResearchPointLedgerTests
    {
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ModuleData _core, _lab, _complex, _sensor, _eco, _farm;
        private ResearchCategoryData _maintenance, _production;
        private RecipeData _recipe;
        private ResearchExpansionConfig _expansion;
        private ResidentConfig _residents;
        private ExplorationConfig _explore;

        /// <summary>난파선 하나를 위로 내는 신호 (장 틀 없이).</summary>
        private sealed class WreckSignals : IExploreSignals
        {
            public int Round => 0;
            public IReadOnlyList<SiteKind> Kinds { get; } = new List<SiteKind> { SiteKind.Wreck };
            public int DistanceMin => 4;
            public int DistanceMax => 4;
            public IReadOnlyList<Vector3Int> Directions { get; } = new List<Vector3Int> { Vector3Int.up };
            public string RoundName(int round) => "";
        }

        /// <summary>측정 도구처럼 출처별 · 쓴 곳별로 셈.</summary>
        private sealed class Ledger
        {
            public readonly int[] Gained = new int[System.Enum.GetValues(typeof(ResearchPointSource)).Length];
            public readonly int[] Spent = new int[System.Enum.GetValues(typeof(ResearchPointUse)).Length];

            public Ledger(SupplyCrateSystem supply)
            {
                supply.ResearchPointsGained += (s, n) => Gained[(int)s] += n;
                supply.ResearchPointsSpent += (u, n) => Spent[(int)u] += n;
            }
        }

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 10;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 800), R(ResourceType.Water, 800), R(ResourceType.Food, 800), R(ResourceType.Metal, 900));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 1000), R(ResourceType.Water, 1000), R(ResourceType.Food, 1000), R(ResourceType.Metal, 1000));
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0f;
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module("MD_TestCore", so =>
            {
                so.FindProperty("_removable").boolValue = false;
                so.FindProperty("_housingCapacity").intValue = 100;
            });
            _lab = Module("MD_TestLab", so => so.FindProperty("_researchSlots").intValue = 1);
            _complex = Module("MD_TestComplex", so => so.FindProperty("_recipeSlots").intValue = 1);
            _sensor = Module("MD_TestSensor", _ => { });
            _eco = Module("MD_TestEco", _ => { });
            _farm = Module("MD_TestFarm", _ => { });

            // 등급 0 · 1 (인구 50) · 2 (인구 100)
            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 3;
            int[] pops = { 0, 50, 100 };
            for (int i = 0; i < 3; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("_minPopulation").intValue = pops[i];
                list.GetArrayElementAtIndex(i).FindPropertyRelative("_minModules").intValue = 0;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("_unlocks").arraySize = 0;
            }
            g.ApplyModifiedPropertiesWithoutUndo();

            _maintenance = Create<ResearchCategoryData>();
            _maintenance.name = "RC_TestMaintenance";
            _maintenance.EditorSet(ResearchCategory.Maintenance, "유지보수", "repair", new List<ResearchLevel>
            {
                new ResearchLevel { StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 30) }, PowerDemand = 0f, Duration = 60f },
                new ResearchLevel { PowerDemand = 0f, Duration = 60f },
            });
            _production = Create<ResearchCategoryData>();
            _production.name = "RC_TestProduction";
            var levels = new List<ResearchLevel>();
            for (int i = 0; i < 5; i++)
                levels.Add(new ResearchLevel { Duration = 10f, PowerDemand = 0f });
            _production.EditorSet(ResearchCategory.Production, "생산", "production", levels);

            _recipe = Create<RecipeData>();
            _recipe.name = "RC_TestEco";
            var r = new SerializedObject(_recipe);
            r.FindProperty("_result").objectReferenceValue = _eco;
            var ing = r.FindProperty("_ingredients");
            ing.arraySize = 1;
            ing.GetArrayElementAtIndex(0).FindPropertyRelative("Module").objectReferenceValue = _farm;
            ing.GetArrayElementAtIndex(0).FindPropertyRelative("Count").intValue = 1;
            r.FindProperty("_stage").intValue = 1;
            r.FindProperty("_unlockGrade").intValue = 0;
            r.FindProperty("_unlockedByDefault").boolValue = false;
            var cat = r.FindProperty("_researchCategory");
            cat.enumValueIndex = System.Array.IndexOf(cat.enumNames, "Production");
            r.ApplyModifiedPropertiesWithoutUndo();

            _expansion = Create<ResearchExpansionConfig>();
            _expansion.EditorSet(new List<RecipeResearchCost>
            {
                new RecipeResearchCost { StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 150) }, ResearchPoints = 1, PowerDemand = 0f, Duration = 30f },
            }, new List<LinkedResearchData>());

            _residents = Create<ResidentConfig>();
            _residents.EditorSet(new[] { new TraitDefinition(ResidentTrait.Optimist, "Optimist", "", true, 2f, 10f) }, 0f,
                new ModuleData[0], new ModuleData[0], new ModuleData[0], new[] { "엘레나", "라지브", "민서" }, new[] { "박", "첸" });

            _explore = Create<ExplorationConfig>();
            _explore.EditorSet(_sensor, new List<string>());
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        [Test]
        public void GainAndSpend_SameAsOldSetCounts_ReportActualChange()
        {
            // 쌍둥이: 예전 길 (SetCounts 직접) ↔ 새 길 (Gain · Spend) — 보유 · 수리권 · Changed 횟수가 같아야 함
            var oldWay = new SupplyCrateSystem();
            var newWay = new SupplyCrateSystem();
            int oldChanged = 0, newChanged = 0;
            oldWay.Changed += () => oldChanged++;
            newWay.Changed += () => newChanged++;
            var gained = new List<(ResearchPointSource, int)>();
            var spent = new List<(ResearchPointUse, int)>();
            newWay.ResearchPointsGained += (s, n) => gained.Add((s, n));
            newWay.ResearchPointsSpent += (u, n) => spent.Add((u, n));

            int amount = 1;
            foreach (ResearchPointSource s in System.Enum.GetValues(typeof(ResearchPointSource)))
            {
                oldWay.SetCounts(oldWay.ResearchPoints + amount, oldWay.FreeRepairs);
                newWay.GainResearchPoints(amount, s);
                Assert.AreEqual(oldWay.ResearchPoints, newWay.ResearchPoints, s.ToString());
                Assert.AreEqual((s, amount), gained[gained.Count - 1], "출처 · 늘어난 양");
                amount++;
            }

            // 상자 자동 회수: 포인트 + 수리권을 한 번에 (예전 SetCounts 한 번)
            oldWay.SetCounts(oldWay.ResearchPoints + 2, oldWay.FreeRepairs + 1);
            newWay.GainResearchPoints(2, ResearchPointSource.CrateAutoCollect, 1);
            Assert.AreEqual(oldWay.FreeRepairs, newWay.FreeRepairs);
            // 수리권만 (포인트 0): 값 · Changed는 예전 그대로, 포인트 기록은 없음
            int records = gained.Count;
            oldWay.SetCounts(oldWay.ResearchPoints, oldWay.FreeRepairs + 1);
            newWay.GainResearchPoints(0, ResearchPointSource.CrateAutoCollect, 1);
            Assert.AreEqual(records, gained.Count, "늘지 않으면 기록 없음");
            Assert.AreEqual(oldWay.FreeRepairs, newWay.FreeRepairs);

            foreach (ResearchPointUse u in System.Enum.GetValues(typeof(ResearchPointUse)))
            {
                oldWay.SetCounts(oldWay.ResearchPoints - 1, oldWay.FreeRepairs);
                newWay.SpendResearchPoints(1, u);
                Assert.AreEqual(oldWay.ResearchPoints, newWay.ResearchPoints, u.ToString());
                Assert.AreEqual((u, 1), spent[spent.Count - 1]);
            }
            // 레시피 비용 0: 예전처럼 SetCounts는 불리고 (Changed) 기록은 없음
            records = spent.Count;
            oldWay.SetCounts(oldWay.ResearchPoints - 0, oldWay.FreeRepairs);
            newWay.SpendResearchPoints(0, ResearchPointUse.RecipeUnlock);
            Assert.AreEqual(records, spent.Count);
            // 가진 것보다 많이: 0에서 멈추고 실제로 줄어든 만큼만 기록
            int held = newWay.ResearchPoints;
            oldWay.SetCounts(oldWay.ResearchPoints - (held + 5), oldWay.FreeRepairs);
            newWay.SpendResearchPoints(held + 5, ResearchPointUse.Other);
            Assert.AreEqual(0, newWay.ResearchPoints);
            Assert.AreEqual(oldWay.ResearchPoints, newWay.ResearchPoints);
            Assert.AreEqual((ResearchPointUse.Other, held), spent[spent.Count - 1]);
            Assert.AreEqual(oldChanged, newChanged, "Changed 횟수도 예전 그대로");

            // SetCounts 직접 (세이브 복원 · 시험) = 기록 없음
            int g0 = gained.Count, s0 = spent.Count;
            newWay.SetCounts(9, 0);
            newWay.SetCounts(2, 0);
            Assert.AreEqual(g0, gained.Count);
            Assert.AreEqual(s0, spent.Count);
        }

        [Test]
        public void GameSites_RecordTheirSource_ValuesAsBefore()
        {
            var (sim, ex) = Sim();
            var ledger = new Ledger(sim.Supply);
            Play(sim, ex);

            int crate = _config.CrateResearchPoints, wreck = _explore.WreckResearchPoints;
            Assert.AreEqual(crate, ledger.Gained[(int)ResearchPointSource.Crate], "상자 줍기");
            Assert.AreEqual(crate, ledger.Gained[(int)ResearchPointSource.CrateAutoCollect], "자동 회수 (수리권 상자는 포인트 기록 없음)");
            Assert.AreEqual(1, ledger.Gained[(int)ResearchPointSource.ResidentRequest], "주민 부탁 (확률 밖은 0)");
            Assert.AreEqual(wreck, ledger.Gained[(int)ResearchPointSource.Wreck], "난파선");
            Assert.AreEqual(0, ledger.Gained[(int)ResearchPointSource.Other]);
            Assert.AreEqual(1, ledger.Spent[(int)ResearchPointUse.LevelDiscount], "레벨 연구 할인");
            Assert.AreEqual(1, ledger.Spent[(int)ResearchPointUse.RecipeUnlock], "레시피 해금 비용 1");
            Assert.AreEqual(0, ledger.Spent[(int)ResearchPointUse.Other]);
            // 예전 SetCounts 식으로 셈한 보유: 상자 + 회수 + 부탁 + 난파선 - 할인 - 레시피
            Assert.AreEqual(crate + crate + 1 + wreck - 1 - 1, sim.Supply.ResearchPoints);
            Assert.AreEqual(1, sim.Supply.FreeRepairs, "수리권 상자 자동 회수");
        }

        [Test]
        public void Unwatched_RunMatchesWatched()
        {
            // 기록을 듣는 판과 안 듣는 판이 같은 순서로 같은 결과 (값 · 순서 · 난수 그대로)
            var (watched, exA) = Sim();
            new Ledger(watched.Supply);
            var (plain, exB) = Sim();
            Assert.AreEqual(Play(plain, exB), Play(watched, exA));
        }

        /// <summary>공통 출처를 모두 한 번씩 거치는 순서. 반환 = 끝 상태 요약 (비교용).</summary>
        private string Play(StationSimulation sim, ExplorationSystem ex)
        {
            // 상자 줍기 (특별 = 연구 포인트)
            sim.Supply.Spawn(sim.Grid, sim.Connectivity.IsActive, sim.Core, _config, 1f, () => 0f);
            SupplyCrate special = null;
            foreach (var c in sim.Supply.Crates)
                if (c.IsSpecial)
                    special = c;
            Assert.AreEqual(CrateBonus.ResearchPoints, special.Bonus);
            Assert.IsTrue(sim.TryPickupCrate(special.Id, out _));
            // 자동 회수: 연구 포인트 상자 → 수리권 상자
            sim.Supply.AutoCollectRate = 0.5f;
            sim.Supply.Spawn(sim.Grid, sim.Connectivity.IsActive, sim.Core, _config, 1f, () => 0f);
            Assert.IsNotNull(sim.AutoCollectCrates());
            sim.Supply.Spawn(sim.Grid, sim.Connectivity.IsActive, sim.Core, _config, 1f, () => 0.4f);
            Assert.AreEqual(CrateBonus.FreeRepair, sim.Supply.Crates[0].Bonus);
            Assert.IsNotNull(sim.AutoCollectCrates());
            // 주민 부탁: 확률 밖 · 안
            var resident = sim.Residents.Residents[0];
            Assert.IsTrue(sim.CompleteResidentRequest(resident, out _, roll01: 0.99f));
            Assert.IsTrue(sim.CompleteResidentRequest(resident, out _, roll01: 0f));
            // 난파선
            ex.Signals = new WreckSignals();
            sim.Tick(1f);
            Assert.AreEqual(1, ex.Sites.Count);
            var site = ex.Sites[0];
            site.Revealed = true;
            ex.ReachRule = _ => true;
            sim.Tick(1f);
            Assert.IsTrue(site.Reached);
            // 레벨 연구 할인 · 레시피 해금
            Assert.AreEqual(ResearchStartResult.Ok, sim.TryStartResearch(_maintenance, usePoint: true));
            sim.Research.SetLevel(_production, 5);
            Assert.AreEqual(ExpansionStartResult.Ok, sim.ResearchExpansion.TryStart(_recipe));
            var inv = CultureInfo.InvariantCulture;
            return $"{sim.Supply.ResearchPoints}/{sim.Supply.FreeRepairs}/{sim.Supply.Crates.Count}"
                   + $"/{sim.Resources.GetStock(ResourceType.Metal).ToString("0.###", inv)}/{sim.Population.Satisfaction.ToString("0.###", inv)}"
                   + $"/{ex.Fragments}/{sim.Research.GetLevel(_maintenance)}/{sim.ResearchExpansion.RecipeProjects.Count}";
        }

        private (StationSimulation, ExplorationSystem) Sim()
        {
            var rng = new System.Random(7);
            var sim = new StationSimulation(new StationSimulationSettings
            {
                Balance = _config,
                Grades = _grades,
                CoreModule = _core,
                Events = new List<GameEventData>(),
                Random01 = () => 0.5f,
                HazardRandom01 = () => 0.99f,
                Residents = _residents,
                ResidentRandom01 = () => (float)rng.NextDouble(),
                ResearchCategories = new List<ResearchCategoryData> { _maintenance, _production },
                Recipes = new List<RecipeData> { _recipe },
                ResearchExpansion = _expansion,
                CrateSeed = 11,
            });
            var ex = sim.AddSystem(new ExplorationSystem(_explore, () => 0.5f), TickStepNames.Population);
            Place(sim, _lab, Vector3Int.left);
            Place(sim, _complex, Vector3Int.back);
            Place(sim, _sensor, Vector3Int.right);
            return (sim, ex);
        }

        private static void Place(StationSimulation sim, ModuleData data, Vector3Int at)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, at, 0, out _));
        }

        private ModuleData Module(string name, System.Action<SerializedObject> setup)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = true;
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            setup(so);
            so.ApplyModifiedPropertiesWithoutUndo();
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
