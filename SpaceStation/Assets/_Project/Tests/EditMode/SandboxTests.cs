using System.Collections.Generic;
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
    /// 12-12 타이쿤판 자유 건설 (사용자 결정 2026-11-29): 규칙 모두 열림 · 자원 늘 가득 · 비용 안 깎임 · 잠긴 모듈도 지음 · 한도 없음 · 게임 오버 없음 ·
    /// 위기 끔 (멈춤 · 피해 없음 · 사고 손실 없음) · 약하게 (운석 · 강도 절반 · 유성우 간격 2배) · 난이도 복사본 · 붙이지 않으면 예전 그대로.
    /// </summary>
    public class SandboxTests
    {
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ModuleData _core, _pricey;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 0;
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_destroyAfterSeconds").floatValue = 100000f;
            b.ApplyModifiedPropertiesWithoutUndo();
            _core = Module("MD_TestCore", removable: false, metal: 0f);
            _pricey = Module("MD_TestPricey", removable: true, metal: 99999f); // 등급 해금 목록에 없음 = 평소엔 잠김
            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            g.FindProperty("_grades").arraySize = 1;
            var grade = g.FindProperty("_grades").GetArrayElementAtIndex(0);
            grade.FindPropertyRelative("_meteorHitsMin").intValue = 4;
            grade.FindPropertyRelative("_meteorHitsMax").intValue = 8;
            grade.FindPropertyRelative("_eventIntensityMultiplier").floatValue = 1f;
            g.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        [Test]
        public void Attach_OpensRulesAndSetsFlags()
        {
            var sim = Sim(SandboxCrisis.Normal, out var sandbox);
            Assert.That(sim.FreeBuild, Is.True);
            Assert.That(sim.Rules, Is.SameAs(sandbox));
            Assert.That(sim.RuleOpen(StationRule.FleetRaid, false), Is.True);
            Assert.That(sim.RuleOpen(StationRule.Radiation, false), Is.True);
            Assert.That(sim.Resources.Unlimited, Is.True);
            Assert.That(sim.Progression.NoLimits, Is.True);
            Assert.That(sim.Session.NoGameOver, Is.True);
            Assert.That(sim.Synthesis == null || sim.Synthesis.AllRecipesOpen, Is.True); // 레시피 없는 시험 판은 합성 시스템이 없음
        }

        [Test]
        public void Unlimited_CostIsFree_AndStocksStayFull()
        {
            var sim = Sim(SandboxCrisis.Normal, out _);
            var cost = new List<ResourceAmount> { new ResourceAmount(ResourceType.Metal, 99999f) };
            float before = sim.Resources.GetStock(ResourceType.Metal);
            Assert.That(sim.Resources.CanAfford(cost), Is.True);
            Assert.That(sim.Resources.TrySpend(cost), Is.True);
            Assert.That(sim.Resources.GetStock(ResourceType.Metal), Is.EqualTo(before));
            sim.Resources.SetStock(ResourceType.Oxygen, 0f);
            sim.Tick(1f);
            Assert.That(sim.Resources.GetStock(ResourceType.Oxygen), Is.EqualTo(sim.Resources.GetCapacity(ResourceType.Oxygen)));
        }

        [Test]
        public void LockedModule_IsBuildable()
        {
            var plain = Sim(SandboxCrisis.Normal, out _, attach: false);
            Assert.That(plain.Progression.CheckBuildable(_pricey, plain.Grid), Is.EqualTo(PlacementResult.ModuleLocked));
            var sim = Sim(SandboxCrisis.Normal, out _);
            Assert.That(sim.Progression.CheckBuildable(_pricey, sim.Grid), Is.EqualTo(PlacementResult.Valid));
            Assert.That(sim.TryPlace(_pricey, new Vector3Int(1, 0, 0), 0, out var placed), Is.True);
            Assert.That(placed, Is.Not.Null);
        }

        [Test]
        public void NoGameOver_FailIgnored()
        {
            var sim = Sim(SandboxCrisis.Normal, out _);
            sim.Session.Fail(GameOverReason.Oxygen);
            Assert.That(sim.Session.IsGameOver, Is.False);
        }

        [Test]
        public void CrisisOff_HoldsEvents_NoDamage_NoIncidentLoss()
        {
            var sim = Sim(SandboxCrisis.Off, out _);
            Assert.That(sim.Events.Held, Is.True);
            sim.Events.Held = false; // 튜토리얼이 풀어도 그대로
            Assert.That(sim.Events.Held, Is.True);
            Assert.That(sim.Damage.Damage(sim.Core), Is.False);
            Assert.That(sim.Incidents.MissScale, Is.EqualTo(0f));
        }

        [Test]
        public void CrisisWeak_HalvesHitsAndIntensity_DoublesShowerInterval()
        {
            var plain = Sim(SandboxCrisis.Weak, out _, attach: false);
            int min = plain.EventScale.MeteorHitsMin, max = plain.EventScale.MeteorHitsMax;
            float intensity = plain.EventScale.EventIntensityMultiplier;
            var sim = Sim(SandboxCrisis.Weak, out _);
            Assert.That(sim.EventScale.MeteorHitsMin, Is.EqualTo(Mathf.Max(1, Mathf.RoundToInt(min * 0.5f))));
            Assert.That(sim.EventScale.MeteorHitsMax, Is.EqualTo(Mathf.Max(sim.EventScale.MeteorHitsMin, Mathf.RoundToInt(max * 0.5f))));
            Assert.That(sim.EventScale.EventIntensityMultiplier, Is.EqualTo(intensity * 0.5f).Within(1e-4f));
            Assert.That(sim.MeteorShower.IntervalScale(), Is.EqualTo(2f));
            Assert.That(sim.Events.Held, Is.False);
            Assert.That(sim.Damage.Immune, Is.False);
        }

        [Test]
        public void Difficulty_ForSandbox_NoFailConditions_WeakDoublesIntervals()
        {
            var normal = Create<DifficultyPreset>();
            normal.name = "DIFF_TestNormal";
            var weak = normal.ForSandbox(SandboxCrisis.Weak, _config, _grades);
            _created.Add(weak);
            Assert.That(weak.name, Is.EqualTo("DIFF_TestNormal"));
            Assert.That(weak.DisplayName, Is.EqualTo("자유 건설 · 위기 약하게"));
            Assert.That(weak.OxygenFailSeconds, Is.EqualTo(0f));
            Assert.That(weak.SatisfactionFailSeconds, Is.EqualTo(0f));
            Assert.That(weak.CoreCollapseSeconds, Is.EqualTo(0f));
            Assert.That(weak.DurabilityDecayPerSecond, Is.EqualTo(_config.DurabilityDecayPerSecond * 0.5f).Within(1e-5f));
            Assert.That(weak.EventIntervalMultipliers[0], Is.EqualTo(_grades.Grades[0].EventIntervalMultiplier * 2f).Within(1e-5f));
            var off = normal.ForSandbox(SandboxCrisis.Off, _config, _grades);
            _created.Add(off);
            Assert.That(off.DurabilityDecayPerSecond, Is.EqualTo(0f));
        }

        [Test]
        public void NotAttached_HooksStayDefault()
        {
            var sim = Sim(SandboxCrisis.Off, out _, attach: false);
            Assert.That(sim.FreeBuild, Is.False);
            Assert.That(sim.Resources.Unlimited, Is.False);
            Assert.That(sim.Progression.NoLimits, Is.False);
            Assert.That(sim.Session.NoGameOver, Is.False);
            Assert.That(sim.Damage.Immune, Is.False);
            Assert.That(sim.Events.Suppressed, Is.False);
            Assert.That(sim.MeteorShower.IntervalScale, Is.Null);
            var cost = new List<ResourceAmount> { new ResourceAmount(ResourceType.Metal, 99999f) };
            Assert.That(sim.Resources.CanAfford(cost), Is.False);
        }

        private StationSimulation Sim(SandboxCrisis crisis, out SandboxSystem sandbox, bool attach = true)
        {
            var sim = new StationSimulation(new StationSimulationSettings
            {
                Balance = _config,
                Grades = _grades,
                CoreModule = _core,
                Events = new List<GameEventData>(),
                Random01 = () => 0.5f,
                HazardRandom01 = () => 0.99f,
            });
            sandbox = attach ? SandboxSystem.AttachTo(sim, crisis) : null;
            return sim;
        }

        private ModuleData Module(string name, bool removable, float metal)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            var cost = so.FindProperty("_buildCost");
            cost.arraySize = metal > 0f ? 1 : 0;
            if (metal > 0f)
            {
                var e = cost.GetArrayElementAtIndex(0);
                e.FindPropertyRelative("Type").enumValueIndex = (int)ResourceType.Metal;
                e.FindPropertyRelative("Amount").floatValue = metal;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return m;
        }

        private T Create<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _created.Add(o);
            return o;
        }
    }
}
