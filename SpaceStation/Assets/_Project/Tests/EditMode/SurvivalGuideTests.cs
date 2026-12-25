using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>4a 초반 생존 안내 (2026-12-06 4번 검증 뒤 사용자 결정 "안내로 먼저").</summary>
    public sealed class SurvivalGuideTests
    {
        private const float Eps = 0.001f;
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- 밤 전력 어림 (순수) ----------------

        [Test]
        public void NightPlan_BatteryRateCapsCover()
        {
            // 판 0 · 2에서 본 고리: 수요 30 · 밤 발전 0 · 배터리 하나 (초당 10) → 배터리가 차 있어도 가동률 1/3
            var p = SurvivalGuideSystem.NightPlan.Estimate(30f, 0f, 10f, 600f, 120f);
            Assert.AreEqual(10f / 30f, p.BatteryEfficiency, Eps);
            Assert.AreEqual(60f, p.BatterySeconds, Eps, "초당 10씩 600 = 60초");
            Assert.IsTrue(p.BatteryRunsOut);
            Assert.AreEqual(0f, p.AfterEfficiency, Eps);
            Assert.AreEqual(0f, p.Worst, Eps);
        }

        [Test]
        public void NightPlan_EnoughBatteryAndRate_NoShortage()
        {
            // 수요 20 · 보조 발전 8 · 배터리 둘 (초당 20) · 저장 1800 → 모자란 12를 120초 = 1440 ≤ 1800
            var p = SurvivalGuideSystem.NightPlan.Estimate(20f, 8f, 20f, 1800f, 120f);
            Assert.AreEqual(1f, p.BatteryEfficiency, Eps);
            Assert.IsFalse(p.BatteryRunsOut);
            Assert.AreEqual(1f, p.Worst, Eps);
        }

        [Test]
        public void NightPlan_NoDemand_IsFull()
        {
            var p = SurvivalGuideSystem.NightPlan.Estimate(0f, 0f, 0f, 0f, 120f);
            Assert.AreEqual(1f, p.Worst, Eps);
            Assert.IsFalse(p.BatteryRunsOut);
        }

        // ---------------- 시뮬레이션에 붙여서 ----------------

        [Test]
        public void NightWarning_OncePerNight_BeforeDusk()
        {
            var sim = Sim(decay: 0f);
            var load = Module("MD_TestLoad", power: 30f);
            var battery = Module("MD_TestBattery", battery: 600f, rate: 10f);
            Assert.IsTrue(sim.Grid.TryPlace(load, Vector3Int.right, 0, out _));
            Assert.IsTrue(sim.Grid.TryPlace(battery, Vector3Int.left, 0, out _));
            var guide = SurvivalGuideSystem.AttachTo(sim, Config());
            var got = new List<string>();
            guide.Guided += got.Add;

            for (int i = 0; i < 100; i++)
                sim.Tick(1f);
            Assert.AreEqual(0, got.Count, "밤 40초 전까지는 조용 (해질녘 170 ~ 180초)");
            for (int i = 0; i < 60; i++)
                sim.Tick(1f);
            Assert.AreEqual(1, got.Count, "해질녘 40초 전에 한 번");
            StringAssert.Contains("밤 전력 부족", got[0]);
            StringAssert.Contains("배터리 초당 최대 10", got[0]);
            for (int i = 0; i < 100; i++)
                sim.Tick(1f);
            Assert.AreEqual(1, got.Count, "같은 밤엔 다시 안 나옴");
        }

        [Test]
        public void DecayWarning_ForLowModules_ThenAgainAfterMaintain()
        {
            var sim = Sim(decay: 1f);
            var block = Module("MD_TestBlock");
            Assert.IsTrue(sim.Grid.TryPlace(block, Vector3Int.right, 0, out var placed));
            var guide = SurvivalGuideSystem.AttachTo(sim, Config());
            var got = new List<string>();
            guide.Guided += got.Add;
            Assert.IsTrue(sim.Durability.TryGetInfo(placed, out var info));

            int ticks = 0;
            while (info.Current > 20f && ticks++ < 200)
                sim.Tick(1f);
            sim.Tick(1f);
            Assert.AreEqual(1, got.FindAll(m => m.Contains("노후로 부서짐")).Count, "내구도 20 아래에서 한 번");
            sim.Tick(1f);
            Assert.AreEqual(1, got.FindAll(m => m.Contains("노후로 부서짐")).Count, "같은 모듈은 한 번");
        }

        // ---------------- 도우미 ----------------

        private SurvivalGuideConfig Config()
        {
            var c = Create<SurvivalGuideConfig>();
            return c; // 기본값: 밤 40초 전 · 가동률 90% · 내구도 20 · 간격 30초
        }

        private StationSimulation Sim(float decay)
        {
            var balance = Create<BalanceConfig>();
            var b = new SerializedObject(balance);
            b.FindProperty("_startingPopulation").intValue = 0;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 150), R(ResourceType.Metal, 100));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 200), R(ResourceType.Water, 200), R(ResourceType.Food, 200), R(ResourceType.Metal, 200));
            b.FindProperty("_baseRepairSlots").intValue = 1;
            b.FindProperty("_durabilityDecayPerSecond").floatValue = decay;
            b.FindProperty("_eventGracePeriod").floatValue = 9999f;
            b.FindProperty("_eventIntervalMin").floatValue = 9999f;
            b.FindProperty("_eventIntervalMax").floatValue = 9999f;
            b.FindProperty("_dayNightPeriod").floatValue = 300f;
            b.FindProperty("_dayLength").floatValue = 180f;
            b.FindProperty("_dayNightTransition").floatValue = 10f;
            b.ApplyModifiedPropertiesWithoutUndo();

            var grades = Create<StationGradeConfig>();
            var g = new SerializedObject(grades);
            g.FindProperty("_grades").arraySize = 1;
            g.ApplyModifiedPropertiesWithoutUndo();

            return new StationSimulation(new StationSimulationSettings
            {
                Balance = balance,
                Grades = grades,
                CoreModule = Module("MD_TestCore", removable: false),
                Events = new List<GameEventData>(),
                Random01 = () => 0.5f,
            });
        }

        private ModuleData Module(string name, float power = 0f, float battery = 0f, float rate = 0f, bool removable = true)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
            if (power > 0f)
                Fill(so.FindProperty("_consumption"), R(ResourceType.Power, power));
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
