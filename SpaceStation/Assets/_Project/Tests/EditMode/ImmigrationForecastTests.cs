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
    /// 연구 화면 ⑩-5 이민선 예보 (docs/DESIGN_research_screen.md 2-6 · 4장 ⑩, 2026-11-30):
    /// 끈 상태 = 그대로 (무료 몫 등급 · 정시 운행 + 예보를 매 틱 읽음 = 같은 시계열 · 같은 주민 · 같은 세이브, 복사 가능 난수 = System.Random과 같은 주민) ·
    /// 예보 = 실제 (승객마다 특성 · 내리는 수 · 빈 집 / 만족도로 못 내림) · 무료 몫 등급 (판 데이터) · HUD 글 (무료 = 시간만 · 연구 = 승객 수) · 마우스 설명 ·
    /// 도착 전 알림 (정시 운행만 · 한 배에 한 번 · 도착보다 먼저) · 난수가 함수뿐인 판 = 승객 수까지.
    /// 판 전용 에셋 (LR_OnTimeService · 등급 값)은 <c>LinkedResearchTycoonTests</c> (타이쿤판).
    /// </summary>
    public class ImmigrationForecastTests
    {
        private const int Seed = 7;
        private const float Interval = 60f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ResidentConfig _residents;
        private ModuleData _core, _port;
        private LinkedResearchData _onTime;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 6;
            b.FindProperty("_startingSatisfaction").floatValue = 80f;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 50000), R(ResourceType.Water, 50000), R(ResourceType.Food, 50000), R(ResourceType.Metal, 50000));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 100000), R(ResourceType.Water, 100000), R(ResourceType.Food, 100000), R(ResourceType.Metal, 100000));
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.FindProperty("_immigrationInterval").floatValue = Interval;
            b.FindProperty("_immigrationSize").intValue = 4;
            b.FindProperty("_immigrationMinSatisfaction").floatValue = 0f; // 시험 정거장은 요구 상한 때문에 만족도가 내려감 — 만족도 조건은 따로
            b.FindProperty("_growthMinSatisfaction").floatValue = 100f;   // 자연 증가 없음 (시나리오마다 켬)
            b.FindProperty("_growthIntervalAtMinSatisfaction").floatValue = 23f;
            b.FindProperty("_growthIntervalAtMaxSatisfaction").floatValue = 23f;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module("MD_TestCore", removable: false, housing: 40);
            _port = Module("MD_TestPort", removable: true, housing: 0, port: true);

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minPopulation").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minModules").intValue = 0;
            var unlocks = list.GetArrayElementAtIndex(0).FindPropertyRelative("_unlocks");
            unlocks.arraySize = 1;
            unlocks.GetArrayElementAtIndex(0).objectReferenceValue = _port;
            g.ApplyModifiedPropertiesWithoutUndo();

            // 능력 · 소비 특성만 (만족도와 무관 — 특성이 만족도를 바꿔 시나리오가 갈라지지 않게), 둘째 특성 50 %, 이름 10개 (늘면 겹쳐 다시 뽑음 · 번호 붙음)
            _residents = Create<ResidentConfig>();
            _residents.EditorSet(new[]
                {
                    Def(ResidentTrait.Technician, "기술자", 2f), Def(ResidentTrait.Scientist, "과학자", 1f), Def(ResidentTrait.Gardener, "원예가", 1f),
                    Def(ResidentTrait.Mechanic, "정비공", 1f), Def(ResidentTrait.BigEater, "대식가", 1.5f), Def(ResidentTrait.LightEater, "소식가", 0.5f),
                }, 0.5f, new ModuleData[0], new ModuleData[0], new ModuleData[0],
                new[] { "두부", "모찌", "호두", "보리", "콩이", "밤톨", "율무", "깨비", "솜이", "단비" }, new string[0]);

            _onTime = Create<LinkedResearchData>();
            _onTime.name = "LR_TestOnTime";
            _onTime.EditorSet("정시 운행", ResearchCategory.Construction, null, new ResearchLevel
            {
                StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 10) },
                PowerDemand = 0f,
                Duration = 5f,
                Description = "이민선 예보",
                Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = ResearchStat.ImmigrationForecast, Value = 1f } },
            });
            _onTime.EditorSetLinkKind(LinkedResearchKind.Experience, ExperienceKeys.Game("orbit-train"), 1, "궤도열차 멈추기 1회", 0, false, 0);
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

        [Test]
        public void Off_SameTimeseries_NoSaveState()
        {
            // 설계 4장 ⑩ "끈 상태 봇 그대로"의 EditMode판: 같은 정거장 (포트 하나 · 자연 증가 · 집이 차서 덜 내리는 배까지) 400초를
            // (가) 아무것도 없음 / (나) 무료 몫 등급 엶 + HUD 글을 매 틱 읽음 / (다) 정시 운행 + 예보 · 마우스 설명을 매 틱 읽음 (복사본으로 특성을 굴림) /
            // (라) 주민 난수를 함수 (System.Random)로만 준 판 = 넷 다 시계열 (인구 · 만족도 · 배 · 남은 시간 · 새 주민 이름 · 특성)이 글자 하나까지 같아야 함
            SetGrowth(on: true);
            string baseline = Run(Expansion(-1), learned: false, query: false, opaque: false, out var baseSim);
            Assert.AreEqual(baseline, Run(Expansion(-1), learned: false, query: false, opaque: false, out _), "결정적");
            Assert.AreEqual(baseline, Run(Expansion(0), learned: false, query: true, opaque: false, out var freeSim), "무료 몫 (남은 시간)은 보이기만");
            Assert.AreEqual(baseline, Run(Expansion(-1), learned: true, query: true, opaque: false, out var learnedSim), "정시 운행 (복사본으로 미리 굴림)도 결과 그대로");
            Assert.AreEqual(baseline, Run(Expansion(-1), learned: false, query: false, opaque: true, out _),
                "복사 가능 난수 (게임이 쓰는 기본) = System.Random과 같은 주민 (명단 난수를 바꿔도 결과 그대로)");

            Assert.GreaterOrEqual(baseSim.Immigration.Visits, 5, "배가 여러 번 옴");
            Assert.Less(baseSim.Immigration.Arrived, baseSim.Immigration.Visits * 4, "집이 차서 덜 내린 배가 있음 (빈 집 길도 봄)");
            Assert.Greater(baseSim.Resources.Population, 6 + baseSim.Immigration.Arrived, "자연 증가도 섞임 (같은 난수를 먼저 씀)");

            // 세이브: 무료 몫 = 글자 그대로 · 정시 운행 = 익힌 연계 이름 (전부터 있던 칸) 말고 그대로, 새 시스템 칸 없음
            Assert.AreEqual(Json(baseSim, dropExpansion: false), Json(freeSim, dropExpansion: false), "세이브 글자 그대로 (무료 몫)");
            Assert.AreEqual(Json(baseSim, dropExpansion: true), Json(learnedSim, dropExpansion: true), "세이브 그대로 (정시 운행 — 익힌 연계 이름만 다름)");
            foreach (var s in StationStateSerializer.Capture(learnedSim).Systems)
                StringAssert.DoesNotContain("orecast", s.Key, "예보 저장 칸 없음");
        }

        // ---------------- 예보 = 실제 ----------------

        [Test]
        public void Forecast_PredictsActualArrivals_TraitsAndRoom()
        {
            var sim = Sim(Expansion(-1), opaque: false);
            Place(sim, _port, 1);
            Done(sim, _onTime);
            sim.Tick(1f); // 포트 시계가 돌기 시작 (첫 틱 전에는 남은 시간 -1 = 예보 없음)
            var o = new ImmigrationOutlook();
            int ships = 0, partial = 0, none = 0, checkedTraits = 0;
            string partialNote = null, noneNote = null, partialNotice = null;
            for (int t = 0; t < Interval * 11 && ships < 10; t++)
            {
                Assert.IsTrue(ImmigrationForecast.TryGet(sim, o), "포트 시계가 돎");
                Assert.IsTrue(o.Detailed && o.TraitsKnown, "정시 운행 + 복사 가능 난수 = 특성까지");
                int before = sim.Residents.Residents.Count, visits = sim.Immigration.Visits;
                sim.Tick(1f);
                if (sim.Immigration.Visits == visits)
                    continue;
                ships++;
                int landed = sim.Residents.Residents.Count - before;
                Assert.AreEqual(4, o.Passengers, "승객 = 이민선 규모");
                Assert.AreEqual(o.Landing, landed, $"배 {ships}: 내리는 수 = 예보");
                for (int i = 0; i < landed; i++)
                {
                    CollectionAssert.AreEqual(o.TraitsOf(i), sim.Residents.Residents[before + i].Traits, $"배 {ships} 승객 {i + 1}: 특성 = 예보 (같은 순서로 미리 굴림)");
                    checkedTraits++;
                }
                if (o.Landing > 0 && o.Landing < o.Passengers)
                {
                    partial++;
                    partialNote = ImmigrationForecast.LandingNote(o);
                    partialNotice = ImmigrationForecast.NoticeText(o, _residents);
                }
                if (o.Landing == 0)
                {
                    none++;
                    noneNote = ImmigrationForecast.LandingNote(o);
                }
            }
            Assert.AreEqual(10, ships);
            Assert.AreEqual(34, checkedTraits, "빈 집 34칸이 다 찰 때까지 모두 맞음");
            Assert.AreEqual(1, partial, "빈 집 2칸 = 2명만");
            Assert.Greater(none, 0, "빈 집 없음 = 아무도 못 내림");
            Assert.AreEqual("빈 집 2칸이라 2명만 내려요", partialNote);
            Assert.AreEqual("빈 집이 없어 아무도 못 내려요", noneNote);
            StringAssert.Contains("내리는 2명 특성", partialNotice);
            NoBadGlyphs(partialNotice);

            // 만족도가 기준 아래 = 아무도 안 내림 (글로)
            var b = new SerializedObject(_config);
            b.FindProperty("_immigrationMinSatisfaction").floatValue = 100f;
            b.ApplyModifiedPropertiesWithoutUndo();
            var low = Sim(Expansion(-1), opaque: false);
            Place(low, _port, 1);
            Done(low, _onTime);
            low.Tick(1f);
            Assert.IsTrue(ImmigrationForecast.TryGet(low, o));
            Assert.IsTrue(o.LowSatisfaction);
            Assert.AreEqual(0, o.Landing);
            StringAssert.Contains("기준 100", ImmigrationForecast.LandingNote(o));
            StringAssert.Contains("아무도 안 내려요", ImmigrationForecast.LandingNote(o));
        }

        // ---------------- 무료 몫 · 글 ----------------

        [Test]
        public void FreeGrade_FromData_HudTimeOnly_ResearchAddsPassengers()
        {
            Assert.IsFalse(ImmigrationForecast.Shown(Sim(Expansion(-1), opaque: false)), "판 데이터 -1 = 없음 (main · 서사판 그대로)");
            Assert.IsFalse(ImmigrationForecast.Shown(Sim(null, opaque: false)), "연구 확장 설정이 없는 판 = 없음");
            Assert.IsFalse(ImmigrationForecast.Shown(Sim(Expansion(1), opaque: false)), "그 등급 전");

            var sim = Sim(Expansion(0), opaque: false);
            var o = new ImmigrationOutlook();
            Assert.IsTrue(ImmigrationForecast.FreeUnlocked(sim), "그 등급에 닿음");
            Assert.IsFalse(ImmigrationForecast.DetailUnlocked(sim));
            Assert.AreEqual("", ImmigrationForecastUi.HudItem(sim, o), "포트가 없으면 빈 글 (= 지금 그대로)");
            Assert.AreEqual(-1, ImmigrationForecastUi.ShownSecond(sim));
            Place(sim, _port, 1);
            sim.Tick(1f);
            Assert.AreEqual(Interval - 1f, sim.Immigration.TimeLeft, 1e-4f);
            string hud = ImmigrationForecastUi.HudItem(sim, o);
            StringAssert.Contains("<link=immigration>", hud);
            StringAssert.Contains("adj_ship", hud);
            StringAssert.Contains(TimeText.Clock(sim.Immigration.TimeLeft), hud, "1인칭 도착 안내판과 같은 시계 · 같은 분:초");
            StringAssert.DoesNotContain("명", hud, "무료 몫 = 남은 시간만");
            Assert.AreEqual(Mathf.CeilToInt(sim.Immigration.TimeLeft), ImmigrationForecastUi.ShownSecond(sim));
            string hover = ImmigrationForecastUi.Hover(sim, o);
            StringAssert.Contains("다음 이민선", hover);
            StringAssert.Contains("여객 포트 1곳", hover);
            StringAssert.Contains("1:00마다", hover);
            StringAssert.Contains("빈 집 34", hover);
            StringAssert.Contains("내리는 기준 0", hover);
            StringAssert.Contains("'정시 운행' 완료 뒤", hover, "이 판에 예보 연구가 있으면 안내 한 줄");
            StringAssert.DoesNotContain("승객", hover.Replace("승객 수", ""), "연구 전 = 승객 없음");
            NoBadGlyphs(hud + hover);

            Done(sim, _onTime);
            sim.Tick(1f);
            Assert.IsTrue(ImmigrationForecast.DetailUnlocked(sim));
            hud = ImmigrationForecastUi.HudItem(sim, o);
            StringAssert.Contains(" · 4명", hud, "정시 운행 = 승객 수");
            StringAssert.DoesNotContain("▲", hud, "모두 내림 = 경고 없음");
            hover = ImmigrationForecastUi.Hover(sim, o);
            StringAssert.Contains("승객 4명 · 모두 내림", hover);
            StringAssert.Contains("1. ", hover);
            StringAssert.Contains("4. ", hover);
            StringAssert.DoesNotContain("못 내림", hover);
            StringAssert.Contains("지금 그대로면", hover);
            StringAssert.DoesNotContain("완료 뒤", hover, "익힌 뒤 = 안내 줄 없음");
            NoBadGlyphs(hud + hover);

            // 빈 집 2칸 = ▲ 2/4명 (▲ + 굵게 — 색만으로 X) · 못 내리는 승객 표시
            sim.Resources.SetPopulation(38);
            sim.Tick(0f);
            hud = ImmigrationForecastUi.HudItem(sim, o);
            StringAssert.Contains("<b>▲ 2/4명</b>", hud);
            hover = ImmigrationForecastUi.Hover(sim, o);
            StringAssert.Contains("2명 내림", hover);
            StringAssert.Contains("(못 내림)", hover);
            StringAssert.Contains("빈 집 2칸이라 2명만 내려요", hover);

            // 연구를 먼저 익혀도 보임 (등급 데이터 없음)
            var research = Sim(Expansion(-1), opaque: false);
            Done(research, _onTime);
            Assert.IsTrue(ImmigrationForecast.Shown(research));
            Assert.IsTrue(ImmigrationForecastUi.IsGiver(_onTime));
            Assert.IsFalse(ImmigrationForecastUi.IsGiver(null));
            Assert.IsTrue(ResearchStatText.HasLabel(ResearchStat.ImmigrationForecast), "카드 칩 이름");
        }

        [Test]
        public void OpaqueRandom_CountOnly_NoTraits()
        {
            var sim = Sim(Expansion(-1), opaque: true);
            Assert.IsFalse(sim.Residents.CanPreview, "설정이 난수 함수만 준 판 (밸런스 봇) = 미리 굴릴 수 없음");
            Place(sim, _port, 1);
            Done(sim, _onTime);
            sim.Tick(1f);
            var o = new ImmigrationOutlook();
            Assert.IsTrue(ImmigrationForecast.TryGet(sim, o));
            Assert.IsTrue(o.Detailed);
            Assert.IsFalse(o.TraitsKnown);
            Assert.AreEqual(4, o.Passengers, "승객 수는 앎");
            StringAssert.Contains("미리 알 수 없어요", ImmigrationForecastUi.Hover(sim, o));
            Assert.AreEqual("이민선 0:59 뒤 도착: 승객 4명", ImmigrationForecast.NoticeText(o, _residents), "특성 없이 승객 수까지");

            var game = new StationSimulation(Settings(Expansion(-1)));
            Assert.IsTrue(game.Residents.CanPreview, "설정이 난수를 안 주면 (게임) 시뮬레이션이 복사 가능 난수를 만듦");
        }

        // ---------------- 도착 전 알림 ----------------

        [Test]
        public void Notice_OncePerShip_BeforeArrival_OnlyWithResearch()
        {
            Assert.AreEqual(0, CountNotices(Expansion(0), learned: false, out _), "무료 몫 = 알림 없음 (남은 시간만)");
            var off = Expansion(-1);
            off.EditorSetImmigrationNotice(0f);
            Assert.AreEqual(0, CountNotices(off, learned: true, out _), "알림 초 0 = 알림 없음");

            int n = CountNotices(Expansion(-1), learned: true, out var reports);
            Assert.AreEqual(2, n, "125초 = 배 둘 · 30초 전마다 한 번");
            int first = reports.FindIndex(r => r.Contains("뒤 도착"));
            int arrive = reports.FindIndex(r => r.StartsWith("이민선 도착"));
            Assert.Less(first, arrive, "알림이 도착보다 먼저");
            StringAssert.StartsWith("이민선 0:30 뒤 도착: 승객 4명 · 특성 ", reports[first], "판 데이터 30초 전");
            NoBadGlyphs(reports[first]);
        }

        // ---------------- 도우미 ----------------

        private int CountNotices(ResearchExpansionConfig expansion, bool learned, out List<string> reports)
        {
            var sim = Sim(expansion, opaque: false);
            var list = new List<string>();
            sim.EffectReported += (m, _) => list.Add(m);
            Place(sim, _port, 1);
            if (learned)
                Done(sim, _onTime);
            sim.Tick(0f);
            for (int t = 0; t < 125; t++)
                sim.Tick(1f);
            reports = list;
            int n = 0;
            foreach (var r in list)
                if (r.Contains("뒤 도착"))
                    n++;
            return n;
        }

        /// <summary>
        /// 같은 정거장 400초: 포트 하나 (60초마다 4명) · 자연 증가 (23초) · 집 40칸 (차면 덜 내림).
        /// 줄 = 초 · 인구 · 만족도 · 배 수 · 내린 수 · 남은 초 · 명단 수 · 가장 새 주민 (이름 · 특성), 끝 = 명단 전부.
        /// </summary>
        private string Run(ResearchExpansionConfig expansion, bool learned, bool query, bool opaque, out StationSimulation sim)
        {
            sim = Sim(expansion, opaque);
            Place(sim, _port, 1);
            if (learned)
                Done(sim, _onTime);
            sim.Tick(0f);
            var o = new ImmigrationOutlook();
            var sb = new StringBuilder(32 * 1024);
            for (int t = 0; t < 400; t++)
            {
                if (query)
                {
                    ImmigrationForecast.TryGet(sim, o);
                    ImmigrationForecastUi.HudItem(sim, o);
                    ImmigrationForecastUi.Hover(sim, o);
                    ImmigrationForecast.NoticeText(o, _residents);
                }
                sim.Tick(1f);
                var rs = sim.Residents.Residents;
                sb.Append(t).Append(' ').Append(sim.Resources.Population).Append(' ')
                  .Append(sim.Population.Satisfaction.ToString("R", CultureInfo.InvariantCulture)).Append(' ')
                  .Append(sim.Immigration.Visits).Append(' ').Append(sim.Immigration.Arrived).Append(' ')
                  .Append(sim.Immigration.TimeLeft.ToString("R", CultureInfo.InvariantCulture)).Append(' ').Append(rs.Count);
                if (rs.Count > 0)
                    AppendResident(sb, rs[rs.Count - 1]);
                sb.Append('\n');
            }
            foreach (var r in sim.Residents.Residents)
                AppendResident(sb, r);
            return sb.ToString();
        }

        private static void AppendResident(StringBuilder sb, Resident r)
        {
            sb.Append(" [").Append(r.Id).Append(' ').Append(r.Name);
            foreach (var t in r.Traits)
                sb.Append(' ').Append(t);
            sb.Append(']');
        }

        private static string Json(StationSimulation sim, bool dropExpansion)
        {
            var state = StationStateSerializer.Capture(sim);
            if (dropExpansion)
                state.Systems.RemoveAll(s => s.Key == ResearchExpansionSystem.SystemKey);
            return JsonUtility.ToJson(state);
        }

        private void SetGrowth(bool on)
        {
            var b = new SerializedObject(_config);
            b.FindProperty("_growthMinSatisfaction").floatValue = on ? 0f : 100f;
            b.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void NoBadGlyphs(string text)
        {
            Assert.IsFalse(text.Contains(" "), "U+00A0 (글꼴에 없음): " + text);
            Assert.IsFalse(text.Contains("—"), "U+2014 (글꼴에 없음): " + text);
        }

        private static void Done(StationSimulation sim, LinkedResearchData linked)
            => sim.ResearchExpansion.Restore("{\"Researched\":[],\"LinkedDone\":[\"" + linked.name + "\"],\"Recipes\":[],\"LinkedProjects\":[]}", _ => null);

        /// <summary>연구 확장 설정 (연계 = 정시 운행 하나) + 무료 몫 등급 (-1 = 없음). 알림 초 = 설정 기본값 (30).</summary>
        private ResearchExpansionConfig Expansion(int grade)
        {
            var c = Create<ResearchExpansionConfig>();
            c.EditorSet(new List<RecipeResearchCost>(), new List<LinkedResearchData> { _onTime });
            c.EditorSetImmigrationForecast(grade);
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
            Residents = _residents,
            ResearchExpansion = expansion,
            CrateSeed = 1,
        };

        /// <summary>opaque = 주민 난수를 함수로만 (System.Random, 밸런스 봇처럼), 아니면 같은 씨앗의 복사 가능 난수.</summary>
        private StationSimulation Sim(ResearchExpansionConfig expansion, bool opaque)
        {
            var settings = Settings(expansion);
            if (opaque)
            {
                var rng = new System.Random(Seed);
                settings.ResidentRandom01 = () => (float)rng.NextDouble();
            }
            else
                settings.ResidentRng = new CopyableRandom(Seed);
            return new StationSimulation(settings);
        }

        private static ModuleInstance Place(StationSimulation sim, ModuleData data, int x)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, new Vector3Int(x, 0, 0), 0, out var m), data.name);
            return m;
        }

        private ModuleData Module(string name, bool removable, int housing, bool port = false)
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
            so.FindProperty("_immigrationPort").boolValue = port;
            so.ApplyModifiedPropertiesWithoutUndo();
            return m;
        }

        private static TraitDefinition Def(ResidentTrait t, string name, float weight) => new TraitDefinition(t, name, "", true, 0.02f, 10f, weight);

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
