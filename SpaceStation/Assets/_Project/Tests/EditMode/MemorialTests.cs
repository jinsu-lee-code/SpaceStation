using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceStation.Tests
{
    /// <summary>14-7c 추모관 (사용자 결정 2026-11-30): 처음 지을 때 한 번 코어 축 (기억 쪽 작게) · 둘째부터 · 불러오기로 다시 놓일 때는 움직이지 않음.</summary>
    public class MemorialTests
    {
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _balance;
        private StationGradeConfig _grades;
        private ModuleData _core;
        private ModuleData _memorial;
        private CoreConfig _coreConfig;
        private ChapterConfig _chapters;

        [SetUp]
        public void SetUp()
        {
            _balance = Create<BalanceConfig>();
            var b = new SerializedObject(_balance);
            b.FindProperty("_startingPopulation").intValue = 10;
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.ApplyModifiedPropertiesWithoutUndo();
            _core = Module("MD_TestCore", false);
            _memorial = Module("MD_Memorial", true);
            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            g.FindProperty("_grades").arraySize = 1;
            g.ApplyModifiedPropertiesWithoutUndo();
            _coreConfig = Create<CoreConfig>();

            var chapter = Create<ChapterData>();
            var cso = new SerializedObject(chapter);
            var goals = cso.FindProperty("_goals");
            goals.arraySize = 1;
            goals.GetArrayElementAtIndex(0).FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.SurviveSeconds;
            goals.GetArrayElementAtIndex(0).FindPropertyRelative("_amount").floatValue = 100000f;
            cso.FindProperty("_unlocks").arraySize = 1; // 불러오기가 추모관을 찾게 (장 해금)
            cso.FindProperty("_unlocks").GetArrayElementAtIndex(0).objectReferenceValue = _memorial;
            cso.ApplyModifiedPropertiesWithoutUndo();
            _chapters = Create<ChapterConfig>();
            var so = new SerializedObject(_chapters);
            so.FindProperty("_chapters").arraySize = 1;
            so.FindProperty("_chapters").GetArrayElementAtIndex(0).objectReferenceValue = chapter;
            so.ApplyModifiedPropertiesWithoutUndo();
            _chapters.EditorSetMemorial(_memorial, new List<AxisShift> { new AxisShift(CoreAxis.Memory, CorePole.First, ShiftSize.Small) });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        [Test]
        public void FirstMemorial_ShiftsMemoryOnce()
        {
            var sim = Sim();
            var core = sim.GetSystem<CorePersonalitySystem>();
            Assert.IsTrue(sim.Grid.TryPlace(_memorial, new Vector3Int(1, 0, 0), 0, out _));
            sim.Tick(1f);
            Assert.AreEqual(-_coreConfig.Amount(ShiftSize.Small), core.Value(CoreAxis.Memory), 1e-4f, "기억 쪽 (앞쪽 극 = 음수) 작게");
            Assert.IsTrue(sim.GetSystem<MemorialSystem>().Shifted);
            Assert.IsTrue(sim.Grid.TryPlace(_memorial, new Vector3Int(-1, 0, 0), 0, out _));
            sim.Tick(1f);
            Assert.AreEqual(-_coreConfig.Amount(ShiftSize.Small), core.Value(CoreAxis.Memory), 1e-4f, "둘째부터는 그대로");
        }

        [Test]
        public void SaveLoad_DoesNotShiftAgain()
        {
            var sim = Sim();
            Assert.IsTrue(sim.Grid.TryPlace(_memorial, new Vector3Int(1, 0, 0), 0, out _));
            sim.Tick(1f);
            var state = StationStateSerializer.Capture(sim);

            var loaded = Sim();
            StationStateSerializer.Restore(loaded, state);
            loaded.Tick(1f);
            Assert.AreEqual(-_coreConfig.Amount(ShiftSize.Small), loaded.GetSystem<CorePersonalitySystem>().Value(CoreAxis.Memory), 1e-4f, "불러온 뒤 추모관이 다시 놓여도 또 움직이지 않음");
            Assert.IsTrue(loaded.GetSystem<MemorialSystem>().Shifted);
        }

        // ---------------- 도우미 ----------------

        private StationSimulation Sim()
        {
            var sim = new StationSimulation(new StationSimulationSettings
            {
                Balance = _balance,
                Grades = _grades,
                CoreModule = _core,
                Events = new List<GameEventData>(),
                Random01 = () => 0.5f,
                HazardRandom01 = () => 0.5f,
                Chapters = _chapters,
            });
            sim.AddSystem(new CorePersonalitySystem(_coreConfig), TickStepNames.Progression);
            sim.AddSystem(new MemorialSystem(_chapters), TickStepNames.Events);
            return sim;
        }

        private ModuleData Module(string name, bool removable)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var c = new SerializedObject(m);
            c.FindProperty("_removable").boolValue = removable;
            var offsets = c.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            c.ApplyModifiedPropertiesWithoutUndo();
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
