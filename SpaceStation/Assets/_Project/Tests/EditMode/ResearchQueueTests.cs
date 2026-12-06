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
    /// 연구 화면 ⑩-1 연구 대기열 (docs/DESIGN_research_screen.md 2-6 · 4장 ⑩, 2026-11-30):
    /// 끈 상태 = 그대로 (같은 입력 → 같은 시계열 · 세이브 칸 없음) · 칸 수 = 학습 경로 효과 (AI 중추가 멈추면 칸은 남고 돌지 않음) · 넣기 (차례대로 · 가득 참 · 겹침) ·
    /// 빼기 (뒤 레벨 · 뒤 단계도) · 시작 (슬롯이 비면 앞에서부터 · 조건을 기다리는 칸은 건너뜀 · 자원 보호선 = 기다림, 뒤 칸도) · 손으로 시작한 칸은 빠짐 ·
    /// 세이브 왕복 · 옛 세이브 = 빈 대기열 · 카드 단추 · 글 (글꼴) · 무료 몫 등급 (판 데이터) · 대기열 배지 자리.
    /// </summary>
    public class ResearchQueueTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ResearchCategoryData _automation, _production, _energy;
        private ModuleData _core, _lab, _hub, _plant, _filler;
        private LinkedResearchData _learning, _prodLinked;
        private BridgeResearchData _bridge;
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
            _lab = Module("MD_TestLab", researchSlots: 1);
            _hub = Module("MD_TestAICore");
            _plant = Module("MD_TestPlant");
            _filler = Module("MD_TestFiller");

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 2;
            for (int i = 0; i < 2; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("_minPopulation").intValue = 0;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("_minModules").intValue = i == 0 ? 0 : 6; // 소형 = 모듈 6 (코어 포함)
            }
            var unlocks = list.GetArrayElementAtIndex(0).FindPropertyRelative("_unlocks"); // 세이브 복원이 모듈을 찾는 목록
            var kinds = new[] { _lab, _hub, _plant, _filler };
            unlocks.arraySize = kinds.Length;
            for (int i = 0; i < kinds.Length; i++)
                unlocks.GetArrayElementAtIndex(i).objectReferenceValue = kinds[i];
            g.ApplyModifiedPropertiesWithoutUndo();

            _automation = Category("RC_TestAutomation", ResearchCategory.Automation, "정비 자동화", 1);
            _production = Category("RC_TestProduction", ResearchCategory.Production, "생산", 3);
            _energy = Category("RC_TestEnergy", ResearchCategory.Energy, "에너지", 2);

            _learning = Create<LinkedResearchData>();
            _learning.name = "LR_TestLearning";
            _learning.EditorSet("학습 경로", ResearchCategory.Automation, _hub, Level(10f, 5f, ResearchStat.ResearchQueueSlots, 3f));
            _learning.EditorSetLinkKind(LinkedResearchKind.Experience, ExperienceKeys.Game("maze-run"), 1, "뇌 미로", 1, false, 0);
            _prodLinked = Create<LinkedResearchData>();
            _prodLinked.name = "LR_TestProdLinked";
            _prodLinked.EditorSet("탐광 시험", ResearchCategory.Production, _plant, Level(20f, 5f, ResearchStat.VeinRespawnDelay, 100f));
            _prodLinked.EditorSetLinkKind(LinkedResearchKind.Module, "", 1, "", 0, false, 0);

            _bridge = Create<BridgeResearchData>();
            _bridge.name = "BR_TestBridge";
            _bridge.EditorSet("시험 다리", "research", ResearchCategory.Production, ResearchCategory.Energy, BridgeAnswer.None, StationRule.None, new List<BridgeTier>
            {
                new BridgeTier { RequiredLevel = 1, CostLevel = 1, Description = "1차", Modifiers = new List<ResearchModifier>() },
                new BridgeTier { RequiredLevel = 2, CostLevel = 2, Description = "2차", Modifiers = new List<ResearchModifier>() },
            });

            _expansion = Create<ResearchExpansionConfig>();
            _expansion.EditorSet(new List<RecipeResearchCost>(), new List<LinkedResearchData> { _learning, _prodLinked });
            _expansion.EditorSetBridges(new List<BridgeResearchData> { _bridge });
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
            // 설계 4장 ⑩ "끈 상태 봇 그대로"의 EditMode판: 같은 정거장 (AI 중추 포함) · 같은 손 시작을 (가) 학습 경로 전 / (나) 익혔지만 비어 있음 /
            // (다) 담았다가 시작 전에 모두 뺌 — 셋 다 시계열이 글자 하나까지 같아야 함 (비어 있으면 대기열은 아무것도 하지 않음)
            string baseline = Run(learned: false, null);
            Assert.AreEqual(baseline, Run(learned: false, null), "결정적");
            Assert.AreEqual(baseline, Run(learned: true, null), "익혔지만 비어 있음 = 그대로");
            Assert.AreEqual(baseline, Run(learned: true, q =>
            {
                Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLevel(_energy, 1)));
                Assert.IsTrue(q.Remove(ResearchQueueEntry.ForLevel(_energy, 1)));
            }), "넣었다 빼면 그대로");
            StringAssert.Contains("Lv.3", baseline, "시나리오가 실제로 연구를 함");

            var sim = Sim();
            Learn(sim);
            foreach (var s in StationStateSerializer.Capture(sim).Systems)
                Assert.AreNotEqual(AutomationSystem.SystemKey, s.Key, "대기열을 쓰지 않으면 저장 칸 없음 (전과 같은 세이브)");
        }

        // ---------------- 칸 수 · 멈춤 ----------------

        [Test]
        public void Slots_FromLearningPath_PausedWithoutHub_KeepsEntries()
        {
            var sim = Sim();
            var q = sim.AutomationRules.ResearchQueue;
            Assert.IsFalse(q.Learned, "학습 경로 전 = 없음");
            Assert.AreEqual(ResearchQueueAdd.NotLearned, q.CanAdd(ResearchQueueEntry.ForLevel(_production, 1)));
            Done(sim, _learning);
            sim.Tick(0f);
            Assert.AreEqual(3, q.LearnedSlots, "익힌 칸 = 연계 연구 값 (AI 중추가 없어도)");
            Assert.AreEqual(0, q.Slots, "AI 중추가 없으면 효과 0");
            Assert.IsFalse(q.Active);
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLevel(_production, 1)), "멈춰 있어도 넣고 빼기는 됨");
            sim.Tick(1f);
            sim.Tick(1f);
            Assert.AreEqual(ResearchQueueWait.Paused, q.Wait);
            Assert.AreEqual(1, q.Count, "멈춤 = 칸은 남음");
            Assert.AreEqual(0, sim.Research.GetLevel(_production));
            Assert.IsNull(sim.Research.GetProject(_production), "돌지 않음");

            var hub = Place(sim, _hub, 2);
            sim.Tick(0f);
            Assert.AreEqual(3, q.Slots, "AI 중추 가동 = 3칸");
            Assert.IsTrue(q.Active);
            sim.Tick(1f);
            Assert.IsNotNull(sim.Research.GetProject(_production), "AI 중추가 돌면 빈 연구소에서 시작");
            Assert.AreEqual(0, q.Count);
            Assert.AreEqual(1, q.StartedCount);
            Assert.IsTrue(sim.TryRemove(hub));
            sim.Tick(0f);
            Assert.AreEqual(0, q.Slots);
            Assert.AreEqual(3, q.LearnedSlots, "AI 중추를 잃어도 익힌 칸은 남음");
        }

        // ---------------- 넣기 · 빼기 ----------------

        [Test]
        public void Add_InOrder_FullDuplicates_RemoveCascades()
        {
            var sim = Sim();
            var q = Learn(sim);
            Assert.AreEqual(1, q.QueueableLevel(_production));
            Assert.AreEqual(ResearchQueueAdd.NotNext, q.CanAdd(ResearchQueueEntry.ForLevel(_production, 2)), "앞 레벨이 연구 중도 대기열에도 없음");
            Assert.AreEqual(ResearchStartResult.Ok, sim.TryStartResearch(_production)); // 손으로 Lv.1 (연구소 1칸을 씀)
            Assert.AreEqual(2, q.QueueableLevel(_production), "연구 중인 레벨 다음");
            Assert.AreEqual(ResearchQueueAdd.Running, q.CanAdd(ResearchQueueEntry.ForLevel(_production, 1)));
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLevel(_production, 2)));
            Assert.AreEqual(3, q.QueueableLevel(_production), "담은 레벨 다음");
            Assert.AreEqual(ResearchQueueAdd.AlreadyQueued, q.Add(ResearchQueueEntry.ForLevel(_production, 2)));
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLevel(_production, 3)));
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLinked(_prodLinked)), "조건 (모듈)은 넣을 때 묻지 않음 (미리 계획)");
            Assert.AreEqual(ResearchQueueAdd.Full, q.CanAdd(ResearchQueueEntry.ForLevel(_energy, 1)), "3칸 가득");
            Assert.AreEqual(ResearchQueueAdd.Unavailable, q.CanAdd(ResearchQueueEntry.ForLevel(_energy, 9)), "없는 레벨");
            Assert.AreEqual(2, q.IndexOf(ResearchQueueEntry.ForLinked(_prodLinked)));
            Assert.AreEqual(1, ResearchQueueRule.OrderOf(sim, ResearchQueueEntry.ForLevel(_production, 2)), "배지 차례 = 1부터");

            Assert.IsTrue(q.Remove(ResearchQueueEntry.ForLevel(_production, 2)));
            Assert.AreEqual(1, q.Count, "Lv.2를 빼면 뒤 Lv.3도 (이어서 시작할 수 없음)");
            Assert.AreSame(_prodLinked, q.Entries[0].Linked);
            Assert.IsFalse(q.Remove(ResearchQueueEntry.ForLevel(_production, 3)), "이미 빠짐");
            q.Clear();
            Assert.AreEqual(0, q.Count);

            // 다리: 1차 연구 중에 2차를 넣을 수 있음 · 1차를 빼면 2차도
            sim.Research.SetLevel(_production, 2);
            sim.Research.SetLevel(_energy, 2);
            Assert.AreEqual(1, q.QueueableTier(_bridge));
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForBridge(_bridge, 1)));
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForBridge(_bridge, 2)));
            Assert.AreEqual(1, q.QueuedTier(_bridge), "가장 앞 차례 단계");
            Assert.IsTrue(q.Remove(ResearchQueueEntry.ForBridge(_bridge, 1)));
            Assert.AreEqual(0, q.Count, "1차를 빼면 2차도");
        }

        // ---------------- 시작 ----------------

        [Test]
        public void Tick_StartsFrontWhenSlotFrees_SkipsBlocked_ChainContinues()
        {
            var sim = Sim();
            var q = Learn(sim);
            var reports = new List<string>();
            sim.EffectReported += (m, _) => reports.Add(m);
            sim.Automation.ReserveRatio = 0f;
            Assert.AreEqual(ResearchStartResult.Ok, sim.TryStartResearch(_energy)); // 연구소 1칸을 손으로 씀 (5초)
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLinked(_prodLinked))); // 앞 = 모듈이 없어 기다림 (건너뜀)
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLevel(_production, 1)));
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLevel(_production, 2)));
            sim.Tick(1f);
            Assert.AreEqual(ResearchQueueWait.Slot, q.Wait, "빈 연구소 없음");
            Assert.AreEqual(3, q.Count);
            for (int i = 0; i < 5 && sim.Research.GetLevel(_energy) < 1; i++)
                sim.Tick(1f);
            Assert.AreEqual(1, sim.Research.GetLevel(_energy));
            var project = sim.Research.GetProject(_production);
            Assert.IsNotNull(project, "연구소가 비는 틱에 바로 (연구 → 자동화 단계 순서)");
            Assert.AreEqual(1, project.TargetLevel, "조건을 기다리는 앞 칸 (연계 · 모듈 없음)은 건너뜀");
            Assert.AreEqual(2, q.Count);
            Assert.AreSame(_prodLinked, q.Entries[0].Linked, "건너뛴 칸은 남음");
            Assert.Contains("연구 대기열: 생산 Lv.1 시작", reports);
            for (int i = 0; i < 8 && sim.Research.GetLevel(_production) < 1; i++)
                sim.Tick(1f);
            Assert.AreEqual(1, sim.Research.GetLevel(_production));
            Assert.IsNotNull(sim.Research.GetProject(_production), "앞 레벨이 끝나면 담아 둔 Lv.2가 이어서");
            Assert.AreEqual(2, sim.Research.GetProject(_production).TargetLevel);
            Assert.AreEqual(1, q.Count);

            // 모듈이 생기면 건너뛰던 연계 칸도 (연구소가 빈 뒤)
            Place(sim, _plant, 3);
            for (int i = 0; i < 8 && q.Count > 0; i++)
                sim.Tick(1f);
            Assert.AreEqual(0, q.Count);
            Assert.IsNotNull(sim.ResearchExpansion.ProjectOf(_prodLinked), "연계 연구도 같은 명령으로 시작");
            Assert.AreEqual(3, q.StartedCount);
        }

        [Test]
        public void Tick_ReserveLine_WaitsAndBlocksLater_ThenStarts()
        {
            var sim = Sim();
            var q = Learn(sim);
            var reports = new List<string>();
            sim.EffectReported += (m, _) => reports.Add(m);
            // 보호선 40 % (정비 규칙과 같은 선): 금속 1000 × 0.4 = 400. 생산 Lv.1 = 금속 50 → 재고 420이면 못 냄 (420 - 50 < 400)
            sim.Resources.SetStock(ResourceType.Metal, 420f);
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLevel(_production, 1)));
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLevel(_energy, 1))); // 뒤 칸 (금속 5 — 보호선 위로 낼 수 있어도 기다림)
            sim.Tick(1f);
            Assert.AreEqual(ResearchQueueWait.Resources, q.Wait);
            Assert.AreEqual(0, q.WaitIndex, "맨 앞 칸 몫을 모음");
            Assert.AreEqual(ResourceType.Metal, q.WaitingResource);
            Assert.AreEqual(30f, q.WaitingShortfall, 0.01f, "400 + 50 - 420");
            Assert.IsNull(sim.Research.GetProject(_production));
            Assert.IsNull(sim.Research.GetProject(_energy), "뒤 칸도 기다림 (앞 칸을 굶기지 않게)");
            Assert.AreEqual(1, reports.FindAll(r => r.StartsWith("연구 대기열 대기:")).Count, "기다림 알림 한 번");
            sim.Tick(1f);
            Assert.AreEqual(1, reports.FindAll(r => r.StartsWith("연구 대기열 대기:")).Count, "계속 기다려도 한 번");
            StringAssert.Contains("모으는 중", ResearchQueueUi.TrackerLine(sim));
            StringAssert.Contains("400개를 남겨 두느라 멈춤", ResearchQueueUi.StatusOf(sim, q, 0, true));
            StringAssert.Contains("앞 차례가 자원을 모으는 중", ResearchQueueUi.StatusOf(sim, q, 1, true));

            sim.Resources.SetStock(ResourceType.Metal, 460f);
            sim.Tick(1f);
            Assert.IsNotNull(sim.Research.GetProject(_production), "모이면 시작");
            Assert.AreEqual(410f, sim.Resources.GetStock(ResourceType.Metal), 0.5f, "손으로 누르는 시작과 같은 비용 (연구 포인트 없이)");
            Assert.AreEqual(ResearchQueueWait.Slot, q.Wait, "연구소 1칸이 찼음 → 뒤 칸은 다음 빈 때");
        }

        [Test]
        public void Prune_ManualStartAndDone_LeaveQueue()
        {
            var sim = Sim();
            var q = Learn(sim);
            Assert.AreEqual(ResearchStartResult.Ok, sim.TryStartResearch(_energy));
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLevel(_production, 1)));
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLevel(_energy, 2)));
            Assert.IsTrue(sim.CancelResearch(_energy));
            Assert.AreEqual(ResearchStartResult.Ok, sim.TryStartResearch(_production)); // 담아 둔 것을 손으로
            sim.Research.SetLevel(_energy, 2); // 담아 둔 Lv.2를 (시험용으로) 마침
            sim.Tick(1f);
            Assert.AreEqual(0, q.Count, "손으로 시작한 칸 · 마친 칸은 빠짐");
            Assert.AreEqual(0, q.StartedCount, "대기열이 시작한 것은 아님");
        }

        // ---------------- 세이브 ----------------

        [Test]
        public void Save_RoundTrip_OldSaveEmpty()
        {
            var sim = Sim();
            var q = Learn(sim);
            sim.Automation.ReserveRatio = 0f;
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLevel(_energy, 1)));
            sim.Tick(1f);
            Assert.IsNotNull(sim.Research.GetProject(_energy), "대기열이 하나 시작 (시작 수 1)");
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLevel(_production, 1)));
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLinked(_prodLinked)));
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForBridge(_bridge, 1)), "조건 (두 분야 Lv.1)은 넣을 때 묻지 않음");
            var json = JsonUtility.ToJson(StationStateSerializer.Capture(sim));
            StringAssert.Contains("RC_TestProduction", json);
            StringAssert.Contains("LR_TestProdLinked", json);
            StringAssert.Contains("BR_TestBridge", json);

            var loaded = new StationSimulation(Settings(_expansion)); // 코어만 (세이브가 연구소 · AI 중추를 놓음)
            Assert.AreEqual(0, StationStateSerializer.Restore(loaded, JsonUtility.FromJson<StationState>(json)), "빠진 항목 없음");
            var lq = loaded.AutomationRules.ResearchQueue;
            Assert.AreEqual(3, lq.Count);
            Assert.AreSame(_production, lq.Entries[0].Category);
            Assert.AreEqual(1, lq.Entries[0].Step);
            Assert.AreSame(_prodLinked, lq.Entries[1].Linked);
            Assert.AreSame(_bridge, lq.Entries[2].Bridge);
            Assert.AreEqual(1, lq.Entries[2].Step);
            Assert.AreEqual(1, lq.StartedCount);

            // 옛 세이브 (⑨ 판 — 자동화 상태에 대기열 칸 없음) = 빈 대기열
            var old = Sim();
            old.AutomationRules.Restore("{\"Rules\":[],\"AutoRepairOff\":true,\"AutoRepairCount\":2}", _ => null);
            Assert.AreEqual(0, old.AutomationRules.ResearchQueue.Count);
            Assert.AreEqual(0, old.AutomationRules.ResearchQueue.StartedCount);
            Assert.IsFalse(old.AutomationRules.AutoRepair.Enabled, "옛 칸은 그대로 읽힘");
            // 이 판에 없는 이름 = 버림
            var other = Sim();
            other.AutomationRules.Restore("{\"Rules\":[],\"Queue\":[{\"Kind\":0,\"Name\":\"RC_Gone\",\"Step\":1},{\"Kind\":1,\"Name\":\"LR_TestProdLinked\",\"Step\":0}],\"QueueStarted\":1}", _ => null);
            Assert.AreEqual(1, other.AutomationRules.ResearchQueue.Count);
        }

        // ---------------- 화면 (카드 단추 · 글) ----------------

        [Test]
        public void Card_QueueButton_AddWhenBlocked_RemoveWhenQueued_NoneWhenStartable()
        {
            var sim = Sim();
            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Production);
            var b = ResearchNodeCard.Buttons(sim, model, 1, false, false);
            Assert.IsFalse(b.Queue, "익히기 전 = 대기열 단추 없음 (지금과 같음)");
            var q = Learn(sim);
            model.Refresh(sim, ResearchCategory.Production);
            b = ResearchNodeCard.Buttons(sim, model, 1, false, false);
            Assert.IsFalse(b.Queue, "지금 시작할 수 있으면 [연구 시작]만");
            Assert.IsTrue(b.StartEnabled);

            Assert.AreEqual(ResearchStartResult.Ok, sim.TryStartResearch(_energy)); // 연구소가 참
            sim.Supply.SetCounts(2, 0); // 연구 포인트가 있어도 대기열 단추가 그 자리
            model.Refresh(sim, ResearchCategory.Production);
            b = ResearchNodeCard.Buttons(sim, model, 1, false, false);
            Assert.IsTrue(b.Queue);
            Assert.AreEqual(ResearchQueueUi.AddText, b.QueueText);
            Assert.IsFalse(b.Point, "같은 자리 (셋째 단추) — 둘이 함께 나오지 않음");
            Assert.IsTrue(b.Start && !b.StartEnabled, "[연구 시작]은 흐린 채 그대로");
            StringAssert.Contains("넣으면 연구소가 빌 때 저절로 시작", ResearchNodeCard.Content(sim, model, 1, true, false, false));
            StringAssert.Contains(ResearchQueueUi.AddText, ResearchNodeCard.Content(sim, model, 1, true, false, false), "키 줄 Enter = 넣기");
            Assert.IsFalse(ResearchNodeCard.Buttons(sim, model, 2, false, false).Queue, "Lv.1을 담기 전 Lv.2 = 없음 (차례대로)");

            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLevel(_production, 1)));
            model.Refresh(sim, ResearchCategory.Production);
            Assert.AreEqual(1, model.Node(1).Queued, "노드 배지 차례");
            b = ResearchNodeCard.Buttons(sim, model, 1, false, false);
            Assert.AreEqual(ResearchQueueUi.RemoveText, b.QueueText);
            StringAssert.Contains("대기열 ①", ResearchNodeCard.Content(sim, model, 1, false, false, false));
            Assert.IsTrue(ResearchNodeCard.Buttons(sim, model, 2, false, false).Queue, "Lv.1을 담은 뒤 Lv.2 = 넣기");

            // 연계 방패 · 다리 마름모도 같은 판정
            var branch = model.Linked;
            var node = branch.Node(branch.IndexOf(_prodLinked));
            Assert.IsNotNull(node);
            var lb = ResearchNodeCard.LinkedButtons(node, false, sim);
            Assert.IsTrue(lb.Queue, "모듈이 없어 지금 못 함 = 넣기");
            Assert.IsFalse(ResearchNodeCard.LinkedButtons(node, false).Queue, "sim 없이 부르면 (옛 호출) 대기열 단추 없음");

            // 가득 차면 단추 없음 + 한 줄
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLinked(_prodLinked)));
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLevel(_production, 2)));
            model.Refresh(sim, ResearchCategory.Production);
            Assert.IsFalse(ResearchNodeCard.Buttons(sim, model, 3, false, false).Queue);
            StringAssert.Contains("대기열이 가득 참 (3/3)", ResearchNodeCard.Content(sim, model, 3, true, false, false));
        }

        [Test]
        public void Texts_ListTrackerChip_NoForbiddenGlyphs()
        {
            var sim = Sim();
            Assert.AreEqual("", ResearchQueueUi.ListText(sim), "익히기 전 = 없음");
            Assert.IsNull(ResearchQueueUi.TrackerLine(sim));
            Assert.IsNull(ResearchQueueUi.CountTag(sim));
            var q = Learn(sim);
            Assert.AreEqual("0/3", ResearchQueueUi.CountTag(sim), "④ 칸 배지");
            StringAssert.Contains("빈칸", ResearchQueueUi.ListText(sim));
            Assert.IsNull(ResearchQueueUi.TrackerLine(sim), "비었으면 추적기 줄 없음");
            Assert.AreEqual(ResearchStartResult.Ok, sim.TryStartResearch(_energy));
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLevel(_production, 1)));
            Assert.AreEqual(ResearchQueueAdd.Ok, q.Add(ResearchQueueEntry.ForLinked(_prodLinked)));
            sim.Tick(1f);
            string list = ResearchQueueUi.ListText(sim);
            StringAssert.Contains("① <b>생산 Lv.1</b>", list);
            StringAssert.Contains("② <b>탐광 시험</b>", list);
            StringAssert.Contains("기다림 · MD_TestPlant 가동 중일 때 연구 가능", list, "모듈이 없는 연계 칸 = 까닭 (연계 카드 · 옛 창과 같은 글)");
            StringAssert.Contains("빈칸 1", list);
            Assert.LessOrEqual(Lines(list), 5, "목록 = 머리 + 칸 셋 + 끝 줄 (멈춤이면 + 1) — ④ 칸 카드가 자동화 카드 자리 시험 크기 (420 × 327) 안에 들게");
            var row = new ResearchAutomationRow();
            row.Refresh(sim);
            ResearchAutomationCell giverCell = null;
            for (int i = 0; i < ResearchAutomationRow.Cells; i++)
                if (row.Cell(i).QueueGiver)
                    giverCell = row.Cell(i);
            Assert.IsNotNull(giverCell, "대기열 칸을 주는 연계 연구 칸 (타이쿤 = ④ 학습 경로, 이 시험 = 자동화 연계 첫 칸)");
            Assert.IsFalse(row.Cell(0).QueueGiver, "① 정비 자동화 = 아님");
            string giver = ResearchNodeCard.QueueGiverContent(sim, giverCell.Linked, true);
            Assert.LessOrEqual(Lines(giver), 8, "④ 칸 카드 = 첫 줄 · 둘째 줄 · 목록 · 키 줄 (효과 칩 · 설명은 뺌)");
            StringAssert.DoesNotContain("AI 중추가 연구 순서", giver);
            string tracker = ResearchQueueUi.TrackerLine(sim);
            StringAssert.Contains("2/3", tracker);
            StringAssert.Contains("생산 Lv.1", tracker);
            Assert.AreEqual("1", ResearchQueueUi.Tag(1));
            Assert.AreEqual("3", ResearchQueueUi.Tag(3));
            Assert.IsNull(ResearchQueueUi.Tag(0));
            Assert.AreEqual("②", ResearchQueueUi.Order(2), "카드 · 목록 글은 동그라미 숫자");
            string chip = ResearchQueueUi.IdleChipText(3, "T");
            StringAssert.Contains("연구소가 쉬고 있어요", chip);
            StringAssert.Contains("시작 가능", chip);
            StringAssert.Contains("9+", ResearchQueueUi.IdleChipText(12, "T"));

            var paused = Sim();
            Done(paused, _learning);
            paused.Tick(0f);
            paused.AutomationRules.ResearchQueue.Add(ResearchQueueEntry.ForLevel(_production, 1));
            paused.Tick(1f);
            StringAssert.Contains("가동 중일 때만 돎", ResearchQueueUi.ListText(paused), "AI 중추 멈춤 한 줄");
            StringAssert.Contains("멈춤", ResearchQueueUi.TrackerLine(paused));

            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Production);
            foreach (var text in new[]
                     {
                         list, tracker, chip, ResearchQueueUi.ListText(paused), ResearchQueueUi.TrackerLine(paused), ResearchNodeCard.Content(sim, model, 1, true, false, false),
                         ResearchNodeCard.Content(sim, model, 2, true, false, false), ResearchQueueUi.StatusOf(sim, q, 1, true),
                     })
            {
                StringAssert.DoesNotContain(((char)0xA0).ToString(), text, "U+00A0 (글꼴에 없음)");
                StringAssert.DoesNotContain(((char)0x2014).ToString(), text, "U+2014 (글꼴에 없음)");
            }
        }

        // ---------------- 무료 몫 (등급 · 판 데이터) ----------------

        [Test]
        public void IdleNotice_GradeFromData_HighestGrade_SameCountAsBadge()
        {
            var sim = Sim();
            Assert.IsFalse(ResearchStartable.IdleNoticeUnlocked(sim), "기본 데이터 -1 = 없음 (지금처럼 추적기 줄만)");
            Assert.AreEqual(-1, _expansion.IdleLabNoticeGrade);
            _expansion.EditorSetFreeGrades(1);
            Assert.IsFalse(ResearchStartable.IdleNoticeUnlocked(sim), "소형 전");
            Assert.AreEqual(0, ResearchStartable.IdleNotice(sim));
            for (int x = 2; x <= 5; x++)
                Place(sim, _filler, x); // 코어 + 연구소 + 넷 = 모듈 6 → 소형 (연구소 옆으로 이어 놓음)
            sim.Tick(1f);
            Assert.AreEqual(1, sim.Progression.HighestGradeIndex);
            Assert.IsTrue(ResearchStartable.IdleNoticeUnlocked(sim));
            Assert.Greater(ResearchStartable.Count(sim), 0);
            Assert.AreEqual(ResearchStartable.Count(sim), ResearchStartable.IdleNotice(sim), "칩 수 = 배지 · 추적기와 같은 판정");
            Assert.AreEqual(ResearchStartResult.Ok, sim.TryStartResearch(_production));
            Assert.AreEqual(0, ResearchStartable.IdleNotice(sim), "연구소가 쉬지 않으면 칩 없음");
            Assert.AreEqual(0, ResearchStartable.IdleNotice(sim, tutorialAllowed: false));

            var noExpansion = new StationSimulation(Settings(null));
            Assert.IsFalse(ResearchStartable.IdleNoticeUnlocked(noExpansion), "연구 확장 설정이 없는 판 = 없음");
        }

        // ---------------- 배지 자리 (순수 계산) ----------------

        [Test]
        public void Layout_QueueTag_InsideNode_ClearOfStatusBadgeAndLvLabel()
        {
            var cases = new (ResearchNodeGraphic.Shape Shape, float Size, Vector2 Box, float Width, string What)[]
            {
                (ResearchNodeGraphic.Shape.Hex, ResearchTreeLayout.BaseNode, new Vector2(ResearchTreeLayout.BaseNode * 0.866f, ResearchTreeLayout.BaseNode), ResearchNodeGraphic.TagOrderWidth, "줄기 육각"),
                (ResearchNodeGraphic.Shape.Shield, ResearchTreeLayout.LinkedSize, new Vector2(2f * ResearchTreeLayout.LinkedSide, ResearchTreeLayout.LinkedUp + ResearchTreeLayout.LinkedDown), ResearchNodeGraphic.TagOrderWidth, "연계 방패"),
                (ResearchNodeGraphic.Shape.Diamond, ResearchTreeLayout.BridgeSize, new Vector2(ResearchTreeLayout.BridgeReserve, ResearchTreeLayout.BridgeReserve), ResearchNodeGraphic.TagOrderWidth, "다리 마름모"),
                (ResearchNodeGraphic.Shape.Arrow, ResearchTreeLayout.AutoCellSize, ResearchNodeGraphic.ArrowExtent(ResearchTreeLayout.AutoCellSize), ResearchNodeGraphic.TagCountWidth, "자동화 칸 (④ = 3/3)"),
            };
            foreach (var c in cases)
            {
                Assert.IsTrue(ResearchNodeGraphic.HasTag(c.Shape), c.What);
                var at = ResearchNodeGraphic.TagAt(c.Shape, c.Size);
                float h = ResearchNodeGraphic.TagHeightOf(c.Shape);
                var tag = new Rect(at.x - c.Width * 0.5f, at.y - h * 0.5f, c.Width, h);
                // 방패 칸 = 가운데가 아니라 위 LinkedUp · 아래 LinkedDown (가로 LinkedSide)
                var box = c.Shape == ResearchNodeGraphic.Shape.Shield
                    ? Rect.MinMaxRect(-ResearchTreeLayout.LinkedSide, -ResearchTreeLayout.LinkedDown, ResearchTreeLayout.LinkedSide, ResearchTreeLayout.LinkedUp)
                    : new Rect(-c.Box.x * 0.5f, -c.Box.y * 0.5f, c.Box.x, c.Box.y);
                Assert.IsTrue(Inside(box, tag), $"{c.What} 배지 {tag} ↔ 노드 칸 {box}");
                Assert.IsFalse(tag.Overlaps(ResearchNodeGraphic.BadgeRect(c.Shape, c.Size)), $"{c.What} 대기열 배지 ↔ 상태 배지 {ResearchNodeGraphic.BadgeRect(c.Shape, c.Size)}");
            }
            // 줄기 Lv 글 (노드 왼쪽 바깥)을 덮지 않음
            var hexAt = ResearchNodeGraphic.TagAt(ResearchNodeGraphic.Shape.Hex, ResearchTreeLayout.BaseNode);
            float lvRight = -(ResearchTreeLayout.BaseNode * 0.4330127f + ResearchTreeLayout.LvLabelGap);
            Assert.Greater(hexAt.x - ResearchNodeGraphic.TagOrderWidth * 0.5f, lvRight, "Lv 글 칸 오른쪽 끝보다 안");
            // 방패 위 해 봄 알약 (가운데 위)과 안 겹침
            var shieldAt = ResearchNodeGraphic.TagAt(ResearchNodeGraphic.Shape.Shield, ResearchTreeLayout.LinkedSize);
            Assert.Less(shieldAt.y + ResearchNodeGraphic.TagHeight * 0.5f, ResearchTreeLayout.LinkedPillY - ResearchTreeLayout.LinkedPillHeight * 0.5f, "방패 배지는 아래쪽 (위 = 해 봄 알약)");
            Assert.IsFalse(ResearchNodeGraphic.HasTag(ResearchNodeGraphic.Shape.Square), "레시피 네모 = 대기열에 넣지 않음");
            Assert.IsFalse(ResearchNodeGraphic.HasTag(ResearchNodeGraphic.Shape.Circle), "이웃 노드 = 없음");
        }

        // ---------------- 시나리오 ----------------

        /// <summary>
        /// 같은 정거장 (코어 + 연구소 + AI 중추)에서 손으로 생산 Lv.1 → Lv.2 → Lv.3 · 에너지 Lv.1을 정해진 초에 시작하고 60초 시계열 (매 초: 자원 넷 · 레벨 · 진행 · 대기열 수).
        /// learned = 학습 경로를 마친 채로 시작, configure = 시작 전 대기열을 고침.
        /// </summary>
        private string Run(bool learned, System.Action<ResearchQueueRule> configure)
        {
            var sim = Sim();
            Place(sim, _hub, 2);
            if (learned)
                Done(sim, _learning);
            sim.Tick(0f);
            configure?.Invoke(sim.AutomationRules.ResearchQueue);
            var sb = new StringBuilder(16 * 1024);
            for (int t = 0; t < 60; t++)
            {
                if (t == 2 || t == 10 || t == 20)
                    sim.TryStartResearch(_production);
                if (t == 30)
                    sim.TryStartResearch(_energy);
                sim.Tick(1f);
                sb.Append(t);
                foreach (var type in new[] { ResourceType.Oxygen, ResourceType.Water, ResourceType.Food, ResourceType.Metal })
                    sb.Append(' ').Append(sim.Resources.GetStock(type).ToString("R", CultureInfo.InvariantCulture));
                sb.Append(" Lv.").Append(sim.Research.GetLevel(_production)).Append('/').Append(sim.Research.GetLevel(_energy));
                var p = sim.Research.GetProject(_production);
                sb.Append(' ').Append(p != null ? p.Progress.ToString("R", CultureInfo.InvariantCulture) : "-");
                sb.Append(" q").Append(sim.AutomationRules.ResearchQueue.Count).Append('\n');
            }
            return sb.ToString();
        }

        // ---------------- 도우미 ----------------

        /// <summary>학습 경로를 마친 채 + AI 중추 가동 (칸 3).</summary>
        private ResearchQueueRule Learn(StationSimulation sim)
        {
            Done(sim, _learning);
            Place(sim, _hub, 2);
            sim.Tick(0f);
            var q = sim.AutomationRules.ResearchQueue;
            Assert.AreEqual(3, q.Slots, "학습 경로 + AI 중추 = 3칸");
            return q;
        }

        private static void Done(StationSimulation sim, LinkedResearchData linked)
            => sim.ResearchExpansion.Restore("{\"Researched\":[],\"LinkedDone\":[\"" + linked.name + "\"],\"Recipes\":[],\"LinkedProjects\":[]}", _ => null);

        private ResearchCategoryData Category(string file, ResearchCategory category, string name, int levels)
        {
            var c = Create<ResearchCategoryData>();
            c.name = file;
            var list = new List<ResearchLevel>();
            for (int i = 1; i <= levels; i++)
                list.Add(Level(category == ResearchCategory.Production ? 50f : 5f, 5f, ResearchStat.DecayMultiplier, 1f - 0.01f * i)); // 노후 0 = 효과가 결과를 바꾸지 않음
            c.EditorSet(category, name, "research", list);
            return c;
        }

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
            ResearchCategories = new List<ResearchCategoryData> { _automation, _production, _energy },
            ResearchExpansion = expansion,
            CrateSeed = 1,
        };

        /// <summary>코어 + 연구소 (x 1) + 정비 자동화 완료 (자동화 줄 연계 = 줄 1).</summary>
        private StationSimulation Sim()
        {
            var sim = new StationSimulation(Settings(_expansion));
            sim.Research.SetLevel(_automation, 1);
            Place(sim, _lab, 1);
            sim.Tick(0f);
            Assert.AreEqual(1, sim.Research.LabSlots);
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

        /// <summary>글 줄 수 (첫 줄바꿈 앞 빈 줄은 뺌).</summary>
        private static int Lines(string text) => string.IsNullOrEmpty(text) ? 0 : text.TrimStart('\n').Split('\n').Length;

        private static bool Inside(Rect outer, Rect inner)
            => inner.xMin >= outer.xMin - 1e-3f && inner.xMax <= outer.xMax + 1e-3f && inner.yMin >= outer.yMin - 1e-3f && inner.yMax <= outer.yMax + 1e-3f;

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
