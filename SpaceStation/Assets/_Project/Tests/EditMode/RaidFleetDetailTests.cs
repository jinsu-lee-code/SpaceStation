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
    /// 외부 위협 세부 전투 (사용자 결정 2026-11-28 — 엔드리스 지구급 엔드 컨텐츠): 호위함 손상 단계 · 포격 기여 / 기함 6파츠 (주포 2 · 방패 발생기 · 격납고 · 엔진 · 함교) /
    /// 꺼져 있으면 예전 그대로 · 세이브.
    /// </summary>
    public class RaidFleetDetailTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ModuleData _core, _block;
        private ContactConfig _contact;
        private RaidFleetConfig _fleet;

        private sealed class Rules : IStationRules
        {
            public StationRule Open;
            public bool Allows(StationRule rule) => rule != StationRule.None && (Open & rule) == rule;
        }

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 0;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 150), R(ResourceType.Water, 150), R(ResourceType.Food, 150), R(ResourceType.Metal, 500));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 500), R(ResourceType.Water, 500), R(ResourceType.Food, 500), R(ResourceType.Metal, 1000));
            b.FindProperty("_destroyAfterSeconds").floatValue = 100000f;
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0f;
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Create<ModuleData>();
            _core.name = "MD_TestCore";
            var c0 = new SerializedObject(_core);
            c0.FindProperty("_removable").boolValue = false;
            c0.ApplyModifiedPropertiesWithoutUndo();

            _block = Create<ModuleData>();
            _block.name = "MD_TestBlock";
            var bl = new SerializedObject(_block);
            bl.FindProperty("_removable").boolValue = true;
            bl.ApplyModifiedPropertiesWithoutUndo();

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            g.FindProperty("_grades").arraySize = 1;
            g.ApplyModifiedPropertiesWithoutUndo();

            _fleet = Create<RaidFleetConfig>();
            _fleet.EditorSetDetailed(true);
            _contact = Create<ContactConfig>();
            var c = new SerializedObject(_contact);
            c.FindProperty("_fleet").objectReferenceValue = _fleet;
            c.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        [Test]
        public void Flagship_HasFiveParts_PlusBridge()
        {
            var raid = Sim().RaidFleet;
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            var f = raid.Flagship;
            Assert.AreEqual(5, f.Parts.Count, "주포 2 · 방패 발생기 · 격납고 · 엔진 (함교 = 기함 체력)");
            Assert.AreEqual(f.MaxHp * 0.25f, f.Part(RaidPartKind.MainGunA).MaxHp, Eps);
            Assert.AreEqual(f.MaxHp * 0.3f, f.Part(RaidPartKind.ShieldGen).MaxHp, Eps);
            Assert.IsTrue(raid.ShieldUp);
        }

        [Test]
        public void ShieldGen_ReducesBridgeDamage_UntilDestroyed()
        {
            var raid = Sim().RaidFleet;
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            var f = raid.Flagship;
            float hp = f.Hp;
            raid.DamagePart(RaidPartKind.Bridge, 10f);
            Assert.AreEqual(hp - 10f * _fleet.ShieldHullFactor, f.Hp, Eps, "방패가 살아 있으면 함교 피해 −60%");
            RaidPart downed = null;
            raid.PartDestroyed += p => downed = p;
            raid.DamagePart(RaidPartKind.ShieldGen, 1000f);
            Assert.IsNotNull(downed);
            Assert.AreEqual(RaidPartKind.ShieldGen, downed.Kind);
            Assert.IsFalse(raid.ShieldUp);
            hp = f.Hp;
            raid.DamagePart(RaidPartKind.Bridge, 10f);
            Assert.AreEqual(hp - 10f, f.Hp, Eps, "방패가 꺾이면 그대로");
            Assert.IsFalse(raid.DamagePart(RaidPartKind.ShieldGen, 5f), "꺾인 파츠를 쏘면 함교로");
            Assert.AreEqual(hp - 15f, f.Hp, Eps);
        }

        [Test]
        public void MainGuns_LowerFirepower_ThroughShowerHook()
        {
            var sim = Sim();
            var raid = sim.RaidFleet;
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            Assert.IsNotNull(sim.MeteorShower.RaidHitScale, "세부 전투 = 포격 파 크기 고리");
            Assert.AreEqual(1f, sim.MeteorShower.RaidHitScale(), Eps);
            raid.DamagePart(RaidPartKind.MainGunA, 1000f);
            Assert.AreEqual(1f - _fleet.GunFirepowerLoss, raid.FirepowerScale, Eps, "주포 하나 = −35%");
            raid.DamagePart(RaidPartKind.MainGunB, 1000f);
            Assert.AreEqual(1f - 2f * _fleet.GunFirepowerLoss, sim.MeteorShower.RaidHitScale(), Eps);
        }

        [Test]
        public void Hangar_Destroyed_NoDrones()
        {
            var sim = Sim();
            Assert.IsTrue(sim.Grid.TryPlace(_block, Vector3Int.right, 0, out _), "침입 드론이 붙을 바깥 모듈");
            var raid = sim.RaidFleet;
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            raid.DamagePart(RaidPartKind.Hangar, 1000f);
            raid.DamagePart(RaidPartKind.ShieldGen, 1000f);
            raid.DamagePart(RaidPartKind.Bridge, raid.Flagship.MaxHp * 0.6f);
            for (int i = 0; i < 5; i++)
                sim.Tick(1f);
            Assert.IsFalse(sim.Contact.Boarding, "격납고가 꺾이면 절반 아래로 떨어져도 침입 드론 없음");
        }

        [Test]
        public void Hangar_Alive_SendsDrones()
        {
            var sim = Sim();
            Assert.IsTrue(sim.Grid.TryPlace(_block, Vector3Int.right, 0, out _), "침입 드론이 붙을 바깥 모듈 (코어 제외)");
            var raid = sim.RaidFleet;
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            raid.DamagePart(RaidPartKind.ShieldGen, 1000f);
            raid.DamagePart(RaidPartKind.Bridge, raid.Flagship.MaxHp * 0.6f);
            sim.Tick(1f);
            Assert.IsTrue(sim.Contact.Boarding, "격납고가 살아 있으면 절반 아래에서 침입 드론");
        }

        [Test]
        public void Engine_Destroyed_NoRetreat()
        {
            _fleet.EditorSetFlagship(100f, 20f, 1, 1, 5f);
            var sim = Sim();
            var raid = sim.RaidFleet;
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            raid.DamagePart(RaidPartKind.Engine, 1000f);
            float left = raid.TimeLeft;
            for (int i = 0; i < 30; i++)
                sim.Tick(1f);
            Assert.IsTrue(raid.Active, "엔진이 꺾이면 물러가지 못함");
            Assert.AreEqual(left, raid.TimeLeft, Eps, "시간 제한이 풀림");
        }

        [Test]
        public void Escort_DamageStages_LowerFirepower()
        {
            var raid = Sim().RaidFleet;
            raid.Start(RaidStage.Fleet, ContactFaction.Outlaw, "무법 선단");
            int n = raid.Ships.Count;
            var s = raid.Ships[0];
            Assert.AreEqual(0, s.DamageStage);
            raid.DamageShip(0, s.MaxHp * 0.4f);
            Assert.AreEqual(1, s.DamageStage, "2/3 아래 = 연기");
            Assert.AreEqual((n - 1 + _fleet.DamagedFirepower) / n, raid.FirepowerScale, Eps);
            raid.DamageShip(0, s.MaxHp * 0.4f);
            Assert.AreEqual(2, s.DamageStage, "1/3 아래 = 불 · 장갑 떨어짐");
            Assert.AreEqual((n - 1 + _fleet.BurningFirepower) / n, raid.FirepowerScale, Eps);
            raid.DamageShip(0, s.MaxHp);
            Assert.AreEqual(3, s.DamageStage, "꺾임");
            Assert.AreEqual((n - 1f) / n, raid.FirepowerScale, Eps);
        }

        [Test]
        public void Counter_HitsPartsOrBridge()
        {
            var raid = Sim().RaidFleet; // 난수 0.5 < 파츠 확률 0.6 → 파츠
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            var f = raid.Flagship;
            float hp = f.Hp;
            raid.DamageFlagship(3f);
            Assert.AreEqual(hp, f.Hp, Eps, "파츠에 맞으면 함교는 그대로");
            float partsLost = 0f;
            foreach (var p in f.Parts)
                partsLost += p.MaxHp - p.Hp;
            Assert.AreEqual(3f, partsLost, Eps);
        }

        [Test]
        public void NotDetailed_Unchanged()
        {
            _fleet.EditorSetDetailed(false);
            var sim = Sim();
            var raid = sim.RaidFleet;
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            Assert.AreEqual(0, raid.Flagship.Parts.Count, "꺼져 있으면 파츠 없음");
            Assert.IsNull(sim.MeteorShower.RaidHitScale, "고리도 없음");
            Assert.IsFalse(raid.ShieldUp);
            float hp = raid.Flagship.Hp;
            raid.DamageFlagship(10f);
            Assert.AreEqual(hp - 10f, raid.Flagship.Hp, Eps, "예전처럼 체력 하나");
        }

        [Test]
        public void SaveRestore_KeepsParts()
        {
            var raid = Sim().RaidFleet;
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            raid.DamagePart(RaidPartKind.Engine, 1000f);
            raid.DamagePart(RaidPartKind.MainGunA, 2f);
            string state = raid.Capture(_ => -1);
            var copy = Sim().RaidFleet;
            copy.Restore(state, _ => null);
            Assert.AreEqual(5, copy.Flagship.Parts.Count);
            Assert.IsFalse(copy.PartAlive(RaidPartKind.Engine));
            Assert.AreEqual(raid.Flagship.Part(RaidPartKind.MainGunA).Hp, copy.Flagship.Part(RaidPartKind.MainGunA).Hp, Eps);
        }

        // ---------------- 도우미 ----------------

        private StationSimulation Sim()
        {
            var sim = new StationSimulation(new StationSimulationSettings
            {
                Balance = _config,
                Grades = _grades,
                CoreModule = _core,
                Events = new List<GameEventData>(),
                Random01 = () => 0.5f,
                HazardRandom01 = () => 0.5f,
                Contact = _contact,
            });
            sim.SetRules(new Rules { Open = StationRule.Contact | StationRule.FleetRaid });
            return sim;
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
