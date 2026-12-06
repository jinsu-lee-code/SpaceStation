using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>Phase 6 연구: 시작 조건·진행·일시정지·상한·취소·효과 조회 지점 (RESEARCH.md).</summary>
    public class ResearchTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private ModuleData _core, _lab, _block, _habitat, _shield;
        private StationGradeConfig _grades;
        private ResearchLevelCapConfig _caps;
        private MeteorEventData _meteor;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 4;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 200), R(ResourceType.Water, 200), R(ResourceType.Food, 200), R(ResourceType.Metal, 200));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 200), R(ResourceType.Water, 200), R(ResourceType.Food, 200), R(ResourceType.Metal, 200));
            b.FindProperty("_minPowerEfficiency").floatValue = 0.25f;
            b.FindProperty("_repairCostRate").floatValue = 0.3f;
            b.FindProperty("_repairDuration").floatValue = 30f;
            b.FindProperty("_demolishRefundRate").floatValue = 0.5f;
            b.FindProperty("_meteorDurabilityDamage").floatValue = 20f;
            b.FindProperty("_destroyAfterSeconds").floatValue = 120f;
            b.FindProperty("_startingSatisfaction").floatValue = 70f;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module(removable: false);
            _lab = Module();
            var l = new SerializedObject(_lab);
            l.FindProperty("_researchSlots").intValue = 1;
            l.ApplyModifiedPropertiesWithoutUndo();
            _block = Module();
            var bs = new SerializedObject(_block);
            Fill(bs.FindProperty("_buildCost"), R(ResourceType.Metal, 40));
            bs.ApplyModifiedPropertiesWithoutUndo();
            _habitat = Module();
            var h = new SerializedObject(_habitat);
            h.FindProperty("_housingCapacity").intValue = 6;
            h.ApplyModifiedPropertiesWithoutUndo();
            _shield = Module();
            var s = new SerializedObject(_shield);
            s.FindProperty("_shieldRadius").intValue = 2;
            s.FindProperty("_shieldReduction").floatValue = 1f;
            s.ApplyModifiedPropertiesWithoutUndo();

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 2;
            list.GetArrayElementAtIndex(1).FindPropertyRelative("_minPopulation").intValue = 999; // 등급 1은 도달 불가
            g.ApplyModifiedPropertiesWithoutUndo();

            _caps = Create<ResearchLevelCapConfig>();
            _caps.EditorSet(new List<ResearchLevelCapConfig.Requirement>
            {
                new ResearchLevelCapConfig.Requirement { Grade = 0, MinPopulation = 4 },
                new ResearchLevelCapConfig.Requirement { Grade = 1, MinPopulation = 15 },
            });
            _meteor = Create<MeteorEventData>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- 시작·진행 ----------------

        [Test]
        public void NoResearch_EffectsEqualBalance()
        {
            var sim = Sim(Category(ResearchStat.RepairCostRate, 0.25f));
            Assert.AreEqual(0.3f, sim.Effects.RepairCostRate, Eps);
            Assert.AreEqual(30f, sim.Effects.RepairDuration, Eps);
            Assert.AreEqual(0.25f, sim.Effects.MinPowerEfficiency, Eps);
            Assert.AreEqual(1f, sim.Effects.BuildCostMultiplier, Eps);
            Assert.AreEqual(40f, sim.GetBuildCost(_block)[0].Amount, Eps);
        }

        [Test]
        public void Start_NeedsLab_PaysStartCost()
        {
            var category = Category(ResearchStat.RepairCostRate, 0.25f);
            var sim = Sim(category);
            Assert.AreEqual(ResearchStartResult.NoFreeLab, sim.TryStartResearch(category), "연구소 없음");

            Assert.IsTrue(sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out _));
            float metal = sim.Resources.GetStock(ResourceType.Metal);
            Assert.AreEqual(ResearchStartResult.Ok, sim.TryStartResearch(category));
            Assert.AreEqual(metal - 30f, sim.Resources.GetStock(ResourceType.Metal), Eps, "시작 비용 금속 30");
            Assert.AreEqual(ResearchStartResult.AlreadyResearching, sim.CanStartResearch(category), "같은 분야는 동시에 하나");
        }

        [Test]
        public void ResearchPoint_DiscountsStartCost_OncePerResearch()
        {
            // 11-17 ②: 보급 특별 상자의 연구 포인트 1개 = 연구 시작 비용 20% 할인
            var category = Category(ResearchStat.RepairCostRate, 0.25f);
            var sim = Sim(category);
            Assert.IsTrue(sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out _));
            var supply = ScriptableObject.CreateInstance<SupplyShipEventData>();
            for (int i = 0; i < 30 && sim.Supply.ResearchPoints == 0; i++)
            {
                foreach (var c in new System.Collections.Generic.List<SupplyCrate>(sim.Supply.Crates))
                    sim.TryPickupCrate(c.Id, out _);
                sim.Events.Trigger(supply);
            }
            Object.DestroyImmediate(supply);
            Assert.AreEqual(1, sim.Supply.ResearchPoints);
            Assert.AreEqual(24f, sim.GetResearchStartCost(category, true)[0].Amount, Eps, "금속 30 × 0.8");
            Assert.AreEqual(30f, sim.GetResearchStartCost(category, false)[0].Amount, Eps);
            float metal = sim.Resources.GetStock(ResourceType.Metal);
            Assert.AreEqual(ResearchStartResult.Ok, sim.TryStartResearch(category, usePoint: true));
            Assert.AreEqual(metal - 24f, sim.Resources.GetStock(ResourceType.Metal), Eps);
            Assert.AreEqual(0, sim.Supply.ResearchPoints, "포인트 1개 사용");
            Assert.AreEqual(30f, sim.GetResearchStartCost(category, true)[0].Amount, Eps, "포인트가 없으면 할인 없음");
        }

        [Test]
        public void Progress_CompletesAndAppliesEffect()
        {
            var category = Category(ResearchStat.RepairCostRate, 0.25f);
            var sim = Sim(category);
            sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out _);
            sim.TryStartResearch(category);
            int completed = 0;
            sim.Research.Completed += (c, lv) => completed++;

            for (int i = 0; i < 30; i++)
                sim.Tick(1f);
            Assert.AreEqual(0.5f, sim.Research.Projects[0].Progress, 0.02f, "전력 100%: 60초 중 30초");
            for (int i = 0; i < 30; i++)
                sim.Tick(1f);
            Assert.AreEqual(1, sim.Research.GetLevel(category));
            Assert.AreEqual(1, completed);
            Assert.AreEqual(0, sim.Research.Projects.Count);
            Assert.AreEqual(0.25f, sim.Effects.RepairCostRate, Eps, "효과 적용");
        }

        // ---------------- M-19 판 고리 ----------------

        private sealed class FakeGate : IResearchGate
        {
            public bool Open = true;
            public string Block;
            public int Started;
            /// <summary>null = 레벨 표 그대로, 빈 목록 = 효과 대기, 값 = 대신 쓸 효과.</summary>
            public List<ResearchModifier> Override;

            public bool IsOpen => Open;
            public string ClosedReason => "닫힘";
            public string Title => "기록";
            public string Status => null;
            public string BlockReason(ResearchCategoryData category, int level) => Block;
            public void OnStarted(ResearchCategoryData category, int level) => Started++;
            public IReadOnlyList<ResearchModifier> Modifiers(ResearchCategoryData category, int level, IReadOnlyList<ResearchModifier> defaults) => Override ?? defaults;
            public string Note(ResearchCategoryData category, int level) => null;
            public bool Linked = true;
            public bool ShowLinked => Linked;
            public bool Bridges = true;
            public bool ShowBridges => Bridges;
        }

        [Test]
        public void Gate_HidesBridges()
        {
            var sim = Sim(Category(ResearchStat.RepairCostRate, 0.25f));
            var gate = new FakeGate();
            sim.Research.Gate = gate;
            Assert.IsTrue(sim.Research.ShowBridges, "고리가 다리를 보이면 그대로");
            gate.Bridges = false;
            Assert.IsFalse(sim.Research.ShowBridges, "판 고리가 다리를 숨김 (서사판)");
            sim.Research.Gate = null;
            Assert.IsTrue(sim.Research.ShowBridges, "고리가 없으면 늘 보임 (타이쿤 · 봇)");
        }

        [Test]
        public void Gate_BlocksStart_ConsumesOnStart_Closes()
        {
            var category = Category(ResearchStat.RepairCostRate, 0.25f);
            var sim = Sim(category);
            sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out _);
            var gate = new FakeGate { Block = "조각 필요" };
            sim.Research.Gate = gate;
            Assert.AreEqual(ResearchStartResult.Gated, sim.TryStartResearch(category));
            Assert.AreEqual(0, gate.Started);
            gate.Block = null;
            Assert.AreEqual(ResearchStartResult.Ok, sim.TryStartResearch(category));
            Assert.AreEqual(1, gate.Started, "시작할 때 판이 쓰는 것");
            Assert.IsTrue(sim.Research.IsOpen);
            gate.Open = false;
            Assert.IsFalse(sim.Research.IsOpen);
            Assert.IsTrue(sim.Research.ShowLinked);
            gate.Linked = false;
            Assert.IsFalse(sim.Research.ShowLinked, "M-21 판이 연계 연구 칸을 숨김");
            sim.Research.Gate = null;
            Assert.IsTrue(sim.Research.IsOpen, "고리가 없으면 늘 열림");
            Assert.IsTrue(sim.Research.ShowLinked, "고리가 없으면 연계 연구 칸도 늘 보임");
        }

        [Test]
        public void Gate_Modifiers_PendingThenBoosted()
        {
            var category = Category(ResearchStat.RepairCostRate, 0.25f);
            var sim = Sim(category);
            var gate = new FakeGate { Override = new List<ResearchModifier>() };
            sim.Research.Gate = gate;
            sim.Research.SetLevel(category, 1);
            Assert.AreEqual(0.3f, sim.Effects.RepairCostRate, Eps, "효과 대기 = 기본값");
            gate.Override = new List<ResearchModifier> { new ResearchModifier { Stat = ResearchStat.RepairCostRate, Value = 0.175f } };
            sim.Research.RefreshEffects();
            Assert.AreEqual(0.175f, sim.Effects.RepairCostRate, Eps, "판이 바꾼 값");
            gate.Override = null;
            sim.Research.RefreshEffects();
            Assert.AreEqual(0.25f, sim.Effects.RepairCostRate, Eps, "레벨 표 그대로");
        }

        [Test]
        public void PowerDemand_SlowsResearch()
        {
            var category = Category(ResearchStat.RepairCostRate, 0.25f, powerDemand: 5f);
            var sim = Sim(category);
            sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out _);
            sim.TryStartResearch(category);
            sim.Tick(1f);
            Assert.AreEqual(5f, sim.Resources.PowerDemand, Eps, "연구 중 전력 수요 +5");
            for (int i = 0; i < 59; i++)
                sim.Tick(1f);
            Assert.AreEqual(0.25f, sim.Research.Projects[0].Progress, 0.02f, "공급 0 → 최소 효율 25%로 느리게 진행");
        }

        [Test]
        public void Paused_WhenLabDamaged_KeepsProgress()
        {
            var category = Category(ResearchStat.RepairCostRate, 0.25f);
            var sim = Sim(category);
            sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out var lab);
            sim.TryStartResearch(category);
            for (int i = 0; i < 10; i++)
                sim.Tick(1f);
            float progress = sim.Research.Projects[0].Progress;
            sim.Damage.Damage(lab);
            for (int i = 0; i < 10; i++)
                sim.Tick(1f);
            Assert.IsTrue(sim.Research.Projects[0].Paused);
            Assert.AreEqual(progress, sim.Research.Projects[0].Progress, Eps, "멈춤 동안 진행 없음, 진행률 유지");
        }

        [Test]
        public void Caps_GradeGatesNextLevel()
        {
            var category = Category(ResearchStat.RepairCostRate, 0.25f);
            var sim = Sim(category);
            sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out _);
            sim.Research.SetLevel(category, 1);
            Assert.AreEqual(ResearchStartResult.GradeTooLow, sim.CanStartResearch(category), "Lv.2는 등급 1 필요");
        }

        [Test]
        public void Cancel_NoRefund()
        {
            var category = Category(ResearchStat.RepairCostRate, 0.25f);
            var sim = Sim(category);
            sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out _);
            sim.TryStartResearch(category);
            float metal = sim.Resources.GetStock(ResourceType.Metal);
            Assert.IsTrue(sim.CancelResearch(category));
            Assert.AreEqual(metal, sim.Resources.GetStock(ResourceType.Metal), Eps, "환급 없음");
            Assert.AreEqual(0, sim.Research.GetLevel(category));
            Assert.AreEqual(ResearchStartResult.Ok, sim.CanStartResearch(category), "다시 시작 가능");
        }

        // ---------------- 효과 조회 지점 ----------------

        [Test]
        public void Effects_BuildCost_Housing_Repair()
        {
            var category = Category(ResearchStat.BuildCostMultiplier, 0.5f, ResearchStat.HousingBonus, 2f, ResearchStat.RepairDuration, 15f);
            var sim = Sim(category);
            sim.Grid.TryPlace(_habitat, Vector3Int.left, 0, out _);
            Assert.AreEqual(6, sim.Resources.HousingCapacity);
            sim.Research.SetLevel(category, 1);
            Assert.AreEqual(20f, sim.GetBuildCost(_block)[0].Amount, Eps, "건설 비용 50%");
            Assert.AreEqual(8, sim.Resources.HousingCapacity, "거주 +2 (효과가 바뀌면 바로 다시 계산)");

            sim.Grid.TryPlace(_block, Vector3Int.right * 2, 0, out var block);
            sim.Damage.Damage(block);
            sim.TryRepair(block);
            Assert.IsTrue(sim.Damage.TryGetInfo(block, out var info) && info.IsRepairing);
            Assert.AreEqual(15f, info.RepairRemaining, Eps, "수리 시간 15초");
        }

        [Test]
        public void Effects_DefenseRadiusBonus_ExtendsShield()
        {
            var category = Category(ResearchStat.DefenseRadiusBonus, 1f);
            var sim = Sim(category);
            sim.Grid.TryPlace(_shield, new Vector3Int(-1, 0, 0), 0, out _);
            sim.Grid.TryPlace(_block, new Vector3Int(-4, 0, 0), 0, out var far); // 실드와 거리 3
            Assert.AreEqual(0f, sim.Defense.GetShieldBlockChance(sim.Grid, far), Eps);
            sim.Research.SetLevel(category, 1);
            Assert.AreEqual(1f, sim.Defense.GetShieldBlockChance(sim.Grid, far), Eps, "반경 2 → 3");
            Assert.AreEqual(3, sim.Effects.ShieldRadius(_shield));
            Assert.AreEqual(0, sim.Effects.ShieldRadius(_block), "방어 모듈이 아니면 0");
        }

        [Test]
        public void Effects_HitImmunity_NoDamageButDurabilityLoss()
        {
            var category = Category(ResearchStat.HitImmunityChance, 1f);
            var sim = Sim(category);
            sim.Grid.TryPlace(_block, Vector3Int.left, 0, out var target);
            sim.Research.SetLevel(category, 1);
            var flights = new List<MeteorFlight>();
            sim.MeteorResolved += flights.Add;
            sim.Events.Trigger(_meteor);
            Assert.AreEqual(1, flights.Count);
            Assert.IsTrue(flights[0].Immune);
            Assert.IsFalse(sim.Damage.IsDamaged(target), "파손 면역");
            Assert.IsTrue(sim.Durability.TryGetInfo(target, out var d));
            Assert.AreEqual(80f, d.Current, Eps, "내구도 피해는 그대로");
        }

        [Test]
        public void Effects_DecayAndEfficiencyFloor()
        {
            var category = Category(ResearchStat.DecayMultiplier, 0.5f, ResearchStat.DurabilityEfficiencyFloor, 0.3f);
            var sim = Sim(category);
            var so = new SerializedObject(_config);
            so.FindProperty("_durabilityDecayPerSecond").floatValue = 1f;
            so.FindProperty("_durabilityEfficiencyThreshold").floatValue = 50f;
            so.ApplyModifiedPropertiesWithoutUndo();
            sim.Grid.TryPlace(_block, Vector3Int.left, 0, out var block);
            sim.Research.SetLevel(category, 1);
            sim.Durability.Tick(10f);
            Assert.IsTrue(sim.Durability.TryGetInfo(block, out var d));
            Assert.AreEqual(95f, d.Current, Eps, "노후 속도 절반");
            Assert.AreEqual(0.3f, sim.Durability.EfficiencyFor(5f), Eps, "효율 최저 30%");
            Assert.AreEqual(1f, sim.Durability.EfficiencyFor(60f), Eps);
        }

        // ---------------- 조기 경보 (방어 연구) ----------------

        [Test]
        public void EarlyWarning_AnnouncesThenFiresSameEvent()
        {
            var (sim, category) = WarningSim(preview: false);
            Ticks(sim, 20);
            Assert.IsNull(sim.Events.Upcoming, "연구 전에는 경보 없음");

            sim.Research.SetLevel(category, 1);
            GameEventData announced = null;
            sim.Events.UpcomingChanged += e => { if (e != null) announced = e; };
            int events = sim.Session.EventsExperienced;
            while (sim.Events.TimeUntilNext > 15.5f)
                sim.Tick(1f);
            sim.Tick(1f);
            Assert.AreSame(_meteor, sim.Events.Upcoming, "15초 전 경보");
            Assert.AreSame(_meteor, announced);
            Assert.AreEqual(0, sim.PlannedMeteorTargets.Count, "Lv.1은 대상 표시 없음");
            while (sim.Session.EventsExperienced == events)
                sim.Tick(1f);
            Assert.IsNull(sim.Events.Upcoming, "발생하면 경보 해제");
        }

        [Test]
        public void EarlyWarning_TargetPreview_HitsPlannedModule_ReplansOnRemoval()
        {
            var (sim, category) = WarningSim(preview: true);
            sim.Grid.TryPlace(_block, Vector3Int.left, 0, out var a);
            sim.Grid.TryPlace(_block, Vector3Int.right, 0, out var b);
            sim.Research.SetLevel(category, 1);
            while (sim.Events.Upcoming == null)
                sim.Tick(1f);
            Assert.AreEqual(1, sim.PlannedMeteorTargets.Count, "등급 기본 운석 1개");
            var planned = sim.PlannedMeteorTargets[0];
            var other = planned == a ? b : a;

            Assert.IsTrue(sim.TryRemove(planned));
            Assert.AreEqual(1, sim.PlannedMeteorTargets.Count);
            Assert.AreSame(other, sim.PlannedMeteorTargets[0], "철거하면 남은 모듈로 다시 뽑음");

            while (sim.Events.Upcoming != null)
                sim.Tick(1f);
            Assert.IsTrue(sim.Damage.IsDamaged(other), "예정 대상이 맞음");
            Assert.AreEqual(0, sim.PlannedMeteorTargets.Count);
        }

        /// <summary>운석만 있는 이벤트 풀, 30초 간격 고정, 경보 15초 (+ 대상 표시).</summary>
        private (StationSimulation sim, ResearchCategoryData category) WarningSim(bool preview)
        {
            var so = new SerializedObject(_config);
            so.FindProperty("_eventGracePeriod").floatValue = 0f;
            so.FindProperty("_eventIntervalMin").floatValue = 30f;
            so.FindProperty("_eventIntervalMax").floatValue = 30f;
            so.FindProperty("_durabilityDecayPerSecond").floatValue = 0f;
            so.ApplyModifiedPropertiesWithoutUndo();
            var category = preview
                ? Category(ResearchStat.EarlyWarningSeconds, 15f, ResearchStat.MeteorTargetPreview, 1f)
                : Category(ResearchStat.EarlyWarningSeconds, 15f);
            var sim = new StationSimulation(new StationSimulationSettings
            {
                Balance = _config,
                Grades = _grades,
                CoreModule = _core,
                Events = new List<GameEventData> { _meteor },
                Random01 = () => 0f,
                ResearchCategories = new[] { category },
                ResearchCaps = _caps,
            });
            return (sim, category);
        }

        // ---------------- 자동화 (정비 자동화 연구) ----------------

        [Test]
        public void Automation_MinGrade_GatesFirstLevel()
        {
            var category = Category(ResearchStat.MaintenanceAutomation, 1f);
            category.EditorSet(ResearchCategory.Automation, "자동화", "module", new List<ResearchLevel>(category.Levels), minGrade: 1);
            var sim = Sim(category);
            sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out _);
            Assert.AreEqual(ResearchStartResult.GradeTooLow, sim.CanStartResearch(category), "레벨 상한 표는 Lv.1 = 등급 0이지만 카테고리 최소 등급 1");
        }

        [Test]
        public void Automation_LockedUntilResearched_ThenMaintains()
        {
            var (sim, category) = AutomationSim();
            sim.Grid.TryPlace(_block, Vector3Int.left, 0, out var block);
            sim.Durability.ApplyImpact(block, 60f); // 내구도 40 < 기준 55
            Ticks(sim, 2);
            sim.Durability.TryGetInfo(block, out var d);
            Assert.AreEqual(40f, d.Current, Eps, "연구 전에는 동작하지 않음");

            sim.Research.SetLevel(category, 1);
            float metal = sim.Resources.GetStock(ResourceType.Metal);
            Ticks(sim, 2);
            Assert.AreEqual(85f, d.Current, Eps, "자동 정비: 최대 100 - 15");
            Assert.AreEqual(metal - 24f, sim.Resources.GetStock(ResourceType.Metal), Eps, "비용은 그대로 냄 (40 × 1.0 × 0.6)");
            Assert.AreEqual(1, sim.Automation.AutoMaintainCount);
        }

        [Test]
        public void Automation_RebuildsWhenMaintenanceNotEnough()
        {
            var (sim, category) = AutomationSim();
            sim.Research.SetLevel(category, 1);
            sim.Automation.AutoMaintain = false; // 준비 중 끼어들지 않게
            sim.Grid.TryPlace(_block, Vector3Int.left, 0, out var block);
            for (int i = 0; i < 3; i++)
            {
                sim.Durability.ApplyImpact(block, 50f);
                sim.Durability.Maintain(block); // 최대 100 → 85 → 70 → 55
            }
            sim.Durability.ApplyImpact(block, 26f); // 29 < 55 × 55% = 30.25, 정비해도 최대 40 < 100 × 55% → 재건축
            sim.Automation.AutoMaintain = true;
            ModuleInstance rebuilt = null;
            sim.Automation.ModuleRebuilt += (old, now) => rebuilt = now;
            Ticks(sim, 2);

            Assert.IsNotNull(rebuilt, "재건축됨");
            Assert.AreNotSame(block, rebuilt);
            Assert.IsTrue(sim.Durability.TryGetInfo(rebuilt, out var d));
            Assert.AreEqual(100f, d.Max, Eps);
            Assert.AreEqual(1, sim.Automation.AutoRebuildCount);
        }

        [Test]
        public void Automation_PercentThreshold_NoRepeatAfterMaintenance()
        {
            // 12-0 (U-4): 절대값 기준이면 최대 내구도가 기준 근처로 내려온 모듈이 조금만 닳아도 곧바로 다시 대상이 되어
            // 정비 · 재건축이 끝없이 반복됐음. % 기준은 그 모듈의 최대 내구도에 비례한다.
            var (sim, category) = AutomationSim();
            sim.Research.SetLevel(category, 1);
            sim.Automation.Threshold = 80f;
            sim.Grid.TryPlace(_block, Vector3Int.left, 0, out var block);
            sim.Durability.ApplyImpact(block, 25f); // 75 < 100 × 80%, 정비 후 최대 85 ≥ 80 → 정비
            Ticks(sim, 2);
            Assert.IsTrue(sim.Durability.TryGetInfo(block, out var d));
            Assert.AreEqual(85f, d.Current, Eps, "정비됨 (최대 85)");
            Ticks(sim, 10);
            Assert.AreEqual(1, sim.Automation.AutoMaintainCount, "정비 직후는 100%라 다시 대상이 아님");

            sim.Durability.ApplyImpact(block, 10f); // 75: 절대값 기준(80)이면 대상, % 기준은 85 × 80% = 68 이상이라 아님
            Ticks(sim, 2);
            Assert.AreEqual(0, sim.Automation.Plan().Count);
            Assert.AreEqual(1, sim.Automation.AutoMaintainCount);
            Assert.AreEqual(0, sim.Automation.AutoRebuildCount);

            sim.Durability.ApplyImpact(block, 10f); // 65 < 68, 정비 후 최대 70 < 100 × 80% → 재건축
            Ticks(sim, 2);
            Assert.AreEqual(1, sim.Automation.AutoRebuildCount);
        }

        [Test]
        public void Automation_ReserveBlocksAuto_BatchIgnoresIt()
        {
            var (sim, category) = AutomationSim();
            sim.Research.SetLevel(category, 1);
            sim.Grid.TryPlace(_block, Vector3Int.left, 0, out var block);
            sim.Durability.ApplyImpact(block, 60f);
            sim.Resources.SetStock(ResourceType.Metal, 100f); // 정비 24 → 76 남음 < 보호선 200 × 40% = 80
            int started = 0;
            sim.Automation.ReserveWaitStarted += (type, shortfall) => started++;
            Ticks(sim, 2);
            sim.Durability.TryGetInfo(block, out var d);
            Assert.AreEqual(40f, d.Current, Eps, "보호선 아래라 미룸");
            Assert.IsTrue(sim.Automation.WaitingForReserve);
            // 보호선을 개수로 (사용자 피드백 2026-10-15): 막은 자원 · 남겨 둘 양 · 더 필요한 양
            Assert.AreEqual(ResourceType.Metal, sim.Automation.WaitingResource);
            Assert.AreEqual(80f, sim.Automation.ReserveLine(ResourceType.Metal), Eps);
            Assert.AreEqual(4f, sim.Automation.WaitingShortfall, Eps, "80 + 24 − 100");
            Ticks(sim, 3);
            Assert.AreEqual(1, started, "대기 시작 알림은 한 번만");

            sim.Automation.ReserveRatio = 0.3f; // 76 ≥ 60
            Ticks(sim, 2);
            Assert.AreEqual(85f, d.Current, Eps, "보호선을 낮추면 진행");

            sim.Durability.ApplyImpact(block, 50f);
            sim.Automation.ReserveRatio = 0.8f;
            sim.Automation.AutoMaintain = false;
            var (maintained, rebuilt) = sim.Automation.RunBatch();
            Assert.AreEqual(1, maintained + rebuilt, "일괄 정비는 보호선 무시");
        }

        private ModuleData Priced(float metal)
        {
            var module = Module();
            var so = new SerializedObject(module);
            Fill(so.FindProperty("_buildCost"), R(ResourceType.Metal, metal));
            so.ApplyModifiedPropertiesWithoutUndo();
            return module;
        }

        /// <summary>M-123: 비용 + 보호선이 저장 한도를 넘으면 금속이 꽉 차도 자동 정비 전체가 멈췄음 → 꽉 찼을 때 처리.</summary>
        [Test]
        public void Automation_CostAboveReserveRoom_RunsWhenFull()
        {
            var (sim, category) = AutomationSim();
            sim.Research.SetLevel(category, 1);
            sim.Grid.TryPlace(Priced(300f), Vector3Int.left, 0, out var module);
            sim.Durability.ApplyImpact(module, 60f); // 정비 180 + 보호선 80 > 한도 200
            sim.Resources.SetStock(ResourceType.Metal, 190f);
            Ticks(sim, 2);
            sim.Durability.TryGetInfo(module, out var d);
            Assert.AreEqual(40f, d.Current, Eps, "꽉 차기 전에는 모은다");
            Assert.IsTrue(sim.Automation.WaitingForReserve);
            Assert.AreEqual(10f, sim.Automation.WaitingShortfall, Eps, "한도까지 남은 양");

            sim.Resources.SetStock(ResourceType.Metal, 200f);
            Ticks(sim, 2);
            Assert.AreEqual(85f, d.Current, Eps, "꽉 차면 처리");
            Assert.IsFalse(sim.Automation.WaitingForReserve);
        }

        /// <summary>M-123: 저장 한도보다 비싼 작업은 건너뛰고 다음 작업을 처리.</summary>
        [Test]
        public void Automation_CostOverCapacity_DoesNotBlockNext()
        {
            var (sim, category) = AutomationSim();
            sim.Research.SetLevel(category, 1);
            sim.Grid.TryPlace(Priced(1000f), Vector3Int.left, 0, out var huge);
            sim.Durability.ApplyImpact(huge, 70f); // 더 낡아 맨 앞 — 정비 비용 > 한도 200
            sim.Grid.TryPlace(_block, Vector3Int.back, 0, out var block);
            sim.Durability.ApplyImpact(block, 60f);
            sim.Resources.SetStock(ResourceType.Metal, 200f);
            Ticks(sim, 2);
            sim.Durability.TryGetInfo(huge, out var h);
            sim.Durability.TryGetInfo(block, out var b);
            Assert.AreEqual(30f, h.Current, Eps, "낼 수 없어 그대로");
            Assert.AreEqual(85f, b.Current, Eps, "뒤 순번은 막히지 않음");
        }

        /// <summary>M-125: 아직 여유가 있는 비싼 작업은 건너뛰고 싼 작업을 먼저.</summary>
        [Test]
        public void Automation_ExpensiveNotUrgent_CheapGoesFirst()
        {
            var (sim, category) = AutomationSim();
            sim.Research.SetLevel(category, 1);
            sim.Grid.TryPlace(Priced(300f), Vector3Int.left, 0, out var dear);
            sim.Durability.ApplyImpact(dear, 60f); // 비율 0.4 · 정비 180
            sim.Grid.TryPlace(_block, Vector3Int.back, 0, out var block);
            sim.Durability.ApplyImpact(block, 50f); // 비율 0.5 · 정비 20
            sim.Resources.SetStock(ResourceType.Metal, 100f);
            Ticks(sim, 2);
            sim.Durability.TryGetInfo(dear, out var d);
            sim.Durability.TryGetInfo(block, out var b);
            Assert.AreEqual(40f, d.Current, Eps);
            Assert.AreEqual(85f, b.Current, Eps, "싼 작업이 먼저");
            Assert.IsTrue(sim.Automation.WaitingForReserve, "비싼 작업은 아직 기다리는 중");
        }

        /// <summary>M-125: 파괴가 가까운 모듈은 건너뛰지 않고 그 몫을 모은다.</summary>
        [Test]
        public void Automation_ExpensiveUrgent_HoldsQueue()
        {
            var (sim, category) = AutomationSim();
            sim.Research.SetLevel(category, 1);
            sim.Grid.TryPlace(Priced(200f), Vector3Int.left, 0, out var dear);
            sim.Durability.ApplyImpact(dear, 80f); // 비율 0.2 · 정비 160
            sim.Grid.TryPlace(_block, Vector3Int.back, 0, out var block);
            sim.Durability.ApplyImpact(block, 50f);
            sim.Resources.SetStock(ResourceType.Metal, 100f);
            Ticks(sim, 2);
            sim.Durability.TryGetInfo(block, out var b);
            Assert.AreEqual(50f, b.Current, Eps, "급한 모듈 몫을 모으는 동안 뒤는 기다림");
            Assert.IsTrue(sim.Automation.WaitingForReserve);
        }

        /// <summary>M-125: 자동 수리는 켜야 돌고, 파손을 대기열에 넣음. 저장에 남음.</summary>
        [Test]
        public void Automation_AutoRepair_QueuesDamaged_Saved()
        {
            var (sim, category) = AutomationSim();
            sim.Research.SetLevel(category, 1);
            sim.Grid.TryPlace(_block, Vector3Int.left, 0, out var block);
            sim.Damage.Damage(block);
            sim.Resources.SetStock(ResourceType.Metal, 200f);
            Ticks(sim, 2);
            Assert.IsTrue(sim.Damage.TryGetInfo(block, out var off) && !off.IsRepairing && !off.IsQueued, "꺼져 있으면 그대로");

            sim.Automation.AutoRepair = true;
            Assert.IsTrue(sim.Automation.AutoRepairActive);
            Ticks(sim, 2);
            Assert.IsTrue(sim.Damage.TryGetInfo(block, out var on) && (on.IsRepairing || on.IsQueued));
            Assert.AreEqual(1, sim.Automation.AutoRepairCount);
            var state = StationStateSerializer.Capture(sim);
            Assert.IsTrue(state.Automation.HasAutoRepair && state.Automation.AutoRepair);
            // ⑨ (2026-11-30): M-125는 자동 수리 규칙 하나로 합침 — 판이 연 자동 수리 = 그 규칙 (정거장 전체 · 보호선 지킴이 기본)
            Assert.IsTrue(sim.AutomationRules.AutoRepairGranted && sim.AutomationRules.AutoRepair.Running);
            Assert.IsTrue(sim.AutomationRules.AutoRepairKeepsReserve, "기본 = 보호선 지킴 (옛 M-125 = 무시)");
            sim.Automation.AutoRepair = false;
            Assert.IsFalse(sim.AutomationRules.AutoRepair.Enabled, "옛 창 단추 끔 = 규칙 끔");
            Assert.IsTrue(sim.AutomationRules.AutoRepairGranted, "판이 연 것은 그대로");
        }

        /// <summary>M-49: 자동 · 일괄 정비가 처리하는 동안만 Executing (소리가 모듈마다 나지 않게), 직접 정비는 아님.</summary>
        [Test]
        public void Automation_Executing_OnlyWhileAutoOrBatch()
        {
            var (sim, category) = AutomationSim();
            sim.Research.SetLevel(category, 1);
            sim.Grid.TryPlace(_block, Vector3Int.left, 0, out var block);
            var seen = new List<bool>();
            sim.Durability.Maintained += info => seen.Add(sim.Automation.Executing);

            sim.Durability.ApplyImpact(block, 60f);
            Ticks(sim, 2);
            sim.Durability.ApplyImpact(block, 60f);
            sim.Automation.AutoMaintain = false;
            sim.Automation.RunBatch();
            sim.Durability.ApplyImpact(block, 10f);
            sim.TryMaintain(block);

            CollectionAssert.AreEqual(new[] { true, true, false }, seen, "자동 · 일괄 · 직접");
            Assert.IsFalse(sim.Automation.Executing);
        }

        [Test]
        public void Automation_SkipsDamagedAndRespectsToggle()
        {
            var (sim, category) = AutomationSim();
            sim.Research.SetLevel(category, 1);
            sim.Grid.TryPlace(_block, Vector3Int.left, 0, out var damaged);
            sim.Grid.TryPlace(_block, Vector3Int.right, 0, out var worn);
            sim.Durability.ApplyImpact(damaged, 60f);
            sim.Durability.ApplyImpact(worn, 60f);
            sim.Damage.Damage(damaged);
            Assert.AreEqual(1, sim.Automation.Plan().Count, "운석 파손 모듈은 수리 시스템에 맡김");

            sim.Automation.AutoMaintain = false;
            Ticks(sim, 2);
            sim.Durability.TryGetInfo(worn, out var d);
            Assert.AreEqual(40f, d.Current, Eps, "자동 정비 꺼짐");
        }

        /// <summary>자동화 카테고리 + 노후 없음 + 정비 비용 비율 1 (비용 = 건설비 × 손실 비율).</summary>
        private (StationSimulation sim, ResearchCategoryData category) AutomationSim()
        {
            var so = new SerializedObject(_config);
            so.FindProperty("_durabilityDecayPerSecond").floatValue = 0f;
            so.FindProperty("_maintenanceCostRate").floatValue = 1f;
            so.FindProperty("_maintenanceMaxLoss").floatValue = 15f;
            so.FindProperty("_maxDurabilityFloor").floatValue = 25f;
            so.ApplyModifiedPropertiesWithoutUndo();
            var g = new SerializedObject(_grades); // 재건축은 해금된 모듈만
            var unlocks = g.FindProperty("_grades").GetArrayElementAtIndex(0).FindPropertyRelative("_unlocks");
            unlocks.arraySize = 1;
            unlocks.GetArrayElementAtIndex(0).objectReferenceValue = _block;
            g.ApplyModifiedPropertiesWithoutUndo();
            var category = Category(ResearchStat.MaintenanceAutomation, 1f);
            return (Sim(category), category);
        }

        private static void Ticks(StationSimulation sim, int seconds)
        {
            for (int i = 0; i < seconds; i++)
                sim.Tick(1f);
        }

        // ---------------- 도우미 ----------------

        /// <summary>랜덤 이벤트 없음 (간격 기본값 1초라 넣으면 매 틱 운석) — 운석은 Events.Trigger로 직접.</summary>
        private StationSimulation Sim(params ResearchCategoryData[] categories)
        {
            return new StationSimulation(new StationSimulationSettings
            {
                Balance = _config,
                Grades = _grades,
                CoreModule = _core,
                Events = null,
                Random01 = () => 0f,
                ResearchCategories = categories,
                ResearchCaps = _caps,
            });
        }

        /// <summary>레벨 2개짜리 카테고리 (레벨 1 = 주어진 효과, 비용 금속 30, 60초).</summary>
        private ResearchCategoryData Category(ResearchStat stat, float value, float powerDemand = 0f)
            => CategoryWith(powerDemand, (stat, value));

        private ResearchCategoryData Category(ResearchStat a, float va, ResearchStat b, float vb, ResearchStat? c = null, float vc = 0f)
            => c.HasValue ? CategoryWith(0f, (a, va), (b, vb), (c.Value, vc)) : CategoryWith(0f, (a, va), (b, vb));

        private ResearchCategoryData CategoryWith(float powerDemand, params (ResearchStat stat, float value)[] mods)
        {
            var category = Create<ResearchCategoryData>();
            var lv1 = new ResearchLevel
            {
                StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 30) },
                PowerDemand = powerDemand,
                Duration = 60f,
                Description = "Lv1",
            };
            foreach (var (stat, value) in mods)
                lv1.Modifiers.Add(new ResearchModifier { Stat = stat, Value = value });
            var lv2 = new ResearchLevel { StartCost = new List<ResourceAmount>(), PowerDemand = 0f, Duration = 60f, Description = "Lv2" };
            category.EditorSet(ResearchCategory.Maintenance, "테스트", "repair", new List<ResearchLevel> { lv1, lv2 });
            return category;
        }

        private ModuleData Module(bool removable = true)
        {
            var m = Create<ModuleData>();
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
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
