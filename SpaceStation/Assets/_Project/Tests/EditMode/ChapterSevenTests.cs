using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 14-5 7장 '마지막 항로' (사용자 결정 2026-11-30): 위기 '대함대' = 평판이 가장 낮은 세력의 기함 단계 · 판정 = 기함 결과 + 주민
    /// (깔끔 = 꺾음 + 떠난 주민 기준 이하 · 잃음 = 주민 0명 → 게임 오버가 아님 · 그 밖 = 피해) · 선택 목표 표시 ('우호' · 함대 막아 냄) · 저장.
    /// </summary>
    public class ChapterSevenTests
    {
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ModuleData _core;
        private ContactConfig _contact;
        private RaidFleetConfig _fleet;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 20;
            b.FindProperty("_startingSatisfaction").floatValue = 80f;
            b.FindProperty("_growthMinSatisfaction").floatValue = 100f; // 자연 증가 없음
            b.FindProperty("_overcrowdedLossInterval").floatValue = 100000f;
            Fill(b.FindProperty("_startingResources"), new ResourceAmount(ResourceType.Oxygen, 500), new ResourceAmount(ResourceType.Water, 500), new ResourceAmount(ResourceType.Food, 500), new ResourceAmount(ResourceType.Metal, 1000));
            Fill(b.FindProperty("_baseStorageCapacity"), new ResourceAmount(ResourceType.Oxygen, 1000), new ResourceAmount(ResourceType.Water, 1000), new ResourceAmount(ResourceType.Food, 1000), new ResourceAmount(ResourceType.Metal, 1000));
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0f;
            b.FindProperty("_destroyAfterSeconds").floatValue = 100000f;
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Create<ModuleData>();
            _core.name = "MD_TestCore";
            var c = new SerializedObject(_core);
            c.FindProperty("_removable").boolValue = false;
            c.FindProperty("_housingCapacity").intValue = 100;
            var offsets = c.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            c.ApplyModifiedPropertiesWithoutUndo();

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            g.FindProperty("_grades").arraySize = 1;
            g.ApplyModifiedPropertiesWithoutUndo();

            _fleet = Create<RaidFleetConfig>();
            _contact = Create<ContactConfig>();
            var cc = new SerializedObject(_contact);
            cc.FindProperty("_fleet").objectReferenceValue = _fleet;
            cc.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        [Test]
        public void Armada_LowestReputationFlagship_Defeated_IsClean()
        {
            var sim = Sim(Chapter());
            sim.Contact.AdjustReputation(ContactFaction.Merchant, -40f);
            BeginClimax(sim);
            var raid = sim.RaidFleet;
            Assert.AreEqual(RaidStage.Flagship, raid.Stage, "위기 = 기함 단계 바로");
            Assert.AreEqual(ContactFaction.Merchant, raid.Faction, "평판이 가장 낮은 세력");
            StringAssert.Contains("상인 연합 기함", sim.Chapters.Climax.Status);
            Assert.IsTrue(raid.DamageFlagship(1000f), "기함 꺾음");
            Tick(sim, 3);
            Assert.AreEqual(ChapterPhase.Transition, sim.Chapters.Phase, "정리 시간 뒤 판정");
            Assert.AreEqual(ChapterOutcome.Clean, sim.Chapters.LastRecord.Outcome);
            StringAssert.Contains("기함을 꺾음", sim.Chapters.LastRecord.Summary);
        }

        [Test]
        public void Armada_TieGoesToOutlaw()
        {
            var sim = Sim(Chapter());
            BeginClimax(sim);
            Assert.AreEqual(ContactFaction.Outlaw, sim.RaidFleet.Faction, "평판이 모두 같으면 무법 선단");
        }

        [Test]
        public void Armada_FlagshipRetreats_WaitsForFinalVolley_IsHurt()
        {
            _fleet.EditorSetFlagship(100f, 20f, 1, 1, 5f);
            var sim = Sim(Chapter());
            BeginClimax(sim);
            Assert.AreEqual(RaidStage.Flagship, sim.RaidFleet.Stage);
            Tick(sim, 21);
            Assert.AreEqual(RaidStage.None, sim.RaidFleet.Stage, "시간 안에 못 꺾어 물러감");
            Assert.AreEqual(ChapterPhase.Climax, sim.Chapters.Phase, "마지막 포격이 끝날 때까지 기다림");
            for (int i = 0; i < 200 && sim.Chapters.Phase == ChapterPhase.Climax; i++)
                sim.Tick(1f);
            Assert.AreEqual(ChapterPhase.Transition, sim.Chapters.Phase);
            Assert.AreEqual(ChapterOutcome.Hurt, sim.Chapters.LastRecord.Outcome, "꺾지 못함 = 피해");
            StringAssert.Contains("기함이 물러감", sim.Chapters.LastRecord.Summary);
        }

        [Test]
        public void Armada_ManyDeparted_EvenIfDefeated_IsHurt()
        {
            var sim = Sim(Chapter(cleanMaxDeparted: 2));
            BeginClimax(sim);
            RemovePopulation(sim, 5);
            Assert.IsTrue(sim.RaidFleet.DamageFlagship(1000f));
            Tick(sim, 3);
            Assert.AreEqual(ChapterOutcome.Hurt, sim.Chapters.LastRecord.Outcome, "꺾었어도 떠난 주민이 많으면 피해");
            StringAssert.Contains("떠난 주민 5명", sim.Chapters.LastRecord.Summary);
        }

        [Test]
        public void Armada_EveryoneLeaves_IsLost_NotGameOver()
        {
            var sim = Sim(Chapter());
            BeginClimax(sim);
            RemovePopulation(sim, sim.Resources.Population);
            Tick(sim, 2);
            Assert.IsFalse(sim.Session.IsGameOver, "대함대 위기에서 빈 정거장은 게임 오버가 아님");
            Assert.AreEqual(ChapterPhase.Transition, sim.Chapters.Phase, "주민 0명 = 바로 판정");
            Assert.AreEqual(ChapterOutcome.Lost, sim.Chapters.LastRecord.Outcome, "잃음 → 엔딩 '홀로 남은 AI'");
            Tick(sim, 30);
            Assert.IsFalse(sim.Session.IsGameOver, "결과가 '잃음'이면 그 뒤로도 빈 정거장 허락");
        }

        [Test]
        public void Armada_Lost_SaveLoad_NotGameOver()
        {
            var config = Chapter();
            var sim = Sim(config);
            BeginClimax(sim);
            RemovePopulation(sim, sim.Resources.Population);
            Tick(sim, 2);
            Assert.AreEqual(ChapterOutcome.Lost, sim.Chapters.LastRecord.Outcome);
            var state = StationStateSerializer.Capture(sim);

            var loaded = Sim(config); // 새 판 = 시작 인구 20 ('주민이 있었음'이 켜진 채)
            StationStateSerializer.Restore(loaded, state);
            Assert.AreEqual(0, loaded.Resources.Population);
            Assert.IsFalse(loaded.Session.IsGameOver, "홀로 남은 코어로 끝난 판을 불러와도 게임 오버가 아님 (장 기록이 복원되기 전에 판정하지 않음)");
            Tick(loaded, 5);
            Assert.IsFalse(loaded.Session.IsGameOver);
        }

        [Test]
        public void EmptyStation_SaveLoad_OutsideArmada_StillGameOver()
        {
            var config = Chapter(kind: ChapterClimaxKind.None, go: false);
            var sim = Sim(config);
            var state = StationStateSerializer.Capture(sim);
            state.Population = 0;
            state.Residents.Clear();
            var loaded = Sim(config);
            StationStateSerializer.Restore(loaded, state);
            Assert.IsTrue(loaded.Session.IsGameOver, "빈 정거장을 허락하지 않는 판은 불러온 뒤 판정에서 예전처럼 게임 오버");
        }

        [Test]
        public void OtherChapters_EmptyStation_StillGameOver()
        {
            var sim = Sim(Chapter(kind: ChapterClimaxKind.None, go: false));
            RemovePopulation(sim, sim.Resources.Population);
            Tick(sim, 2);
            Assert.IsTrue(sim.Session.IsGameOver, "대함대 위기 밖에서는 예전 그대로");
        }

        [Test]
        public void Flags_Friendly_And_FleetHeld()
        {
            var sim = Sim(Chapter(go: false));
            Tick(sim, 1);
            Assert.IsFalse(sim.Chapters.HasFlag(ChapterSystem.ScopedFlag(ChapterRaid.FriendlyFlag, 1)));
            sim.Contact.AdjustReputation(ContactFaction.Scholar, 100f);
            Tick(sim, 1);
            Assert.IsTrue(sim.Chapters.HasFlag(ChapterSystem.ScopedFlag(ChapterRaid.FriendlyFlag, 1)), "세력 하나 '우호' 이상");

            var raid = sim.RaidFleet;
            raid.Start(RaidStage.Fleet, ContactFaction.Outlaw, "무법 선단");
            for (int i = 0; i < raid.Ships.Count; i++)
                raid.DamageShip(i, 1000f);
            Assert.IsTrue(sim.Chapters.HasFlag(ChapterSystem.ScopedFlag(ChapterRaid.FleetHeldFlag, 1)), "함대 단계가 끝나면 막아 냄");
        }

        [Test]
        public void Armada_SaveRestore_KeepsFactionAndResult()
        {
            var sim = Sim(Chapter());
            sim.Contact.AdjustReputation(ContactFaction.Scholar, -40f);
            BeginClimax(sim);
            var climax = sim.Chapters.Climax;
            var capture = typeof(ChapterClimax).GetMethod("Capture", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            string state = (string)capture.Invoke(climax, null);
            StringAssert.Contains("\"Faction\":1", state, "학술 함대");
            StringAssert.Contains("\"Requested\":true", state);
        }

        /// <summary>
        /// 7장은 외부 위협 1차까지만 (사용자 결정 2026-12-25): 캠페인 함대 설정에서 방어 갈래 · 편대 · 근접 방어(2차, main M-464 ~ M-471)가 열리지 않음.
        /// 방어 갈래는 공통 기본값이 켜짐이라 방어 연구에 없는 레벨로 닫아 둠 (메뉴 Chapters/Setup Raid Fleet).
        /// </summary>
        [Test]
        public void CampaignFleet_SecondStageStaysClosed()
        {
            // 합본: 캠페인 방문 세력은 전용 사본 (공통 칸 = 엔드리스)
            var contact = AssetDatabase.LoadAssetAtPath<ContactConfig>("Assets/_Project/Data/Campaign/ContactConfig_Campaign.asset");
            Assert.IsNotNull(contact);
            var fleet = contact.Fleet;
            Assert.IsNotNull(fleet, "캠페인 함대 설정");
            Assert.IsNull(fleet.SquadronResearch, "방어 편대 연구 = 비움");
            Assert.IsNull(fleet.CloseDefenseResearch, "근접 방어 연구 = 비움");
            int defense = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:ResearchCategoryData"))
            {
                var data = AssetDatabase.LoadAssetAtPath<ResearchCategoryData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data != null && data.Category == ResearchCategory.Defense)
                    defense = Mathf.Max(defense, data.MaxLevel);
            }
            Assert.Greater(defense, 0, "방어 연구");
            Assert.Greater(fleet.BranchLevel, defense, "방어 갈래 레벨 = 방어 연구에 없는 레벨");
        }

        // ---------------- 도우미 ----------------

        /// <summary>주민 내보내기 (PopulationSimulation.Remove는 internal — 시험은 리플렉션).</summary>
        private static void RemovePopulation(StationSimulation sim, int count)
        {
            var m = typeof(PopulationSimulation).GetMethod("Remove", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(m, "PopulationSimulation.Remove");
            m.Invoke(sim.Population, new object[] { count, PopulationChangeReason.Crisis });
        }
        private static void BeginClimax(StationSimulation sim)
        {
            sim.Chapters.SetFlag("go");
            for (int i = 0; i < 10 && sim.Chapters.Phase != ChapterPhase.Climax; i++)
                sim.Tick(1f);
            Assert.AreEqual(ChapterPhase.Climax, sim.Chapters.Phase, "예고 뒤 위기");
            sim.Tick(1f);
        }

        private StationSimulation Sim(ChapterConfig chapters)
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
                Chapters = chapters,
            });
            sim.AddSystem(new ChapterRaid(), TickStepNames.Events);
            return sim;
        }

        private ChapterConfig Chapter(ChapterClimaxKind kind = ChapterClimaxKind.Armada, bool go = true, int cleanMaxDeparted = 10)
        {
            var c = Create<ChapterData>();
            c.name = "CH_Test7";
            var so = new SerializedObject(c);
            so.FindProperty("_displayName").stringValue = "시험 7장";
            so.FindProperty("_rules").intValue = (int)(StationRule.Contact | StationRule.FleetRaid);
            var goals = so.FindProperty("_goals");
            goals.arraySize = 1;
            var first = goals.GetArrayElementAtIndex(0);
            if (go)
            {
                first.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.Flag;
                first.FindPropertyRelative("_flag").stringValue = "go";
            }
            else
            {
                first.FindPropertyRelative("_kind").enumValueIndex = (int)ChapterGoalKind.SurviveSeconds;
                first.FindPropertyRelative("_amount").floatValue = 100000f;
            }
            var climax = so.FindProperty("_climax");
            climax.FindPropertyRelative("_kind").enumValueIndex = (int)kind;
            climax.FindPropertyRelative("_title").stringValue = "대함대";
            climax.FindPropertyRelative("_warningSeconds").floatValue = 1f;
            climax.FindPropertyRelative("_settleSeconds").floatValue = 2f;
            climax.FindPropertyRelative("_cleanMaxDeparted").intValue = cleanMaxDeparted;
            so.ApplyModifiedPropertiesWithoutUndo();
            var config = Create<ChapterConfig>();
            var cso = new SerializedObject(config);
            cso.FindProperty("_chapters").arraySize = 1;
            cso.FindProperty("_chapters").GetArrayElementAtIndex(0).objectReferenceValue = c;
            cso.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private static void Tick(StationSimulation sim, int seconds)
        {
            for (int i = 0; i < seconds; i++)
                sim.Tick(1f);
        }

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
