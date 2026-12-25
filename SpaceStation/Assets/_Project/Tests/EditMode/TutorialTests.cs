using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>Phase 9 튜토리얼: 단계 진행·이벤트 정지, 첫 밤 직전 시간 정지, 부족분 보급, 대본 운석 수리, 저장 복원, 건너뛰기.</summary>
    public class TutorialTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ModuleData _core, _block, _battery;
        private MeteorEventData _meteor;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 0;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 150), R(ResourceType.Metal, 100));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 200), R(ResourceType.Water, 200), R(ResourceType.Food, 200), R(ResourceType.Metal, 200));
            b.FindProperty("_baseRepairSlots").intValue = 1;
            b.FindProperty("_repairDuration").floatValue = 5f;
            b.FindProperty("_destroyAfterSeconds").floatValue = 600f;
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0f;
            b.FindProperty("_eventGracePeriod").floatValue = 30f;
            b.FindProperty("_eventIntervalMin").floatValue = 30f;
            b.FindProperty("_eventIntervalMax").floatValue = 30f;
            b.FindProperty("_dayNightPeriod").floatValue = 300f;
            b.FindProperty("_dayLength").floatValue = 180f;
            b.FindProperty("_dayNightTransition").floatValue = 10f;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module("MD_TestCore", 0f, removable: false);
            _block = Module("MD_TestBlock", 40f);
            _battery = Module("MD_TestBattery", 30f);

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            var grade = list.GetArrayElementAtIndex(0);
            grade.FindPropertyRelative("_meteorHitsMin").intValue = 1;
            grade.FindPropertyRelative("_meteorHitsMax").intValue = 1;
            grade.FindPropertyRelative("_eventIntervalMultiplier").floatValue = 1f;
            g.ApplyModifiedPropertiesWithoutUndo();

            _meteor = Create<MeteorEventData>();
            _meteor.name = "EV_TestMeteor";
            var m = new SerializedObject(_meteor);
            m.FindProperty("_weight").floatValue = 0f; // 무작위로는 안 나옴
            m.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        [Test]
        public void BuildStep_AdvancesWhenBuilt_AndHoldsRandomEvents()
        {
            var sim = Sim();
            var t = sim.StartTutorial(Data(Step(TutorialGoal.Build, false, _block), Step(TutorialGoal.Build, false, _battery)));
            float before = sim.Events.TimeUntilNext;
            for (int i = 0; i < 100; i++)
                sim.Tick(1f);
            Assert.AreEqual(before, sim.Events.TimeUntilNext, Eps, "진행 중엔 무작위 이벤트 타이머 정지");
            Assert.AreEqual(0, t.StepIndex);
            Assert.AreEqual(_block, t.NextModule(t.Current));

            Assert.IsTrue(sim.Grid.TryPlace(_block, Vector3Int.right, 0, out _));
            sim.Tick(1f);
            Assert.AreEqual(1, t.StepIndex);
            Assert.IsTrue(sim.Grid.TryPlace(_battery, Vector3Int.left, 0, out _));
            sim.Tick(1f);
            Assert.IsFalse(t.Active);
            Assert.IsFalse(sim.Events.Held);
        }

        [Test]
        public void BatteryStep_StopsTimeBeforeFirstNight_UntilBuilt()
        {
            var sim = Sim();
            var t = sim.StartTutorial(Data(Step(TutorialGoal.Build, true, _battery)));
            for (int i = 0; i < 200; i++)
                sim.Tick(1f);
            Assert.IsTrue(t.HoldsTime);
            Assert.AreEqual(165f, sim.ElapsedSeconds, Eps, "해질녘(170초) 5초 전에 멈춤");
            Assert.IsTrue(sim.DayNight.IsDay(sim.ElapsedSeconds));

            Assert.IsTrue(sim.Grid.TryPlace(_battery, Vector3Int.right, 0, out _));
            sim.Tick(1f); // 배터리 확인 → 단계 완료
            sim.Tick(1f);
            Assert.IsFalse(t.HoldsTime);
            Assert.Greater(sim.ElapsedSeconds, 165f, "배터리를 지으면 시간 재개");
        }

        [Test]
        public void ShortCost_IsSuppliedAfterDelay()
        {
            var sim = Sim();
            var data = Data(Step(TutorialGoal.Build, false, _block));
            var t = sim.StartTutorial(data);
            sim.Resources.RemoveStock(ResourceType.Metal, 90f); // 금속 10, 필요 40
            IReadOnlyList<ResourceAmount> supplied = null;
            t.Supplied += a => supplied = new List<ResourceAmount>(a);

            for (int i = 0; i < 7; i++)
                sim.Tick(1f);
            Assert.IsNull(supplied, "대기 시간 전에는 보급 없음");
            sim.Tick(1f);
            Assert.IsNotNull(supplied);
            Assert.GreaterOrEqual(sim.Resources.GetStock(ResourceType.Metal), 40f);
            Assert.IsTrue(sim.CanAfford(_block));
        }

        [Test]
        public void RepairStep_FiresScriptedMeteor_AndFinishesWhenRepaired()
        {
            var sim = Sim();
            Assert.IsTrue(sim.Grid.TryPlace(_block, Vector3Int.right, 0, out var block));
            var t = sim.StartTutorial(Data(Step(TutorialGoal.Repair, false)));
            bool finished = false;
            t.Finished += skipped => finished = !skipped;

            sim.Tick(1f);
            sim.Tick(1f);
            Assert.IsTrue(t.MeteorFired, "대기 2초 뒤 운석");
            Assert.IsTrue(sim.Damage.IsDamaged(block), "외곽 모듈 1개 명중");
            Assert.IsTrue(t.Active);

            Assert.AreEqual(RepairResult.Started, sim.TryRepair(block));
            for (int i = 0; i < 6; i++)
                sim.Tick(1f);
            Assert.IsFalse(sim.Damage.IsDamaged(block));
            Assert.IsTrue(finished);
            Assert.IsFalse(sim.Events.Held);
            Assert.GreaterOrEqual(sim.Events.TimeUntilNext, 120f - 1f, "끝난 뒤 유예");
        }

        [Test]
        public void SaveRoundTrip_ResumesStep()
        {
            var data = Data(Step(TutorialGoal.Camera, false), Step(TutorialGoal.Build, false, _block), Step(TutorialGoal.Build, false, _battery));
            var sim = Sim();
            var t = sim.StartTutorial(data);
            t.ReportCamera(TutorialRunner.CameraUse.All);
            sim.Tick(1f);
            Assert.AreEqual(1, t.StepIndex);

            var json = JsonUtility.ToJson(StationStateSerializer.Capture(sim));
            var state = JsonUtility.FromJson<StationState>(json);
            Assert.IsTrue(state.Tutorial.Active);
            var loaded = Sim();
            loaded.StartTutorial(data);
            StationStateSerializer.Restore(loaded, state);
            Assert.IsTrue(loaded.Tutorial.Active);
            Assert.AreEqual(1, loaded.Tutorial.StepIndex);
            Assert.AreEqual(TutorialRunner.CameraUse.All, loaded.Tutorial.CameraDone);
            Assert.IsTrue(loaded.Events.Held);

            // 튜토리얼 없는 저장은 Active false
            var plain = JsonUtility.FromJson<StationState>(JsonUtility.ToJson(StationStateSerializer.Capture(Sim())));
            Assert.IsFalse(plain.Tutorial.Active);
        }

        [Test]
        public void Transient_NotSaved_HeaderLabelDefaults()
        {
            // 13-4 공통 고리: 저장하지 않는 짧은 안내 · 카드 머리말 (비면 "튜토리얼")
            var data = Data(Step(TutorialGoal.Camera, false));
            Assert.AreEqual("튜토리얼", data.HeaderLabel);
            data.SetTexts("내부 안내", "다 둘러봄", "본문", true, 0f);
            Assert.AreEqual("내부 안내", data.HeaderLabel);
            Assert.AreEqual("다 둘러봄", data.FinishTitle);
            var sim = Sim();
            sim.StartTutorial(data);
            var state = JsonUtility.FromJson<StationState>(JsonUtility.ToJson(StationStateSerializer.Capture(sim)));
            Assert.IsFalse(state.Tutorial.Active, "진행 중이어도 저장하지 않음");
        }

        [Test]
        public void Skip_EndsAndResumesEvents()
        {
            var sim = Sim();
            var t = sim.StartTutorial(Data(Step(TutorialGoal.Camera, false)));
            bool? skipped = null;
            t.Finished += s => skipped = s;
            t.Skip();
            Assert.IsFalse(t.Active);
            Assert.AreEqual(true, skipped);
            Assert.IsFalse(sim.Events.Held);
            float before = sim.Events.TimeUntilNext;
            sim.Tick(1f);
            Assert.AreEqual(before - 1f, sim.Events.TimeUntilNext, Eps);
        }

        [Test]
        public void SkipStep_AdvancesOneStep_LastStepFinishesAsCompleted()
        {
            // 2026-12-06 4번 검증 (A1): [이 단계 넘기기] = 지금 단계만, 마지막 단계를 넘기면 완료와 같음 (건너뜀 아님)
            var sim = Sim();
            var t = sim.StartTutorial(Data(Step(TutorialGoal.Camera, false), Step(TutorialGoal.Build, false, _block)));
            int completed = -1;
            t.StepCompleted += i => completed = i;
            bool? skipped = null;
            t.Finished += s => skipped = s;

            t.SkipStep();
            Assert.IsTrue(t.Active);
            Assert.AreEqual(1, t.StepIndex);
            Assert.AreEqual(0, completed);
            Assert.IsTrue(t.LastStepSkipped);
            Assert.IsTrue(sim.Events.Held, "단계만 넘김 — 튜토리얼은 계속 (이벤트 멈춤 그대로)");

            t.SkipStep();
            Assert.IsFalse(t.Active);
            Assert.AreEqual(false, skipped, "마지막 단계를 넘기면 완료 카드");
            Assert.IsFalse(sim.Events.Held);
        }

        [Test]
        public void BuildStep_CountsDuplicates_AndOnlyStepActionsAllowed()
        {
            // 11-18: 같은 모듈 두 번 = 2개 (태양광), 단계에 해당하는 조작만 · 배속은 밤 넘기기 단계부터 · 건너뛰면 자유
            var g = new SerializedObject(_grades);
            var unlocks = g.FindProperty("_grades").GetArrayElementAtIndex(0).FindPropertyRelative("_unlocks");
            unlocks.arraySize = 2;
            unlocks.GetArrayElementAtIndex(0).objectReferenceValue = _block;
            unlocks.GetArrayElementAtIndex(1).objectReferenceValue = _battery;
            g.ApplyModifiedPropertiesWithoutUndo();
            var sim = Sim();
            var t = sim.StartTutorial(Data(Step(TutorialGoal.Build, false, _block, _block), Step(TutorialGoal.SurviveNight, false)));
            Assert.AreEqual(PlacementResult.Valid, sim.CheckBuildable(_block));
            Assert.AreEqual(PlacementResult.TutorialLocked, sim.CheckBuildable(_battery), "다른 단계 모듈은 잠김");
            Assert.IsFalse(t.Allows(Core.TutorialAction.Speed));
            Assert.IsFalse(t.Allows(Core.TutorialAction.Demolish));
            Assert.IsFalse(t.Allows(Core.TutorialAction.Research));

            Assert.IsTrue(sim.TryPlace(_block, Vector3Int.right, 0, out _));
            sim.Tick(1f);
            Assert.AreEqual(0, t.StepIndex, "1개로는 안 끝남");
            Assert.AreEqual(_block, t.NextModule(t.Current));
            Assert.IsTrue(sim.TryPlace(_block, Vector3Int.left, 0, out _));
            sim.Tick(1f);
            Assert.AreEqual(1, t.StepIndex);
            Assert.AreEqual(PlacementResult.TutorialLocked, sim.CheckBuildable(_block), "다 지었으면 더 못 지음");
            Assert.IsTrue(t.Allows(Core.TutorialAction.Speed), "밤 넘기기 단계부터 배속");

            t.Skip();
            Assert.AreEqual(PlacementResult.Valid, sim.CheckBuildable(_battery));
            Assert.IsTrue(t.Allows(Core.TutorialAction.Demolish));
        }

        [Test]
        public void Tutorial_FreezesWearAndDamageTimers_MaintainStepTeaches()
        {
            var b = new SerializedObject(_config);
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0.5f;
            b.FindProperty("_durabilityEfficiencyThreshold").floatValue = 50f;
            b.FindProperty("_spreadAfterSeconds").floatValue = 10f;
            b.ApplyModifiedPropertiesWithoutUndo();
            var sim = Sim();
            Assert.IsTrue(sim.Grid.TryPlace(_block, Vector3Int.right, 0, out var block));
            var t = sim.StartTutorial(Data(Step(TutorialGoal.Camera, false), Step(TutorialGoal.Maintain, false)));
            Assert.IsTrue(sim.Durability.TryGetInfo(block, out var info));
            Assert.IsTrue(sim.Damage.Damage(block));
            for (int i = 0; i < 30; i++)
                sim.Tick(1f);
            Assert.AreEqual(100f, info.Current, Eps, "튜토리얼 중 노후화 멈춤");
            Assert.IsTrue(sim.Damage.TryGetInfo(block, out var dmg) && !dmg.HasSpread, "확산 타이머 멈춤");
            Assert.AreEqual(RepairResult.Started, sim.TryRepair(block));
            for (int i = 0; i < 6; i++)
                sim.Tick(1f);

            t.ReportCamera(TutorialRunner.CameraUse.All);
            sim.Tick(1f);
            sim.Tick(1f);
            Assert.AreEqual(1, t.StepIndex);
            Assert.AreEqual(block, t.MaintainTarget);
            Assert.AreEqual(40f, info.Current, Eps, "정비 단계: 일부러 낡게");
            Assert.IsTrue(t.Allows(Core.TutorialAction.Maintain));
            Assert.AreEqual(MaintainResult.Done, sim.TryMaintain(block));
            sim.Tick(1f);
            Assert.IsFalse(t.Active, "정비하면 완료");
            sim.Tick(1f);
            Assert.Less(info.Current, info.Max, "끝나면 노후화 다시 흐름");
        }

        [Test]
        public void ScriptedMeteor_HitsOnlyOneModule()
        {
            var g = new SerializedObject(_grades);
            var grade = g.FindProperty("_grades").GetArrayElementAtIndex(0);
            grade.FindPropertyRelative("_meteorHitsMin").intValue = 3;
            grade.FindPropertyRelative("_meteorHitsMax").intValue = 3;
            g.ApplyModifiedPropertiesWithoutUndo();
            var sim = Sim();
            Assert.IsTrue(sim.Grid.TryPlace(_block, Vector3Int.right, 0, out _));
            Assert.IsTrue(sim.Grid.TryPlace(_block, Vector3Int.left, 0, out _));
            Assert.IsTrue(sim.Grid.TryPlace(_block, Vector3Int.forward, 0, out _));
            sim.StartTutorial(Data(Step(TutorialGoal.Repair, false)));
            for (int i = 0; i < 3; i++)
                sim.Tick(1f);
            Assert.AreEqual(1, sim.Damage.DamagedModules.Count, "튜토리얼 운석은 1개 (등급은 3발)");
        }

        [Test]
        public void InteriorSteps_AdvanceOnReports_WithoutTicks()
        {
            var sim = Sim();
            var t = sim.StartTutorial(Data(Step(TutorialGoal.Camera, false), Step(TutorialGoal.EnterInterior, false), Step(TutorialGoal.InteriorPad, false),
                Step(TutorialGoal.InteriorRequest, false), Step(TutorialGoal.InteriorIncident, false)));
            Assert.IsFalse(t.Allows(Core.TutorialAction.EnterInterior), "내부 단계 전엔 들어가기 막힘");
            t.ReportInside(true);
            t.ReportInterior(TutorialGoal.InteriorPad);
            Assert.AreEqual(0, t.StepIndex, "다른 단계의 보고는 무시");
            t.ReportInside(false);

            t.ReportCamera(TutorialRunner.CameraUse.All);
            sim.Tick(1f);
            Assert.AreEqual(1, t.StepIndex);
            Assert.IsTrue(t.Allows(Core.TutorialAction.EnterInterior));
            Assert.IsFalse(t.Allows(Core.TutorialAction.Repair));

            // 내부에서는 시간이 멈춰 틱이 없어도 바로 진행
            t.ReportInside(true);
            Assert.AreEqual(2, t.StepIndex, "들어가면 완료");
            t.ReportInterior(TutorialGoal.InteriorRequest);
            Assert.AreEqual(2, t.StepIndex, "패드 단계에서 부탁 보고는 무시");
            t.ReportInterior(TutorialGoal.InteriorPad);
            Assert.AreEqual(3, t.StepIndex);
            t.ReportInside(false);
            Assert.IsTrue(t.Allows(Core.TutorialAction.EnterInterior), "내부 단계 중 나왔으면 다시 들어가기 허용");
            Assert.IsTrue(TutorialRunner.NeedsInside(t.Current.Goal));
            t.ReportInside(true);
            Assert.AreEqual(3, t.StepIndex, "다시 들어가도 부탁 단계 그대로");
            t.ReportInterior(TutorialGoal.InteriorRequest);
            t.ReportInterior(TutorialGoal.InteriorIncident);
            Assert.IsFalse(t.Active, "사고까지 처리하면 끝");
            Assert.IsTrue(t.Allows(Core.TutorialAction.Demolish));
        }

        [Test]
        public void FreeGuide_HoldsNothing_SynthesisStepsAdvanceOnReports()
        {
            var sim = Sim();
            var data = Data(Step(TutorialGoal.OpenRecipes, false), Step(TutorialGoal.PlaceSynthesis, false), Step(TutorialGoal.StartSynthesis, false));
            data.SetFree(true); // M-51 막지 않는 안내
            var t = sim.StartTutorial(data);
            Assert.IsFalse(sim.Events.Held, "무작위 이벤트 그대로");
            Assert.IsTrue(t.Allows(Core.TutorialAction.Demolish), "모든 조작 허용");
            Assert.IsTrue(t.Allows(Core.TutorialAction.Build, _block));
            sim.Tick(1f);
            Assert.IsFalse(sim.Damage.TimersHeld, "파손 · 노후 타이머 그대로");
            Assert.AreEqual(0, t.StepIndex);

            t.ReportSynthesis(TutorialGoal.PlaceSynthesis);
            Assert.AreEqual(2, t.StepIndex, "뒤 단계에 닿으면 앞 단계까지 완료 (틱 없이)");
            sim.Events.Held = true; // 예: 위기가 이벤트를 잡아 둠
            t.ReportSynthesis(TutorialGoal.StartSynthesis);
            Assert.IsFalse(t.Active);
            Assert.IsTrue(sim.Events.Held, "끝나도 다른 쪽이 잡은 이벤트를 풀지 않음");
        }

        // ---------------- 도우미 ----------------

        private static TutorialStep Step(TutorialGoal goal, bool holdBeforeNight, params ModuleData[] modules) =>
            new TutorialStep(goal.ToString(), "", goal, TutorialHighlight.None, holdBeforeNight, modules);

        private TutorialData Data(params TutorialStep[] steps)
        {
            var d = Create<TutorialData>();
            d.SetSteps(steps);
            var so = new SerializedObject(d);
            so.FindProperty("_nightHoldLead").floatValue = 5f;
            so.FindProperty("_supplyDelay").floatValue = 8f;
            so.FindProperty("_supplyMargin").floatValue = 5f;
            so.FindProperty("_meteorDelay").floatValue = 2f;
            so.FindProperty("_postTutorialGrace").floatValue = 120f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return d;
        }

        private StationSimulation Sim()
        {
            return new StationSimulation(new StationSimulationSettings
            {
                Balance = _config,
                Grades = _grades,
                CoreModule = _core,
                Events = new List<GameEventData> { _meteor },
                Random01 = () => 0.5f,
            });
        }

        private ModuleData Module(string name, float metal, bool removable = true)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
            Fill(so.FindProperty("_buildCost"), R(ResourceType.Metal, metal));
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
