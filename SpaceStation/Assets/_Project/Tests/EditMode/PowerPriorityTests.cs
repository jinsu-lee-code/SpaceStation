using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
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
    /// 연구 화면 ⑩-4 전력 배분 우선순위 (docs/DESIGN_research_screen.md 2-6 · 4장 ⑩, 2026-11-30):
    /// 끈 상태 = 그대로 (등급 없음 · 등급 엶 + 고르게 낮춤 · 차례만 바꿈 · 부하 분산만 익힘 = 같은 시계열 · 세이브 칸 없음) · 자원 틱 고리 (꺼짐 = 부르지 않음 · 안 끄면 같은 값) ·
    /// 차례대로 끄기 (분류 차례 · 같은 분류는 나중에 지은 것부터 · 끄지 않는 것 · 남은 모듈 제 효율) · 다시 켜기 여유 (깜빡거리지 않음) · 부하 분산 (미리 끔 · 배터리 남김 · 떨어지는 추세) ·
    /// 판정 순수 값 · 세이브 왕복 · 열림 (등급 · 다리) · 카드 글.
    /// 판 전용 값 (타이쿤 등급 = 중형)은 <c>LinkedResearchTycoonTests</c>.
    /// </summary>
    public class PowerPriorityTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ModuleData _core, _gen, _battery, _bigBattery, _o2, _ind, _def, _life;
        private List<BridgeResearchData> _bridges;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 0;
            b.FindProperty("_startingSatisfaction").floatValue = 70f;
            b.FindProperty("_minPowerEfficiency").floatValue = 0f;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 500), R(ResourceType.Water, 500), R(ResourceType.Food, 500), R(ResourceType.Metal, 500));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 5000), R(ResourceType.Water, 5000), R(ResourceType.Food, 5000), R(ResourceType.Metal, 5000));
            b.FindProperty("_consumptionPerResident").arraySize = 0;
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.FindProperty("_heatMinGrade").intValue = 99;
            b.FindProperty("_destroyAfterSeconds").floatValue = 100000f;
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0f;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module("MD_TestCore", ModuleCategory.Industry, removable: false);
            _gen = Module("MD_TestGen", ModuleCategory.Power, production: new[] { R(ResourceType.Power, 10f) });
            _battery = Module("MD_TestBattery", ModuleCategory.Power, battery: 100f, rate: 5f);
            _bigBattery = Module("MD_TestBigBattery", ModuleCategory.Power, battery: 100f, rate: 10f);
            _o2 = Module("MD_TestOxygen", ModuleCategory.Power, production: new[] { R(ResourceType.Oxygen, 1f) }, consumption: new[] { R(ResourceType.Power, 3f) });
            _ind = Module("MD_TestIndustry", ModuleCategory.Industry, consumption: new[] { R(ResourceType.Power, 4f) });
            _def = Module("MD_TestDefense", ModuleCategory.Defense, consumption: new[] { R(ResourceType.Power, 3f) });
            _life = Module("MD_TestLife", ModuleCategory.Life, consumption: new[] { R(ResourceType.Power, 2f) });

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minPopulation").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minModules").intValue = 0;
            var unlocks = list.GetArrayElementAtIndex(0).FindPropertyRelative("_unlocks"); // 세이브 복원이 모듈을 찾는 목록
            var all = new[] { _gen, _battery, _bigBattery, _o2, _ind, _def, _life };
            unlocks.arraySize = all.Length;
            for (int i = 0; i < all.Length; i++)
                unlocks.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
            g.ApplyModifiedPropertiesWithoutUndo();

            _bridges = BridgeResearchSetup.CreateInMemory(); // 메뉴가 굽는 것과 같은 7개 (저장하지 않음)
            _created.AddRange(_bridges);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null)
                    Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- 끈 상태 ----------------

        [Test]
        public void Off_SameTimeseries_NoSaveState()
        {
            // 설계 4장 ⑩ "끈 상태 봇 그대로"의 EditMode판: 같은 정거장 · 같은 발전 변화 (충전 → 모자람 → 더 모자람 → 회복)를
            // (가) 등급 없음 / (나) 무료 몫 등급 엶 (고르게 낮춤 = 기본) / (다) 차례만 바꿈 / (라) 부하 분산만 익힘 — 시계열이 글자 하나까지 같아야 함
            string baseline = Run(Expansion(-1, false), null, null, out var baseSim);
            Assert.AreEqual(baseline, Run(Expansion(-1, false), null, null, out _), "결정적");
            Assert.AreEqual(baseline, Run(Expansion(0, false), null, null, out var freeSim), "무료 몫 등급만 열림 = 고르기 전엔 그대로");
            Assert.AreEqual(baseline, Run(Expansion(0, false), p => p.Move(ModuleCategory.Defense, -1), null, out _), "차례만 바꿈 (고르게 낮춤) = 그대로");
            string withBridges = Run(Expansion(-1, true), null, null, out _);
            Assert.AreEqual(withBridges, Run(Expansion(-1, true), null, sim => sim.ResearchExpansion.SetStage(Bridge("BR_LoadBalancing"), 1), out var learnedSim),
                "부하 분산만 익힘 (차례대로 끄기를 고르지 않음) = 그대로");
            Assert.IsTrue(learnedSim.Effects.PowerPriorityAuto, "다리 값은 켜짐");
            StringAssert.Contains(" 0.625", baseline, "시나리오에 전력 부족이 있음 (고르게 낮춤 = 효율 62.5%)");
            Assert.AreNotEqual(baseline, Run(Expansion(0, false), p => p.Mode = PowerShedMode.Ordered, null, out var orderedSim), "차례대로 끄기를 고르면 달라짐 (시나리오가 끄기를 탐)");
            Assert.IsTrue(orderedSim.PowerPriority.Active);

            foreach (var sim in new[] { baseSim, freeSim, learnedSim })
            {
                Assert.AreEqual(0, sim.PowerPriority.ShedCount, "고르게 낮춤 = 꺼 둔 모듈 없음");
                foreach (var s in StationStateSerializer.Capture(sim).Systems)
                    Assert.AreNotEqual(PowerPrioritySystem.SystemKey, s.Key, "기본이면 저장 칸 없음 (전과 같은 세이브)");
            }
            Assert.AreEqual(JsonUtility.ToJson(StationStateSerializer.Capture(baseSim)), JsonUtility.ToJson(StationStateSerializer.Capture(freeSim)), "세이브 글자 그대로");

            var bare = Sim(null);
            Assert.IsNull(bare.PowerPriority, "연구 확장 설정이 없는 판 = 시스템 없음");
            Assert.IsNull(bare.Resources.PowerShedding);
            Assert.IsFalse(bare.IsPowerShed(bare.Core));
        }

        [Test]
        public void ResourceHook_OffNotCalled_NoShedSameValues_ShedZeroesModule()
        {
            var modules = new List<ModuleData> { _gen, _o2, _ind, _ind };
            var plain = new ResourceSimulation(_config);
            plain.Tick(modules, 1f);
            Assert.AreEqual(10f / 11f, plain.PowerEfficiency, Eps, "지금 = 모두 함께 효율 저하");

            var off = new FakeShedder { Active = false };
            var a = new ResourceSimulation(_config) { PowerShedding = off };
            a.Tick(modules, 1f);
            Assert.AreEqual(0, off.Calls, "꺼짐 = 부르지 않음");
            var none = new FakeShedder { Active = true };
            var c = new ResourceSimulation(_config) { PowerShedding = none };
            c.Tick(modules, 1f);
            Assert.AreEqual(1, none.Calls);
            foreach (var r in new[] { a, c })
            {
                Assert.AreEqual(plain.PowerEfficiency, r.PowerEfficiency, "안 끄면 같은 값");
                Assert.AreEqual(plain.PowerDemand, r.PowerDemand);
                Assert.AreEqual(plain.GetStock(ResourceType.Oxygen), r.GetStock(ResourceType.Oxygen));
            }
            Assert.AreEqual(10f, none.Last.Supply, Eps, "발전");
            Assert.AreEqual(1f, none.Last.DemandScale, Eps);
            Assert.AreEqual(1f, none.Last.Dt, Eps);
            Assert.AreEqual(new[] { 0f, 3f, 4f, 4f }, none.Demands.ToArray(), "모듈별 전력 수요 (발전은 0)");

            var one = new FakeShedder { Active = true, ShedIndex = 3 };
            var d = new ResourceSimulation(_config) { PowerShedding = one };
            d.Tick(modules, 1f);
            Assert.AreEqual(7f, d.PowerDemand, Eps, "끈 모듈 수요 빠짐");
            Assert.AreEqual(1f, d.PowerEfficiency, Eps, "남은 모듈 = 제 효율");
            Assert.AreEqual(1f, d.GetProduction(ResourceType.Oxygen), Eps, "생명 유지 = 제 생산");
            Assert.AreEqual(0, d.StoppedModuleCount, "입력 부족 정지 수에는 안 셈");
        }

        // ---------------- 차례대로 끄기 ----------------

        [Test]
        public void Ordered_ShedsByCategoryOrder_RestRunsFull()
        {
            var even = Sim(Expansion(0, false));
            Build(even, _battery);
            even.Tick(0f);
            even.Tick(1f);
            Assert.AreEqual(0.625f, even.Resources.PowerEfficiency, Eps, "고르게 낮춤 = 10 / 16");
            Assert.AreEqual(0.625f, even.Resources.GetProduction(ResourceType.Oxygen), Eps);

            var sim = Sim(Expansion(0, false));
            var m = Build(sim, _battery);
            var p = sim.PowerPriority;
            Assert.IsTrue(p.Unlocked && !p.Active, "등급 = 열림, 고르기 전 = 꺼짐");
            p.Mode = PowerShedMode.Ordered;
            sim.Tick(0f);
            sim.Tick(1f);
            Assert.IsTrue(sim.IsPowerShed(m.Ind1) && sim.IsPowerShed(m.Ind2), "산업 (1번) 둘을 끔 (16 → 12 → 8 ≤ 발전 10)");
            foreach (var keep in new[] { m.Def, m.Life, m.O2, m.Gen, m.Battery, sim.Core })
                Assert.IsFalse(sim.IsPowerShed(keep), keep.Data.name);
            Assert.AreEqual(2, p.ShedCount);
            Assert.AreEqual(8f, p.ShedPower, Eps, "아낀 전력");
            Assert.AreEqual(8f, sim.Resources.PowerDemand, Eps);
            Assert.AreEqual(1f, sim.Resources.PowerEfficiency, Eps, "남은 모듈 = 제 효율");
            Assert.AreEqual(1f, sim.Resources.GetProduction(ResourceType.Oxygen), Eps, "생명 유지 = 제 생산");
            Assert.AreEqual(0f, sim.GetModuleEfficiency(m.Ind1), Eps, "꺼짐 = 효율 0");
            Assert.AreEqual(0, sim.Resources.StoppedModuleCount, "입력 부족 정지 수에는 안 셈");
            Assert.IsTrue(sim.IsRunning(m.Ind1), "가동 판정 (연결)은 그대로");
            Assert.AreEqual(SpaceStation.Building.ModulePowerLook.Off, SpaceStation.Building.ModuleView.PowerLookOf(sim, m.Ind1), "3D = 멈춤과 같은 모습 (정보 창 글로 구분)");
            Assert.AreEqual(SpaceStation.Building.ModulePowerLook.On, SpaceStation.Building.ModuleView.PowerLookOf(sim, m.Def));
            Assert.AreEqual("산업 2곳", p.ShedSummary());
            StringAssert.Contains("꺼짐 · 전력 배분", PowerPriorityUi.InfoLine(sim, m.Ind1));
            StringAssert.Contains("1번 산업", PowerPriorityUi.InfoLine(sim, m.Ind1));
            Assert.AreEqual("끔 2", PowerPriorityUi.ChipText(p));
            StringAssert.Contains("산업 2곳", PowerPriorityUi.StatusLine(sim));

            p.Mode = PowerShedMode.Even;
            Assert.AreEqual(0, p.ShedCount, "고르게 낮춤으로 바꾸면 바로 모두 켬");
            Assert.IsFalse(sim.IsPowerShed(m.Ind1));
            sim.Tick(1f);
            Assert.AreEqual(16f, sim.Resources.PowerDemand, Eps, "다시 지금 그대로");
        }

        [Test]
        public void Order_Move_DefenseFirst_ThenNewestIndustry()
        {
            var sim = Sim(Expansion(0, false));
            var m = Build(sim, _battery);
            var p = sim.PowerPriority;
            Assert.IsTrue(p.Move(ModuleCategory.Defense, -1), "방어를 한 칸 앞으로");
            CollectionAssert.AreEqual(new[] { ModuleCategory.Defense, ModuleCategory.Industry, ModuleCategory.Life, ModuleCategory.Power }, p.Order);
            Assert.IsFalse(p.Move(ModuleCategory.Defense, -1), "맨 앞은 더 못 감");
            Assert.IsFalse(p.Move(ModuleCategory.Power, 1), "맨 뒤는 더 못 감");
            p.Mode = PowerShedMode.Ordered;
            sim.Tick(0f);
            sim.Tick(1f);
            Assert.IsTrue(sim.IsPowerShed(m.Def), "방어 (1번) 먼저");
            Assert.IsTrue(sim.IsPowerShed(m.Ind2), "다음 산업 — 나중에 지은 것부터");
            Assert.IsFalse(sim.IsPowerShed(m.Ind1), "16 − 3 − 4 = 9 ≤ 10 → 먼저 지은 산업은 켜 둠");
            Assert.AreEqual(9f, sim.Resources.PowerDemand, Eps);
        }

        [Test]
        public void Protected_NeverShed_EvenAtZeroSupply()
        {
            Assert.IsTrue(PowerPriority.IsProtected(_o2, false), "생명 유지 (산소)");
            Assert.IsTrue(PowerPriority.IsProtected(_gen, false), "발전");
            Assert.IsTrue(PowerPriority.IsProtected(_battery, false), "배터리");
            Assert.IsTrue(PowerPriority.IsProtected(_core, false), "철거 못 하는 모듈");
            Assert.IsTrue(PowerPriority.IsProtected(_ind, true), "코어");
            Assert.IsFalse(PowerPriority.IsProtected(_ind, false));
            Assert.IsFalse(PowerPriority.IsProtected(_life, false));

            var sim = Sim(Expansion(0, false));
            var m = Build(sim, _battery);
            sim.PowerPriority.Mode = PowerShedMode.Ordered;
            sim.Resources.PowerSupplyMultiplier = 0f;
            sim.Tick(0f);
            sim.Tick(1f);
            Assert.AreEqual(4, sim.PowerPriority.ShedCount, "끌 수 있는 넷 모두");
            foreach (var keep in new[] { m.O2, m.Gen, m.Battery, sim.Core })
                Assert.IsFalse(sim.IsPowerShed(keep), keep.Data.name + " = 끄지 않음");
            Assert.AreEqual(3f, sim.Resources.PowerDemand, Eps, "남은 수요 = 생명 유지");
            Assert.AreEqual(0f, sim.Resources.PowerEfficiency, Eps, "남은 모듈은 지금 규칙 그대로 (남은 전력으로 효율)");
        }

        [Test]
        public void Restore_WaitsForBatteryHold_NoFlicker()
        {
            // 발전 10 · 끄지 않는 수요 8 (산소 3 · 방어 3 · 생활 2) + 산업 4 · 4 · 배터리 100 (초당 5):
            // 산업 둘을 끄면 남는 2로 충전 → 배터리가 산업 하나 (수요 12 × 1.05 − 10 = 2.6)를 30초 버틸 때 (78) 다시 켬 → 다 쓰면 다시 끔 = 약 78초 주기
            var sim = Sim(Expansion(0, false));
            var m = Build(sim, _battery);
            sim.PowerPriority.Mode = PowerShedMode.Ordered;
            sim.Tick(0f);
            int flips = 0, onTicks = 0;
            bool was = sim.IsPowerShed(m.Ind1);
            for (int t = 0; t < 200; t++)
            {
                sim.Tick(1f);
                bool now = sim.IsPowerShed(m.Ind1);
                if (now != was)
                    flips++;
                if (!now)
                    onTicks++;
                was = now;
                Assert.IsTrue(sim.IsPowerShed(m.Ind2), $"t {t}: 둘 다 켜면 방전 속도 (5)를 넘음 — 늘 꺼짐");
                Assert.AreEqual(1f, sim.Resources.GetProduction(ResourceType.Oxygen), Eps, $"t {t}: 생명 유지는 늘 제 생산");
            }
            Assert.That(flips, Is.InRange(3, 7), "다시 켜기 여유 = 몇십 초 주기 (깜빡거리지 않음)");
            Assert.That(onTicks, Is.InRange(60, 140), "배터리에 모은 만큼은 켜서 씀");
        }

        // ---------------- 부하 분산 (미리 끄기) ----------------

        [Test]
        public void Predictive_ShedsEarly_KeepsBatteryReserve()
        {
            var reactive = Phase(learned: false, out var reactiveFirst, out float reactiveMin);
            var predictive = Phase(learned: true, out var predictiveFirst, out float predictiveMin);
            Assert.IsTrue(predictive.PowerPriority.Predictive && !reactive.PowerPriority.Predictive);
            Assert.AreEqual(0, reactiveFirst, "다리 전 = 배터리로 버티는 동안 안 끔");
            Assert.AreEqual(2, predictiveFirst, "부하 분산 = 발전이 떨어지는 추세 → 산업 둘을 미리 끔");
            Assert.Less(reactiveMin, 10f, "다리 전 = 배터리를 거의 다 씀");
            Assert.GreaterOrEqual(predictiveMin, 10f - 0.01f, "부하 분산 = 저장량 10%를 남김");
        }

        /// <summary>발전 ×2로 30초 충전 → 발전 ×1 (수요 16 · 발전 10 · 배터리 초당 10)로 60초. 모자람 첫 틱의 꺼짐 수 · 그동안 가장 낮은 배터리.</summary>
        private StationSimulation Phase(bool learned, out int firstShed, out float minBattery)
        {
            var sim = Sim(Expansion(0, true));
            Build(sim, _bigBattery);
            if (learned)
                sim.ResearchExpansion.SetStage(Bridge("BR_LoadBalancing"), 1);
            sim.PowerPriority.Mode = PowerShedMode.Ordered;
            sim.Resources.PowerSupplyMultiplier = 2f;
            sim.Tick(0f);
            for (int t = 0; t < 30; t++)
                sim.Tick(1f);
            Assert.AreEqual(100f, sim.Resources.BatteryCharge, Eps, "충전 끝");
            Assert.AreEqual(0, sim.PowerPriority.ShedCount, "넉넉할 때 = 안 끔");
            sim.Resources.PowerSupplyMultiplier = 1f;
            firstShed = -1;
            minBattery = float.MaxValue;
            for (int t = 0; t < 60; t++)
            {
                sim.Tick(1f);
                if (firstShed < 0)
                    firstShed = sim.PowerPriority.ShedCount;
                minBattery = Math.Min(minBattery, sim.Resources.BatteryCharge);
                Assert.AreEqual(1f, sim.Resources.PowerEfficiency, Eps, $"t {t}: 남은 모듈 = 제 효율");
            }
            return sim;
        }

        // ---------------- 판정 (순수) ----------------

        [Test]
        public void Planner_ShedInOrder_RestoreAfterHold()
        {
            var t = PowerShedTuning.Default;
            var b = Budget(supply: 10f, charge: 0f, rate: 5f);
            Assert.IsFalse(PowerPriority.Covers(b, 16f, 1f, 0f, 0f, 0f), "16 > 10 + 방전 5");
            Assert.IsFalse(PowerPriority.Covers(b, 12f, 1f, 0f, 0f, 0f), "빈 배터리");
            Assert.IsTrue(PowerPriority.Covers(b, 8f, 1f, 0f, 0f, 0f));

            var list = Entries(4f, 4f, 3f, 2f); // 차례대로: 산업 · 산업 · 방어 · 생활
            PowerPriority.Plan(b, 16f, list, false, 0f, t);
            CollectionAssert.AreEqual(new[] { true, true, false, false }, Flags(list), "모자라는 만큼만 차례대로");

            PowerPriority.Plan(Budget(10f, 77f, 5f), 16f, list, false, 0f, t);
            CollectionAssert.AreEqual(new[] { true, true, false, false }, Flags(list), "77 < 2.6 × 30 = 아직");
            PowerPriority.Plan(Budget(10f, 78f, 5f), 16f, list, false, 0f, t);
            CollectionAssert.AreEqual(new[] { true, false, false, false }, Flags(list), "78 = 늦게 끈 것부터 하나 다시 켬 (16은 방전 속도를 넘어 그대로)");
            PowerPriority.Plan(Budget(10f, 78f, 5f), 16f, list, false, 0f, t);
            CollectionAssert.AreEqual(new[] { true, false, false, false }, Flags(list), "그대로");
            PowerPriority.Plan(Budget(10f, 1f, 5f), 16f, list, false, 0f, t);
            CollectionAssert.AreEqual(new[] { true, true, false, false }, Flags(list), "배터리를 다 쓰면 다시 끔");
        }

        [Test]
        public void Planner_Predictive_ReserveAndFallingTrend()
        {
            var t = PowerShedTuning.Default; // 20초 · 남김 10%
            var b = Budget(supply: 10f, charge: 50f, rate: 10f);
            var list = Entries(4f, 4f);
            PowerPriority.Plan(b, 16f, list, false, 0f, t);
            CollectionAssert.AreEqual(new[] { false, false }, Flags(list), "다리 전 = 지금 버티면 안 끔");
            PowerPriority.Plan(b, 16f, list, true, 0f, t);
            CollectionAssert.AreEqual(new[] { true, false }, Flags(list), "20초 동안 (50 − 10) / 20 = 2까지만 → 하나 미리 끔");

            var flat = Budget(supply: 10f, charge: 0f, rate: 10f);
            flat.BatteryCapacity = 0f;
            var one = Entries(4f);
            PowerPriority.Plan(flat, 10f, one, true, 0.5f, t);
            Assert.IsFalse(one[0].Shed, "오르는 추세는 믿지 않음 = 지금 버티면 그대로");
            PowerPriority.Plan(flat, 10f, one, true, -0.5f, t);
            Assert.IsTrue(one[0].Shed, "떨어지는 추세 (20초 뒤 발전 0) → 미리 끔");
            one = Entries(4f);
            PowerPriority.Plan(flat, 10f, one, false, -0.5f, t);
            Assert.IsFalse(one[0].Shed, "다리 전 = 추세를 보지 않음");
        }

        [Test]
        public void Planner_RestoreIsStricterThanKeep_Random()
        {
            // 다시 켤 수 있으면 다음 판단에서도 켜 둠 (같은 형편) — 깜빡거리지 않는 바탕
            var rng = new System.Random(410);
            var t = PowerShedTuning.Default;
            for (int i = 0; i < 2000; i++)
            {
                var b = new PowerBudget
                {
                    Supply = rng.Next(0, 31),
                    OnDemandMax = rng.Next(0, 3) == 0 ? rng.Next(0, 6) : 0f,
                    BatteryCharge = (float)(rng.NextDouble() * 100.0),
                    BatteryCapacity = 100f,
                    BatteryRate = rng.Next(0, 11),
                    DemandScale = 1f,
                    Dt = 1f,
                };
                float demand = (float)(rng.NextDouble() * 40.0);
                float slope = (float)(rng.NextDouble() * 2.0 - 1.0);
                foreach (bool predictive in new[] { false, true })
                {
                    if (PowerPriority.FitsRestore(b, demand, predictive, slope, t))
                        Assert.IsTrue(PowerPriority.FitsNow(b, demand, predictive, slope, t), $"#{i} 예측 {predictive}");
                }
            }
        }

        // ---------------- 열림 · 세이브 · 글 ----------------

        [Test]
        public void Unlock_ByGradeOrBridge()
        {
            var locked = Sim(Expansion(-1, true));
            var m = Build(locked, _battery);
            var p = locked.PowerPriority;
            Assert.IsFalse(p.Unlocked, "등급 없음 · 다리 전 = 잠김");
            Assert.IsFalse(PowerPriorityUi.CanOpen(locked));
            Assert.AreEqual(string.Empty, PowerPriorityUi.PowerHoverTail(locked), "전력 줄 설명 그대로");
            p.Mode = PowerShedMode.Ordered;
            Assert.IsFalse(p.Active, "잠겨 있으면 골라도 돌지 않음");
            locked.Tick(0f);
            locked.Tick(1f);
            Assert.AreEqual(0, p.ShedCount);

            locked.ResearchExpansion.SetStage(Bridge("BR_LoadBalancing"), 1);
            Assert.IsTrue(p.Researched && p.Unlocked && !p.FreeUnlocked, "부하 분산 1차 = 등급 전이라도 열림");
            Assert.IsTrue(p.Active && p.Predictive);
            locked.Tick(1f);
            Assert.IsTrue(locked.IsPowerShed(m.Ind2));
            StringAssert.Contains("부하 분산", PowerPriorityUi.AutoLine(p));
            StringAssert.Contains("20초", PowerPriorityUi.AutoLine(p), "판 데이터 값");

            var free = Sim(Expansion(0, false));
            Assert.IsTrue(free.PowerPriority.FreeUnlocked && !free.PowerPriority.Researched);
            StringAssert.Contains("눌러서 끄는 차례", PowerPriorityUi.PowerHoverTail(free));
            StringAssert.Contains("익히면", PowerPriorityUi.AutoLine(free.PowerPriority), "다리 전 = 얻는 법");
        }

        [Test]
        public void Save_RoundTrip_ModeOrderShed()
        {
            var sim = Sim(Expansion(0, false));
            Build(sim, _battery);
            var p = sim.PowerPriority;
            Assert.IsNull(p.Capture(_ => 0), "기본 = 저장 칸 없음");
            p.Move(ModuleCategory.Life, -1); // 산업 · 방어 · 생활 → 산업 · 생활 · 방어
            p.Mode = PowerShedMode.Ordered;
            sim.Tick(0f);
            sim.Tick(1f);
            Assert.IsTrue(sim.IsPowerShed(At(sim, 4)) && sim.IsPowerShed(At(sim, 5)));
            string json = JsonUtility.ToJson(StationStateSerializer.Capture(sim));

            var copy = Sim(Expansion(0, false));
            Assert.AreEqual(0, StationStateSerializer.Restore(copy, JsonUtility.FromJson<StationState>(json)), "빠진 항목 없음");
            var q = copy.PowerPriority;
            Assert.AreEqual(PowerShedMode.Ordered, q.Mode);
            CollectionAssert.AreEqual(p.Order, q.Order);
            Assert.IsTrue(copy.IsPowerShed(At(copy, 4)) && copy.IsPowerShed(At(copy, 5)), "꺼 둔 모듈 그대로 (불러온 0초 틱 뒤에도)");
            Assert.IsFalse(copy.IsPowerShed(At(copy, 6)));

            var old = Sim(Expansion(0, false));
            var state = JsonUtility.FromJson<StationState>(json);
            state.Systems.RemoveAll(s => s.Key == PowerPrioritySystem.SystemKey);
            Assert.AreEqual(0, StationStateSerializer.Restore(old, state));
            Assert.AreEqual(PowerShedMode.Even, old.PowerPriority.Mode, "옛 세이브 = 고르게 낮춤 (지금 그대로)");
            Assert.IsTrue(old.PowerPriority.OrderIsDefault);
            Assert.AreEqual(0, old.PowerPriority.ShedCount);
        }

        [Test]
        public void CardText_FontSafe_ShapeNotColor()
        {
            var sim = Sim(Expansion(0, false));
            Build(sim, _battery);
            var p = sim.PowerPriority;
            Assert.GreaterOrEqual(PowerPriorityCard.MinFont, 13f, "카드 글자 최소 13 px");
            StringAssert.Contains("■", PowerPriorityUi.ModeButton(PowerShedMode.Ordered, true));
            StringAssert.Contains("<b>", PowerPriorityUi.ModeButton(PowerShedMode.Ordered, true), "고른 것 = 모양 + 굵게 (색만으로 X)");
            StringAssert.Contains("□", PowerPriorityUi.ModeButton(PowerShedMode.Even, false));
            StringAssert.Contains("산업", PowerPriorityUi.RowText(p, 0));
            StringAssert.Contains("2곳 · 전력 8", PowerPriorityUi.RowText(p, 0), "산업 = 끌 수 있는 둘 · 4 + 4");
            StringAssert.Contains("끌 모듈 없음", PowerPriorityUi.RowText(p, 3), "생산 = 생명 유지 · 발전 · 배터리뿐");
            var texts = new List<string>
            {
                PowerPriorityUi.Title, PowerPriorityUi.ProtectedLine, PowerPriorityUi.CloseText, PowerPriorityUi.ModeHint(PowerShedMode.Even), PowerPriorityUi.ModeHint(PowerShedMode.Ordered),
                PowerPriorityUi.OrderHead(PowerShedMode.Even), PowerPriorityUi.OrderHead(PowerShedMode.Ordered), PowerPriorityUi.AutoLine(p), PowerPriorityUi.StatusLine(sim),
                PowerPriorityUi.PowerHoverTail(sim), PowerPriorityUi.ChipHover(sim),
            };
            for (int i = 0; i < 4; i++)
                texts.Add(PowerPriorityUi.RowText(p, i));
            foreach (var s in texts)
                Assert.IsFalse(s.Contains("—") || s.Contains(" "), "글꼴에 없는 글자: " + s);

            // 부하 분산 1차 카드 글: "끄는 순서 자동"이 생겨 "(준비 중)"을 뗌 (메뉴 · 구운 에셋 같은 글)
            string menu = Bridge("BR_LoadBalancing").GetTier(1).Description;
            StringAssert.Contains("끄는 순서 자동", menu);
            StringAssert.DoesNotContain("준비 중", menu);
            var asset = AssetDatabase.LoadAssetAtPath<BridgeResearchData>("Assets/_Project/Data/Research/BR_LoadBalancing.asset");
            if (asset != null)
                Assert.AreEqual(menu, asset.GetTier(1).Description, "구운 에셋 = 메뉴 글");
        }

        // ---------------- 도우미 ----------------

        private sealed class FakeShedder : IPowerShedder
        {
            public bool Active { get; set; }
            public int Calls;
            public int ShedIndex = -1;
            public PowerBudget Last;
            public readonly List<float> Demands = new List<float>();

            public bool Decide(in PowerBudget budget, IReadOnlyList<float> demands, List<bool> shed)
            {
                Calls++;
                Last = budget;
                Demands.Clear();
                Demands.AddRange(demands);
                if (ShedIndex < 0)
                    return false;
                shed[ShedIndex] = true;
                return true;
            }
        }

        private sealed class Built
        {
            public ModuleInstance Gen, Battery, O2, Ind1, Ind2, Def, Life;
        }

        /// <summary>코어 0 · 발전 1 (10) · 배터리 2 · 산소 3 (전력 3) · 산업 4 · 5 (전력 4 · 4) · 방어 6 (3) · 생활 7 (2) = 수요 16.</summary>
        private Built Build(StationSimulation sim, ModuleData battery) => new Built
        {
            Gen = Place(sim, _gen, 1),
            Battery = Place(sim, battery, 2),
            O2 = Place(sim, _o2, 3),
            Ind1 = Place(sim, _ind, 4),
            Ind2 = Place(sim, _ind, 5),
            Def = Place(sim, _def, 6),
            Life = Place(sim, _life, 7),
        };

        /// <summary>
        /// 같은 정거장 · 같은 발전 변화 120초 시계열 (자원 · 전력 효율 · 배터리 · 수요 · 공급 · 정지 수 · 모듈마다 효율). 발전 ×2 (0 ~ 29초) → ×1 → ×0.5 (80 ~ 99초) → ×1.
        /// </summary>
        private string Run(ResearchExpansionConfig expansion, Action<PowerPrioritySystem> configure, Action<StationSimulation> before, out StationSimulation sim)
        {
            sim = Sim(expansion);
            var m = Build(sim, _battery);
            var mods = new[] { m.Gen, m.Battery, m.O2, m.Ind1, m.Ind2, m.Def, m.Life };
            before?.Invoke(sim);
            configure?.Invoke(sim.PowerPriority);
            sim.Resources.PowerSupplyMultiplier = 2f;
            sim.Tick(0f);
            var sb = new StringBuilder(16 * 1024);
            for (int t = 0; t < 120; t++)
            {
                if (t == 30)
                    sim.Resources.PowerSupplyMultiplier = 1f;
                if (t == 80)
                    sim.Resources.PowerSupplyMultiplier = 0.5f;
                if (t == 100)
                    sim.Resources.PowerSupplyMultiplier = 1f;
                sim.Tick(1f);
                var r = sim.Resources;
                sb.Append(t);
                foreach (var type in new[] { ResourceType.Oxygen, ResourceType.Water, ResourceType.Food, ResourceType.Metal })
                    sb.Append(' ').Append(r.GetStock(type).ToString("R", CultureInfo.InvariantCulture));
                sb.Append(' ').Append(r.PowerEfficiency.ToString("R", CultureInfo.InvariantCulture))
                  .Append(' ').Append(r.BatteryCharge.ToString("R", CultureInfo.InvariantCulture))
                  .Append(' ').Append(r.PowerDemand.ToString("R", CultureInfo.InvariantCulture))
                  .Append(' ').Append(r.PowerSupply.ToString("R", CultureInfo.InvariantCulture))
                  .Append(' ').Append(r.StoppedModuleCount);
                foreach (var mod in mods)
                    sb.Append(' ').Append(sim.GetModuleEfficiency(mod).ToString("R", CultureInfo.InvariantCulture));
                sb.Append('\n');
            }
            return sb.ToString();
        }

        private static PowerBudget Budget(float supply, float charge, float rate) => new PowerBudget
        {
            Supply = supply,
            BatteryCharge = charge,
            BatteryCapacity = 100f,
            BatteryRate = rate,
            DemandScale = 1f,
            Dt = 1f,
        };

        /// <summary>끄는 차례대로 줄 (번호 = 차례, 분류 차례 = 번호 — 같은 분류 묶음은 시험에서 따지지 않음).</summary>
        private static List<PowerShedEntry> Entries(params float[] demands)
        {
            var list = new List<PowerShedEntry>();
            for (int i = 0; i < demands.Length; i++)
                list.Add(new PowerShedEntry(i, demands[i], i, false));
            return list;
        }

        private static bool[] Flags(List<PowerShedEntry> list)
        {
            var flags = new bool[list.Count];
            for (int i = 0; i < list.Count; i++)
                flags[i] = list[i].Shed;
            return flags;
        }

        private static ModuleInstance At(StationSimulation sim, int x)
        {
            Assert.IsTrue(sim.Grid.TryGetModule(new Vector3Int(x, 0, 0), out var m), $"x {x}");
            return m;
        }

        private BridgeResearchData Bridge(string file)
        {
            foreach (var b in _bridges)
                if (b.name == file)
                    return b;
            Assert.Fail(file + " 없음");
            return null;
        }

        /// <summary>연구 확장 설정 (연계 없음) + 무료 몫 등급 (-1 = 없음) · 다리 7개 (메뉴와 같은 값).</summary>
        private ResearchExpansionConfig Expansion(int grade, bool bridges)
        {
            var c = Create<ResearchExpansionConfig>();
            c.EditorSet(new List<RecipeResearchCost>(), new List<LinkedResearchData>());
            if (bridges)
                c.EditorSetBridges(new List<BridgeResearchData>(_bridges));
            c.EditorSetPowerOrder(grade);
            return c;
        }

        private StationSimulation Sim(ResearchExpansionConfig expansion) => new StationSimulation(new StationSimulationSettings
        {
            Balance = _config,
            Grades = _grades,
            CoreModule = _core,
            Events = new List<GameEventData>(),
            Random01 = () => 0.5f,
            HazardRandom01 = () => 0.5f,
            ResearchCategories = new List<ResearchCategoryData>(),
            ResearchExpansion = expansion,
            CrateSeed = 1,
        });

        private static ModuleInstance Place(StationSimulation sim, ModuleData data, int x)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, new Vector3Int(x, 0, 0), 0, out var m), data.name);
            return m;
        }

        private ModuleData Module(string name, ModuleCategory category, bool removable = true, ResourceAmount[] production = null, ResourceAmount[] consumption = null,
            float battery = 0f, float rate = 0f)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
            so.FindProperty("_category").enumValueIndex = (int)category;
            so.FindProperty("_displayName").stringValue = name;
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            Fill(so.FindProperty("_buildCost"), R(ResourceType.Metal, 10));
            Fill(so.FindProperty("_production"), production ?? new ResourceAmount[0]);
            Fill(so.FindProperty("_consumption"), consumption ?? new ResourceAmount[0]);
            so.FindProperty("_batteryCapacity").floatValue = battery;
            so.FindProperty("_batteryRate").floatValue = rate;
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
