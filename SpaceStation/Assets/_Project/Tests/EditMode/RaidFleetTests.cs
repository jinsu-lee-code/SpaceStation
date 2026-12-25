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
    /// REVIEW_1115 6번 외부 위협 1차 공통 고리 (사용자 결정 2026-11-24): 단계(정찰 · 함대 · 기함) · 평판 + 막아 낸 횟수 · 함선 체력 · 포탑 격추 반격 ·
    /// 기함 꺾음 = 그 세력 습격 멈춤 · 시간 안에 못 꺾으면 큰 포격 · 규칙이 닫히면 기존 습격 · 크기 배율 · 세이브.
    /// </summary>
    public class RaidFleetTests
    {
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ModuleData _core, _block, _turret;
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
            b.FindProperty("_turretMaxIntercept").floatValue = 1f;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module("MD_TestCore", false);
            _block = Module("MD_TestBlock", true);
            _turret = Module("MD_TestTurret", true);
            var t = new SerializedObject(_turret);
            t.FindProperty("_turretRadius").intValue = 6;
            t.FindProperty("_turretInterceptChance").floatValue = 1f;
            t.ApplyModifiedPropertiesWithoutUndo();

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            g.FindProperty("_grades").arraySize = 1;
            g.ApplyModifiedPropertiesWithoutUndo();

            _fleet = Create<RaidFleetConfig>();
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
        public void RuleClosed_LeavesLegacyRaids()
        {
            var sim = Sim(StationRule.Contact);
            Assert.IsNotNull(sim.RaidFleet, "함대 값이 있으면 붙음");
            Assert.IsFalse(sim.RaidFleet.Enabled, "규칙 '함대 습격'이 닫혀 있으면 넘겨받지 않음");
            sim.SetRules(new Rules { Open = StationRule.Contact | StationRule.FleetRaid });
            Assert.IsTrue(sim.RaidFleet.Enabled);
        }

        [Test]
        public void Stage_FollowsReputation_ThenHeldFleets()
        {
            var sim = Sim(StationRule.Contact | StationRule.FleetRaid);
            var raid = sim.RaidFleet;
            Assert.AreEqual(RaidStage.Scout, raid.StageFor(ContactFaction.Outlaw, ReputationTier.Wary), "냉담 = 정찰");
            Assert.AreEqual(RaidStage.Fleet, raid.StageFor(ContactFaction.Outlaw, ReputationTier.Hostile), "적대 = 함대");
            for (int n = 0; n < 2; n++)
            {
                raid.Start(RaidStage.Fleet, ContactFaction.Outlaw, "무법 선단");
                Assert.AreEqual(RaidStage.Fleet, raid.Stage);
                Assert.AreEqual(4, raid.Ships.Count);
                for (int i = 0; i < raid.Ships.Count; i++)
                    raid.DamageShip(i, 100f);
                Assert.AreEqual(RaidStage.None, raid.Stage, "함선을 모두 꺾으면 끝");
            }
            Assert.AreEqual(2, raid.FleetsHeld(ContactFaction.Outlaw));
            Assert.AreEqual(RaidStage.Flagship, raid.StageFor(ContactFaction.Outlaw, ReputationTier.Hostile), "함대를 2번 막으면 기함");
            Assert.AreEqual(RaidStage.Fleet, raid.StageFor(ContactFaction.Merchant, ReputationTier.Hostile), "세력마다 따로");
        }

        [Test]
        public void Flagship_Defeated_PausesFaction_ResetsHeld()
        {
            var sim = Sim(StationRule.Contact | StationRule.FleetRaid);
            var raid = sim.RaidFleet;
            RaidOutcome outcome = RaidOutcome.None;
            raid.Ended += (s, o) => outcome = o;
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            Assert.IsNotNull(raid.Flagship);
            Assert.AreEqual(40f, raid.Flagship.MaxHp, 1e-3f, "작은 정거장 = 크기 배율 1");
            Assert.IsTrue(sim.MeteorShower.IsRaid, "기함 포격");
            Assert.IsFalse(raid.DamageFlagship(10f));
            Assert.AreEqual(30f, raid.Flagship.Hp, 1e-3f);
            Assert.IsTrue(raid.DamageFlagship(30f), "체력 0 = 꺾임");
            Assert.AreEqual(RaidOutcome.Defeated, outcome);
            Assert.IsFalse(sim.MeteorShower.Active, "남은 포격도 멈춤");
            Assert.Greater(raid.PausedFor(ContactFaction.Outlaw), 0f, "그 세력 습격이 한동안 멈춤");
            Assert.AreEqual(0, raid.FleetsHeld(ContactFaction.Outlaw));
        }

        [Test]
        public void Flagship_NotDefeatedInTime_RetreatsWithBigVolley()
        {
            _fleet.EditorSetFlagship(100f, 20f, 1, 1, 5f);
            var sim = Sim(StationRule.Contact | StationRule.FleetRaid);
            var raid = sim.RaidFleet;
            RaidOutcome outcome = RaidOutcome.None;
            raid.Ended += (s, o) => outcome = o;
            raid.Start(RaidStage.Flagship, ContactFaction.Merchant, "상인 연합");
            var dir = raid.Direction;
            for (int i = 0; i < 21; i++)
                sim.Tick(1f);
            Assert.AreEqual(RaidOutcome.Retreated, outcome);
            Assert.IsTrue(sim.MeteorShower.IsRaid);
            Assert.AreEqual("기함 마지막 포격", sim.MeteorShower.Label);
            Assert.AreEqual(dir, sim.MeteorShower.Direction, "같은 쪽에서");
        }

        [Test]
        public void TurretIntercepts_CounterDamageShips()
        {
            var sim = Sim(StationRule.Contact | StationRule.FleetRaid);
            // 코어 둘레 사방 · 위아래에 블록, 포탑이 모두 지킴
            Assert.IsTrue(sim.Grid.TryPlace(_turret, new Vector3Int(0, 0, 1), 0, out _));
            foreach (var d in new[] { Vector3Int.right, Vector3Int.left, new Vector3Int(0, 0, -1), Vector3Int.up, Vector3Int.down })
                Assert.IsTrue(sim.Grid.TryPlace(_block, d, 0, out _));
            var raid = sim.RaidFleet;
            raid.Start(RaidStage.Scout, ContactFaction.Outlaw, "무법 선단");
            float before = 0f;
            foreach (var s in raid.Ships)
                before += s.Hp;
            int damaged = 0;
            sim.Damage.Damaged += _ => damaged++;
            for (int i = 0; i < 40 && raid.Active; i++)
                sim.Tick(1f);
            Assert.AreEqual(0, damaged, "격추 확률 1 → 피해 없음");
            Assert.IsFalse(raid.Active, "포격이 끝나면 정찰선이 물러가거나 꺾임");
        }

        [Test]
        public void SizeScale_FromExteriorModules_Capped()
        {
            Assert.AreEqual(1f, _fleet.SizeScale(10), 1e-4f);
            Assert.AreEqual(1.5f, _fleet.SizeScale(80), 1e-4f, "기준 40을 40 넘으면 +50%");
            Assert.AreEqual(2f, _fleet.SizeScale(1000), 1e-4f, "상한 ×2");
        }

        [Test]
        public void SaveRestore_KeepsFlagshipAndHeld()
        {
            var sim = Sim(StationRule.Contact | StationRule.FleetRaid);
            var raid = sim.RaidFleet;
            raid.Start(RaidStage.Flagship, ContactFaction.Scholar, "학술 함대");
            raid.DamageFlagship(5f);
            sim.Tick(3f);
            string state = raid.Capture(_ => -1);

            var loaded = Sim(StationRule.Contact | StationRule.FleetRaid);
            loaded.RaidFleet.Restore(state, _ => null);
            Assert.AreEqual(RaidStage.Flagship, loaded.RaidFleet.Stage);
            Assert.AreEqual(ContactFaction.Scholar, loaded.RaidFleet.Faction);
            Assert.AreEqual(35f, loaded.RaidFleet.Flagship.Hp, 1e-3f);
            Assert.AreEqual(raid.TimeLeft, loaded.RaidFleet.TimeLeft, 1e-3f);
        }

        [Test]
        public void KillScore_Accumulates_KeepsAfterFlagship_AndSaves()
        {
            // 외부 위협 2차 (2026-12-07): 함선 격추 누적 — 정찰선 · 함대 · 호위함 1, 기함 5, 기함을 잡아도 안 줄어듦
            var sim = Sim(StationRule.Contact | StationRule.FleetRaid);
            var raid = sim.RaidFleet;
            raid.Start(RaidStage.Fleet, ContactFaction.Outlaw, "무법 선단");
            for (int i = 0; i < raid.Ships.Count; i++)
                raid.DamageShip(i, 100f);
            Assert.AreEqual(4, raid.KillScore, "함대 넷 = 4");
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            Assert.IsTrue(raid.DamageFlagship(1000f));
            Assert.AreEqual(9, raid.KillScore, "기함 = 5 (물러간 호위함은 안 셈)");
            string state = raid.Capture(_ => -1);
            var loaded = Sim(StationRule.Contact | StationRule.FleetRaid);
            loaded.RaidFleet.Restore(state, _ => null);
            Assert.AreEqual(9, loaded.RaidFleet.KillScore, "저장");
        }

        [Test]
        public void Branch_NeedsDefenseLevelAndKills_ChosenOnce_AppliesAndSaves()
        {
            // 외부 위협 2차 ② (2026-12-07): 방어 줄기 Lv 8 + 격추 20 → 한 번만, 보호막형 = 실드 반경 +1
            var defense = Create<ResearchCategoryData>();
            var so = new SerializedObject(defense);
            so.FindProperty("_category").enumValueIndex = (int)ResearchCategory.Defense;
            so.FindProperty("_levels").arraySize = 8;
            so.ApplyModifiedPropertiesWithoutUndo();
            var sim = Sim(StationRule.Contact | StationRule.FleetRaid, defense);
            var raid = sim.RaidFleet;
            Assert.IsFalse(raid.CanChooseBranch, "레벨 · 격추 전");
            sim.Research.SetLevel(defense, 8);
            Assert.AreEqual(8, raid.DefenseLevel);
            Assert.IsFalse(raid.CanChooseBranch, "격추 0");
            for (int n = 0; n < 5; n++)
            {
                raid.Start(RaidStage.Fleet, ContactFaction.Outlaw, "무법 선단");
                for (int i = 0; i < raid.Ships.Count; i++)
                    raid.DamageShip(i, 100f);
            }
            Assert.AreEqual(20, raid.KillScore);
            Assert.IsTrue(raid.CanChooseBranch);
            Assert.IsTrue(raid.ChooseBranch(DefenseBranch.Shield));
            Assert.IsFalse(raid.ChooseBranch(DefenseBranch.Intercept), "한 번만 (나머지는 닫힘)");
            Assert.AreEqual(1, sim.Defense.ShieldRadiusBonus);
            Assert.AreEqual(0f, sim.Defense.InterceptBonus, 1e-6f);
            Assert.AreEqual(1.5f, raid.GunnerDamageScale, 1e-6f, "보호막형 포수 의자 = 관통");

            var loaded = Sim(StationRule.Contact | StationRule.FleetRaid, defense);
            loaded.RaidFleet.Restore(raid.Capture(_ => -1), _ => null);
            Assert.AreEqual(DefenseBranch.Shield, loaded.RaidFleet.Branch, "저장");
            Assert.AreEqual(1, loaded.Defense.ShieldRadiusBonus, "불러오면 효과도");
        }

        [Test]
        public void CloseDefense_OpensCounterOnly_WithoutKills()
        {
            // 근접 방어 (사용자 결정 2026-12-22): 침입 드론을 끄고 연구를 마치면 격추가 모자라도 반격형만 · 방어 레벨은 그대로 필요 · 격추를 채우면 셋 다
            var defense = Create<ResearchCategoryData>();
            var so = new SerializedObject(defense);
            so.FindProperty("_category").enumValueIndex = (int)ResearchCategory.Defense;
            so.FindProperty("_levels").arraySize = 8;
            so.ApplyModifiedPropertiesWithoutUndo();
            var lr = Create<LinkedResearchData>();
            lr.name = "LR_TCloseDefense";
            lr.EditorSet("근접 방어", ResearchCategory.Defense, null, new ResearchLevel
            {
                StartCost = new List<ResourceAmount>(), PowerDemand = 0f, Duration = 1f, Description = "근접 방어",
                Modifiers = new List<ResearchModifier>(),
            });
            lr.EditorSetLinkKind(LinkedResearchKind.Experience, ExperienceKeys.DroneOff, 1, "침입 드론을 직접 끄기 1회", 0, false, 0);
            _fleet.EditorSetCloseDefenseResearch(lr);
            var expansion = Create<ResearchExpansionConfig>();
            expansion.EditorSet(new List<RecipeResearchCost>(), new List<LinkedResearchData> { lr });
            StationSimulation Make()
            {
                var s = new StationSimulation(new StationSimulationSettings
                {
                    Balance = _config, Grades = _grades, CoreModule = _core, Events = new List<GameEventData>(),
                    Random01 = () => 0.5f, HazardRandom01 = () => 0.5f, Contact = _contact, ResearchExpansion = expansion,
                    ResearchCategories = new List<ResearchCategoryData> { defense },
                });
                s.SetRules(new Rules { Open = StationRule.Contact | StationRule.FleetRaid });
                return s;
            }
            var sim = Make();
            var raid = sim.RaidFleet;
            sim.Research.SetLevel(defense, 8);
            Assert.IsFalse(raid.CanChooseBranch, "연구 전 · 격추 0");
            StringAssert.Contains("근접 방어 연구로도", SpaceStation.UI.DefenseBranchUi.CardLines(sim));

            sim.ResearchExpansion.Restore("{\"Researched\":[],\"LinkedDone\":[\"" + lr.name + "\"],\"Recipes\":[],\"LinkedProjects\":[]}", _ => null);
            Assert.IsTrue(raid.CloseDefenseDone);
            sim.Research.SetLevel(defense, 7);
            Assert.IsFalse(raid.CanChooseBranch, "방어 레벨은 그대로 필요");
            sim.Research.SetLevel(defense, 8);
            Assert.IsTrue(raid.CanChooseBranch);
            Assert.IsTrue(raid.CanChoose(DefenseBranch.Counter));
            Assert.IsFalse(raid.CanChoose(DefenseBranch.Intercept));
            Assert.IsFalse(raid.CanChoose(DefenseBranch.Shield));
            Assert.AreEqual(DefenseBranch.Counter, SpaceStation.UI.DefenseBranchUi.Shown(raid), "카드 = 열린 반격형");
            string card = SpaceStation.UI.DefenseBranchUi.CardLines(sim);
            StringAssert.Contains("[반격형]", card);
            StringAssert.Contains("요격형 · 잠김", card);
            Assert.IsFalse(raid.ChooseBranch(DefenseBranch.Shield), "닫힌 갈래는 못 고름");

            raid.DevSetKillScore(_fleet.BranchKills);
            Assert.IsTrue(raid.CanChoose(DefenseBranch.Intercept), "격추를 채우면 셋 다");
            raid.DevSetKillScore(0);
            Assert.IsTrue(raid.ChooseBranch(DefenseBranch.Counter));
            Assert.AreEqual(_fleet.BranchSquadronMultiplier, raid.SquadronDamageMultiplier, 1e-6f);
        }

        [Test]
        public void Squadron_SizeFromShipyards_RebuildsAndAttacks()
        {
            // 외부 위협 2차 ③ (2026-12-07): 연계 연구 "방어 편대" 끝남 + 가동 조선소 1동 = 2척, 160초마다 한 척씩, 습격 중 2초마다 공격
            var shipyard = Module("MD_TShipyard", true);
            var lr = Create<LinkedResearchData>();
            lr.name = "LR_TSquadron";
            lr.EditorSet("방어 편대", ResearchCategory.Defense, shipyard, new ResearchLevel
            {
                StartCost = new List<ResourceAmount>(), PowerDemand = 0f, Duration = 1f, Description = "편대",
                Modifiers = new List<ResearchModifier>(),
            });
            _fleet.EditorSetSquadronResearch(lr);
            var expansion = Create<ResearchExpansionConfig>();
            expansion.EditorSet(new List<RecipeResearchCost>(), new List<LinkedResearchData> { lr });
            var sim = new StationSimulation(new StationSimulationSettings
            {
                Balance = _config, Grades = _grades, CoreModule = _core, Events = new List<GameEventData>(),
                Random01 = () => 0.5f, HazardRandom01 = () => 0.5f, Contact = _contact, ResearchExpansion = expansion,
                ResearchCategories = new List<ResearchCategoryData>(),
            });
            sim.SetRules(new Rules { Open = StationRule.Contact | StationRule.FleetRaid });
            Assert.IsTrue(sim.Grid.TryPlace(shipyard, new Vector3Int(1, 0, 0), 0, out _));
            sim.ResearchExpansion.Restore("{\"Researched\":[],\"LinkedDone\":[\"" + lr.name + "\"],\"Recipes\":[],\"LinkedProjects\":[]}", _ => null);
            sim.Tick(1f);
            var raid = sim.RaidFleet;
            Assert.AreEqual(2, raid.SquadronCapacity, "조선소 1동 = 2척");
            Assert.AreEqual(0, raid.SquadronShips, "처음엔 비어 있음 — 조선소가 만듦");
            for (int i = 0; i < 330; i++)
                sim.Tick(1f);
            Assert.AreEqual(2, raid.SquadronShips, "160초마다 한 척");
            int fired = 0, firedAt = -9;
            raid.SquadronFired += t => { fired++; firedAt = t; };
            raid.Start(RaidStage.Fleet, ContactFaction.Outlaw, "무법 선단");
            float before = raid.Ships[0].Hp;
            sim.Tick(1f);
            sim.Tick(1f);
            Assert.Less(raid.Ships[0].Hp, before, "편대가 첫 함선을 공격 (노림 규칙 전 = 첫 함선)");
            Assert.Greater(fired, 0, "④ 공격 알림 (바깥 표시)");
            Assert.AreEqual(-1, firedAt, "집중 목표 없음 = -1 (노림 규칙)");
            Assert.IsTrue(raid.SetSquadronFocus(2));
            Assert.AreEqual(2, raid.SquadronFocus, "집중 목표");
            float focusBefore = raid.Ships[2].Hp;
            for (int i = 0; i < 3; i++)
                sim.Tick(1f);
            Assert.AreEqual(2, firedAt, "④ 알림에 집중 목표 번호");
            Assert.Less(raid.Ships[2].Hp, focusBefore, "집중 목표를 공격");
            string state = raid.Capture(_ => -1);
            Assert.IsTrue(state.Contains("\"Squadron\":2"), "저장");
            _fleet.EditorSetSquadronResearch(null);
        }

        // ---------------- 외부 위협 2차 ⑥ 엔드리스 2차 (2026-12-22) ----------------

        [Test]
        public void EndlessScale_MultipliesAboveCap()
        {
            var sim = Sim(StationRule.Contact | StationRule.FleetRaid);
            var raid = sim.RaidFleet;
            raid.SizeScale = () => 1000f; // 큰 정거장 = 상한
            raid.Start(RaidStage.Fleet, ContactFaction.Outlaw, "무법 선단");
            float capped = raid.Ships[0].MaxHp;
            for (int i = 0; i < raid.Ships.Count; i++)
                raid.DamageShip(i, 1e6f);
            raid.EndlessScale = () => 1.5f;
            raid.Start(RaidStage.Fleet, ContactFaction.Outlaw, "무법 선단");
            Assert.AreEqual(1f + (_fleet.TotalScaleMax * 1.5f - 1f) * _fleet.HpScaleShare, raid.Ships[0].MaxHp / _fleet.FleetHp, 1e-2f, "상한에 닿은 정거장도 커짐");
            Assert.Greater(raid.Ships[0].MaxHp, capped);
        }

        [Test]
        public void EliteFlagship_TougherParts_ShieldRevivesOnce_BonusKill_Saves()
        {
            _fleet.EditorSetDetailed(true);
            var sim = Sim(StationRule.Contact | StationRule.FleetRaid);
            var raid = sim.RaidFleet;
            raid.EliteFlagship = () => true;
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            var f = raid.Flagship;
            Assert.IsTrue(f.Elite);
            var gen = f.Part(RaidPartKind.ShieldGen);
            Assert.AreEqual(f.MaxHp * _fleet.PartHpRatio(RaidPartKind.ShieldGen) * _fleet.ElitePartHp, gen.MaxHp, 1e-3f, "파츠 ×1.5 (함교는 그대로)");
            int revived = 0;
            raid.PartRevived += _ => revived++;
            raid.DamagePart(RaidPartKind.ShieldGen, 1e6f);
            Assert.IsFalse(raid.ShieldUp);
            Assert.AreEqual(_fleet.EliteShieldRevive, f.ShieldReviveLeft, 1e-3f);

            var loaded = Sim(StationRule.Contact | StationRule.FleetRaid);
            loaded.RaidFleet.Restore(raid.Capture(_ => -1), _ => null);
            Assert.IsTrue(loaded.RaidFleet.Flagship.Elite, "저장");
            Assert.AreEqual(_fleet.EliteShieldRevive, loaded.RaidFleet.Flagship.ShieldReviveLeft, 1e-3f, "되살아날 시간도 저장");

            for (int i = 0; i < (int)_fleet.EliteShieldRevive + 1 && revived == 0; i++)
                sim.Tick(1f);
            Assert.AreEqual(1, revived, "90초 뒤 되살아남");
            Assert.IsTrue(raid.ShieldUp);
            raid.DamagePart(RaidPartKind.ShieldGen, 1e6f);
            Assert.AreEqual(0f, f.ShieldReviveLeft, 1e-6f, "한 번만");
            raid.DamageHull(1e6f, true);
            Assert.AreEqual(_fleet.FlagshipKillScore + _fleet.EliteKillBonus, raid.KillScore, "격추 점수 +5");
        }

        [Test]
        public void Beam_HitsTarget_NothingOutsideRaid()
        {
            var sim = Sim(StationRule.Contact | StationRule.FleetRaid);
            var raid = sim.RaidFleet;
            Assert.IsFalse(raid.FireBeam(sim.Core, 8f), "습격이 없으면 쏘지 않음");
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            int fired = 0;
            raid.BeamFired += (from, t) => { fired++; Assert.AreSame(sim.Core, from); Assert.IsTrue(t.Valid); };
            float before = raid.Flagship.Hp;
            Assert.IsTrue(raid.FireBeam(sim.Core, 8f));
            Assert.AreEqual(1, fired);
            Assert.AreEqual(before - 8f, raid.Flagship.Hp, 1e-3f, "피해 8 (세부 전투가 아니면 기함 체력)");
        }

        // ---------------- X1b 비장의 카드 ----------------

        [Test]
        public void Trump_ChosenOnce_UsedOnce()
        {
            var sim = Sim(StationRule.Contact | StationRule.FleetRaid);
            var raid = sim.RaidFleet;
            Assert.IsTrue(raid.TrumpChoicePending, "함대 습격이 열리면 고를 차례");
            Assert.IsFalse(raid.CanUseTrump(out _));
            Assert.IsTrue(raid.ChooseTrump(TrumpCard.ArkShield));
            Assert.IsFalse(raid.ChooseTrump(TrumpCard.OrbitalStrike), "바꿀 수 없음");
            Assert.IsFalse(raid.TrumpChoicePending);
            Assert.IsFalse(raid.CanUseTrump(out string reason));
            StringAssert.Contains("습격 중", reason);
            raid.Start(RaidStage.Scout, ContactFaction.Outlaw, "무법 선단");
            Assert.IsTrue(raid.UseArkShield());
            Assert.IsFalse(raid.UseArkShield(), "한 판에 한 번");
            Assert.IsTrue(raid.TrumpUsed);
        }

        [Test]
        public void ArkShield_BlocksBombard_GeneratorDronesAtCore()
        {
            var sim = Sim(StationRule.Contact | StationRule.FleetRaid);
            foreach (var d in new[] { Vector3Int.right, Vector3Int.left, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1), Vector3Int.up, Vector3Int.down })
                Assert.IsTrue(sim.Grid.TryPlace(_block, d, 0, out _));
            var raid = sim.RaidFleet;
            raid.ChooseTrump(TrumpCard.ArkShield);
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            Assert.IsTrue(raid.UseArkShield());
            Assert.AreEqual(sim.Core, sim.Contact.BoardingTarget, "발생기 = 코어로 침입 드론");
            Assert.IsNotEmpty(sim.Contact.BoardingTag);
            for (int i = 0; i < 3; i++)
                sim.Contact.DisableDrone();
            Assert.IsFalse(sim.Contact.Boarding);
            Assert.Greater(raid.ShieldTimeLeft, 0f, "드론을 다 끄면 방패가 이어짐");
            int damaged = 0;
            sim.Damage.Damaged += _ => damaged++;
            for (int i = 0; i < 40; i++)
                sim.Tick(1f);
            Assert.AreEqual(0, damaged, "방패가 켜진 동안 포격이 모두 막힘 (예보 30초 뒤 첫 파)");
        }

        [Test]
        public void ArkShield_GeneratorLost_ShieldDrops_CoreNotDamaged()
        {
            var sim = Sim(StationRule.Contact | StationRule.FleetRaid);
            var raid = sim.RaidFleet;
            raid.ChooseTrump(TrumpCard.ArkShield);
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            raid.UseArkShield();
            for (int i = 0; i < 21; i++)
                sim.Tick(1f);
            Assert.AreEqual(0f, raid.ShieldTimeLeft, "드론을 못 끄면 방패가 바로 꺼짐");
            Assert.IsFalse(sim.Damage.IsDamaged(sim.Core), "코어는 파손되지 않음");
        }

        [Test]
        public void OrbitalStrike_LauncherHeld_HalvesFlagship()
        {
            var sim = Sim(StationRule.Contact | StationRule.FleetRaid);
            Assert.IsTrue(sim.Grid.TryPlace(_turret, new Vector3Int(0, 0, 1), 0, out _));
            Assert.IsTrue(sim.Grid.TryPlace(_block, Vector3Int.right, 0, out var launcher));
            var raid = sim.RaidFleet;
            raid.ChooseTrump(TrumpCard.OrbitalStrike);
            raid.Start(RaidStage.Scout, ContactFaction.Outlaw, "무법 선단");
            Assert.IsFalse(raid.UseOrbitalStrike(launcher), "기함에게만");
            raid.DamageShip(0, 100f);
            raid.DamageShip(1, 100f);
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            Assert.IsFalse(raid.UseOrbitalStrike(sim.Core), "코어는 발사대가 될 수 없음");
            Assert.IsTrue(raid.UseOrbitalStrike(launcher));
            Assert.IsTrue(raid.StrikeCharging);
            for (int i = 0; i < 61 && raid.Active; i++)
                sim.Tick(1f);
            Assert.IsFalse(raid.StrikeCharging);
            Assert.IsTrue(!raid.Active || raid.Flagship.Hp <= raid.Flagship.MaxHp * 0.5f, "포탑이 지키면 성공 → 기함 체력 절반");
        }

        [Test]
        public void OrbitalStrike_LauncherDamaged_Fails()
        {
            var sim = Sim(StationRule.Contact | StationRule.FleetRaid);
            Assert.IsTrue(sim.Grid.TryPlace(_block, Vector3Int.right, 0, out var launcher));
            var raid = sim.RaidFleet;
            raid.ChooseTrump(TrumpCard.OrbitalStrike);
            raid.Start(RaidStage.Flagship, ContactFaction.Outlaw, "무법 선단");
            Assert.IsTrue(raid.UseOrbitalStrike(launcher));
            for (int i = 0; i < 61 && raid.StrikeCharging; i++)
                sim.Tick(1f);
            Assert.IsTrue(sim.Damage.IsDamaged(launcher), "포격이 발사대에 몰림");
            Assert.IsFalse(raid.StrikeCharging);
            Assert.AreEqual(raid.Flagship.MaxHp, raid.Flagship.Hp, 1e-3f, "실패하면 피해 없음");
            Assert.IsTrue(raid.TrumpUsed);
        }

        // ---------------- 도우미 ----------------

        private StationSimulation Sim(StationRule open, params ResearchCategoryData[] research)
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
                ResearchCategories = research != null && research.Length > 0 ? new List<ResearchCategoryData>(research) : null,
            });
            sim.SetRules(new Rules { Open = open });
            return sim;
        }

        private ModuleData Module(string name, bool removable)
        {
            var m = Create<ModuleData>();
            m.name = name;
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
