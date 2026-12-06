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
    /// 연구 화면 ⑩-3 수리 자동 우선순위 (docs/DESIGN_research_screen.md 2-6 · 4장 ⑩, 2026-11-30):
    /// 끈 상태 = 그대로 (무료 몫 등급 · 연구 전 규칙 = 같은 시계열 · 세이브 칸 없음 · ⑨ 상태 JSON 글자 그대로) · 대기열 줄 세우기 (안정 · 고정 = 맨 앞 · 규칙 없으면 들어온 순서) ·
    /// 규칙 셋 (확산 임박 · 코어 가까움 · 거주 먼저) · 자동 수리 순서 (연구 전 = 옛 정렬과 같음) · 세이브 왕복 (규칙 · 고정) · 무료 몫 등급 (판 데이터) · HUD 목록 순서 · 글 · 단추.
    /// 판 전용 에셋 (LR_RepairOrder · 등급 값)은 <c>LinkedResearchTycoonTests</c> (타이쿤판).
    /// </summary>
    public class RepairPriorityTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ResearchCategoryData _automation;
        private ModuleData _core, _block, _home;
        private LinkedResearchData _order;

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
            b.FindProperty("_repairCostRate").floatValue = 0.3f;
            b.FindProperty("_repairDuration").floatValue = 20f;
            b.FindProperty("_destroyAfterSeconds").floatValue = 60f;
            b.FindProperty("_spreadAfterSeconds").floatValue = 0f; // 번짐 없음 (순서만 봄)
            b.FindProperty("_baseRepairSlots").intValue = 1;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module("MD_TestCore", ModuleCategory.Life, removable: false, housing: 10);
            _block = Module("MD_TestBlock", ModuleCategory.Industry);
            _home = Module("MD_TestHome", ModuleCategory.Life, housing: 4);

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minPopulation").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minModules").intValue = 0;
            var unlocks = list.GetArrayElementAtIndex(0).FindPropertyRelative("_unlocks"); // 세이브 복원이 모듈을 찾는 목록
            unlocks.arraySize = 2;
            unlocks.GetArrayElementAtIndex(0).objectReferenceValue = _block;
            unlocks.GetArrayElementAtIndex(1).objectReferenceValue = _home;
            g.ApplyModifiedPropertiesWithoutUndo();

            _automation = Create<ResearchCategoryData>();
            _automation.name = "RC_TestAutomation";
            _automation.EditorSet(ResearchCategory.Automation, "정비 자동화", "module", new List<ResearchLevel>
            {
                new ResearchLevel
                {
                    StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 30) }, PowerDemand = 0f, Duration = 10f, Description = "자동 정비",
                    Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = ResearchStat.MaintenanceAutomation, Value = 1f } },
                },
            });

            _order = Create<LinkedResearchData>();
            _order.name = "LR_TestRepairOrder";
            _order.EditorSet("수리 순서", ResearchCategory.Maintenance, null, new ResearchLevel
            {
                StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 10) },
                PowerDemand = 0f,
                Duration = 5f,
                Description = "수리 순서",
                Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = ResearchStat.RepairPriorityRules, Value = 1f } },
            });
            _order.EditorSetLinkKind(LinkedResearchKind.Experience, ExperienceKeys.Game("drone-memory"), 1, "드론 순서 기억하기 1회", 0, false, 0);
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
            // 설계 4장 ⑩ "끈 상태 봇 그대로"의 EditMode판: 같은 정거장 · 같은 파손 · 같은 손 수리 · 우선 수리를 (가) 아무것도 없음 / (나) 무료 몫 등급 (HUD 목록) 엶 /
            // (다) 규칙을 골라 두었지만 수리 순서 연구 전 — 셋 다 시계열 (자원 · 파손 · 대기 순번 · 남은 시간 · 파괴)이 글자 하나까지 같아야 함
            string baseline = Run(Expansion(-1), learned: false, null, out var baseSim);
            Assert.AreEqual(baseline, Run(Expansion(-1), learned: false, null, out _), "결정적");
            Assert.AreEqual(baseline, Run(Expansion(0), learned: false, null, out var freeSim), "무료 몫 (HUD 목록)은 보이기만");
            Assert.AreEqual(baseline, Run(Expansion(-1), learned: false, r => r.RepairOrder = RepairOrder.NearCore, out _), "연구 전 = 골라 둔 규칙은 돌지 않음");
            StringAssert.Contains("X", baseline, "시나리오에 파괴가 있음 (대기 중 파괴 길도 봄)");
            StringAssert.Contains("Q2", baseline, "대기열이 둘 이상 (순서가 뜻이 있음)");
            Assert.AreNotEqual(baseline, Run(Expansion(-1), learned: true, null, out _), "수리 순서를 익히면 대기열 순서가 바뀜 (시나리오가 규칙을 탐)");

            Assert.IsNull(baseSim.Damage.QueueKey, "연구 전 = 들어온 순서 (줄 세우기 없음)");
            foreach (var sim in new[] { baseSim, freeSim })
                foreach (var s in StationStateSerializer.Capture(sim).Systems)
                    Assert.AreNotEqual(AutomationSystem.SystemKey, s.Key, "규칙 · 고정이 없으면 저장 칸 없음 (전과 같은 세이브)");
            Assert.AreEqual(JsonUtility.ToJson(StationStateSerializer.Capture(baseSim)), JsonUtility.ToJson(StationStateSerializer.Capture(freeSim)), "세이브 글자 그대로");

            // ⑨ 상태가 저장되는 판 (자동 수리를 끔)도 ⑩-3 칸은 떼어 냄 = ⑩-3 전과 같은 JSON
            var off = Sim(Expansion(-1));
            off.AutomationRules.AutoRepair.Enabled = false;
            string json = off.AutomationRules.Capture(m => -1);
            StringAssert.DoesNotContain("RepairOrder", json);
            StringAssert.DoesNotContain("RepairPinned", json);
            StringAssert.EndsWith("\"QueueStarted\":0}", json, "⑩-1 칸이 끝 (⑩-3 전 글자)");
            StringAssert.Contains("\"AutoRepairOff\":true", json);
        }

        [Test]
        public void AutoRepairSort_OffKey_SameAsOldComparison()
        {
            // ⑨ 자동 수리 정렬 (옛: 남은 초 → 그리드 순서) = ⑩-3 열쇠 (0, 남은 초, 0) → 그리드 순서 — 같은 초 · 무한 (장갑)이 섞여도 순서가 하나하나 같음
            var rng = new System.Random(310);
            for (int round = 0; round < 200; round++)
            {
                int n = rng.Next(2, 12);
                var old = new List<(float Urgent, int Order)>();
                var now = new List<(RepairKey Key, int Order)>();
                for (int i = 0; i < n; i++)
                {
                    float t = rng.Next(6) == 0 ? float.PositiveInfinity : rng.Next(5) * 7.5f; // 같은 값 · 무한을 일부러 섞음
                    old.Add((t, i));
                    now.Add((new RepairKey(0, t, 0f), i));
                }
                old.Sort((a, c) => a.Urgent != c.Urgent ? a.Urgent.CompareTo(c.Urgent) : a.Order.CompareTo(c.Order));
                now.Sort((a, c) =>
                {
                    int k = a.Key.CompareTo(c.Key);
                    return k != 0 ? k : a.Order.CompareTo(c.Order);
                });
                for (int i = 0; i < n; i++)
                    Assert.AreEqual(old[i].Order, now[i].Order, $"round {round} #{i}");
            }
        }

        // ---------------- 대기열 줄 세우기 (DamageSystem) ----------------

        [Test]
        public void Queue_NoKeyFifo_KeyStable_PinnedFront()
        {
            var damage = new DamageSystem(_config) { RepairCapacity = 1 };
            var grid = new StationGrid();
            var m = new ModuleInstance[5];
            for (int i = 0; i < m.Length; i++)
                Assert.IsTrue(grid.TryPlace(_block, new Vector3Int(i, 0, 0), 0, out m[i]));
            damage.Damage(m[0]);
            damage.Damage(m[3]);
            damage.Tick(10f);
            damage.Damage(m[2]);
            damage.Tick(10f);
            damage.Damage(m[1]); // 남은 초: m3 = 40 · m2 = 50 · m1 = 60 (m0은 곧 수리 시작)
            damage.StartRepair(m[0]);
            damage.StartRepair(m[1]);
            damage.StartRepair(m[2]);
            damage.StartRepair(m[3]);
            Assert.AreEqual(new[] { 1, 2, 3 }, Positions(damage, m[1], m[2], m[3]), "규칙 없음 = 들어온 순서 (지금 그대로)");
            Assert.IsFalse(damage.Prioritize(m[1]), "규칙 없음 = 이미 맨 앞이면 false (지금 그대로)");

            damage.QueueKey = _ => new RepairKey(0, 0f, 0f);
            Assert.AreEqual(new[] { 1, 2, 3 }, Positions(damage, m[1], m[2], m[3]), "열쇠가 같으면 들어온 순서 (안정)");
            damage.QueueKey = info => RepairPriority.Key(RepairOrder.Urgent, info, null);
            Assert.AreEqual(new[] { 3, 2, 1 }, Positions(damage, m[1], m[2], m[3]), "확산 임박 = 파괴까지 짧은 것 먼저");

            Assert.IsTrue(damage.Prioritize(m[1]), "우선 수리 = 맨 앞 + 고정");
            Assert.AreEqual(1, damage.GetQueuePosition(m[1]));
            damage.Tick(1f);
            Assert.AreEqual(1, damage.GetQueuePosition(m[1]), "고정 = 다시 줄 세워도 맨 앞");
            Assert.IsTrue(damage.TryGetInfo(m[2], out var i2) && !i2.Pinned);
            Assert.IsTrue(damage.Prioritize(m[3]), "다른 것을 우선 = 그것이 맨 앞 (고정끼리는 넣은 순서)");
            Assert.AreEqual(new[] { 2, 3, 1 }, Positions(damage, m[1], m[2], m[3]));
            Assert.IsFalse(damage.Prioritize(m[3]), "고정된 맨 앞 = false");

            Assert.IsTrue(damage.CancelQueued(m[3]));
            Assert.IsTrue(damage.TryGetInfo(m[3], out var i3) && !i3.Pinned, "취소 = 고정 풀림");
            damage.Tick(19f); // m0 끝 (수리 20초 = 1 + 19) → 맨 앞 (고정 m1) 시작
            Assert.IsTrue(damage.TryGetInfo(m[1], out var i1) && i1.IsRepairing && !i1.Pinned, "시작 = 고정 풀림");

            damage.QueueKey = null;
            damage.StartRepair(m[3]);
            Assert.AreEqual(2, damage.GetQueuePosition(m[3]), "규칙을 빼면 끝에 섬 (들어온 순서)");
        }

        // ---------------- 규칙 셋 (시뮬레이션) ----------------

        [Test]
        public void Learned_QueueFollowsChosenRule_CycleReorders_SaveRoundTrip()
        {
            var expansion = Expansion(-1);
            var sim = Sim(expansion);
            var near = Place(sim, _block, 1);   // 코어 거리 1
            var home = Place(sim, _home, 2);    // 거주 · 거리 2
            var far = Place(sim, _block, 3);    // 거리 3
            var busy = Place(sim, _block, -1);  // 수리 칸을 차지
            Done(sim, _order);
            sim.Tick(0f);
            var rules = sim.AutomationRules;
            Assert.IsTrue(rules.RepairRulesOn, "수리 순서 익힘 = 효과 켜짐 (해 봄형 · 모듈 없음)");
            Assert.IsNotNull(sim.Damage.QueueKey, "대기열 줄 세우기 = 규칙");
            Assert.AreEqual(RepairOrder.Urgent, rules.RepairOrder, "기본 = 확산 임박");

            sim.Damage.Damage(far);
            sim.Tick(1f);
            sim.Damage.Damage(home);
            sim.Tick(1f);
            sim.Damage.Damage(near);
            sim.Damage.Damage(busy);
            Assert.AreEqual(RepairResult.Started, sim.TryRepair(busy));
            Assert.AreEqual(RepairResult.Queued, sim.TryRepair(near));
            Assert.AreEqual(RepairResult.Queued, sim.TryRepair(home));
            Assert.AreEqual(RepairResult.Queued, sim.TryRepair(far));
            Assert.AreEqual(new[] { 1, 2, 3 }, Positions(sim.Damage, far, home, near), "확산 임박 = 먼저 맞은 것 (파괴까지 짧은 것)부터");

            rules.CycleRepairOrder();
            Assert.AreEqual(RepairOrder.NearCore, rules.RepairOrder);
            Assert.AreEqual(new[] { 1, 2, 3 }, Positions(sim.Damage, near, home, far), "코어 가까움 = 바로 다시 줄 세움");
            rules.CycleRepairOrder();
            Assert.AreEqual(RepairOrder.HomesFirst, rules.RepairOrder);
            Assert.AreEqual(1, sim.Damage.GetQueuePosition(home), "거주 먼저");
            Assert.AreEqual(new[] { 2, 3 }, Positions(sim.Damage, far, near), "그 안에서 급한 것");

            Assert.IsTrue(sim.TryPrioritizeRepair(near), "우선 수리 (R) = 고정");
            rules.CycleRepairOrder(); // 거주 먼저 → 확산 임박 (한 바퀴)
            Assert.AreEqual(RepairOrder.Urgent, rules.RepairOrder);
            Assert.AreEqual(new[] { 1, 2, 3 }, Positions(sim.Damage, near, far, home), "고정은 규칙을 바꿔도 맨 앞");
            rules.RepairOrder = RepairOrder.NearCore;

            // 세이브 왕복: 고른 규칙 · 고정
            var json = JsonUtility.ToJson(StationStateSerializer.Capture(sim));
            StringAssert.Contains("RepairOrder", json);
            var loaded = new StationSimulation(Settings(expansion));
            Assert.AreEqual(0, StationStateSerializer.Restore(loaded, JsonUtility.FromJson<StationState>(json)), "빠진 항목 없음");
            loaded.Tick(0f);
            Assert.AreEqual(RepairOrder.NearCore, loaded.AutomationRules.RepairOrder, "규칙 왕복");
            ModuleInstance lNear = null, lHome = null, lFar = null;
            foreach (var m in loaded.Grid.Modules)
            {
                if (m.Origin == near.Origin) lNear = m;
                if (m.Origin == home.Origin) lHome = m;
                if (m.Origin == far.Origin) lFar = m;
            }
            Assert.IsTrue(loaded.Damage.TryGetInfo(lNear, out var ln) && ln.Pinned, "고정 왕복");
            Assert.AreEqual(new[] { 1, 2, 3 }, Positions(loaded.Damage, lNear, lHome, lFar), "불러온 뒤 = 고정 → 코어 가까움");

            // 옛 세이브 (⑩-3 칸 없음) = 확산 임박
            var old = Sim(expansion);
            old.AutomationRules.Restore("{\"Rules\":[],\"AutoRepairOff\":true,\"AutoRepairCount\":2,\"Queue\":[],\"QueueStarted\":0}", _ => null);
            Assert.AreEqual(RepairOrder.Urgent, old.AutomationRules.RepairOrder);
            Assert.IsFalse(old.AutomationRules.AutoRepair.Enabled, "옛 칸은 그대로 읽힘");
        }

        [Test]
        public void AutoRepair_FollowsRule_OnlyAfterResearch()
        {
            // 자동 수리 (판이 연 것 — 연구 · 정비 공창 없이)가 빈 수리 칸에 먼저 넣는 것: 연구 전 = 가장 급한 것 · 코어 가까움을 익혀 고르면 가장 가까운 것
            foreach (bool learned in new[] { false, true })
            {
                var sim = Sim(Expansion(-1));
                sim.Research.SetLevel(_automation, 1);
                var near = Place(sim, _block, 1);
                Place(sim, _block, 2);
                var far = Place(sim, _block, 3);
                if (learned)
                    Done(sim, _order);
                var rules = sim.AutomationRules;
                rules.AutoRepairGranted = true;
                sim.Automation.ReserveRatio = 0f;
                rules.RepairOrder = RepairOrder.NearCore; // 연구 전에는 골라 둬도 돌지 않음
                sim.Tick(0f);
                Assert.AreEqual(learned, rules.RepairRulesOn);
                sim.Damage.Damage(far); // 먼저 맞음 = 더 급함
                sim.Tick(0.5f);
                sim.Damage.Damage(near);
                sim.Tick(1f);
                sim.Tick(1f);
                Assert.AreEqual(2, rules.AutoRepair.Count, learned ? "익힘" : "연구 전");
                var first = learned ? near : far;
                var second = learned ? far : near;
                Assert.IsTrue(sim.Damage.TryGetInfo(first, out var f) && f.IsRepairing, learned ? "코어 가까움 = 가까운 것을 먼저 수리" : "연구 전 = 급한 것 먼저 (지금 그대로)");
                Assert.IsTrue(sim.Damage.TryGetInfo(second, out var s) && s.IsQueued);
                Assert.AreEqual(learned ? RepairOrder.NearCore : RepairOrder.Urgent, rules.ActiveRepairOrder);
            }
        }

        [Test]
        public void Keys_ThreeRules_NamesCycle()
        {
            var sim = Sim(Expansion(-1));
            var near = Place(sim, _block, 1);
            var home = Place(sim, _home, 2);
            Assert.AreEqual(0, RepairPriority.CoreDistance(sim.Core, sim.Core));
            Assert.AreEqual(1, RepairPriority.CoreDistance(sim.Core, near));
            Assert.AreEqual(2, RepairPriority.CoreDistance(sim.Core, home));
            Assert.AreEqual(0, RepairPriority.CoreDistance(null, near), "코어 없음 = 0");
            Assert.IsTrue(RepairPriority.IsHome(home));
            Assert.IsTrue(RepairPriority.IsHome(sim.Core), "코어도 수용이 있으면 거주");
            Assert.IsFalse(RepairPriority.IsHome(near));

            var names = new HashSet<string>();
            var order = RepairOrder.Urgent;
            for (int i = 0; i < RepairPriority.OrderCount; i++)
            {
                Assert.IsTrue(names.Add(RepairPriority.Name(order)), "이름이 겹치지 않음");
                Assert.IsFalse(string.IsNullOrEmpty(RepairPriority.Describe(order)));
                NoBadGlyphs(RepairPriority.Name(order) + RepairPriority.Describe(order));
                order = RepairPriority.Next(order);
            }
            Assert.AreEqual(RepairOrder.Urgent, order, "셋을 돌면 처음으로");
            Assert.AreEqual("확산 임박", RepairPriority.Name(RepairOrder.Urgent));
            Assert.AreEqual("코어 가까움", RepairPriority.Name(RepairOrder.NearCore));
            Assert.AreEqual("거주 먼저", RepairPriority.Name(RepairOrder.HomesFirst));
            Assert.Less(new RepairKey(0, 9f, 0f).CompareTo(new RepairKey(1, 0f, 0f)), 0, "묶음이 먼저");
            Assert.Less(new RepairKey(0, 1f, 9f).CompareTo(new RepairKey(0, 2f, 0f)), 0, "그다음 첫째 값");
            Assert.Less(new RepairKey(0, 1f, 1f).CompareTo(new RepairKey(0, 1f, 2f)), 0, "그다음 둘째 값");
            sim.AutomationRules.RepairOrder = (RepairOrder)7;
            Assert.AreEqual(RepairOrder.Urgent, sim.AutomationRules.RepairOrder, "없는 값 = 확산 임박");
        }

        // ---------------- 무료 몫 · HUD 목록 ----------------

        [Test]
        public void FreeList_GradeFromData_ListOrder_TextAndButtons()
        {
            Assert.IsFalse(RepairPriority.ListUnlocked(Sim(Expansion(-1))), "판 데이터 -1 = 없음 (main · 서사판 그대로)");
            Assert.IsFalse(RepairPriority.ListUnlocked(Sim(null)), "연구 확장 설정이 없는 판 = 없음");
            Assert.IsFalse(RepairPriority.ListUnlocked(Sim(Expansion(1))), "그 등급 전");
            var sim = Sim(Expansion(0));
            Assert.IsTrue(RepairPriority.ListUnlocked(sim), "그 등급에 닿음");
            Assert.IsTrue(RepairPriority.ListShown(sim));

            var a = Place(sim, _block, 1);
            var bHome = Place(sim, _home, 2);
            var c = Place(sim, _block, 3);
            var d = Place(sim, _block, 4);
            sim.Tick(0f);
            sim.Damage.Damage(d);
            sim.Tick(1f);
            sim.Damage.Damage(c);
            sim.Tick(1f);
            sim.Damage.Damage(bHome);
            sim.Damage.Damage(a);
            Assert.AreEqual(RepairResult.Started, sim.TryRepair(a));
            Assert.AreEqual(RepairResult.Queued, sim.TryRepair(bHome));
            Assert.AreEqual(RepairResult.Queued, sim.TryRepair(c));
            var list = new List<DamageInfo>();
            RepairPriority.BuildList(sim, list);
            Assert.AreEqual(4, list.Count);
            Assert.AreSame(a, list[0].Module, "수리 중 먼저");
            Assert.AreSame(bHome, list[1].Module, "대기열 순번대로 (연구 전 = 들어온 순서)");
            Assert.AreSame(c, list[2].Module);
            Assert.AreSame(d, list[3].Module, "손 안 댄 것 = 자동 수리가 넣을 순서");

            // 글 (글꼴에 없는 U+00A0 · U+2014 없음, 상태는 글로)
            string chip = RepairPriorityUi.ChipText(sim, false);
            StringAssert.Contains("파손 4곳", chip);
            StringAssert.Contains("수리 중 1", chip);
            StringAssert.Contains("대기 2", chip);
            StringAssert.Contains("펼치기", chip);
            StringAssert.Contains("접기", RepairPriorityUi.ChipText(sim, true));
            NoBadGlyphs(chip);
            StringAssert.Contains("수리 중", RepairPriorityUi.RowState(sim, list[0]));
            StringAssert.Contains("대기 2번째", RepairPriorityUi.RowState(sim, list[2]));
            StringAssert.DoesNotContain("우선", RepairPriorityUi.RowState(sim, list[1]), "연구 전 = 고정 표시 없음");
            StringAssert.Contains("수리 안 함", RepairPriorityUi.RowState(sim, list[3]));
            StringAssert.Contains("뒤 파괴", RepairPriorityUi.RowTime(list[3], 30f));
            StringAssert.DoesNotContain("warning", RepairPriorityUi.RowTime(list[3], 30f), "여유 = 경고 없음");
            StringAssert.Contains("warning", RepairPriorityUi.RowTime(list[3], 1000f), "급함 = 경고 아이콘 + 굵게 (색만으로 X)");
            StringAssert.Contains("<b>", RepairPriorityUi.RowTime(list[3], 1000f));
            Assert.IsTrue(RepairPriority.IsUrgent(list[3], 1000f));
            Assert.IsFalse(RepairPriority.IsUrgent(list[0], 1000f), "수리 중 = 급함 아님 (파괴 멈춤)");
            Assert.IsFalse(RepairPriority.IsUrgent(list[3], 0f), "0 = 깜빡이지 않음");
            foreach (var info in list)
                NoBadGlyphs(RepairPriorityUi.RowName(info) + RepairPriorityUi.RowTime(info, 30f) + RepairPriorityUi.RowState(sim, info));

            // 단추: 수리 중 = 없음 · 대기 1번째 = 없음 (연구 전) · 대기 2번째 = [우선] · 손 안 댄 것 = [수리]
            Assert.AreEqual(DamageRowAction.None, RepairPriorityUi.ActionOf(sim, list[0]));
            Assert.AreEqual(DamageRowAction.None, RepairPriorityUi.ActionOf(sim, list[1]));
            Assert.AreEqual(DamageRowAction.Prioritize, RepairPriorityUi.ActionOf(sim, list[2]));
            Assert.AreEqual(DamageRowAction.Repair, RepairPriorityUi.ActionOf(sim, list[3]));
            Assert.AreEqual("우선", RepairPriorityUi.ActionText(DamageRowAction.Prioritize));
            Assert.AreEqual("수리", RepairPriorityUi.ActionText(DamageRowAction.Repair));
            Assert.IsTrue(RepairPriorityUi.CanPay(sim, list[3]));

            Assert.IsTrue(RepairPriorityUi.Run(sim, list[2]), "[우선] = 우선 수리 (R과 같은 명령)");
            Assert.AreEqual(1, sim.Damage.GetQueuePosition(c));
            Assert.IsTrue(RepairPriorityUi.Run(sim, list[3]), "[수리] = 수리 명령 (빈 칸 없음 = 대기열 끝)");
            Assert.AreEqual(3, sim.Damage.GetQueuePosition(d));
            Assert.IsFalse(RepairPriorityUi.Run(sim, list[0]), "수리 중 = 아무것도 안 함");
            sim.Resources.SetStock(ResourceType.Metal, 0f);
            var e = Place(sim, _block, 5);
            sim.Damage.Damage(e);
            Assert.IsTrue(sim.Damage.TryGetInfo(e, out var ie));
            Assert.IsFalse(RepairPriorityUi.CanPay(sim, ie), "비용 모자람 = [수리] 흐림");
            Assert.IsFalse(RepairPriorityUi.Run(sim, ie));
            Assert.IsFalse(ie.IsQueued || ie.IsRepairing);
        }

        [Test]
        public void ResearchCard_LinesAndCycle_OnlyAfterLearning()
        {
            var sim = Sim(Expansion(-1));
            Assert.IsTrue(RepairPriorityUi.IsGiver(_order));
            Assert.IsFalse(RepairPriorityUi.IsGiver(null));
            Assert.IsFalse(RepairPriority.ListShown(sim), "무료 몫 없음 · 연구 전 = 목록 없음");
            RepairPriorityUi.Cycle(sim);
            Assert.AreEqual(RepairOrder.Urgent, sim.AutomationRules.RepairOrder, "연구 전 = 바꿀 수 없음");

            Done(sim, _order);
            sim.Tick(0f);
            Assert.IsTrue(RepairPriority.ListShown(sim), "연구 뒤 = 목록 (규칙을 고를 곳)");
            string card = RepairPriorityUi.CardLines(sim);
            StringAssert.Contains("<b>[확산 임박]</b>", card, "고른 것 = 괄호 + 굵게 (색만으로 X)");
            StringAssert.Contains("코어 가까움", card);
            StringAssert.Contains("거주 먼저", card);
            NoBadGlyphs(card);
            RepairPriorityUi.Cycle(sim);
            Assert.AreEqual(RepairOrder.NearCore, sim.AutomationRules.RepairOrder);
            StringAssert.Contains("<b>[코어 가까움]</b>", RepairPriorityUi.CardLines(sim));
            StringAssert.Contains("코어 가까움", RepairPriorityUi.HeaderText(sim));
            NoBadGlyphs(RepairPriorityUi.HeaderText(sim));
            Assert.IsTrue(ResearchStatText.HasLabel(ResearchStat.RepairPriorityRules), "카드 칩 이름");
        }

        // ---------------- 도우미 ----------------

        /// <summary>
        /// 같은 정거장 120초: 파손 다섯 (시차) · 손 수리 넷 (수리 칸 1 → 대기열 셋) · 우선 수리 하나 · 늦은 수리 하나.
        /// 줄 = 초 · 자원 넷 · 모듈마다 상태 (R 수리 중 · Q순번 · D 손 안 댐 · X 없음) + 남은 초.
        /// </summary>
        private string Run(ResearchExpansionConfig expansion, bool learned, Action<AutomationSystem> configure, out StationSimulation sim)
        {
            sim = Sim(expansion);
            var mods = new[]
            {
                Place(sim, _block, 1), Place(sim, _block, 2), Place(sim, _home, 3), Place(sim, _block, 4), Place(sim, _block, -1),
            };
            if (learned)
                Done(sim, _order);
            sim.Tick(0f);
            configure?.Invoke(sim.AutomationRules);
            var sb = new StringBuilder(16 * 1024);
            for (int t = 0; t < 120; t++)
            {
                if (t == 1)
                    sim.Damage.Damage(mods[3]);
                if (t == 6)
                {
                    sim.Damage.Damage(mods[0]);
                    sim.Damage.Damage(mods[2]);
                }
                if (t == 8)
                {
                    sim.Damage.Damage(mods[1]);
                    sim.Damage.Damage(mods[4]);
                }
                if (t == 10)
                {
                    sim.TryRepair(mods[2]);
                    sim.TryRepair(mods[0]);
                    sim.TryRepair(mods[3]);
                    sim.TryRepair(mods[1]);
                }
                if (t == 12)
                    sim.TryPrioritizeRepair(mods[1]);
                if (t == 50)
                    sim.TryRepair(mods[4]);
                sim.Tick(1f);
                sb.Append(t);
                foreach (var type in new[] { ResourceType.Oxygen, ResourceType.Water, ResourceType.Food, ResourceType.Metal })
                    sb.Append(' ').Append(sim.Resources.GetStock(type).ToString("R", CultureInfo.InvariantCulture));
                foreach (var m in mods)
                {
                    if (!Alive(sim, m))
                        sb.Append(" X");
                    else if (!sim.Damage.TryGetInfo(m, out var info))
                        sb.Append(" -");
                    else
                        sb.Append(' ').Append(info.IsRepairing ? "R" : info.IsQueued ? "Q" + sim.Damage.GetQueuePosition(m) : "D")
                          .Append(':').Append(info.TimeUntilDestroyed.ToString("R", CultureInfo.InvariantCulture));
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }

        private static bool Alive(StationSimulation sim, ModuleInstance module)
        {
            foreach (var m in sim.Grid.Modules)
                if (m == module)
                    return true;
            return false;
        }

        private static int[] Positions(DamageSystem damage, params ModuleInstance[] modules)
        {
            var result = new int[modules.Length];
            for (int i = 0; i < modules.Length; i++)
                result[i] = damage.GetQueuePosition(modules[i]);
            return result;
        }

        private static void NoBadGlyphs(string text)
        {
            Assert.IsFalse(text.Contains("\u00A0"), "U+00A0 (글꼴에 없음): " + text);
            Assert.IsFalse(text.Contains("\u2014"), "U+2014 (글꼴에 없음): " + text);
        }

        private static void Done(StationSimulation sim, LinkedResearchData linked)
            => sim.ResearchExpansion.Restore("{\"Researched\":[],\"LinkedDone\":[\"" + linked.name + "\"],\"Recipes\":[],\"LinkedProjects\":[]}", _ => null);

        /// <summary>연구 확장 설정 (연계 = 수리 순서 하나) + 무료 몫 등급 (-1 = 없음).</summary>
        private ResearchExpansionConfig Expansion(int listGrade)
        {
            var c = Create<ResearchExpansionConfig>();
            c.EditorSet(new List<RecipeResearchCost>(), new List<LinkedResearchData> { _order });
            c.EditorSetRepairList(listGrade);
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
            ResearchCategories = new List<ResearchCategoryData> { _automation },
            ResearchExpansion = expansion,
            CrateSeed = 1,
        };

        private StationSimulation Sim(ResearchExpansionConfig expansion) => new StationSimulation(Settings(expansion));

        private static ModuleInstance Place(StationSimulation sim, ModuleData data, int x)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, new Vector3Int(x, 0, 0), 0, out var m), data.name);
            return m;
        }

        private ModuleData Module(string name, ModuleCategory category, bool removable = true, int housing = 0)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
            so.FindProperty("_category").enumValueIndex = (int)category;
            so.FindProperty("_displayName").stringValue = name;
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            Fill(so.FindProperty("_buildCost"), R(ResourceType.Metal, 40));
            so.FindProperty("_housingCapacity").intValue = housing;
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
