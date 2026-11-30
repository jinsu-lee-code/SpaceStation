using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Interior;
using SpaceStation.Simulation;
using SpaceStation.UI;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 연구 화면 ⑩-2 다음 위험 예고 (docs/DESIGN_research_screen.md 2-6 · 2-3 사고 대응 훈련, 2026-11-30):
    /// 사고 난수 = System.Random과 같은 수열 + 복사 (복사본을 굴려도 원래는 그대로) · 방 순서 함수 = 옛 TrySpawn 코드와 같은 뽑기 ·
    /// 예고 켬 / 끔 = 사고 시각 · 방 · 종류 · 다음 난수가 같고 예고 = 실제로 생긴 사고 · "사고 잦음" 기준 (판 데이터 무게) · 무료 몫 등급 (판 데이터) ·
    /// 연구 효과 = 예고 · 끈 상태 = 시뮬레이션 시계열 · 세이브 그대로 · 칩 글 (글 · 밝기 · 깜빡임 — 색만이 아니라, 글꼴에 없는 글자 없음).
    /// 1인칭 내부의 사고 (InteriorIncidents, MonoBehaviour)는 EditMode에서 띄우지 않음 — 같은 순수 함수 (OrderRooms · Predict · Pick · CopyableRandom)로 흐름을 따라 함.
    /// </summary>
    public class IncidentForecastTests
    {
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ResearchCategoryData _maintenance;
        private ModuleData _core, _filler, _lab;
        private LinkedResearchData _drill;
        private ResearchExpansionConfig _expansion;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 0;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 800), R(ResourceType.Water, 800), R(ResourceType.Food, 800), R(ResourceType.Metal, 900));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 1000), R(ResourceType.Water, 1000), R(ResourceType.Food, 1000), R(ResourceType.Metal, 1000));
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0f;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module("MD_TestCore", removable: false);
            _filler = Module("MD_TestFiller");
            _lab = Module("MD_TestLab", researchSlots: 1);

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 2;
            for (int i = 0; i < 2; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("_minPopulation").intValue = 0;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("_minModules").intValue = i == 0 ? 0 : 6; // 둘째 등급 = 모듈 6 (코어 포함)
            }
            var unlocks = list.GetArrayElementAtIndex(0).FindPropertyRelative("_unlocks");
            unlocks.arraySize = 1;
            unlocks.GetArrayElementAtIndex(0).objectReferenceValue = _filler;
            g.ApplyModifiedPropertiesWithoutUndo();

            _maintenance = Create<ResearchCategoryData>();
            _maintenance.name = "RC_TestMaintenance";
            _maintenance.EditorSet(ResearchCategory.Maintenance, "유지보수", "repair", new List<ResearchLevel> { Level(30f, 5f, ResearchStat.DecayMultiplier, 1f) });

            _drill = Create<LinkedResearchData>();
            _drill.name = "LR_TestDrill";
            _drill.EditorSet("사고 대응 훈련", ResearchCategory.Maintenance, null, Level(0f, 1f, ResearchStat.IncidentForecast, 1f));
            _drill.EditorSetLinkKind(LinkedResearchKind.Experience,
                string.Join(",", ExperienceKeys.Incident(IncidentKind.Leak), ExperienceKeys.Incident(IncidentKind.Fire)), 1, "사고 둘", 0, false, 0);

            _expansion = Create<ResearchExpansionConfig>();
            _expansion.EditorSet(new List<RecipeResearchCost>(), new List<LinkedResearchData> { _drill });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null)
                    Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- 난수 ----------------

        [Test]
        public void CopyableRandom_SameAsSystemRandom_CopyDoesNotDisturb()
        {
            foreach (int seed in new[] { 0, 1, 42, 12345, -7, 161803398, 999999999, int.MaxValue, int.MinValue })
            {
                var a = new System.Random(seed);
                var b = new CopyableRandom(seed);
                for (int i = 0; i < 3000; i++)
                {
                    string at = $"씨앗 {seed} · {i}번째";
                    switch (i % 6)
                    {
                        case 0: Assert.AreEqual(a.Next(), b.Next(), at); break;
                        case 1: Assert.AreEqual(a.Next(7), b.Next(7), at); break;
                        case 2: Assert.IsTrue(a.NextDouble() == b.NextDouble(), at); break; // 글자 하나까지 같은 값
                        case 3: Assert.AreEqual(a.Next(-5, 300), b.Next(-5, 300), at); break;
                        case 4: Assert.AreEqual(a.Next(int.MinValue, int.MaxValue), b.Next(int.MinValue, int.MaxValue), at); break;
                        default:
                            var x = new byte[5];
                            var y = new byte[5];
                            a.NextBytes(x);
                            b.NextBytes(y);
                            CollectionAssert.AreEqual(x, y, at);
                            break;
                    }
                }
                var copy = b.Copy();
                for (int i = 0; i < 50; i++)
                    copy.NextDouble(); // 복사본을 미리 굴려 봄 (예고)
                var reuse = new CopyableRandom(1);
                reuse.CopyFrom(b);
                for (int i = 0; i < 200; i++)
                {
                    int expected = a.Next(1000);
                    Assert.AreEqual(expected, b.Next(1000), "복사본을 굴려도 원래 수열 그대로");
                    Assert.AreEqual(expected, reuse.Next(1000), "CopyFrom = 그 순간 상태");
                }
            }
            Assert.AreEqual(1559595546, new CopyableRandom(0).Next(), ".NET 참조 구현과 같은 첫 값 (씨앗 0)");
        }

        // ---------------- 방 순서 (11-17 ④ 코드와 같은 뽑기) ----------------

        [Test]
        public void OrderRooms_SameDrawsAsOldCode()
        {
            for (int seed = 0; seed < 300; seed++)
            {
                for (int count = 0; count <= 5; count++)
                {
                    foreach (bool forced in new[] { false, true })
                    {
                        var oldRng = new System.Random(seed);
                        var newRng = new CopyableRandom(seed);
                        var oldRooms = Ids(count);
                        var newRooms = Ids(count);
                        OldOrder(oldRng, oldRooms, 99, forced);
                        InteriorIncidentRules.OrderRooms(newRng, newRooms, 99, forced);
                        CollectionAssert.AreEqual(oldRooms, newRooms, $"씨앗 {seed} · 옆방 {count} · 정한 사고 {forced}");
                        Assert.AreEqual(oldRng.Next(), newRng.Next(), "뽑은 수 · 순서가 같음 (다음 수가 같음)");
                    }
                }
            }
        }

        // ---------------- 예고 켬 / 끔 = 같은 사고 ----------------

        [Test]
        public void Forecast_OnOff_SameIncidentTimeline_PredictsNextSpawn()
        {
            int totalPredicted = 0, totalMatched = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                string old = Timeline(seed, forecast: false, oldCode: true, out _, out _, out _);
                string off = Timeline(seed, forecast: false, oldCode: false, out _, out _, out _);
                string on = Timeline(seed, forecast: true, oldCode: false, out int predicted, out int matched, out int placeFailed);
                Assert.AreEqual(old, off, $"씨앗 {seed}: 고친 코드 (CopyableRandom · OrderRooms) = 옛 코드 (System.Random · 안에 있던 순서)");
                Assert.AreEqual(off, on, $"씨앗 {seed}: 예고를 켜도 사고 시각 · 방 · 종류 · 다음 난수가 같음");
                Assert.AreEqual(predicted - placeFailed, matched, $"씨앗 {seed}: 예고 = 실제로 생긴 사고 (방 · 종류) — 다른 것은 소품 자리를 못 찾은 경우뿐");
                totalPredicted += predicted;
                totalMatched += matched;
            }
            Assert.Greater(totalPredicted, 100, "시나리오가 실제로 사고를 냄");
            Assert.Greater(totalMatched, totalPredicted / 2);
        }

        // ---------------- 사고 잦음 (무료 몫) ----------------

        [Test]
        public void FrequentKinds_ThresholdFromData_BreakerNeedsTrip_WeightSameAsPick()
        {
            var basic = IncidentCatalog.KindsForStage(0);
            var result = new List<IncidentKind>();
            float W(IncidentKind k) => k == IncidentKind.Filter || k == IncidentKind.Breaker ? 2f : 1f;
            Assert.AreEqual(2, InteriorIncidentRules.FrequentKinds(basic, W, true, 2f, result));
            CollectionAssert.AreEquivalent(new[] { IncidentKind.Breaker, IncidentKind.Filter }, result);
            Assert.AreEqual(1, InteriorIncidentRules.FrequentKinds(basic, W, false, 2f, result), "차단기는 생산 · 전력 방에서만 (뽑기와 같은 규칙)");
            Assert.AreEqual(IncidentKind.Filter, result[0]);
            Assert.AreEqual(0, InteriorIncidentRules.FrequentKinds(basic, W, true, 2.5f, result), "기준 = 판 데이터 (무게 2.5면 둘 다 아님)");
            Assert.AreEqual(2, InteriorIncidentRules.FrequentKinds(basic, W, true, 1.5f, result));
            Assert.AreEqual(0, InteriorIncidentRules.FrequentKinds(basic, _ => 1f, true, 2f, result), "보통 방 = 칩 없음");
            Assert.AreEqual(0, InteriorIncidentRules.FrequentKinds(basic, W, true, float.PositiveInfinity, result), "설정이 없는 판 = 없음");
            Assert.AreEqual(0, InteriorIncidentRules.FrequentKinds(new IncidentKind[0], W, true, 2f, result), "사고가 없는 트인 방");

            // 무게 = 뽑기 (InteriorIncidents.Biased)가 쓰는 값 그대로: 이웃 · 열이 없으면 1, 환기 경보가 잦은 방 = 환기만 2
            Assert.AreEqual(1f, InteriorIncidentRules.KindWeight(IncidentKind.Filter, false, null, null));
            Assert.AreEqual(2f, InteriorIncidentRules.KindWeight(IncidentKind.Filter, true, null, null));
            Assert.AreEqual(1f, InteriorIncidentRules.KindWeight(IncidentKind.Fire, true, null, null), "환기 잦음은 화재를 바꾸지 않음");
        }

        // ---------------- 무료 몫 등급 · 연구 몫 ----------------

        [Test]
        public void Notice_GradeFromData_HighestGrade_ForecastFromResearch()
        {
            var sim = Sim();
            Assert.AreEqual(-1, _expansion.IncidentNoticeGrade, "기본 데이터 -1 = 없음 (main · 서사판 그대로)");
            Assert.IsFalse(InteriorIncidentRules.NoticeUnlocked(sim));
            _expansion.EditorSetIncidentNotice(1);
            Assert.IsFalse(InteriorIncidentRules.NoticeUnlocked(sim), "그 등급 전");
            for (int x = 1; x <= 5; x++)
                Place(sim, _filler, x); // 코어 + 다섯 = 모듈 6 → 둘째 등급
            sim.Tick(1f);
            Assert.AreEqual(1, sim.Progression.HighestGradeIndex);
            Assert.IsTrue(InteriorIncidentRules.NoticeUnlocked(sim), "한 번 닿은 가장 높은 등급 기준");

            Assert.IsFalse(InteriorIncidentRules.ForecastOn(sim), "사고 대응 훈련 전 = 예고 없음");
            Done(sim, _drill);
            sim.Tick(0f);
            Assert.IsTrue(sim.Effects.IncidentForecast);
            Assert.IsTrue(InteriorIncidentRules.ForecastOn(sim), "사고 대응 훈련 = 다음 사고 예고");

            Assert.AreEqual(2f, InteriorIncidentRules.FrequentThreshold(sim), 1e-5f, "기준 무게 기본 = 2 (무게가 오른 종류)");
            Assert.AreEqual(10f, InteriorIncidentRules.ForecastBlinkSeconds(sim), 1e-5f);
            _expansion.EditorSetIncidentForecast(3f, 5f);
            Assert.AreEqual(3f, InteriorIncidentRules.FrequentThreshold(sim), 1e-5f, "판 데이터");
            Assert.AreEqual(5f, InteriorIncidentRules.ForecastBlinkSeconds(sim), 1e-5f);

            var none = new StationSimulation(Settings(null));
            Assert.IsFalse(InteriorIncidentRules.NoticeUnlocked(none), "연구 확장 설정이 없는 판 = 없음");
            Assert.IsFalse(InteriorIncidentRules.ForecastOn(none));
            Assert.AreEqual(0f, InteriorIncidentRules.ForecastBlinkSeconds(none));
            Assert.IsTrue(float.IsPositiveInfinity(InteriorIncidentRules.FrequentThreshold(none)));
        }

        // ---------------- 끈 상태 = 그대로 ----------------

        [Test]
        public void Off_SameTimeseries_NoSaveState()
        {
            // 설계 4장 ⑩ "끈 상태 봇 그대로"의 EditMode판: 같은 정거장 · 같은 손 조작 (연구 시작 · 사고 놓침 · 해결)을 (가) 그대로 / (나) 사고 대응 훈련을 익힘 /
            // (다) 사고 잦음 칩 등급을 엶 / (라) 둘 다 — 넷 다 시계열이 글자 하나까지 같아야 함 (예고 · 칩은 읽기만)
            string baseline = Run(drill: false, grade: -1);
            Assert.AreEqual(baseline, Run(drill: false, grade: -1), "결정적");
            Assert.AreEqual(baseline, Run(drill: true, grade: -1), "사고 대응 훈련을 익혀도 그대로 (보이기만)");
            Assert.AreEqual(baseline, Run(drill: false, grade: 0), "사고 잦음 칩 등급을 열어도 그대로");
            Assert.AreEqual(baseline, Run(drill: true, grade: 0));
            StringAssert.Contains("Lv.1", baseline, "시나리오가 실제로 연구를 함");

            // 세이브: 예고 · 사고 잦음은 저장 칸이 없음 — 익힌 연계 연구 이름 (전부터 있던 연구 확장 칸)만 다름
            var plain = Sim();
            var drilled = Sim();
            Done(drilled, _drill);
            _expansion.EditorSetIncidentNotice(0);
            for (int t = 0; t < 10; t++)
            {
                plain.Tick(1f);
                drilled.Tick(1f);
            }
            var a = StationStateSerializer.Capture(plain);
            var b = StationStateSerializer.Capture(drilled);
            Assert.AreEqual(0, a.Systems.FindAll(s => s.State != null && s.State.Contains(_drill.name)).Count);
            Assert.AreEqual(1, b.Systems.RemoveAll(s => s.State != null && s.State.Contains("\"LinkedDone\":[\"" + _drill.name + "\"]")),
                "연구 확장 저장 (이미 있던 칸)에만 이름");
            Assert.AreEqual(JsonUtility.ToJson(a), JsonUtility.ToJson(b), "나머지 세이브 = 글자 하나까지 같음 (예고 · 사고 잦음 칸 없음)");
        }

        // ---------------- 칩 글 (색약: 글 · 밝기 · 깜빡임) ----------------

        [Test]
        public void Chips_TextAndBrightness_NotHueOnly_NoForbiddenGlyphs()
        {
            string frequent = InteriorStatusScreens.FrequentChip(new[] { IncidentKind.Fire, IncidentKind.Filter });
            StringAssert.Contains("사고 잦음", frequent, "글로 (색만이 아니라)");
            StringAssert.Contains(HudTheme.Icon("warning"), frequent, "경고 모양");
            StringAssert.Contains(HudTheme.Icon("inc_fire"), frequent);
            StringAssert.Contains(HudTheme.Icon("inc_filter"), frequent);
            StringAssert.Contains("<b>", frequent, "굵게 = 밝기");
            StringAssert.DoesNotContain("<color", frequent, "색으로 가르지 않음");

            string here = InteriorStatusScreens.ForecastChip(IncidentKind.Leak, 80.2f, null, false);
            StringAssert.Contains("다음 사고", here);
            StringAssert.Contains(HudTheme.Icon("inc_leak"), here, "다음 사고 종류 아이콘");
            StringAssert.Contains("1:21", here, "남은 시간 (분:초, 올림)");
            StringAssert.DoesNotContain("옆", here, "그 방 화면 = 방 이름 없음");
            StringAssert.DoesNotContain("<color", here);
            string away = InteriorStatusScreens.ForecastChip(IncidentKind.Fire, 80f, "생태 모듈", false);
            StringAssert.Contains("1:20", away);
            StringAssert.Contains("옆 생태 모듈", away, "지금 방 화면 = 옆방 이름");

            string bright = InteriorStatusScreens.ForecastChip(IncidentKind.Breaker, 8f, null, false);
            string dim = InteriorStatusScreens.ForecastChip(IncidentKind.Breaker, 8f, null, true);
            Assert.AreNotEqual(bright, dim, "깜빡임 = 꺼진 순간이 다름");
            Assert.AreEqual(bright, Regex.Replace(dim, "</?color[^>]*>", ""), "깜빡임은 같은 글의 밝기만 (글 · 아이콘은 그대로)");
            var m = Regex.Match(dim, "<color=#([0-9A-Fa-f]{2})([0-9A-Fa-f]{2})([0-9A-Fa-f]{2})([0-9A-Fa-f]{2})>");
            Assert.IsTrue(m.Success, dim);
            int Hex(int group) => int.Parse(m.Groups[group].Value, NumberStyles.HexNumber);
            Assert.Less(Hex(4), 0x80, "꺼진 순간 = 흐린 밝기");
            Assert.GreaterOrEqual(Mathf.Min(Hex(1), Mathf.Min(Hex(2), Hex(3))), 0xB0, "빛깔은 화면 글자 그대로 (밝은 청록 · 빨강 · 주황으로 바꾸지 않음)");

            foreach (var s in new[] { frequent, here, away, bright, dim })
            {
                Assert.IsFalse(s.Contains(" ") || s.Contains("—") || s.Contains("−") || s.Contains("×") || s.Contains("≈"), "글꼴에 없는 글자: " + s);
                Assert.IsFalse(s.Contains("준비 중"), s);
            }
        }

        // ---------------- 도우미: 사고 흐름 (InteriorIncidents.Update · TrySpawn을 순수 계산으로) ----------------

        /// <summary>
        /// 방 넷 (0 · 1 · 2 · 3 — 3은 사고가 없는 트인 방, 1은 차단기 없는 방, 0은 환기 잦음 무게), 플레이어는 앞 절반 방 0 · 뒤 절반 방 1.
        /// 쉼 (시계 줄어듦) → 0 이하면 방 순서 → 방마다 종류 뽑기 (무게 목록) → 같은 방 다른 종류를 뒤에 섞음 → 소품 놓기 (난수 둘 · 방 2 화재는 자리가 없어 실패) →
        /// 처리 시간 (난수) 뒤 끝 → 다음 간격 (난수). 못 만들면 20초 뒤 다시. 예고 = 쉬는 동안 프레임마다 원래 난수의 복사본으로 같은 순서를 따라감.
        /// oldCode = 11-17 ④ 코드 (System.Random · 방 순서가 TrySpawn 안에 있던 모양) — 고친 코드와 같아야 함.
        /// </summary>
        private static string Timeline(int seed, bool forecast, bool oldCode, out int predicted, out int matched, out int placeFailed)
        {
            predicted = matched = placeFailed = 0;
            System.Random rng = oldCode ? new System.Random(seed) : new CopyableRandom(seed);
            var probe = new CopyableRandom(0);
            var rooms = new List<int>();
            var tryKinds = new List<IncidentKind>();
            var sb = new StringBuilder();
            IncidentKind? last = null;
            float timer = 90f, age = 0f, window = 0f;
            bool active = false;
            const float dt = 0.25f;
            for (int frame = 0; frame < 24000; frame++)
            {
                int current = frame < 12000 ? 0 : 1;
                if (active)
                {
                    age += dt;
                    if (age > window)
                    {
                        active = false;
                        timer = ResidentRequestRules.NextDelay(120f, 240f, rng.NextDouble());
                    }
                    continue;
                }
                bool guessed = false;
                int guessRoom = -1;
                IncidentKind guessKind = default;
                if (forecast)
                {
                    probe.CopyFrom((CopyableRandom)rng);
                    Candidates(current, rooms);
                    InteriorIncidentRules.OrderRooms(probe, rooms, current, false);
                    var seen = last;
                    guessed = InteriorIncidentRules.Predict(probe, rooms, (r, x) => InteriorIncidentRules.Pick(PickPool(r), CanTrip(r), seen, x.NextDouble()), out guessRoom, out guessKind);
                }
                timer -= dt;
                if (timer > 0f)
                    continue;
                // TrySpawn
                Candidates(current, rooms);
                if (oldCode)
                    OldOrder(rng, rooms, current, false);
                else
                    InteriorIncidentRules.OrderRooms(rng, rooms, current, false);
                int spawnedRoom = -1;
                IncidentKind spawnedKind = default;
                foreach (int room in rooms)
                {
                    var picked = InteriorIncidentRules.Pick(PickPool(room), CanTrip(room), last, rng.NextDouble());
                    if (picked == null)
                        continue;
                    tryKinds.Clear();
                    tryKinds.Add(picked.Value);
                    foreach (var k in KindsOf(room))
                    {
                        if (k != picked.Value)
                            tryKinds.Add(k);
                    }
                    for (int i = tryKinds.Count - 1; i > 1; i--)
                    {
                        int j = 1 + rng.Next(i - 1 + 1);
                        (tryKinds[i], tryKinds[j]) = (tryKinds[j], tryKinds[i]);
                    }
                    foreach (var k in tryKinds)
                    {
                        if (k == IncidentKind.Breaker && !CanTrip(room))
                            continue;
                        rng.Next(6); // 소품 자리 (벽 · 바닥 고르기)
                        rng.NextDouble();
                        if (room == 2 && k == IncidentKind.Fire)
                            continue; // 자리 없음
                        spawnedRoom = room;
                        spawnedKind = k;
                        break;
                    }
                    if (spawnedRoom >= 0)
                        break;
                }
                if (spawnedRoom < 0)
                {
                    timer = 20f;
                    sb.Append(frame).Append(" none\n");
                    continue;
                }
                if (guessed)
                {
                    predicted++;
                    if (guessRoom == spawnedRoom && guessKind == spawnedKind)
                        matched++;
                    else if (guessRoom == 2 && guessKind == IncidentKind.Fire)
                        placeFailed++;
                }
                sb.Append(frame).Append(' ').Append(spawnedRoom).Append(' ').Append(spawnedKind).Append('\n');
                active = true;
                last = spawnedKind;
                age = 0f;
                window = 60f + rng.Next(3) * 15f;
                timer = 0f;
            }
            sb.Append("next ").Append(rng.Next());
            return sb.ToString();
        }

        /// <summary>11-17 ④ TrySpawn에 있던 방 순서 코드 그대로 (2026-11-30 ⑩-2 전).</summary>
        private static void OldOrder(System.Random rng, List<int> rooms, int current, bool forced)
        {
            for (int i = rooms.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (rooms[i], rooms[j]) = (rooms[j], rooms[i]);
            }
            if (forced || rng.NextDouble() < 0.6)
                rooms.Insert(0, current);
            else
                rooms.Add(current);
        }

        private static readonly IncidentKind[] FilterFrequentRoom =
            { IncidentKind.Leak, IncidentKind.Breaker, IncidentKind.Fire, IncidentKind.Filter, IncidentKind.Filter }; // Biased: 환기 ×2 = 뒤에 하나 더

        /// <summary>그 방에서 낼 수 있는 종류 (KindsFor — 무게 없이, 같은 방 다른 종류를 섞을 때).</summary>
        private static IReadOnlyList<IncidentKind> KindsOf(int room) => room == 3 ? new IncidentKind[0] : IncidentCatalog.KindsForStage(0);

        /// <summary>뽑을 때 쓰는 목록 (Biased — 방 0 = 환기 잦음 무게).</summary>
        private static IReadOnlyList<IncidentKind> PickPool(int room) => room == 0 ? FilterFrequentRoom : KindsOf(room);

        private static bool CanTrip(int room) => room != 1;

        /// <summary>지금 방이 아닌 방 (그리드 이웃 순서 = 번호 순).</summary>
        private static void Candidates(int current, List<int> rooms)
        {
            rooms.Clear();
            for (int r = 0; r < 4; r++)
            {
                if (r != current)
                    rooms.Add(r);
            }
        }

        private static List<int> Ids(int count)
        {
            var list = new List<int>();
            for (int i = 0; i < count; i++)
                list.Add(i);
            return list;
        }

        // ---------------- 도우미: 시뮬레이션 ----------------

        private string Run(bool drill, int grade)
        {
            _expansion.EditorSetIncidentNotice(grade);
            var sim = Sim();
            var room = Place(sim, _filler, 1);
            Place(sim, _lab, 2);
            if (drill)
                Done(sim, _drill);
            sim.Tick(0f);
            var kinds = new List<IncidentKind>();
            var sb = new StringBuilder(16 * 1024);
            for (int t = 0; t < 60; t++)
            {
                if (t == 2)
                    sim.TryStartResearch(_maintenance);
                if (t == 8)
                    sim.MissIncident(IncidentKind.Leak, room, ResourceType.Water); // 1인칭 사고를 놓침 (InteriorIncidents.Miss와 같은 부름)
                if (t == 20)
                    sim.ResolveIncident();
                if (t == 30)
                    sim.MissIncident(IncidentKind.Filter, room);
                // 예고 · 사고 잦음은 읽기만 (화면이 0.25초마다 부르는 것과 같은 함수)
                InteriorIncidentRules.NoticeUnlocked(sim);
                InteriorIncidentRules.ForecastOn(sim);
                InteriorIncidentRules.FrequentKinds(IncidentCatalog.KindsForStage(0), k => InteriorIncidentRules.KindWeight(k, false, sim.Heat, room), true,
                    InteriorIncidentRules.FrequentThreshold(sim), kinds);
                sim.Tick(1f);
                sb.Append(t);
                foreach (var type in new[] { ResourceType.Oxygen, ResourceType.Water, ResourceType.Food, ResourceType.Metal })
                    sb.Append(' ').Append(sim.Resources.GetStock(type).ToString("R", CultureInfo.InvariantCulture));
                sb.Append(" mood ").Append(sim.Population.Satisfaction.ToString("R", CultureInfo.InvariantCulture));
                sb.Append(" Lv.").Append(sim.Research.GetLevel(_maintenance));
                var p = sim.Research.GetProject(_maintenance);
                sb.Append(' ').Append(p != null ? p.Progress.ToString("R", CultureInfo.InvariantCulture) : "-").Append('\n');
            }
            _expansion.EditorSetIncidentNotice(-1);
            return sb.ToString();
        }

        private static void Done(StationSimulation sim, LinkedResearchData linked)
            => sim.ResearchExpansion.Restore("{\"Researched\":[],\"LinkedDone\":[\"" + linked.name + "\"],\"Recipes\":[],\"LinkedProjects\":[]}", _ => null);

        private static ResearchLevel Level(float metal, float duration, ResearchStat stat, float value) => new ResearchLevel
        {
            StartCost = new List<ResourceAmount> { R(ResourceType.Metal, metal) },
            PowerDemand = 0f,
            Duration = duration,
            Description = "시험",
            Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = stat, Value = value } },
        };

        private StationSimulationSettings Settings(ResearchExpansionConfig expansion) => new StationSimulationSettings
        {
            Balance = _config,
            Grades = _grades,
            CoreModule = _core,
            Events = new List<GameEventData>(),
            Random01 = () => 0.5f,
            HazardRandom01 = () => 0.5f,
            ResearchCategories = new List<ResearchCategoryData> { _maintenance },
            ResearchExpansion = expansion,
            CrateSeed = 1,
        };

        private StationSimulation Sim()
        {
            var sim = new StationSimulation(Settings(_expansion));
            sim.Tick(0f);
            return sim;
        }

        private static ModuleInstance Place(StationSimulation sim, ModuleData data, int x)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, new Vector3Int(x, 0, 0), 0, out var m), data.name);
            return m;
        }

        private ModuleData Module(string name, bool removable = true, int researchSlots = 0)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
            so.FindProperty("_category").enumValueIndex = (int)ModuleCategory.Industry;
            so.FindProperty("_displayName").stringValue = name;
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            so.FindProperty("_researchSlots").intValue = researchSlots;
            Fill(so.FindProperty("_buildCost"), R(ResourceType.Metal, 40));
            if (!removable)
                so.FindProperty("_housingCapacity").intValue = 10;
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
