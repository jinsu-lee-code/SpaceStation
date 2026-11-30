using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NUnit.Framework;
using SpaceStation.Building;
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
    /// 연구 화면 ⑩-8 명소 등록 → 정거장 행사 (docs/DESIGN_research_screen.md 2-6 "정거장 행사 | 없음 | 명소 등록 → 정거장 행사" · 2-3 표 · CONNECT_1121 R14, 2026-11-30 —
    /// 사용자 결정 1 = B 둘로 나눔: 명소 등록 = 해 봄형 · 탄 탈것 종류마다 이민선 승객 + / 정거장 행사 = 모듈 가동형 (문화 센터 계통) · 명소 등록 뒤 · 행사 열기):
    /// 끈 상태 = 그대로 (연구 없음 · 익히기 전에 눌러도 · 익혔지만 안 엶 = 같은 시계열 · 세이브 칸 없음) · 열면 = 비용 · 만족도 바로 + · 상한 + · 그 모듈은 쉼
    /// (수리 슬롯 · 방어) · 끝나면 다시 일함 · 다시 열기까지 (연 때부터 · 축제 정책 배율) · 막는 까닭 (아무것도 안 바뀜 · 효과 꺼짐) · 예보가 뜨면 일찍 끝 · 파업 경고 늘림 (해소 아님) ·
    /// 선행 · 계통 (연계 연구 새 칸) · 탈것 승객 (PassengersFor와 같은 값) · 세이브 · 단추 · 정보 창 · 카드 · 자원 창 글 · 바깥 연출 배율 (순수 함수).
    /// 판 전용 에셋 (LR_LandmarkRegistry · LR_StationEvents · 명소 · 축제 정책 · 설정 값)은 <c>LinkedResearchTycoonTests</c> (타이쿤판).
    /// </summary>
    public class LandmarkEventTests
    {
        private const float Eps = 1e-3f;
        /// <summary>판 고리로 만족도 상한을 100 → 70으로 내려 둠 (요구가 없는 시험 정거장은 상한 100이라 행사 상한 +가 안 보임).</summary>
        private const float CapHook = -30f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private PolicyConfig _policies;
        private PolicyData _festival;
        private ModuleData _core, _depot, _fort, _block, _culture, _hall, _ferris, _carousel, _flume;
        private LinkedResearchData _registry, _events;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 4;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 800), R(ResourceType.Water, 800), R(ResourceType.Food, 800), R(ResourceType.Metal, 900));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 1000), R(ResourceType.Water, 1000), R(ResourceType.Food, 1000), R(ResourceType.Metal, 1000));
            b.FindProperty("_startingSatisfaction").floatValue = 40f;
            b.FindProperty("_satisfactionRecoveryPerSecond").floatValue = 0.05f; // 파업 경고 동안 기준 + 10 (60)에 닿지 않게 (경고 → 파업 길을 봄)
            b.FindProperty("_satisfactionAboveCapDecayPerSecond").floatValue = 0.5f;
            b.FindProperty("_growthMinSatisfaction").floatValue = 99f; // 인구 그대로 (만족도 99 미만)
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0f;
            b.FindProperty("_repairCostRate").floatValue = 0.3f;
            b.FindProperty("_repairDuration").floatValue = 20f;
            b.FindProperty("_destroyAfterSeconds").floatValue = 600f;
            b.FindProperty("_spreadAfterSeconds").floatValue = 0f; // 번짐 없음
            b.FindProperty("_baseRepairSlots").intValue = 1;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module("MD_TestCore", "코어", ModuleCategory.Life, removable: false, housing: 10);
            _depot = Module("MD_TestDepot", "드론 정비창", ModuleCategory.Industry, repairSlots: 2);
            _fort = Module("MD_TestFort", "요새 포대", ModuleCategory.Defense, turret: true);
            _block = Module("MD_TestBlock", "블록", ModuleCategory.Industry);
            _culture = Module("MD_TestCulture", "문화 센터", ModuleCategory.Life);
            _hall = Module("MD_TestHall", "시민 회관", ModuleCategory.Life);
            _ferris = Module("MD_TestFerris", "관람차 공장", ModuleCategory.Industry);
            _carousel = Module("MD_TestCarousel", "회전목마 창고", ModuleCategory.Industry);
            _flume = Module("MD_TestFlume", "후룸 항구", ModuleCategory.Industry);

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minPopulation").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minModules").intValue = 0;
            var unlocks = list.GetArrayElementAtIndex(0).FindPropertyRelative("_unlocks"); // 세이브 복원이 모듈을 찾는 목록
            var all = new[] { _block, _depot, _fort, _culture, _hall, _ferris, _carousel, _flume };
            unlocks.arraySize = all.Length;
            for (int i = 0; i < all.Length; i++)
                unlocks.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
            g.ApplyModifiedPropertiesWithoutUndo();

            _festival = Create<PolicyData>();
            _festival.name = "PO_TestFestival";
            _festival.Set("축제", "", new PolicyModifier { Stat = PolicyStat.SatisfactionCap, Value = 10f }, new PolicyModifier { Stat = PolicyStat.Production, Value = 0.9f });
            _policies = Create<PolicyConfig>(); // 파업 값 = 기본 (기준 50 · 경고 90초 · 파업 60초)
            var p = new SerializedObject(_policies);
            var slots = p.FindProperty("_slotsByGrade");
            slots.arraySize = 1;
            slots.GetArrayElementAtIndex(0).intValue = 1;
            p.FindProperty("_applyDelay").floatValue = 0f;
            p.ApplyModifiedPropertiesWithoutUndo();
            _policies.SetPolicies(new List<PolicyData> { _festival });

            _registry = Create<LinkedResearchData>();
            _registry.name = "LR_TestLandmarkRegistry";
            _registry.EditorSet("명소 등록", ResearchCategory.Habitation, null, new ResearchLevel
            {
                StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 10) },
                PowerDemand = 0f,
                Duration = 5f,
                Description = "탄 탈것 종류마다 이민선 승객 +1",
                Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = ResearchStat.ImmigrantPerRide, Value = 1f } },
            });
            _registry.EditorSetLinkKind(LinkedResearchKind.Experience, ExperienceKeys.Ride2, 1, "2단계 탑승 체험 1회", 0, false, 0);

            _events = Create<LinkedResearchData>();
            _events.name = "LR_TestStationEvents";
            _events.EditorSet("정거장 행사", ResearchCategory.Habitation, _culture, new ResearchLevel
            {
                StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 10) },
                PowerDemand = 0f,
                Duration = 5f,
                Description = "명소에서 정거장 행사",
                Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = ResearchStat.StationEvents, Value = 1f } },
            });
            _events.EditorSetLinkKind(LinkedResearchKind.Module, "", 1, "", 0, false, 0);
            _events.EditorSetLine(new List<ModuleData> { _hall }, _registry);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null)
                    Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- 끈 상태 ----------------

        private enum Probe { None, PressAll, ReadUi }

        [Test]
        public void Off_SameTimeseries_NoSaveState()
        {
            // 설계 4장 ⑩ "끈 상태 봇 그대로"의 EditMode판: 같은 정거장 (명소 둘 · 블록 · 문화 센터 · 탈것 하나) · 같은 파손 · 같은 손 수리 · 같은 파업 경고를
            // (가) 두 연구가 없는 판 / (나) 연구 전에 매 틱 모든 모듈에서 행사를 열려 함 (= 막힘) / (다) 둘 다 익혔지만 행사를 열지 않고 탈것도 안 탐 · 단추 · 정보 창 · 카드 · 자원 창 글만 매 틱 읽음
            // = 셋 다 시계열 (자원 · 만족도 · 상한 · 인구 · 수리 슬롯 · 포탑 가동률 · 파업 단계 · 남은 초 · 이민선 승객)이 글자 하나까지 같아야 함
            string baseline = Run(Expansion(withResearch: false), learned: false, Probe.None, -1, out var baseSim);
            Assert.AreEqual(baseline, Run(Expansion(withResearch: false), learned: false, Probe.None, -1, out _), "결정적");
            Assert.AreEqual(baseline, Run(Expansion(withResearch: true), learned: false, Probe.PressAll, -1, out var lockedSim), "연구 전 = 눌러도 막힘 (아무것도 안 바뀜)");
            Assert.AreEqual(baseline, Run(Expansion(withResearch: true), learned: true, Probe.ReadUi, -1, out var learnedSim), "익혔지만 열지 않음 = 그대로 (글 읽기는 보이기만)");
            StringAssert.Contains(" k2:", baseline, "시나리오에 파업이 있음");
            StringAssert.Contains(" r3 D", baseline, "수리 중 · 정비창 슬롯 길도 봄");
            Assert.AreNotEqual(baseline, Run(Expansion(withResearch: true), learned: true, Probe.None, 30, out var usedSim), "행사를 열면 달라짐 (시나리오가 기능을 탐)");

            foreach (var sim in new[] { baseSim, lockedSim, learnedSim })
                Assert.IsNull(Entry(StationStateSerializer.Capture(sim)), "열지 않았으면 저장 칸 없음 (전과 같은 세이브)");
            // 연 판: t = 30에 열고 t = 399까지 370초 = 다시 열기까지 (360초)를 다 기다림 → 칸 없음 (기다리는 중 · 행사 중 칸은 Save_OnlyWhileActiveOrCooling_RoundTrip)
            Assert.IsFalse(usedSim.LandmarkEvents.Active);
            Assert.AreEqual(0f, usedSim.LandmarkEvents.CooldownLeft, Eps, "연 지 370초 > 다시 열기까지 360초");
            Assert.IsNull(Entry(StationStateSerializer.Capture(usedSim)), "다 기다렸으면 칸 없음 (전과 같은 세이브 모양)");
            Assert.AreEqual(Json(baseSim, dropExpansion: false), Json(lockedSim, dropExpansion: false), "세이브 글자 그대로 (연구 전)");
            Assert.AreEqual(Json(baseSim, dropExpansion: true), Json(learnedSim, dropExpansion: true), "세이브 그대로 (익힌 연계 이름 칸만 다름)");
        }

        private string Run(ResearchExpansionConfig expansion, bool learned, Probe probe, int openAt, out StationSimulation sim)
        {
            sim = Sim(expansion);
            sim.SatisfactionCapBonus = () => CapHook;
            var depot = Place(sim, _depot, 1);
            var fort = Place(sim, _fort, 2);
            var block = Place(sim, _block, 3);
            Place(sim, _culture, 4);
            Place(sim, _ferris, 5);
            var mods = new[] { depot, fort, block };
            if (learned)
                Done(sim, _registry, _events);
            sim.Tick(0f);
            if (learned)
                Assert.IsTrue(sim.LandmarkEvents.Unlocked, "문화 센터 가동 = 정거장 행사 켜짐");
            var sb = new StringBuilder(32 * 1024);
            for (int t = 0; t < 400; t++)
            {
                if (t == 5)
                    sim.Damage.Damage(block);
                if (t == 6)
                    sim.TryRepair(block); // 수리 중 (슬롯 = 기본 1 + 정비창 2)
                if (t == 20)
                    sim.Crisis.BeginWarning(); // 만족도 40 < 기준 50 → 90초 뒤 파업
                if (t == openAt)
                    Assert.AreEqual(LandmarkEventStatus.Opened, sim.TryOpenStationEvent(depot), "시나리오가 행사를 엶");
                foreach (var m in mods)
                {
                    if (probe == Probe.PressAll)
                        sim.TryOpenStationEvent(m);
                    else if (probe == Probe.ReadUi)
                    {
                        LandmarkEventUi.Shown(sim, m);
                        LandmarkEventUi.CanUse(sim, m);
                        LandmarkEventUi.ButtonText(sim, m);
                        LandmarkEventUi.InfoLine(sim, m);
                    }
                }
                if (probe == Probe.ReadUi)
                {
                    LandmarkEventUi.CardLines(sim);
                    LandmarkEventUi.CapLine(sim);
                    LandmarkEventUi.RideCardLines(sim);
                    LandmarkEventUi.RideNote(sim);
                }
                sim.Tick(1f);
                sb.Append(t);
                foreach (var type in new[] { ResourceType.Oxygen, ResourceType.Water, ResourceType.Food, ResourceType.Metal })
                    sb.Append(' ').Append(F(sim.Resources.GetStock(type)));
                sb.Append(" s").Append(F(sim.Population.Satisfaction)).Append(" c").Append(F(sim.Population.SatisfactionCap)).Append(" p").Append(sim.Resources.Population)
                  .Append(" r").Append(sim.Damage.RepairCapacity).Append(sim.Damage.IsDamaged(block) ? " D" : " -")
                  .Append(" f").Append(F(sim.Defense.GetStrength(fort)))
                  .Append(" k").Append((int)sim.Crisis.Phase).Append(':').Append(F(sim.Crisis.TimeLeft))
                  .Append(" i").Append(sim.Immigration.NextPassengers);
                var events = sim.LandmarkEvents;
                if (events != null && (events.Active || events.CooldownLeft > 0f))
                    sb.Append(" e").Append(F(events.TimeLeft)).Append(':').Append(F(events.CooldownLeft));
                sb.Append('\n');
            }
            return sb.ToString();
        }

        // ---------------- 열기 · 쉼 · 끝 ----------------

        [Test]
        public void Open_SpendsBoostsCapRestsVenue_ThenEndsAndCoolsDown()
        {
            var sim = Learned(out var depot, out var fort, out _);
            var notices = new List<string>();
            sim.EffectReported += (m, _) => notices.Add(m);
            for (int i = 0; i < 3; i++)
                sim.Tick(1f);
            float cap = sim.Population.SatisfactionCap;
            Assert.AreEqual(100f + CapHook, cap, Eps, "시험 상한 = 70 (판 고리)");
            Assert.AreEqual(3, sim.Damage.RepairCapacity, "수리 슬롯 = 기본 1 + 정비창 2");
            Assert.Greater(sim.Defense.GetStrength(fort), 0.99f);
            Assert.AreEqual(LandmarkEventStatus.Ready, sim.LandmarkEvents.Check(depot));

            float metal = Stock(sim, ResourceType.Metal), food = Stock(sim, ResourceType.Food), sat = sim.Population.Satisfaction;
            Assert.AreEqual(LandmarkEventStatus.Opened, sim.TryOpenStationEvent(depot));
            Assert.AreEqual(metal - 60f, Stock(sim, ResourceType.Metal), Eps, "비용 = 판 데이터 (금속 60)");
            Assert.AreEqual(food - 30f, Stock(sim, ResourceType.Food), Eps, "비용 = 판 데이터 (식량 30)");
            Assert.AreEqual(sat + 4f, sim.Population.Satisfaction, Eps, "만족도 바로 +4");
            Assert.IsTrue(sim.LandmarkEvents.Active);
            Assert.AreSame(depot, sim.LandmarkEvents.Venue);
            Assert.IsTrue(sim.IsEventResting(depot), "그 명소가 쉼");
            Assert.IsFalse(sim.IsEventResting(fort), "다른 명소는 그대로");
            Assert.AreEqual(120f, sim.LandmarkEvents.TimeLeft, Eps, "행사 길이 = 판 데이터");
            Assert.AreEqual(360f, sim.LandmarkEvents.CooldownLeft, Eps, "다시 열기까지 = 연 때부터 판 데이터 초");
            StringAssert.Contains("정거장 행사 시작", notices[notices.Count - 1]);
            StringAssert.Contains("드론 정비창", notices[notices.Count - 1]);

            sim.Tick(1f);
            Assert.AreEqual(cap + 8f, sim.Population.SatisfactionCap, Eps, "행사 동안 상한 +8");
            Assert.AreEqual(1, sim.Damage.RepairCapacity, "정비창이 쉼 = 정비창 수리 슬롯 없음");
            Assert.Greater(sim.Defense.GetStrength(fort), 0.99f, "다른 명소는 일함");
            Assert.AreEqual(119f, sim.LandmarkEvents.TimeLeft, Eps);
            for (int i = 0; i < 118; i++)
                sim.Tick(1f);
            Assert.IsTrue(sim.LandmarkEvents.Active, "119초 = 아직 행사 중");
            Assert.AreEqual(1f, sim.LandmarkEvents.TimeLeft, Eps);
            sim.Tick(1f);
            Assert.IsFalse(sim.LandmarkEvents.Active, "120초 = 끝");
            Assert.IsFalse(sim.IsEventResting(depot), "다시 일함");
            StringAssert.Contains("끝났습니다", notices[notices.Count - 1]);
            sim.Tick(1f);
            Assert.AreEqual(cap, sim.Population.SatisfactionCap, Eps, "상한 + 끝");
            Assert.AreEqual(3, sim.Damage.RepairCapacity, "수리 슬롯 되돌아옴");
            Assert.AreEqual(0f, sim.LandmarkEvents.CapBonus, Eps);
            Assert.AreEqual(LandmarkEventStatus.CoolingDown, sim.LandmarkEvents.Check(depot), "다시 열기까지 기다림 (정거장 전체)");
            Assert.AreEqual(LandmarkEventStatus.CoolingDown, sim.LandmarkEvents.Check(fort), "다시 열기까지 기다림 (정거장 전체)");
            Assert.AreEqual(239f, sim.LandmarkEvents.CooldownLeft, Eps);
            for (int i = 0; i < 239; i++)
                sim.Tick(1f);
            Assert.AreEqual(LandmarkEventStatus.Ready, sim.LandmarkEvents.Check(fort), "다 기다리면 다시 열 수 있음");

            // 방어 명소 = 행사 동안 가동률 0 (포탑 격추 · 반격 없음), 끝나면 다시
            Assert.AreEqual(LandmarkEventStatus.Opened, sim.TryOpenStationEvent(fort));
            sim.Tick(1f);
            Assert.AreEqual(0f, sim.Defense.GetStrength(fort), Eps, "요새 포대가 쉼 = 방어 0");
            Assert.AreEqual(3, sim.Damage.RepairCapacity, "정비창은 일함");
            for (int i = 0; i < 120; i++)
                sim.Tick(1f);
            Assert.IsFalse(sim.LandmarkEvents.Active);
            Assert.Greater(sim.Defense.GetStrength(fort), 0.99f, "끝나면 다시 방어");
        }

        // ---------------- 막는 까닭 ----------------

        [Test]
        public void Check_BlockReasons_InOrder_ChangeNothing()
        {
            // 연구 전 = 막힘 (단추 없음)
            var sim = Sim(Expansion(withResearch: true));
            var depot = Place(sim, _depot, 1);
            var fort = Place(sim, _fort, 2);
            var block = Place(sim, _block, 3);
            var culture = Place(sim, _culture, 4);
            sim.Tick(0f);
            Assert.IsFalse(sim.LandmarkEvents.Unlocked);
            Assert.IsFalse(sim.LandmarkEvents.Learned);
            Refused(sim, depot, LandmarkEventStatus.Locked, "정거장 행사 연구 전");
            Assert.IsFalse(LandmarkEventUi.Shown(sim, depot), "연구 전 = 단추 줄 없음");

            Done(sim, _registry, _events);
            sim.Tick(0f);
            Assert.IsTrue(sim.LandmarkEvents.Unlocked, "정거장 행사 (모듈 가동형) = 문화 센터 가동 중이면 켜짐");
            Refused(sim, block, LandmarkEventStatus.NotVenue, "명소가 아닌 모듈");
            Assert.IsFalse(LandmarkEventUi.Shown(sim, block));
            Assert.IsTrue(LandmarkEventUi.Shown(sim, depot));

            sim.MeteorShower.BeginWarning(1000f);
            Assert.AreEqual("유성우", LandmarkEventSystem.ThreatName(sim), "예보 이름");
            Refused(sim, depot, LandmarkEventStatus.Threat, "예보 중");
            Assert.IsTrue(sim.MeteorShower.CancelWarning());
            Assert.IsNull(LandmarkEventSystem.ThreatName(sim));
            Assert.AreEqual(LandmarkEventStatus.Ready, sim.LandmarkEvents.Check(depot));

            sim.Damage.Damage(depot);
            Refused(sim, depot, LandmarkEventStatus.NotRunning, "파손 명소");
            Assert.AreEqual(LandmarkEventStatus.Ready, sim.LandmarkEvents.Check(fort));

            float metal = Stock(sim, ResourceType.Metal);
            Assert.IsTrue(sim.Resources.TrySpend(new List<ResourceAmount> { R(ResourceType.Metal, metal - 50f) }));
            Refused(sim, fort, LandmarkEventStatus.InsufficientResources, "금속 50 < 60");

            // 문화 센터가 멈춤 = 연구는 마쳤지만 효과 꺼짐 → 흐린 단추 (모듈 가동형 그대로)
            sim.Damage.Damage(culture);
            sim.Tick(1f);
            Assert.IsFalse(sim.LandmarkEvents.Unlocked, "효과 꺼짐");
            Assert.IsTrue(sim.LandmarkEvents.Learned, "연구는 마침");
            Refused(sim, fort, LandmarkEventStatus.ResearchOff, "문화 센터 계통이 가동 중이 아님");
            Assert.IsTrue(LandmarkEventUi.Shown(sim, fort), "마친 판 = 흐린 단추로 보임");
            StringAssert.Contains("문화 센터 계통 가동 중일 때만", LandmarkEventUi.ButtonText(sim, fort));

            // 행사 중 = 정거장 어디서나 Busy, 끝나면 기다림
            var busy = Learned(out var d2, out var f2, out _);
            Assert.AreEqual(LandmarkEventStatus.Opened, busy.TryOpenStationEvent(d2));
            Refused(busy, f2, LandmarkEventStatus.Busy, "다른 명소에서 행사 중");
            Refused(busy, d2, LandmarkEventStatus.Busy, "같은 명소");
            for (int i = 0; i < 120; i++)
                busy.Tick(1f);
            Refused(busy, f2, LandmarkEventStatus.CoolingDown, "다시 열기까지");

            // 명소 목록이 빈 판 (main 기본) = 행사 없음
            var empty = Sim(Expansion(withResearch: true, venues: false));
            var d3 = Place(empty, _depot, 1);
            Place(empty, _culture, 2);
            Done(empty, _registry, _events);
            empty.Tick(0f);
            Refused(empty, d3, LandmarkEventStatus.NotVenue, "명소 목록이 빈 판");
            Assert.IsFalse(LandmarkEventUi.Shown(empty, d3));
            Assert.AreEqual("없음", LandmarkEventUi.VenueNames(empty.LandmarkEvents.Config));

            // 연구 확장 설정이 없는 판 = 시스템 없음 → 막힘
            var plain = Sim(null);
            var d4 = Place(plain, _depot, 1);
            Assert.IsNull(plain.LandmarkEvents, "연구 확장 설정이 없으면 시스템 없음 (틱 · 세이브 그대로)");
            Assert.AreEqual(LandmarkEventStatus.Locked, plain.TryOpenStationEvent(d4));
            Assert.IsFalse(plain.IsEventResting(d4));
            Assert.IsFalse(LandmarkEventUi.Shown(plain, d4));
            Assert.AreEqual(string.Empty, LandmarkEventUi.CardLines(plain));
            Assert.AreEqual(string.Empty, LandmarkEventUi.CapLine(plain));
            Assert.AreEqual(string.Empty, LandmarkEventUi.RideNote(plain));
        }

        /// <summary>막힌 까닭이 맞고, 눌러도 자원 · 만족도 · 행사 · 기다림이 하나도 안 바뀜.</summary>
        private static void Refused(StationSimulation sim, ModuleInstance module, LandmarkEventStatus expected, string label)
        {
            string before = Snapshot(sim);
            Assert.AreEqual(expected, sim.LandmarkEvents != null ? sim.LandmarkEvents.Check(module) : LandmarkEventStatus.Locked, label + " (판정)");
            Assert.AreEqual(expected, sim.TryOpenStationEvent(module), label + " (명령)");
            Assert.AreEqual(before, Snapshot(sim), label + ": 아무것도 안 바뀜");
        }

        // ---------------- 연구 둘: 선행 · 계통 ----------------

        [Test]
        public void StationEventsResearch_AfterRegistry_CultureLine()
        {
            var sim = Sim(Expansion(withResearch: true));
            var depot = Place(sim, _depot, 1);
            sim.Tick(0f);
            var ex = sim.ResearchExpansion;
            Assert.AreEqual(ExpansionStartResult.PreviousTierMissing, ex.CanStart(_events), "명소 등록 전 = 선행 먼저");
            Assert.AreEqual(LinkedState.LevelTooLow, ex.StateOf(_events), "아직 (레벨 전과 같은 모습)");
            Assert.AreEqual("명소 등록 연구 뒤에 시작 가능", ResearchActions.LinkedReason(sim, ExpansionStartResult.PreviousTierMissing, _events));
            Assert.AreEqual(ExpansionStartResult.Unknown, ex.CanStart(_registry), "명소 등록 = 해 봄형 (이 시험 판에 분야가 없음 — 선행과 상관없이 따로)");

            var node = new ResearchLinkedNode { Linked = _events, State = LinkedNodeState.LevelTooLow, AfterDone = false, ModuleActive = false };
            string card = ResearchNodeCard.LinkedContent(sim, null, node, true, false);
            StringAssert.Contains("명소 등록 먼저", card, "선행 칩 (경고 + 글)");
            StringAssert.Contains("문화 센터 계통 가동 필요", card, "필요 모듈 = 계통");

            Done(sim, _registry);
            sim.Tick(0f);
            Assert.AreEqual(ExpansionStartResult.ModuleMissing, ex.CanStart(_events), "명소 등록 뒤 = 문화 센터 계통 가동 필요");
            Assert.AreEqual("문화 센터 계통 가동 중일 때 연구 가능", ResearchActions.LinkedReason(sim, ExpansionStartResult.ModuleMissing, _events));
            node.AfterDone = true;
            StringAssert.Contains("명소 등록 완료", ResearchNodeCard.LinkedContent(sim, null, node, true, false));

            var hall = Place(sim, _hall, 2); // 계통 모듈 (시민 회관)만 있어도 됨
            sim.Tick(0f);
            Assert.IsTrue(ex.HasModule(_events), "계통 모듈이 가동 중");
            var check = ex.CanStart(_events);
            Assert.AreNotEqual(ExpansionStartResult.ModuleMissing, check);
            Assert.AreNotEqual(ExpansionStartResult.PreviousTierMissing, check);

            Done(sim, _registry, _events);
            sim.Tick(0f);
            Assert.IsTrue(ex.IsActive(_events), "시민 회관 가동 = 효과 켜짐 (문화 센터를 합성해도 이어짐)");
            Assert.IsTrue(sim.Effects.StationEvents);
            Assert.AreEqual(LandmarkEventStatus.Ready, sim.LandmarkEvents.Check(depot));
            sim.Damage.Damage(hall);
            sim.Tick(1f);
            Assert.IsFalse(sim.Effects.StationEvents, "계통 모듈도 멈추면 효과 꺼짐 (모듈 가동형)");
            Assert.AreEqual(LandmarkEventStatus.ResearchOff, sim.LandmarkEvents.Check(depot));
            StringAssert.Contains("문화 센터 계통", LandmarkEventUi.FailText(sim, depot, LandmarkEventStatus.ResearchOff));

            // 계통 · 선행이 빈 옛 모듈 가동형 = 필요 모듈만 (지금 그대로)
            var old = Create<LinkedResearchData>();
            old.name = "LR_TestOldModuleKind";
            old.EditorSet("옛 연계", ResearchCategory.Habitation, _culture, new ResearchLevel { Modifiers = new List<ResearchModifier>() });
            Assert.AreEqual(0, old.LineModules.Count);
            Assert.IsNull(old.AfterLinked);
            Assert.IsTrue(old.AcceptsModule(_culture));
            Assert.IsFalse(old.AcceptsModule(_hall), "계통이 없으면 시민 회관은 안 셈");
            Assert.IsTrue(_events.AcceptsModule(_hall));
            Assert.AreEqual("문화 센터", ResearchActions.ModuleName(old), "계통 없음 = 옛 글 그대로");
        }

        // ---------------- 명소 등록: 탄 탈것 종류마다 이민선 승객 + ----------------

        [Test]
        public void RidePassengers_RiddenRunningKinds_CappedAndInPassengersFor()
        {
            var sim = Learned(out _, out _, out _);
            var ferris = Place(sim, _ferris, 5);
            Place(sim, _carousel, 6);
            sim.Tick(0f);
            var events = sim.LandmarkEvents;
            Assert.IsTrue(events.RecordsRides, "탈것 승객 연구가 있는 판");
            int baseCount = sim.Immigration.PassengersFor(0);
            Assert.AreEqual(0, events.RidePassengers, "아직 탄 탈것 없음");
            Assert.AreEqual(string.Empty, LandmarkEventUi.RideNote(sim));

            events.MarkRide(_ferris);
            Assert.AreEqual(1, sim.Experience.Count(ExperienceKeys.RideAt("MD_TestFerris")), "탈것 종류 기록 (모듈 에셋 이름)");
            Assert.AreEqual(1, events.RidePassengers, "탄 탈것 1종 가동 중 = +1");
            Assert.AreEqual(baseCount + 1, sim.Immigration.PassengersFor(0), "이민선 승객 = 같은 함수 (⑩-5 예보와 실제 도착이 함께 읽음)");
            Assert.AreEqual(baseCount + 1, sim.Immigration.NextPassengers);
            events.MarkRide(_ferris);
            Assert.AreEqual(1, events.RidePassengers, "같은 종류를 또 타도 +1");
            events.MarkRide(_carousel);
            events.MarkRide(_flume); // 정거장에 없는 탈것 = 안 셈
            Assert.AreEqual(2, events.RiddenKindsRunning());
            Assert.AreEqual(2, events.RidePassengers);
            Assert.AreEqual(baseCount + 2, sim.Immigration.PassengersFor(3), "어느 배든");
            StringAssert.Contains("(명소 +2)", LandmarkEventUi.RideNote(sim));
            string rideCard = LandmarkEventUi.RideCardLines(sim);
            StringAssert.Contains("이민선 승객 <b>+2</b>", rideCard);
            StringAssert.Contains("탄 탈것 2종 가동 중 (최대 +4)", rideCard);
            var node = new ResearchLinkedNode { Linked = _registry, State = LinkedNodeState.Active };
            Assert.IsTrue(LandmarkEventUi.RideCardShown(sim, node));
            StringAssert.Contains("이민선 승객", ResearchNodeCard.LinkedContent(sim, null, node, true, false), "명소 등록 카드에 붙음");

            sim.LandmarkEvents.Config.EditorSetRidePassengerMax(1);
            Assert.AreEqual(1, events.RidePassengers, "판 데이터 최대");
            sim.LandmarkEvents.Config.EditorSetRidePassengerMax(4);
            sim.Damage.Damage(ferris);
            Assert.AreEqual(1, events.RidePassengers, "파손된 탈것은 안 셈 (가동 중일 때만)");

            // 명소 등록 전 = 기록은 남지만 승객은 그대로
            var before = Sim(Expansion(withResearch: true));
            Place(before, _ferris, 1);
            before.Tick(0f);
            int plainCount = before.Immigration.PassengersFor(0);
            before.LandmarkEvents.MarkRide(_ferris);
            Assert.AreEqual(1, before.Experience.Count(ExperienceKeys.RideAt("MD_TestFerris")), "연구 전에도 탄 종류는 기록 (익히는 그 탑승도 셈)");
            Assert.AreEqual(0, before.LandmarkEvents.RidePassengers, "연구 전 = 0");
            Assert.AreEqual(plainCount, before.Immigration.PassengersFor(0), "연구 전 = 승객 그대로");

            // 탈것 승객 연구가 없는 판 = 기록도 안 함 (세이브 그대로)
            var none = Sim(Expansion(withResearch: false));
            Place(none, _ferris, 1);
            none.Tick(0f);
            Assert.IsFalse(none.LandmarkEvents.RecordsRides);
            none.LandmarkEvents.MarkRide(_ferris);
            Assert.AreEqual(0, none.Experience.Count(ExperienceKeys.RideAt("MD_TestFerris")), "연구가 없는 판 = 기록 안 함");
            none.LandmarkEvents.MarkRide(null);
        }

        // ---------------- 예보 · 파업 · 축제 ----------------

        [Test]
        public void Threat_DuringEvent_EndsEarly_VenueBackToWork()
        {
            var sim = Learned(out _, out var fort, out _);
            var notices = new List<string>();
            sim.EffectReported += (m, _) => notices.Add(m);
            sim.Tick(1f);
            float cap = sim.Population.SatisfactionCap;
            Assert.AreEqual(LandmarkEventStatus.Opened, sim.TryOpenStationEvent(fort));
            sim.Tick(1f);
            Assert.AreEqual(0f, sim.Defense.GetStrength(fort), Eps, "행사 중 = 방어 쉼");
            Assert.AreEqual(cap + 8f, sim.Population.SatisfactionCap, Eps);

            sim.MeteorShower.BeginWarning(1000f); // 행사 중에 유성우 예보 (R14 "방어 모듈이 쉬는 동안 운석이 오면 함정")
            sim.Tick(1f);
            Assert.IsFalse(sim.LandmarkEvents.Active, "예보가 뜨면 바로 끝");
            Assert.Greater(sim.Defense.GetStrength(fort), 0.99f, "요새 포대가 바로 방어로 돌아감");
            StringAssert.Contains("유성우 예보로 정거장 행사를 일찍 마쳤습니다", notices[notices.Count - 1]);
            Assert.AreEqual(358f, sim.LandmarkEvents.CooldownLeft, Eps, "다시 열기까지는 그대로 (연 때부터)");
            sim.Tick(1f);
            Assert.AreEqual(cap, sim.Population.SatisfactionCap, Eps, "상한 + 끝");
        }

        [Test]
        public void Strike_WarningExtendedNotResolved_FestivalShortensCooldownOnly()
        {
            var sim = Learned(out var depot, out _, out _);
            var notices = new List<string>();
            sim.EffectReported += (m, _) => notices.Add(m);
            Assert.IsFalse(sim.Crisis.ExtendWarning(30f), "경고가 아니면 늘리지 않음");
            sim.Crisis.BeginWarning();
            Assert.AreEqual(SocialCrisisSystem.CrisisPhase.Warning, sim.Crisis.Phase);
            Assert.AreEqual(90f, sim.Crisis.TimeLeft, Eps, "파업 경고 90초 (정책 설정 기본값)");
            Assert.AreEqual(LandmarkEventStatus.Opened, sim.TryOpenStationEvent(depot));
            Assert.AreEqual(SocialCrisisSystem.CrisisPhase.Warning, sim.Crisis.Phase, "해소는 아님 (무마 · 강경 대응 · 임금 인상을 대신하지 않음)");
            Assert.AreEqual(120f, sim.Crisis.TimeLeft, Eps, "경고 +30초 (판 데이터)");
            Assert.AreEqual(120f, sim.Crisis.WarningLength, Eps, "막대 전체 길이도 함께");
            StringAssert.Contains("파업 경고 +30초", notices[notices.Count - 1]);
            for (int i = 0; i < 120; i++)
                sim.Tick(1f);
            Assert.AreEqual(SocialCrisisSystem.CrisisPhase.Striking, sim.Crisis.Phase, "늘린 시간이 다 가면 그대로 파업");
            Assert.Greater(sim.LandmarkEvents.CooldownLeft, 0f, "다시 열기까지 (360초) > 늘린 경고 (120초) — 연달아 열어 미루지 못함");

            // 축제 정책 시행 중 = 다시 열기까지만 짧아짐 (행사 상한 +는 그대로 — 겹쳐 쌓지 않음)
            var fest = Sim(Expansion(withResearch: true, festival: _festival));
            var d2 = Place(fest, _depot, 1);
            Place(fest, _culture, 2);
            Done(fest, _registry, _events);
            fest.Tick(0f);
            Assert.AreEqual(360f, fest.LandmarkEvents.CooldownSeconds, Eps, "정책 전");
            Assert.AreEqual(PolicySystem.AssignResult.Ok, fest.Policies.Assign(0, _festival));
            fest.Tick(0f);
            Assert.IsTrue(fest.Policies.IsActive(_festival));
            Assert.IsTrue(fest.LandmarkEvents.FestivalActive);
            Assert.AreEqual(270f, fest.LandmarkEvents.CooldownSeconds, Eps, "360 × 0.75");
            Assert.AreEqual(LandmarkEventStatus.Opened, fest.TryOpenStationEvent(d2));
            Assert.AreEqual(270f, fest.LandmarkEvents.CooldownLeft, Eps);
            Assert.AreEqual(8f, fest.LandmarkEvents.CapBonus, Eps, "행사 상한 +는 정책과 상관없이 같음");

            // 축제 정책을 정하지 않은 판 = 정책이 시행 중이어도 배율 없음
            var noFest = Sim(Expansion(withResearch: true));
            Place(noFest, _depot, 1);
            Place(noFest, _culture, 2);
            Done(noFest, _registry, _events);
            noFest.Tick(0f);
            noFest.Policies.Assign(0, _festival);
            noFest.Tick(0f);
            Assert.IsFalse(noFest.LandmarkEvents.FestivalActive);
            Assert.AreEqual(360f, noFest.LandmarkEvents.CooldownSeconds, Eps);
        }

        // ---------------- 바깥 연출 (결정 4 = B, 순수 함수) ----------------

        [Test]
        public void Fx_FestivalMakesExistingShowStronger_OffIsSame()
        {
            Assert.AreEqual(4.5f, FireworkFx.FestivalInterval(4.5f, false, 0.3f), 1e-6f, "행사 아님 = 박격포대 간격 그대로");
            Assert.AreEqual(1.35f, FireworkFx.FestivalInterval(4.5f, true, 0.3f), 1e-5f, "행사 중 = 잦게 (배율)");
            Assert.AreEqual(4.5f * 0.05f, FireworkFx.FestivalInterval(4.5f, true, 0f), 1e-5f, "배율은 0.05 아래로 안 감 (쉬지 않고 쏘지 않게)");
            Assert.AreEqual(4.5f, FireworkFx.FestivalInterval(4.5f, true, 3f), 1e-5f, "배율은 1을 넘지 않음 (행사가 더 드물게 X)");
            Assert.AreEqual(1f, DroneShowFx.FestivalFactor(0f, 1.4f), 1e-6f, "행사 아님 = 드론 쇼 크기 · 빠르기 그대로");
            Assert.AreEqual(1.4f, DroneShowFx.FestivalFactor(1f, 1.4f), 1e-5f, "행사 중 = 크게");
            Assert.AreEqual(1.2f, DroneShowFx.FestivalFactor(0.5f, 1.4f), 1e-5f, "부드럽게 오감");
            Assert.AreEqual(1.4f, DroneShowFx.FestivalFactor(2f, 1.4f), 1e-5f);
        }

        // ---------------- 세이브 ----------------

        [Test]
        public void Save_OnlyWhileActiveOrCooling_RoundTrip()
        {
            var sim = Learned(out var depot, out _, out _);
            Assert.IsNull(Entry(StationStateSerializer.Capture(sim)), "익혔지만 안 엶 = 칸 없음");
            Assert.AreEqual(LandmarkEventStatus.Opened, sim.TryOpenStationEvent(depot));
            for (int i = 0; i < 30; i++)
                sim.Tick(1f);
            var state = StationStateSerializer.Capture(sim);
            Assert.IsNotNull(Entry(state), "행사 중 = 칸");
            string json = JsonUtility.ToJson(state);

            var copy = Sim(Expansion(withResearch: true));
            copy.SatisfactionCapBonus = () => CapHook;
            Assert.AreEqual(0, StationStateSerializer.Restore(copy, JsonUtility.FromJson<StationState>(json)), "빠진 항목 없음");
            var events = copy.LandmarkEvents;
            Assert.IsTrue(events.Unlocked, "정거장 행사도 불러옴 (문화 센터도)");
            Assert.IsTrue(events.Active, "행사 중 그대로");
            Assert.AreEqual(depot.Origin, events.Venue.Origin, "같은 명소");
            Assert.AreSame(_depot, events.Venue.Data);
            Assert.AreEqual(90f, events.TimeLeft, Eps, "남은 초 그대로 (불러오기의 0초 틱은 줄이지 않음)");
            Assert.AreEqual(120f, events.Length, Eps);
            Assert.AreEqual(8f, events.CapBonus, Eps);
            Assert.AreEqual(330f, events.CooldownLeft, Eps);
            Assert.IsTrue(copy.IsEventResting(events.Venue));
            copy.Tick(1f);
            Assert.AreEqual(1, copy.Damage.RepairCapacity, "불러온 뒤에도 정비창이 쉼");
            Assert.AreEqual(100f + CapHook + 8f, copy.Population.SatisfactionCap, Eps, "불러온 뒤에도 상한 +");
            for (int i = 0; i < 89; i++)
                copy.Tick(1f);
            Assert.IsFalse(events.Active);
            Assert.IsNotNull(Entry(StationStateSerializer.Capture(copy)), "다시 열기까지 기다리는 중 = 칸");
            for (int i = 0; i < 240; i++)
                copy.Tick(1f);
            Assert.AreEqual(0f, events.CooldownLeft, Eps);
            Assert.IsNull(Entry(StationStateSerializer.Capture(copy)), "다 기다렸으면 칸 없음 (전과 같은 세이브)");

            var shorter = Sim(Expansion(withResearch: true, cooldown: 100f));
            StationStateSerializer.Restore(shorter, JsonUtility.FromJson<StationState>(json));
            Assert.AreEqual(100f, shorter.LandmarkEvents.CooldownLeft, Eps, "설정이 줄면 그 초까지");
            Assert.IsTrue(shorter.LandmarkEvents.Active, "행사는 그대로");

            var old = JsonUtility.FromJson<StationState>(json);
            old.Systems.RemoveAll(s => s.Key == LandmarkEventSystem.SystemKey);
            var oldSim = Sim(Expansion(withResearch: true));
            Assert.AreEqual(0, StationStateSerializer.Restore(oldSim, old));
            Assert.IsFalse(oldSim.LandmarkEvents.Active, "옛 세이브 (칸 없음) = 행사 없음");
            Assert.AreEqual(0f, oldSim.LandmarkEvents.CooldownLeft, Eps, "옛 세이브 = 바로 열 수 있음");

            // 탄 탈것 기록은 해 봄 기록 (experience) 칸에 함께 남음 — 왕복
            var rides = Learned(out _, out _, out _);
            Place(rides, _ferris, 5);
            rides.LandmarkEvents.MarkRide(_ferris);
            rides.Tick(0f);
            var rideCopy = Sim(Expansion(withResearch: true));
            StationStateSerializer.Restore(rideCopy, JsonUtility.FromJson<StationState>(JsonUtility.ToJson(StationStateSerializer.Capture(rides))));
            Assert.AreEqual(1, rideCopy.Experience.Count(ExperienceKeys.RideAt("MD_TestFerris")), "탈것 기록 왕복");
            Assert.AreEqual(1, rideCopy.LandmarkEvents.RidePassengers, "불러온 뒤에도 승객 +1");
        }

        private static SystemState Entry(StationState state) => state.Systems.Find(s => s.Key == LandmarkEventSystem.SystemKey);

        // ---------------- 글 ----------------

        [Test]
        public void Ui_ButtonInfoCardAndCapTexts()
        {
            var sim = Learned(out var depot, out var fort, out var block);
            var texts = new List<string>();

            string ready = LandmarkEventUi.ButtonText(sim, depot);
            texts.Add(ready);
            StringAssert.StartsWith("정거장 행사 열기\n", ready, "첫 줄");
            StringAssert.Contains("2:00 상한 +8", ready, "길이 · 상한 = 판 데이터");
            StringAssert.Contains(HudText.Cost(sim.LandmarkEvents.Config.EventCost), ready, "비용");
            Assert.IsTrue(LandmarkEventUi.CanUse(sim, depot));
            string card = LandmarkEventUi.CardLines(sim);
            texts.Add(card);
            StringAssert.Contains("지금 열 수 있음", card);
            StringAssert.Contains("드론 정비창 · 요새 포대", card, "명소 종류 = 판 데이터 차례");
            StringAssert.Contains("만족도 +4 · 2:00 상한 +8", card);
            StringAssert.Contains("다시 열기까지 6:00", card);
            Assert.AreEqual(string.Empty, LandmarkEventUi.InfoLine(sim, depot), "쉬지 않으면 상태 줄 없음");
            Assert.AreEqual(string.Empty, LandmarkEventUi.CapLine(sim), "행사 중이 아니면 자원 창 줄 없음");

            var node = new ResearchLinkedNode { Linked = _events, State = LinkedNodeState.Active };
            Assert.IsTrue(LandmarkEventUi.IsGiver(_events));
            Assert.IsFalse(LandmarkEventUi.IsGiver(_registry), "명소 등록은 행사를 열지 않음 (결정 B)");
            Assert.IsTrue(LandmarkEventUi.CardShown(sim, node), "켜진 정거장 행사 카드");
            string linkedCard = ResearchNodeCard.LinkedContent(sim, null, node, true, false);
            texts.Add(linkedCard);
            StringAssert.Contains("지금 열 수 있음", linkedCard, "연구 화면 카드에 붙음");
            StringAssert.Contains("정보 창에서 열기", linkedCard, "여는 곳");
            node.State = LinkedNodeState.Inactive;
            Assert.IsFalse(LandmarkEventUi.CardShown(sim, node), "효과가 꺼진 카드엔 없음");
            StringAssert.DoesNotContain("지금 열 수 있음", ResearchNodeCard.LinkedContent(sim, null, node, true, false));

            Assert.AreEqual("수리 슬롯 쉼", LandmarkEventUi.RestText(_depot));
            Assert.AreEqual("방어 쉼", LandmarkEventUi.RestText(_fort));
            Assert.AreEqual("본래 일 쉼", LandmarkEventUi.RestText(_block));

            Assert.AreEqual(LandmarkEventStatus.Opened, sim.TryOpenStationEvent(depot));
            sim.Tick(1f);
            string here = LandmarkEventUi.ButtonText(sim, depot);
            string other = LandmarkEventUi.ButtonText(sim, fort);
            string info = LandmarkEventUi.InfoLine(sim, depot);
            string capLine = LandmarkEventUi.CapLine(sim);
            card = LandmarkEventUi.CardLines(sim);
            texts.AddRange(new[] { here, other, info, capLine, card });
            StringAssert.Contains("행사 중 1:59 · 수리 슬롯 쉼", here);
            StringAssert.Contains("드론 정비창에서 행사 중 1:59", other);
            Assert.IsFalse(LandmarkEventUi.CanUse(sim, fort), "흐린 단추");
            StringAssert.Contains("정거장 행사 중", info);
            StringAssert.Contains("수리 슬롯 쉼 · 끝나면 다시 일함", info);
            Assert.AreEqual(string.Empty, LandmarkEventUi.InfoLine(sim, fort));
            StringAssert.Contains("정거장 행사 상한 +8", capLine);
            StringAssert.Contains("드론 정비창에서 행사 중", card);
            texts.Add(LandmarkEventUi.FailText(sim, fort, LandmarkEventStatus.Busy));
            StringAssert.Contains("이미 드론 정비창에서 행사 중", texts[texts.Count - 1]);

            for (int i = 0; i < 120; i++)
                sim.Tick(1f);
            string cooling = LandmarkEventUi.ButtonText(sim, fort);
            texts.Add(cooling);
            StringAssert.Contains("다시 열기까지 3:59", cooling);
            texts.Add(LandmarkEventUi.CardLines(sim));
            StringAssert.Contains("다시 열기까지", texts[texts.Count - 1]);
            texts.Add(LandmarkEventUi.FailText(sim, fort, LandmarkEventStatus.CoolingDown));

            sim.LandmarkEvents.DevClearCooldown();
            sim.MeteorShower.BeginWarning(1000f);
            string threat = LandmarkEventUi.ButtonText(sim, fort);
            texts.Add(threat);
            StringAssert.Contains("유성우 예보 중에는 못 엶", threat);
            texts.Add(LandmarkEventUi.CardLines(sim));
            StringAssert.Contains("유성우 예보 중", texts[texts.Count - 1]);
            texts.Add(LandmarkEventUi.FailText(sim, fort, LandmarkEventStatus.Threat));
            sim.MeteorShower.CancelWarning();

            sim.Damage.Damage(fort);
            string down = LandmarkEventUi.ButtonText(sim, fort);
            texts.Add(down);
            StringAssert.Contains("가동 중일 때만", down);
            texts.Add(LandmarkEventUi.FailText(sim, fort, LandmarkEventStatus.NotRunning));

            sim.Resources.TrySpend(new List<ResourceAmount> { R(ResourceType.Metal, Stock(sim, ResourceType.Metal) - 10f) });
            string poor = LandmarkEventUi.ButtonText(sim, depot);
            texts.Add(poor);
            StringAssert.Contains("<b>부족</b>", poor, "비용 부족 = 글 + 굵게 (색만으로 X)");
            texts.Add(LandmarkEventUi.FailText(sim, depot, LandmarkEventStatus.InsufficientResources));
            texts.Add(LandmarkEventUi.FailText(sim, block, LandmarkEventStatus.NotVenue));
            texts.Add(LandmarkEventUi.FailText(sim, depot, LandmarkEventStatus.Locked));
            texts.Add(LandmarkEventUi.FailText(sim, depot, LandmarkEventStatus.ResearchOff));
            StringAssert.Contains("문화 센터 계통이 가동 중일 때", texts[texts.Count - 1]);

            // 명소가 아직 없는 정거장 (익혔지만 짓지 않음)
            var bare = Sim(Expansion(withResearch: true));
            Place(bare, _culture, 1);
            Done(bare, _registry, _events);
            bare.Tick(0f);
            texts.Add(LandmarkEventUi.CardLines(bare));
            StringAssert.Contains("정거장에 명소가 아직 없음", texts[texts.Count - 1]);
            texts.Add(LandmarkEventUi.RideCardLines(bare));
            StringAssert.Contains("이민선 승객 <b>+0</b>", texts[texts.Count - 1]);

            foreach (var t in texts)
            {
                Assert.IsFalse(string.IsNullOrEmpty(t));
                Assert.IsFalse(t.Contains("\u00A0"), "U+00A0 (글꼴에 없음): " + t);
                Assert.IsFalse(t.Contains("\u2014"), "U+2014 (글꼴에 없음): " + t);
                foreach (var name in System.Enum.GetNames(typeof(LandmarkEventStatus)))
                    StringAssert.DoesNotContain(name, t, "enum 이름이 그대로 나옴");
            }
        }

        // ---------------- 도우미 ----------------

        /// <summary>두 연구를 익힌 정거장 (정비창 · 포대 · 블록 · 문화 센터 가동, 상한 고리 -30).</summary>
        private StationSimulation Learned(out ModuleInstance depot, out ModuleInstance fort, out ModuleInstance block)
        {
            var sim = Sim(Expansion(withResearch: true));
            sim.SatisfactionCapBonus = () => CapHook;
            depot = Place(sim, _depot, 1);
            fort = Place(sim, _fort, 2);
            block = Place(sim, _block, 3);
            Place(sim, _culture, 4);
            Done(sim, _registry, _events);
            sim.Tick(0f);
            Assert.IsTrue(sim.LandmarkEvents.Unlocked);
            return sim;
        }

        private static string Snapshot(StationSimulation sim)
        {
            var sb = new StringBuilder();
            foreach (var type in new[] { ResourceType.Oxygen, ResourceType.Water, ResourceType.Food, ResourceType.Metal })
                sb.Append(F(sim.Resources.GetStock(type))).Append(' ');
            sb.Append(F(sim.Population.Satisfaction));
            if (sim.Crisis != null)
                sb.Append(' ').Append((int)sim.Crisis.Phase).Append(':').Append(F(sim.Crisis.TimeLeft));
            var events = sim.LandmarkEvents;
            if (events != null)
                sb.Append(' ').Append(events.Active).Append(':').Append(F(events.TimeLeft)).Append(':').Append(F(events.CooldownLeft));
            return sb.ToString();
        }

        private static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

        private static float Stock(StationSimulation sim, ResourceType type) => sim.Resources.GetStock(type);

        private static void Done(StationSimulation sim, params LinkedResearchData[] linked)
        {
            var names = new StringBuilder();
            for (int i = 0; i < linked.Length; i++)
                names.Append(i > 0 ? "," : "").Append('"').Append(linked[i].name).Append('"');
            sim.ResearchExpansion.Restore("{\"Researched\":[],\"LinkedDone\":[" + names + "],\"Recipes\":[],\"LinkedProjects\":[]}", _ => null);
        }

        private static string Json(StationSimulation sim, bool dropExpansion)
        {
            var state = StationStateSerializer.Capture(sim);
            if (dropExpansion)
                state.Systems.RemoveAll(s => s.Key == ResearchExpansionSystem.SystemKey);
            return JsonUtility.ToJson(state);
        }

        /// <summary>연구 확장 설정 (연계 = 명소 등록 · 정거장 행사 둘 또는 없음) + 명소 (정비창 · 포대) + 행사 수치 (tycoon 기본값과 같은 수).</summary>
        private ResearchExpansionConfig Expansion(bool withResearch, bool venues = true, PolicyData festival = null, float cooldown = 360f)
        {
            var c = Create<ResearchExpansionConfig>();
            c.EditorSet(new List<RecipeResearchCost>(), withResearch ? new List<LinkedResearchData> { _registry, _events } : new List<LinkedResearchData>());
            c.EditorSetLandmarkEvents(venues ? new List<ModuleData> { _depot, _fort } : new List<ModuleData>(), festival);
            c.EditorSetLandmarkEventTuning(new List<ResourceAmount> { R(ResourceType.Metal, 60), R(ResourceType.Food, 30) }, 120f, 4f, 8f, cooldown, 30f, 0.75f);
            c.EditorSetRidePassengerMax(4);
            return c;
        }

        private StationSimulationSettings Settings(ResearchExpansionConfig expansion) => new StationSimulationSettings
        {
            Balance = _config,
            Grades = _grades,
            CoreModule = _core,
            Events = new List<GameEventData>(),
            Random01 = () => 0.5f,
            HazardRandom01 = () => 0.5f,
            ResearchCategories = new List<ResearchCategoryData>(),
            ResearchExpansion = expansion,
            Policies = _policies,
            CrateSeed = 1,
        };

        private StationSimulation Sim(ResearchExpansionConfig expansion) => new StationSimulation(Settings(expansion));

        private static ModuleInstance Place(StationSimulation sim, ModuleData data, int x)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, new Vector3Int(x, 0, 0), 0, out var m), data.name);
            return m;
        }

        private ModuleData Module(string name, string display, ModuleCategory category, bool removable = true, int housing = 0, int repairSlots = 0, bool turret = false)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
            so.FindProperty("_category").enumValueIndex = (int)category;
            so.FindProperty("_displayName").stringValue = display;
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            Fill(so.FindProperty("_buildCost"), R(ResourceType.Metal, 40));
            so.FindProperty("_housingCapacity").intValue = housing;
            so.FindProperty("_repairSlots").intValue = repairSlots;
            if (turret)
            {
                so.FindProperty("_turretRadius").intValue = 3;
                so.FindProperty("_turretInterceptChance").floatValue = 0.5f;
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
