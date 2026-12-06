using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Editor;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 연구 화면 ⑦ 외곽 설계 (다리: 건설 × 방어 — 타이쿤 전용, 성장 비례 위협 13-2): 구조 프레임 · 장갑 격벽의 노출 면을 위협 규모 셈에서 × 0.5 (2차 × 0.25).
    /// 다리 없음 = 노출 면 정수 합 그대로 · 운석이 맞을 곳 무게는 그대로 · 실제 설정 에셋의 대상 모듈.
    /// </summary>
    public class ResearchBridgeHullTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private GrowthThreatConfig _threat;
        private ResearchExpansionConfig _expansion;
        private List<BridgeResearchData> _bridges;
        private ModuleData _core, _box, _frame;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 10;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.ApplyModifiedPropertiesWithoutUndo();
            _core = Module("MD_TestCore", false);
            _box = Module("MD_TestBox", true);
            _frame = Module("MD_TestFrame", true);
            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minPopulation").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minModules").intValue = 0;
            g.ApplyModifiedPropertiesWithoutUndo();

            _threat = Create<GrowthThreatConfig>();
            _threat.Set(new List<ExposurePoint>
                {
                    new ExposurePoint(0f, 1f, 1f, 1f, 1f),
                    new ExposurePoint(20f, 5f, 7f, 0.5f, 3f),
                },
                new List<ModulePoint> { new ModulePoint(0f, 1f), new ModulePoint(10f, 2f) },
                0.8f, 10f);
            _threat.SetShellModules(new List<ModuleData> { _frame });

            _bridges = BridgeResearchSetup.CreateInMemory(); // 메뉴가 굽는 BR_* 와 같은 값
            _created.AddRange(_bridges);
            _expansion = Create<ResearchExpansionConfig>();
            _expansion.EditorSet(new List<RecipeResearchCost>(), new List<LinkedResearchData>());
            _expansion.EditorSetBridges(new List<BridgeResearchData>(_bridges));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null)
                    Object.DestroyImmediate(o);
            _created.Clear();
        }

        [Test]
        public void HullDesign_ShellFacesScaled_HalfThenQuarter_MeteorWeightUnchanged()
        {
            var sim = Sim(out var threat);
            Assert.IsTrue(sim.Grid.TryPlace(_frame, new Vector3Int(1, 0, 0), 0, out var frame));
            Assert.IsTrue(sim.Grid.TryPlace(_box, new Vector3Int(-1, 0, 0), 0, out var box));
            sim.Tick(0.1f);
            // 코어 4면 + 프레임 5면 + 상자 5면
            Assert.AreEqual(14, threat.Exposure);
            Assert.AreEqual(14f, threat.WeightedExposure, Eps, "다리 없음 = 정수 합 그대로");
            Assert.AreEqual(0f, threat.ShellSaved, Eps);
            Assert.IsNull(threat.ShellInfo(frame));
            Assert.AreEqual(Mathf.RoundToInt(_threat.AtExposure(14f).HitsMin), sim.EventScale.MeteorHitsMin);
            float weight = sim.Damage.ModuleMeteorWeight(sim.Grid, frame);

            var bridge = Bridge("BR_HullDesign");
            sim.ResearchExpansion.SetStage(bridge, 1);
            Assert.AreEqual(0.5f, sim.Effects.FrameExposureScale, Eps, "1차 = × 0.5 (다리 데이터)");
            sim.Tick(0.1f);
            Assert.AreEqual(14, threat.Exposure, "노출 면 수 자체는 그대로");
            Assert.AreEqual(11.5f, threat.WeightedExposure, Eps, "프레임 5면 × 0.5");
            Assert.AreEqual(2.5f, threat.ShellSaved, Eps);
            var at = _threat.AtExposure(11.5f);
            Assert.AreEqual(Mathf.RoundToInt(at.HitsMin), sim.EventScale.MeteorHitsMin, "운석 개수는 덜 센 노출 면으로");
            Assert.AreEqual(at.Interval, threat.EventIntervalMultiplier, Eps, "간격도");
            Assert.AreEqual(_threat.ShowerAt(11.5f), sim.MeteorShower.HitsMultiplier(), Eps, "유성우 배율도");
            Assert.AreEqual(weight, sim.Damage.ModuleMeteorWeight(sim.Grid, frame), Eps, "운석이 맞을 곳 무게는 그대로");
            StringAssert.Contains("×0.5", threat.ShellInfo(frame), "정보 창 한 줄");
            StringAssert.Contains("외곽 설계", sim.ModuleInfoText(frame), "판 고리로 정보 창에 붙음");
            Assert.IsNull(threat.ShellInfo(box), "대상 아닌 모듈은 그대로");

            sim.ResearchExpansion.SetStage(bridge, 2);
            sim.Tick(0.1f);
            Assert.AreEqual(10.25f, threat.WeightedExposure, Eps, "2차 = × 0.25");
            StringAssert.Contains("×0.25", threat.ShellInfo(frame));
        }

        [Test]
        public void HullDesign_ConfigAsset_ListsStructureFrameAndArmor()
        {
            var config = AssetDatabase.LoadAssetAtPath<GrowthThreatConfig>("Assets/_Project/Data/Tycoon/GrowthThreatConfig.asset");
            Assert.IsNotNull(config);
            var names = new List<string>();
            foreach (var m in config.ShellModules)
                if (m != null)
                    names.Add(m.name);
            CollectionAssert.AreEquivalent(new[] { "MD_StructureFrame", "MD_ArmorBulkhead" }, names, "구조 프레임 · 장갑 격벽 (TycoonSetup.SetupGrowthThreat와 같은 값)");
        }

        // ---------------- 도우미 ----------------

        private BridgeResearchData Bridge(string file)
        {
            foreach (var b in _bridges)
                if (b.name == file)
                    return b;
            Assert.Fail(file + " 없음");
            return null;
        }

        private StationSimulation Sim(out GrowthThreatSystem threat)
        {
            var sim = new StationSimulation(new StationSimulationSettings
            {
                Balance = _config,
                Grades = _grades,
                CoreModule = _core,
                Events = new List<GameEventData>(),
                Random01 = () => 0.5f,
                HazardRandom01 = () => 0.99f,
                ResearchExpansion = _expansion,
            });
            threat = GrowthThreatSystem.AttachTo(sim, _threat);
            return sim;
        }

        private ModuleData Module(string name, bool removable)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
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
