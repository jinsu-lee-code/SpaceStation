using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>CONNECT 11번 진화 태그 표 (2026-12-07): 다시 받지 않는 관계 · 단계 배율 · 진화 주거 수용 비율 · 진화 모듈만 규칙.</summary>
    public class EvolvedAdjacencyTests
    {
        private readonly List<Object> _created = new List<Object>();
        private AdjacencyTag _waterUse, _waterSource, _greenery, _oxygenTag, _residence, _noise;
        private ModuleData _oxygen, _recycler, _eco, _bigGarden, _habitat, _arcology, _drill;

        [SetUp]
        public void SetUp()
        {
            _waterUse = Tag("물 사용");
            _waterSource = Tag("수원");
            _greenery = Tag("녹지");
            _oxygenTag = Tag("산소원");
            _residence = Tag("주거");
            _noise = Tag("소음원");
            _oxygen = Module("MD_TOxygen", ResourceType.Oxygen, 0, _oxygenTag, _waterUse);
            _recycler = Module("MD_TRecycler", ResourceType.Water, 0, _waterSource);
            _eco = Module("MD_Evo_TEco", ResourceType.Oxygen, 0, _greenery, _waterUse, _oxygenTag, _waterSource);
            _bigGarden = Module("MD_Evo_TGarden", ResourceType.Food, 0, _greenery);
            _habitat = Module("MD_THabitat", ResourceType.Power, 6, _residence);
            _arcology = Module("MD_Evo_TArcology", ResourceType.Power, 80, _residence);
            _drill = Module("MD_Evo_TDrill", ResourceType.Metal, 0, _noise);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        [Test]
        public void ClosedPair_IsNotReceived_ButOtherTargetsStillGetIt()
        {
            var set = Set(new[] { AdjacencyRule.Create(AdjacencyEffect.Consumption, -0.2f, 3, "물 공유", targetTag: _waterUse, neighborTag: _waterSource) },
                Profile(_eco, 1, new AdjacencyTagPair(_waterUse, _waterSource)));
            var system = new AdjacencySystem(set);
            var applied = new List<AppliedAdjacency>();
            system.Evaluate(_eco, new[] { _recycler }, applied);
            Assert.AreEqual(0, applied.Count, "생태 모듈은 물 공유를 다시 받지 않음 (재료끼리 맺던 관계)");
            system.Evaluate(_oxygen, new[] { _eco }, applied);
            Assert.AreEqual(1, applied.Count, "기본 산소 생성기는 생태 모듈(수원)에게서 받음");
        }

        [Test]
        public void EvolvedNeighbor_Bonus_ScalesByStage_PenaltyDoesNot()
        {
            var set = Set(new[]
            {
                AdjacencyRule.Create(AdjacencyEffect.Production, 0.15f, 3, "광합성 보조", targetTag: _oxygenTag, neighborTag: _greenery),
                AdjacencyRule.Create(AdjacencyEffect.Housing, -1f, 3, "소음", targetTag: _residence, neighborTag: _noise),
            }, Profile(_bigGarden, 3), Profile(_drill, 2));
            var system = new AdjacencySystem(set);
            var applied = new List<AppliedAdjacency>();
            system.Evaluate(_oxygen, new[] { _bigGarden }, applied);
            Assert.AreEqual(1, applied.Count);
            Assert.AreEqual(0.3f, applied[0].Total, 1e-4f, "3단계 녹지 = 0.15 × 2");
            system.Evaluate(_habitat, new[] { _drill }, applied);
            Assert.AreEqual(1, applied.Count);
            Assert.AreEqual(-1f, applied[0].Total, 1e-4f, "벌칙은 단계가 올라도 안 세짐");
        }

        [Test]
        public void EvolvedResidence_HousingEffect_IsRatioOfItsCapacity()
        {
            var set = Set(new[] { AdjacencyRule.Create(AdjacencyEffect.Housing, 1f, 3, "주거 단지", targetTag: _residence, neighborTag: _residence) },
                Profile(_arcology, 2));
            var system = new AdjacencySystem(set);
            var applied = new List<AppliedAdjacency>();
            system.Evaluate(_arcology, new[] { _habitat, _habitat }, applied);
            Assert.AreEqual(1, applied.Count);
            Assert.AreEqual(2 * 80 * 0.08f, applied[0].Total, 1e-3f, "+1 → 기본 수용 80의 8% × 이웃 둘");
            system.Evaluate(_habitat, new[] { _arcology }, applied);
            Assert.AreEqual(1.5f, applied[0].Total, 1e-4f, "기본 거주 모듈 = 칸 수, 주는 쪽이 2단계 진화 모듈이라 보너스 × 1.5");
        }

        [Test]
        public void EvolvedOnlyRule_SkipsBaseModules()
        {
            var set = Set(new[] { AdjacencyRule.Create(AdjacencyEffect.Production, 0.15f, 3, "광합성 보조", targetTag: _oxygenTag, neighborTag: _greenery, evolvedOnly: true) },
                Profile(_eco, 1));
            var system = new AdjacencySystem(set);
            var applied = new List<AppliedAdjacency>();
            system.Evaluate(_oxygen, new[] { _bigGarden }, applied);
            Assert.AreEqual(0, applied.Count, "기본 산소 생성기는 진화 전용 규칙을 안 받음");
            system.Evaluate(_eco, new[] { _bigGarden }, applied);
            Assert.AreEqual(1, applied.Count, "진화 모듈은 받음");
        }

        [Test]
        public void NoProfiles_BehavesAsBefore()
        {
            var set = Set(new[] { AdjacencyRule.Create(AdjacencyEffect.Production, 0.15f, 3, "광합성 보조", targetTag: _oxygenTag, neighborTag: _greenery) });
            var system = new AdjacencySystem(set);
            var applied = new List<AppliedAdjacency>();
            system.Evaluate(_oxygen, new[] { _bigGarden, _eco }, applied);
            Assert.AreEqual(1, applied.Count);
            Assert.AreEqual(0.3f, applied[0].Total, 1e-4f, "진화 목록이 비면 이웃 둘 × 0.15 그대로");
        }

        private EvolvedAdjacencyProfile Profile(ModuleData module, int stage, params AdjacencyTagPair[] closed)
            => new EvolvedAdjacencyProfile(module, stage, closed);

        private AdjacencyRuleSet Set(AdjacencyRule[] rules, params EvolvedAdjacencyProfile[] profiles)
        {
            var set = Create<AdjacencyRuleSet>();
            var so = new SerializedObject(set);
            so.FindProperty("_maxMultiplier").floatValue = 3f;
            so.ApplyModifiedPropertiesWithoutUndo();
            set.EditorSetRules(rules);
            set.EditorSetEvolved(profiles, new[] { 1f, 1.5f, 2f, 2.5f }, 0.08f);
            return set;
        }

        private AdjacencyTag Tag(string name)
        {
            var t = Create<AdjacencyTag>();
            t.EditorSet(name, "");
            return t;
        }

        private ModuleData Module(string name, ResourceType produces, int housing, params AdjacencyTag[] tags)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            var prod = so.FindProperty("_production");
            prod.arraySize = 1;
            prod.GetArrayElementAtIndex(0).FindPropertyRelative("Type").enumValueIndex = (int)produces;
            prod.GetArrayElementAtIndex(0).FindPropertyRelative("Amount").floatValue = 1f;
            var cons = so.FindProperty("_consumption");
            cons.arraySize = 1;
            cons.GetArrayElementAtIndex(0).FindPropertyRelative("Type").enumValueIndex = (int)ResourceType.Water;
            cons.GetArrayElementAtIndex(0).FindPropertyRelative("Amount").floatValue = 1f;
            so.FindProperty("_housingCapacity").intValue = housing;
            var list = so.FindProperty("_adjacencyTags");
            list.arraySize = tags.Length;
            for (int i = 0; i < tags.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = tags[i];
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
