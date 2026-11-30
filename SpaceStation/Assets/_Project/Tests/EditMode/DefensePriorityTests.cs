using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NUnit.Framework;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using SpaceStation.UI;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 연구 화면 ⑩-7 방어 목표 우선순위 (docs/DESIGN_research_screen.md 2-6 "방어 목표 우선순위 | 대륙: 포탑 · 방어망이 지금 노리는 대상 표시 | 요격 교범: 규칙 (큰 것 · 거주 쪽 · 기함 파츠 순서)", 2026-11-30):
    /// 끈 상태 = 그대로 (요격 교범 없음 · 무료 등급 글만 매 틱 읽음 · 익히기 전에 규칙을 바꾸려 함 = 같은 시계열 · 세이브 칸 없음) · 반격 대상 (기본 = 지금 순서, 규칙마다) ·
    /// 익힌 뒤 습격 반격이 규칙을 따름 · 거주 쪽 먼저 = 튕김이 거주 모듈을 피함 · 장갑 격벽이 거주 모듈로 오던 운석부터 · 규칙은 연구 뒤에만 · 세이브 · 글.
    /// 판 전용 에셋 (LR_InterceptManual · 무료 등급)은 <c>LinkedResearchTycoonTests</c> (타이쿤판).
    /// </summary>
    public class DefensePriorityTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ModuleData _core, _block, _home, _turret, _sureTurret, _shield, _wall, _decoy;
        private ContactConfig _contact;
        private RaidFleetConfig _fleet;
        private MeteorEventData _meteor;
        private LinkedResearchData _manual;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 0;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 800), R(ResourceType.Water, 800), R(ResourceType.Food, 800), R(ResourceType.Metal, 900));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 1000), R(ResourceType.Water, 1000), R(ResourceType.Food, 1000), R(ResourceType.Metal, 1000));
            b.FindProperty("_destroyAfterSeconds").floatValue = 100000f;
            b.FindProperty("_spreadAfterSeconds").floatValue = 0f; // 번짐 없음
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0f;
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.FindProperty("_turretMaxIntercept").floatValue = 1f;
            b.FindProperty("_shieldRicochetChance").floatValue = 0.5f;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module("MD_TestCore", removable: false);
            _block = Module("MD_TestBlock");
            _home = Module("MD_TestHome", housing: 2);
            _turret = Module("MD_TestTurret", turret: 0.5f);
            _sureTurret = Module("MD_TestSureTurret", turret: 1f);
            _shield = Module("MD_TestShield", shield: 0.6f);
            _wall = Module("MD_TestWall", shield: 1f); // 늘 빗겨냄 (튕김 시험)
            _decoy = Module("MD_TestDecoy");
            var d = new SerializedObject(_decoy);
            d.FindProperty("_decoyRadius").intValue = 2;
            d.FindProperty("_decoyChance").floatValue = 0.5f;
            d.ApplyModifiedPropertiesWithoutUndo();

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minPopulation").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minModules").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_meteorHitsMin").intValue = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_meteorHitsMax").intValue = 1;
            g.ApplyModifiedPropertiesWithoutUndo();

            _fleet = Create<RaidFleetConfig>();
            _fleet.EditorSetDetailed(true); // 타이쿤 에셋과 같이 세부 전투 (기함 파츠)
            _contact = Create<ContactConfig>();
            var c = new SerializedObject(_contact);
            c.FindProperty("_fleet").objectReferenceValue = _fleet;
            c.ApplyModifiedPropertiesWithoutUndo();

            _meteor = Create<MeteorEventData>();

            _manual = Create<LinkedResearchData>();
            _manual.name = "LR_TestInterceptManual";
            _manual.EditorSet("요격 교범", ResearchCategory.Defense, null, new ResearchLevel
            {
                StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 10) },
                PowerDemand = 0f,
                Duration = 5f,
                Description = "방어 목표 규칙",
                Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = ResearchStat.DefensePriorityRules, Value = 1f } },
            });
            _manual.EditorSetLinkKind(LinkedResearchKind.Experience, ExperienceKeys.Game("starfall"), 1, "궤도 방어망에서 별똥별 막기 1회", 0, false, 0);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- 끈 상태 ----------------

        private enum Probe { None, ReadUi, TryChoose }

        [Test]
        public void Off_SameTimeseries_NoSaveState()
        {
            // 설계 4장 ⑩ "끈 상태 봇 그대로"의 EditMode판: 같은 정거장 (포탑 · 실드 · 장갑 격벽 · 집) · 같은 기함 습격 (세부 전투 — 반격이 파츠 무작위) · 같은 운석 (튕김 · 끌어오기)을
            // (가) 요격 교범이 없는 판 / (나) 무료 등급을 열고 노림 글 · 습격 창 줄 · 카드 글을 매 틱 읽음 / (다) 요격 교범이 목록에 있지만 익히기 전에 매 틱 규칙을 바꾸려 함 (= 막힘)
            // = 셋 다 시계열 (함선 · 파츠 체력 · 파손 · 격추 · 빗겨냄 · 튕김 · 금속)이 글자 하나까지 같아야 함 (난수 순서 그대로)
            SetRicochet(1f); // 빗겨내면 늘 튕김 (튕김 길 · 주사위가 시나리오에 꼭 들어가게)
            SetMeteorHits(2); // 한 운석 무리에 2발 = 장갑 격벽 끌어오기 차례가 의미 있음
            string baseline = Run(Expansion(withManual: false, grade: -1), learned: false, Probe.None, null, out var baseSim);
            Assert.AreEqual(baseline, Run(Expansion(withManual: false, grade: -1), learned: false, Probe.None, null, out _), "결정적");
            Assert.AreEqual(baseline, Run(Expansion(withManual: false, grade: 0), learned: false, Probe.ReadUi, null, out var freeSim), "무료 등급 = 보이기만");
            Assert.AreEqual(baseline, Run(Expansion(withManual: true, grade: -1), learned: false, Probe.TryChoose, null, out var lockedSim), "요격 교범 전 = 규칙을 못 바꿈 (아무것도 안 바뀜)");
            Assert.Greater(baseSim.Session.MeteorsIntercepted, 0, "시나리오에 격추 (= 반격)가 있음");
            Assert.Greater(baseSim.Session.Ricochets, 0, "시나리오에 튕김이 있음");
            Assert.IsTrue(baseSim.RaidFleet.Active, "기함이 아직 있음");
            int hitParts = 0;
            foreach (var p in baseSim.RaidFleet.Flagship.Parts)
                if (p.Hp < p.MaxHp - Eps)
                    hitParts++;
            Assert.Greater(hitParts, 0, "기본 = 파츠 무작위 반격");
            Assert.AreNotEqual(baseline, Run(Expansion(withManual: true, grade: -1), learned: true, Probe.None, null, out var learnedSim), "익히면 (기본 규칙 큰 것 먼저) 반격 대상이 달라짐 (시나리오가 규칙을 탐)");

            foreach (var sim in new[] { baseSim, freeSim, lockedSim, learnedSim })
                Assert.IsNull(Entry(StationStateSerializer.Capture(sim)), "기본 규칙이면 저장 칸 없음 (전과 같은 세이브)");
            Assert.AreEqual(Json(baseSim, dropExpansion: false), Json(freeSim, dropExpansion: false), "세이브 글자 그대로 (무료 등급)");
            Assert.AreEqual(Json(baseSim, dropExpansion: false), Json(lockedSim, dropExpansion: false), "세이브 글자 그대로 (요격 교범 전)");
        }

        private string Run(ResearchExpansionConfig expansion, bool learned, Probe probe, DefenseRule? rule, out StationSimulation sim)
        {
            sim = Sim(expansion, seeded: true);
            var modules = Layout(sim);
            if (learned)
            {
                Done(sim, _manual);
                sim.Tick(0f);
                if (rule.HasValue)
                    Assert.IsTrue(sim.DefensePriority.SetRule(rule.Value));
            }
            sim.Tick(0f);
            var sb = new StringBuilder(32 * 1024);
            for (int t = 0; t < 300; t++)
            {
                if (t == 2)
                    sim.RaidFleet.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
                if (t % 10 == 5)
                    sim.Events.Trigger(_meteor);
                foreach (var m in modules) // 손 수리 (정거장이 살아 있어 운석 · 포격이 계속 맞을 곳이 있게)
                    if (sim.Damage.TryGetInfo(m, out var info) && !info.IsRepairing && !info.IsQueued)
                        sim.TryRepair(m);
                if (probe == Probe.ReadUi || probe == Probe.TryChoose)
                {
                    foreach (var m in modules)
                    {
                        DefensePriorityUi.TurretLine(sim, m);
                        if (m.Data == _turret)
                            DefensePriorityUi.Threat(sim, m);
                    }
                    DefensePriorityUi.RaidLine(sim);
                    DefensePriorityUi.CardLines(sim);
                    var target = sim.RaidFleet.CounterTargetNow;
                    DefensePriorityUi.CounterText(sim.RaidFleet, target);
                }
                if (probe == Probe.TryChoose)
                {
                    Assert.IsFalse(sim.DefensePriority.Cycle(), "요격 교범 전 = 못 바꿈");
                    Assert.IsFalse(sim.DefensePriority.SetRule(DefenseRule.FlagshipParts));
                }
                sim.Tick(1f);
                sb.Append(t).Append(' ').Append((int)sim.RaidFleet.Stage);
                foreach (var s in sim.RaidFleet.Ships)
                {
                    sb.Append(" s").Append(F(s.Hp));
                    foreach (var p in s.Parts)
                        sb.Append('/').Append(F(p.Hp));
                }
                foreach (var m in sim.Grid.Modules)
                    sb.Append(sim.Damage.IsDamaged(m) ? 'D' : '-');
                sb.Append(" i").Append(sim.Session.MeteorsIntercepted).Append(" b").Append(sim.Session.MeteorsBlocked).Append(" r").Append(sim.Session.Ricochets);
                sb.Append(" m").Append(F(sim.Resources.GetStock(ResourceType.Metal)));
                sb.Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>코어 둘레 정거장: 포탑 (모두 지킴) · 실드 (반경 1) · 장갑 격벽 (반경 2) · 집 둘 · 블록 셋 — 모두 바깥에 드러남.</summary>
        private List<ModuleInstance> Layout(StationSimulation sim)
        {
            return new List<ModuleInstance>
            {
                Place(sim, _home, 1, 0, 0),
                Place(sim, _turret, 0, 0, 1),
                Place(sim, _shield, -1, 0, 0),
                Place(sim, _block, 0, 0, -1),
                Place(sim, _decoy, 2, 0, 0),
                Place(sim, _block, -2, 0, 0),
                Place(sim, _home, 0, 1, 0),
                Place(sim, _block, 1, 0, 1),
            };
        }

        // ---------------- 반격 대상 (순수) ----------------

        [Test]
        public void CounterTarget_DefaultIsOldOrder_RulesPickShipsAndParts()
        {
            var fleet = new List<RaidShip>
            {
                Ship(RaidShipClass.Escort, 0f),
                Ship(RaidShipClass.Escort, 3f),
                Ship(RaidShipClass.Escort, 4f),
            };
            foreach (var rule in new DefenseRule?[] { null, DefenseRule.Largest, DefenseRule.Habitat, DefenseRule.FlagshipParts })
            {
                var t = DefensePriority.CounterTargetFor(RaidStage.Fleet, fleet, true, rule);
                Assert.AreEqual(1, t.Ship, $"함대 = 살아 있는 첫 함선 (규칙 {rule}) — 한 척을 꺾을 때까지 (지금 그대로)");
                Assert.IsFalse(t.HasPart || t.RandomPart);
            }
            var mixed = new List<RaidShip> { Ship(RaidShipClass.Scout, 3f), Ship(RaidShipClass.Escort, 4f) };
            Assert.AreEqual(0, DefensePriority.CounterTargetFor(RaidStage.Scout, mixed, true, null).Ship, "기본 = 목록 순서");
            Assert.AreEqual(1, DefensePriority.CounterTargetFor(RaidStage.Scout, mixed, true, DefenseRule.Largest).Ship, "큰 것 먼저 = 급이 큰 것");
            Assert.IsFalse(DefensePriority.CounterTargetFor(RaidStage.Fleet, new List<RaidShip> { Ship(RaidShipClass.Escort, 0f) }, true, null).Valid, "살아 있는 함선 없음");
            Assert.IsFalse(DefensePriority.CounterTargetFor(RaidStage.None, fleet, true, null).Valid);

            var flag = Ship(RaidShipClass.Flagship, 40f);
            foreach (RaidPartKind k in Enum.GetValues(typeof(RaidPartKind)))
                if (k != RaidPartKind.Bridge)
                    flag.Parts.Add(new RaidPart { Kind = k, Hp = 10f, MaxHp = 10f });
            var ships = new List<RaidShip> { Ship(RaidShipClass.Escort, 4f), flag };
            var none = DefensePriority.CounterTargetFor(RaidStage.Flagship, ships, true, null);
            Assert.AreEqual(1, none.Ship, "기함 단계 = 기함 (호위함은 지금처럼 안 쏨)");
            Assert.IsTrue(none.RandomPart, "기본 = 파츠 무작위 · 나머지 함교 (지금 그대로)");
            Assert.IsTrue(DefensePriority.CounterTargetFor(RaidStage.Flagship, ships, true, DefenseRule.Habitat).RandomPart, "거주 쪽 먼저 = 반격은 기본");
            AssertPart(RaidPartKind.ShieldGen, DefensePriority.CounterTargetFor(RaidStage.Flagship, ships, true, DefenseRule.Largest), "큰 것 먼저 = 방패 발생기부터 (가장 빨리 꺾는 길)");
            AssertPart(RaidPartKind.MainGunA, DefensePriority.CounterTargetFor(RaidStage.Flagship, ships, true, DefenseRule.FlagshipParts), "기함 파츠 먼저 = 좌현 주포부터");
            flag.Part(RaidPartKind.MainGunA).Hp = 0f;
            AssertPart(RaidPartKind.MainGunB, DefensePriority.CounterTargetFor(RaidStage.Flagship, ships, true, DefenseRule.FlagshipParts), "꺾이면 다음 차례");
            flag.Part(RaidPartKind.MainGunB).Hp = 0f;
            AssertPart(RaidPartKind.ShieldGen, DefensePriority.CounterTargetFor(RaidStage.Flagship, ships, true, DefenseRule.FlagshipParts), "주포 둘 → 방패 발생기");
            flag.Part(RaidPartKind.ShieldGen).Hp = 0f;
            AssertPart(RaidPartKind.Bridge, DefensePriority.CounterTargetFor(RaidStage.Flagship, ships, true, DefenseRule.Largest), "방패가 꺾이면 함교로 곧장");
            AssertPart(RaidPartKind.Hangar, DefensePriority.CounterTargetFor(RaidStage.Flagship, ships, true, DefenseRule.FlagshipParts), "→ 격납고");
            flag.Part(RaidPartKind.Hangar).Hp = 0f;
            flag.Part(RaidPartKind.Engine).Hp = 0f;
            AssertPart(RaidPartKind.Bridge, DefensePriority.CounterTargetFor(RaidStage.Flagship, ships, true, DefenseRule.FlagshipParts), "다 꺾이면 함교");
            AssertPart(RaidPartKind.Bridge, DefensePriority.CounterTargetFor(RaidStage.Flagship, ships, true, null), "기본도 파츠가 없으면 함교 (지금 그대로)");

            var plain = new List<RaidShip> { Ship(RaidShipClass.Flagship, 40f) };
            foreach (var rule in new DefenseRule?[] { null, DefenseRule.Largest, DefenseRule.FlagshipParts })
            {
                var t = DefensePriority.CounterTargetFor(RaidStage.Flagship, plain, false, rule);
                Assert.AreEqual(0, t.Ship);
                Assert.IsFalse(t.HasPart || t.RandomPart, "세부 전투가 아니면 기함 = 선체 (지금 그대로)");
            }
            Assert.AreEqual(DefenseRule.Habitat, DefensePriority.Next(DefenseRule.Largest));
            Assert.AreEqual(DefenseRule.Largest, DefensePriority.Next(DefenseRule.FlagshipParts), "끝에서 처음으로");
        }

        // ---------------- 익힌 뒤 = 반격이 규칙을 따름 ----------------

        [Test]
        public void Learned_CounterFire_FollowsRule()
        {
            foreach (var rule in new[] { DefenseRule.FlagshipParts, DefenseRule.Largest })
            {
                var sim = Sim(Expansion(withManual: true, grade: -1), seeded: true);
                Place(sim, _sureTurret, 1, 0, 0); // 격추 확률 1 → 포격마다 반격
                Place(sim, _block, -1, 0, 0);
                Place(sim, _block, 0, 0, 1);
                Place(sim, _block, 0, 0, -1);
                Done(sim, _manual);
                sim.Tick(0f);
                Assert.IsTrue(sim.DefensePriority.SetRule(rule));
                var raid = sim.RaidFleet;
                raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
                var first = raid.CounterTargetNow;
                AssertPart(rule == DefenseRule.Largest ? RaidPartKind.ShieldGen : RaidPartKind.MainGunA, first, "보이는 노림 = 반격 대상");
                for (int t = 0; t < 60; t++) // 예보 30초 → 두 파 (다음 쏘기는 쉬었다가 = 60초 안에는 없음)
                    sim.Tick(1f);
                Assert.Greater(sim.Session.MeteorsIntercepted, 0, "격추 = 반격");
                Assert.LessOrEqual(sim.Session.MeteorsIntercepted, 10, "한 번 쏘기 = 두 파 × 다섯 발까지");
                var f = raid.Flagship;
                Assert.AreEqual(f.MaxHp, f.Hp, Eps, "함교는 그대로 (규칙이 고른 파츠만)");
                var gunA = f.Part(RaidPartKind.MainGunA);
                var shield = f.Part(RaidPartKind.ShieldGen);
                if (rule == DefenseRule.FlagshipParts)
                {
                    Assert.Less(gunA.Hp, gunA.MaxHp, "좌현 주포부터");
                    Assert.AreEqual(shield.MaxHp, shield.Hp, Eps, "방패 발생기는 아직");
                }
                else
                {
                    Assert.Less(shield.Hp, shield.MaxHp, "방패 발생기부터");
                    Assert.AreEqual(gunA.MaxHp, gunA.Hp, Eps, "주포는 그대로");
                }
                Assert.AreEqual(f.Part(RaidPartKind.Hangar).MaxHp, f.Part(RaidPartKind.Hangar).Hp, Eps);
                Assert.AreEqual(f.Part(RaidPartKind.Engine).MaxHp, f.Part(RaidPartKind.Engine).Hp, Eps);
            }
        }

        // ---------------- 거주 쪽 먼저 ----------------

        [Test]
        public void HomesFirst_RicochetSkipsHomes_DecoysPullHomeBoundFirst()
        {
            SetRicochet(1f);
            foreach (bool homesFirst in new[] { false, true })
            {
                // 난수 0 = 첫 후보: 운석이 실드 안 블록을 노림 → 늘 빗겨냄 → 늘 튕김 → 실드 밖 첫 후보 = 집 (기본) / 그다음 블록 (거주 쪽 먼저)
                var sim = Sim(Expansion(withManual: true, grade: -1), seeded: false);
                var target = Place(sim, _block, 1, 0, 0);
                var wall = Place(sim, _wall, 2, 0, 0);
                var home = Place(sim, _home, -1, 0, 0);
                var other = Place(sim, _block, -2, 0, 0);
                if (homesFirst)
                {
                    Done(sim, _manual);
                    sim.Tick(0f);
                    Assert.IsTrue(sim.DefensePriority.SetRule(DefenseRule.Habitat));
                    Assert.IsTrue(DefensePriority.HomesFirst(sim));
                }
                var flights = new List<MeteorFlight>();
                sim.MeteorResolved += flights.Add;
                sim.Events.Trigger(_meteor);
                Assert.AreEqual(1, flights.Count, "운석 1발");
                Assert.AreSame(target, flights[0].Target);
                Assert.AreSame(wall, flights[0].DeflectedBy, "실드가 빗겨냄");
                Assert.AreSame(homesFirst ? other : home, flights[0].RicochetTarget, homesFirst ? "거주 쪽 먼저 = 집으로 튕기지 않음" : "기본 = 지금 그대로 (첫 후보 = 집)");
                Assert.AreEqual(!homesFirst, sim.Damage.IsDamaged(home));
            }
            // 튕길 곳이 집뿐이면 그대로 집 (튕길 곳이 사라지지 않음)
            var only = new List<ModuleInstance>();
            var grid = new StationGrid();
            Assert.IsTrue(grid.TryPlace(_home, Vector3Int.zero, 0, out var h));
            only.Add(h);
            DefensePriority.PreferAwayFromHomes(only);
            Assert.AreEqual(1, only.Count, "집뿐이면 빼지 않음");

            // 장갑 격벽 끌어오기 차례 (한 이벤트에 격벽 하나 = 1발): 기본 = 목록 순서, 거주 쪽 먼저 = 집을 노린 운석부터
            Assert.IsTrue(grid.TryPlace(_decoy, new Vector3Int(1, 0, 0), 0, out var decoy));
            Assert.IsTrue(grid.TryPlace(_block, new Vector3Int(2, 0, 0), 0, out var block));
            var defense = new DefenseSystem(_config, _ => 1f);
            var targets = new List<ModuleInstance> { block, h };
            defense.RedirectToDecoys(grid, targets, () => 0f);
            Assert.AreSame(decoy, targets[0], "기본 = 앞의 운석 (블록을 노린 것)을 끌어옴");
            Assert.AreSame(h, targets[1]);
            targets = new List<ModuleInstance> { block, h };
            var order = DefensePriority.HomeFirstOrder(targets, new List<int>());
            CollectionAssert.AreEqual(new[] { 1, 0 }, order, "집을 노린 운석 먼저 (각 무리 안은 목록 순서)");
            defense.RedirectToDecoys(grid, targets, () => 0f, order);
            Assert.AreSame(block, targets[0]);
            Assert.AreSame(decoy, targets[1], "거주 쪽 먼저 = 집을 노린 운석을 끌어옴");
        }

        // ---------------- 규칙 · 세이브 ----------------

        [Test]
        public void Rule_OnlyAfterResearch_SaveOnlyWhenNotDefault_RoundTrip()
        {
            Assert.IsNull(new StationSimulation(Settings(null, seeded: false)).DefensePriority, "연구 확장 설정이 없는 판 = 시스템 없음");
            var sim = Sim(Expansion(withManual: true, grade: -1), seeded: false);
            var dp = sim.DefensePriority;
            Assert.IsNotNull(dp);
            Assert.IsNull(DefensePriority.ActiveRule(sim), "요격 교범 전 = 기본 순서");
            Assert.IsFalse(dp.CanChoose);
            Assert.IsFalse(dp.SetRule(DefenseRule.FlagshipParts));
            Assert.IsFalse(dp.Cycle());
            Assert.AreEqual(DefenseRule.Largest, dp.Rule);
            Assert.IsNull(Entry(StationStateSerializer.Capture(sim)));

            Done(sim, _manual);
            sim.Tick(0f);
            Assert.IsTrue(dp.CanChoose);
            Assert.AreEqual(DefenseRule.Largest, DefensePriority.ActiveRule(sim), "익히면 기본 = 큰 것 먼저");
            Assert.IsNull(Entry(StationStateSerializer.Capture(sim)), "기본 규칙 = 칸 없음");
            int changed = 0;
            dp.Changed += () => changed++;
            Assert.IsTrue(dp.Cycle());
            Assert.AreEqual(DefenseRule.Habitat, dp.Rule);
            Assert.IsTrue(dp.Cycle());
            Assert.AreEqual(DefenseRule.FlagshipParts, DefensePriority.ActiveRule(sim));
            Assert.AreEqual(2, changed);
            var entry = Entry(StationStateSerializer.Capture(sim));
            Assert.IsNotNull(entry, "기본이 아니면 저장");

            var copy = Sim(Expansion(withManual: true, grade: -1), seeded: false);
            copy.DefensePriority.Restore(entry.State, _ => null);
            Assert.AreEqual(DefenseRule.FlagshipParts, copy.DefensePriority.Rule, "왕복");
            copy.DefensePriority.Restore(null, _ => null);
            Assert.AreEqual(DefenseRule.Largest, copy.DefensePriority.Rule, "옛 세이브 · 칸 없음 = 큰 것 먼저");
            copy.DefensePriority.Restore("{\"Rule\":9}", _ => null);
            Assert.AreEqual(DefenseRule.Largest, copy.DefensePriority.Rule, "모르는 값 = 기본");

            Assert.IsTrue(dp.Cycle());
            Assert.AreEqual(DefenseRule.Largest, dp.Rule, "돌아 처음으로");
            Assert.IsNull(Entry(StationStateSerializer.Capture(sim)), "다시 기본 = 칸 없음");

            // 무료 몫 등급 = 판 데이터
            Assert.IsFalse(DefensePriority.FreeUnlocked(Sim(Expansion(withManual: false, grade: -1), seeded: false)), "-1 = 없음 (main · 서사판 그대로)");
            Assert.IsTrue(DefensePriority.FreeUnlocked(Sim(Expansion(withManual: false, grade: 0), seeded: false)), "닿은 등급 0 ≥ 0");
            Assert.IsFalse(DefensePriority.FreeUnlocked(Sim(Expansion(withManual: false, grade: 1), seeded: false)), "등급 전");
            Assert.IsFalse(DefensePriority.FreeUnlocked(new StationSimulation(Settings(null, seeded: false))), "설정 없음");
            Assert.IsTrue(DefensePriority.Shown(sim), "등급 전이라도 요격 교범을 익히면 보임");
        }

        // ---------------- 글 ----------------

        [Test]
        public void Ui_LinesCardAndButton_Texts()
        {
            var texts = new List<string>();
            var hidden = Sim(Expansion(withManual: true, grade: -1), seeded: false);
            var hiddenTurret = Place(hidden, _turret, 1, 0, 0);
            Assert.AreEqual("", DefensePriorityUi.TurretLine(hidden, hiddenTurret), "등급 전 · 요격 교범 전 = 줄 없음 (지금 창 그대로)");
            hidden.RaidFleet.Start(RaidStage.Fleet, ContactFaction.Outlaw, "무법 선단");
            Assert.IsNull(DefensePriorityUi.RaidLine(hidden), "습격 창 줄도 없음");

            var sim = Sim(Expansion(withManual: true, grade: 0), seeded: false);
            var turret = Place(sim, _turret, 1, 0, 0);
            var block = Place(sim, _block, -1, 0, 0);
            Assert.AreEqual("", DefensePriorityUi.TurretLine(sim, block), "포탑 계통만");
            string idle = DefensePriorityUi.TurretLine(sim, turret);
            texts.Add(idle);
            StringAssert.Contains("노림", idle);
            StringAssert.Contains("대기 (위협 없음)", idle);
            StringAssert.Contains("<size=85%>", idle, "정보 창 글 85 % (최소 13 px)");
            StringAssert.DoesNotContain("규칙", idle, "요격 교범 전 = 규칙 글 없음");
            Assert.IsNull(DefensePriorityUi.RaidLine(sim), "습격 중에만");

            sim.MeteorShower.BeginWarning(10f);
            string shower = DefensePriorityUi.TurretLine(sim, turret);
            texts.Add(shower);
            StringAssert.Contains("유성우", shower);
            StringAssert.Contains("범위 안 앞면", shower);
            sim.MeteorShower.CancelWarning();

            sim.RaidFleet.Start(RaidStage.Fleet, ContactFaction.Outlaw, "무법 선단");
            string fleet = DefensePriorityUi.TurretLine(sim, turret);
            texts.Add(fleet);
            StringAssert.Contains("반격 <b>호위함</b> (멀쩡 · 4/4)", fleet, "이름 · 손상 단계 글자 · 체력 (색만으로 X)");
            string fleetRaid = DefensePriorityUi.RaidLine(sim);
            texts.Add(fleetRaid);
            StringAssert.Contains("포탑 반격 노림", fleetRaid);
            sim.RaidFleet.DamageShip(0, 2f);
            StringAssert.Contains("(연기 · 2/4)", DefensePriorityUi.RaidLine(sim));
            for (int i = 0; i < sim.RaidFleet.Ships.Count; i++)
                sim.RaidFleet.DamageShip(i, 100f);
            Assert.IsFalse(sim.RaidFleet.Active);

            sim.RaidFleet.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            string random = DefensePriorityUi.RaidLine(sim);
            texts.Add(random);
            StringAssert.Contains("<b>기함</b> (파츠 무작위 · 나머지 함교)", random, "기본 = 지금 그대로");

            Done(sim, _manual);
            sim.Tick(0f);
            string largest = DefensePriorityUi.RaidLine(sim);
            texts.Add(largest);
            StringAssert.Contains("<b>기함 방패 발생기</b>", largest);
            StringAssert.Contains("규칙</color> 큰 것 먼저", largest);
            StringAssert.Contains("규칙</color> 큰 것 먼저", DefensePriorityUi.TurretLine(sim, turret));
            Assert.IsTrue(sim.DefensePriority.SetRule(DefenseRule.FlagshipParts));
            string parts = DefensePriorityUi.RaidLine(sim);
            texts.Add(parts);
            StringAssert.Contains("<b>기함 좌현 주포</b>", parts);
            foreach (var p in sim.RaidFleet.Flagship.Parts)
                sim.RaidFleet.DamagePart(p.Kind, 1000f);
            string bridge = DefensePriorityUi.RaidLine(sim);
            texts.Add(bridge);
            StringAssert.Contains("<b>기함 함교</b>", bridge);
            StringAssert.DoesNotContain("방패 발생기가 피해를 줄임", bridge, "방패가 꺾임");

            sim.Damage.Damage(turret);
            string stopped = DefensePriorityUi.TurretLine(sim, turret);
            texts.Add(stopped);
            StringAssert.Contains("멈춤", stopped, "파손 포탑 = 노리지 않음 (글로)");
            StringAssert.Contains("<b>반격할 포탑 없음</b>", stopped, "습격 중 가동 중인 포탑 없음 = 반격할 포탑 없음 (사용자 결정 2026-11-30)");
            string noCounter = DefensePriorityUi.RaidLine(sim);
            texts.Add(noCounter);
            StringAssert.Contains("<b>반격할 포탑 없음</b>", noCounter);

            var node = new ResearchLinkedNode { Linked = _manual, State = LinkedNodeState.Active };
            Assert.IsTrue(DefensePriorityUi.IsGiver(_manual));
            Assert.IsTrue(DefensePriorityUi.CanCycle(sim, node));
            string card = ResearchNodeCard.LinkedContent(sim, null, node, true, false);
            texts.Add(card);
            StringAssert.Contains("지금 노리는 대상 = ", card, "보는 곳 줄");
            StringAssert.Contains("<b>[기함 파츠 먼저]</b>", card, "고른 것 = 괄호 + 굵게 (색만으로 X)");
            var buttons = ResearchNodeCard.LinkedButtons(node, false, sim);
            Assert.IsTrue(buttons.Queue);
            Assert.AreEqual(DefensePriorityUi.CycleText, buttons.QueueText, "셋째 단추 자리 [규칙 바꾸기]");
            DefensePriorityUi.Cycle(sim);
            Assert.AreEqual(DefenseRule.Largest, sim.DefensePriority.Rule);
            string cardLargest = DefensePriorityUi.CardLines(sim);
            texts.Add(cardLargest);
            StringAssert.Contains("<b>[큰 것 먼저]</b>", cardLargest);
            foreach (DefenseRule r in Enum.GetValues(typeof(DefenseRule)))
                texts.Add(DefensePriority.Describe(r));
            node.State = LinkedNodeState.ExperienceWaiting;
            Assert.IsFalse(DefensePriorityUi.CanCycle(sim, node), "켜지기 전 카드엔 없음");
            Assert.IsFalse(ResearchNodeCard.LinkedButtons(node, false, sim).Queue);
            StringAssert.DoesNotContain("지금 노리는 대상 = ", ResearchNodeCard.LinkedContent(sim, null, node, true, false));
            var other = Create<LinkedResearchData>();
            other.EditorSet("다른 연구", ResearchCategory.Defense, null, new ResearchLevel
            {
                StartCost = new List<ResourceAmount>(), Description = "x",
                Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = ResearchStat.EarlyWarningExtra, Value = 20f } },
            });
            Assert.IsFalse(DefensePriorityUi.IsGiver(other));

            var names = new List<string>(Enum.GetNames(typeof(DefenseRule)));
            names.AddRange(Enum.GetNames(typeof(RaidPartKind)));
            names.AddRange(Enum.GetNames(typeof(RaidShipClass)));
            foreach (var t in texts)
            {
                Assert.IsFalse(t.Contains(" "), "U+00A0 (글꼴에 없음): " + t);
                Assert.IsFalse(t.Contains("—"), "U+2014 (글꼴에 없음): " + t);
                foreach (var n in names)
                    StringAssert.DoesNotContain(n, t, $"enum 이름 '{n}'이 화면 글에 나옴");
            }
        }

        // ---------------- 3D 조준 테 (⑩-7 후속) ----------------

        [Test]
        public void Ring_TargetIsCounterTarget_FaintPartsAndNoTurretHides()
        {
            var hidden = Sim(Expansion(withManual: true, grade: -1), seeded: false);
            Place(hidden, _turret, 1, 0, 0);
            hidden.RaidFleet.Start(RaidStage.Fleet, ContactFaction.Outlaw, "무법 선단");
            Assert.AreEqual(0, Rings(hidden).Count, "등급 전 · 요격 교범 전 = 테 없음 (노림 글과 같이)");

            var bare = Sim(Expansion(withManual: true, grade: 0), seeded: false);
            Place(bare, _block, 1, 0, 0);
            bare.RaidFleet.Start(RaidStage.Fleet, ContactFaction.Outlaw, "무법 선단");
            Assert.AreEqual(0, Rings(bare).Count, "포탑이 없으면 반격도 없음 = 테 숨김 (사용자 결정 2026-11-30)");
            string bareLine = DefensePriorityUi.RaidLine(bare);
            StringAssert.Contains("<b>반격할 포탑 없음</b>", bareLine);
            StringAssert.Contains("(포탑 없음)", bareLine);

            var sim = Sim(Expansion(withManual: true, grade: 0), seeded: false);
            var turret = Place(sim, _turret, 1, 0, 0);
            Assert.AreEqual(0, Rings(sim).Count, "습격 중에만");
            var raid = sim.RaidFleet;
            raid.Start(RaidStage.Fleet, ContactFaction.Outlaw, "무법 선단");
            AssertOneRing(sim, "함대 = 살아 있는 첫 함선");
            Assert.AreEqual(0, Rings(sim)[0].Ship);
            Assert.IsFalse(Rings(sim)[0].OnPart, "함선 전체");
            raid.DamageShip(0, 100f);
            AssertOneRing(sim, "첫 함선이 꺾이면 다음 함선으로 옮겨 감");
            Assert.AreEqual(1, Rings(sim)[0].Ship);
            for (int i = 0; i < raid.Ships.Count; i++)
                raid.DamageShip(i, 100f);
            Assert.IsFalse(raid.Active);
            Assert.AreEqual(0, Rings(sim).Count, "습격이 끝나면 숨김");

            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            AssertFaintParts(sim, 5, "기함 기본 = 파츠 무작위 → 살아 있는 파츠마다 옅은 테");
            raid.DamagePart(RaidPartKind.Hangar, 1000f);
            AssertFaintParts(sim, 4, "꺾인 파츠 (격납고)의 테는 사라짐");
            foreach (var r in Rings(sim))
                Assert.AreNotEqual(RaidPartKind.Hangar, r.Part);
            Done(sim, _manual);
            sim.Tick(0f);
            AssertOneRing(sim, "큰 것 먼저 = 큰 테 하나");
            Assert.AreEqual(RaidPartKind.ShieldGen, Rings(sim)[0].Part);
            Assert.IsTrue(sim.DefensePriority.SetRule(DefenseRule.FlagshipParts));
            AssertOneRing(sim, "규칙을 바꾸면 테도 옮겨 감");
            Assert.AreEqual(RaidPartKind.MainGunA, Rings(sim)[0].Part);
            raid.DamagePart(RaidPartKind.MainGunA, 1000f);
            AssertOneRing(sim, "파츠가 꺾이면 다음 파츠");
            Assert.AreEqual(RaidPartKind.MainGunB, Rings(sim)[0].Part);
            foreach (var p in raid.Flagship.Parts)
                if (p.Alive) // 이미 꺾인 파츠를 또 치면 DamagePart가 함교 (선체)로 넘겨 기함이 꺾이고 습격이 끝남
                    raid.DamagePart(p.Kind, 1000f);
            Assert.IsTrue(raid.Active, "파츠만 꺾음 (기함은 살아 있음)");
            AssertOneRing(sim, "다 꺾이면 함교");
            Assert.AreEqual(RaidPartKind.Bridge, Rings(sim)[0].Part);
            StringAssert.Contains("<b>기함 함교</b>", DefensePriorityUi.RaidLine(sim), "글 줄과 같은 대상");

            sim.Damage.Damage(turret);
            Assert.IsFalse(DefensePriority.CanCounter(sim));
            Assert.AreEqual(0, Rings(sim).Count, "가동 중인 포탑이 없으면 테 숨김");
            string none = DefensePriorityUi.RaidLine(sim);
            StringAssert.Contains("<b>반격할 포탑 없음</b>", none, "습격 창 줄");
            StringAssert.Contains("(포탑 1곳 가동률 0)", none, "까닭 = 포탑 수 · 가동률");
            StringAssert.DoesNotContain("포탑 반격 노림", none);
            string line = DefensePriorityUi.TurretLine(sim, turret);
            StringAssert.Contains("멈춤 (가동률 0) · <b>반격할 포탑 없음</b>", line, "정보 창 노림 줄");
        }

        private static List<SpaceStation.Building.RaidFleetView.RingTarget> Rings(StationSimulation sim)
            => SpaceStation.Building.RaidFleetView.RingTargetsFor(sim, new List<SpaceStation.Building.RaidFleetView.RingTarget>());

        /// <summary>대상이 하나로 정해짐 = 큰 테 하나, 대상 = 포탑 반격 노림 대상 (습격 창 · 정보 창 노림 줄이 쓰는 것).</summary>
        private static void AssertOneRing(StationSimulation sim, string message)
        {
            var rings = Rings(sim);
            var aim = sim.RaidFleet.CounterTargetNow;
            Assert.IsTrue(aim.Valid, message);
            Assert.IsFalse(aim.RandomPart, message);
            Assert.AreEqual(1, rings.Count, message);
            var ring = rings[0];
            Assert.IsFalse(ring.Faint, message + " (큰 테)");
            Assert.AreEqual(aim.Ship, ring.Ship, message);
            Assert.AreEqual(aim.HasPart, ring.OnPart, message);
            if (aim.HasPart)
                Assert.AreEqual(aim.Part, ring.Part, message);
        }

        /// <summary>기본 기함 "파츠 무작위" = 기함의 살아 있는 파츠마다 옅은 테 하나 (차례 = 파츠 목록).</summary>
        private static void AssertFaintParts(StationSimulation sim, int alive, string message)
        {
            var rings = Rings(sim);
            var aim = sim.RaidFleet.CounterTargetNow;
            Assert.IsTrue(aim.Valid && aim.RandomPart, message);
            Assert.AreEqual(RaidShipClass.Flagship, sim.RaidFleet.Ships[aim.Ship].Class, "호위함이 아니라 기함");
            var want = new List<RaidPartKind>();
            foreach (var p in sim.RaidFleet.Flagship.Parts)
                if (p.Alive)
                    want.Add(p.Kind);
            Assert.AreEqual(alive, want.Count, message);
            Assert.AreEqual(want.Count, rings.Count, message);
            for (int i = 0; i < rings.Count; i++)
            {
                Assert.IsTrue(rings[i].Faint, message + " (옅은 테)");
                Assert.IsTrue(rings[i].OnPart, message);
                Assert.AreEqual(aim.Ship, rings[i].Ship, message);
                Assert.AreEqual(want[i], rings[i].Part, message);
            }
        }

        // ---------------- 도우미 ----------------

        private static void AssertPart(RaidPartKind kind, CounterTarget t, string message)
        {
            Assert.IsTrue(t.Valid, message);
            Assert.IsTrue(t.HasPart, message);
            Assert.IsFalse(t.RandomPart, message);
            Assert.AreEqual(kind, t.Part, message);
        }

        private static RaidShip Ship(RaidShipClass cls, float hp) => new RaidShip { Class = cls, Hp = hp, MaxHp = Math.Max(1f, hp) };

        private static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

        private static SystemState Entry(StationState state) => state.Systems.Find(s => s.Key == DefensePrioritySystem.SystemKey);

        private static void Done(StationSimulation sim, LinkedResearchData linked)
            => sim.ResearchExpansion.Restore("{\"Researched\":[],\"LinkedDone\":[\"" + linked.name + "\"],\"Recipes\":[],\"LinkedProjects\":[]}", _ => null);

        private static string Json(StationSimulation sim, bool dropExpansion)
        {
            var state = StationStateSerializer.Capture(sim);
            if (dropExpansion)
                state.Systems.RemoveAll(s => s.Key == ResearchExpansionSystem.SystemKey);
            return JsonUtility.ToJson(state);
        }

        private void SetMeteorHits(int hits)
        {
            var g = new SerializedObject(_grades);
            var grade = g.FindProperty("_grades").GetArrayElementAtIndex(0);
            grade.FindPropertyRelative("_meteorHitsMin").intValue = hits;
            grade.FindPropertyRelative("_meteorHitsMax").intValue = hits;
            g.ApplyModifiedPropertiesWithoutUndo();
        }

        private void SetRicochet(float chance)
        {
            var so = new SerializedObject(_config);
            so.FindProperty("_shieldRicochetChance").floatValue = chance;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>연구 확장 설정 (연계 = 요격 교범 하나 또는 없음) + 무료 몫 등급 (-1 = 없음).</summary>
        private ResearchExpansionConfig Expansion(bool withManual, int grade)
        {
            var c = Create<ResearchExpansionConfig>();
            c.EditorSet(new List<RecipeResearchCost>(), withManual ? new List<LinkedResearchData> { _manual } : new List<LinkedResearchData>());
            c.EditorSetDefenseTarget(grade);
            return c;
        }

        /// <summary>seeded = 씨앗 난수 (시계열 시험) / 아니면 늘 0 (첫 후보 · 모든 확률 판정 성공).</summary>
        private StationSimulationSettings Settings(ResearchExpansionConfig expansion, bool seeded)
        {
            Func<float> main = () => 0f, hazard = () => 0f;
            if (seeded)
            {
                var a = new System.Random(7);
                var h = new System.Random(11);
                main = () => (float)a.NextDouble();
                hazard = () => (float)h.NextDouble();
            }
            return new StationSimulationSettings
            {
                Balance = _config,
                Grades = _grades,
                CoreModule = _core,
                Events = new List<GameEventData> { _meteor },
                Random01 = main,
                HazardRandom01 = hazard,
                ResearchCategories = new List<ResearchCategoryData>(),
                ResearchExpansion = expansion,
                Contact = _contact,
                CrateSeed = 1,
            };
        }

        private StationSimulation Sim(ResearchExpansionConfig expansion, bool seeded) => new StationSimulation(Settings(expansion, seeded));

        private static ModuleInstance Place(StationSimulation sim, ModuleData data, int x, int y, int z)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, new Vector3Int(x, y, z), 0, out var m), data.name);
            return m;
        }

        private ModuleData Module(string name, bool removable = true, int housing = 0, float turret = 0f, float shield = 0f)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
            so.FindProperty("_displayName").stringValue = name;
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            Fill(so.FindProperty("_buildCost"), R(ResourceType.Metal, 40));
            so.FindProperty("_housingCapacity").intValue = housing;
            if (turret > 0f)
            {
                so.FindProperty("_turretRadius").intValue = 6;
                so.FindProperty("_turretInterceptChance").floatValue = turret;
            }
            if (shield > 0f)
            {
                so.FindProperty("_shieldRadius").intValue = 1;
                so.FindProperty("_shieldReduction").floatValue = shield;
            }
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
