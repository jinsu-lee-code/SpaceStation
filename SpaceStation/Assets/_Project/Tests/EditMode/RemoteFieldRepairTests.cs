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
    /// 연구 화면 ⑩-6 원격 현장 수리 (docs/DESIGN_research_screen.md 2-6 "원격 현장 수리 | 없음 (1인칭 현장 수리가 기본) | 현장 교범", 2026-11-30):
    /// 끈 상태 = 그대로 (현장 교범 없음 · 익히기 전에 눌러도 · 익혔지만 안 씀 = 같은 시계열 · 세이브 칸 없음) · 결과 = 1인칭 현장 수리 완료와 같음 (비용 · 무료 수리권 ·
    /// 이미 낸 대기 · 수리 중 — 해 봄 기록만 빼고) · 다시 쓰기까지 판 데이터 초 (게임 시간) · 막는 까닭 · 세이브 (기다리는 중일 때만 칸 · 왕복 · 옛 세이브 · 설정이 줄면) ·
    /// 단추 · 알림 · 연구 카드 글.
    /// 판 전용 에셋 (LR_FieldManual 설명 · 설정 값)은 <c>LinkedResearchTycoonTests</c> (타이쿤판).
    /// </summary>
    public class RemoteFieldRepairTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ModuleData _core, _block;
        private LinkedResearchData _manual;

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
            b.FindProperty("_repairCostRate").floatValue = 0.3f;    // 수리비 = 짓는 비용 40 × 0.3 = 12 → 현장 수리 = × 0.5 (기본) = 6
            b.FindProperty("_repairDuration").floatValue = 20f;
            b.FindProperty("_destroyAfterSeconds").floatValue = 60f;
            b.FindProperty("_spreadAfterSeconds").floatValue = 0f; // 번짐 없음
            b.FindProperty("_baseRepairSlots").intValue = 1;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module("MD_TestCore", ModuleCategory.Life, removable: false, housing: 10);
            _block = Module("MD_TestBlock", ModuleCategory.Industry);

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minPopulation").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minModules").intValue = 0;
            var unlocks = list.GetArrayElementAtIndex(0).FindPropertyRelative("_unlocks"); // 세이브 복원이 모듈을 찾는 목록
            unlocks.arraySize = 1;
            unlocks.GetArrayElementAtIndex(0).objectReferenceValue = _block;
            g.ApplyModifiedPropertiesWithoutUndo();

            _manual = Create<LinkedResearchData>();
            _manual.name = "LR_TestFieldManual";
            _manual.EditorSet("현장 교범", ResearchCategory.Maintenance, null, new ResearchLevel
            {
                StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 10) },
                PowerDemand = 0f,
                Duration = 5f,
                Description = "바깥에서 원격 현장 수리",
                Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = ResearchStat.RemoteFieldRepair, Value = 1f } },
            });
            _manual.EditorSetLinkKind(LinkedResearchKind.Experience, ExperienceKeys.FieldRepair, 1, "내부에서 현장 긴급 수리 1회", 0, false, 0);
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
            // 설계 4장 ⑩ "끈 상태 봇 그대로"의 EditMode판: 같은 정거장 · 같은 파손 · 같은 손 수리 · 대기 중 파괴를
            // (가) 현장 교범이 없는 판 / (나) 현장 교범 전에 매 틱 모든 모듈에 원격을 누름 (= 막힘) / (다) 익혔지만 쓰지 않고 단추 · 카드 글만 매 틱 읽음
            // = 셋 다 시계열 (자원 · 파손 · 대기 순번 · 남은 초 · 파괴 · 다시 쓰기까지)이 글자 하나까지 같아야 함
            string baseline = Run(Expansion(withManual: false), learned: false, Probe.None, -1, out var baseSim);
            Assert.AreEqual(baseline, Run(Expansion(withManual: false), learned: false, Probe.None, -1, out _), "결정적");
            Assert.AreEqual(baseline, Run(Expansion(withManual: true), learned: false, Probe.PressAll, -1, out var lockedSim), "현장 교범 전 = 눌러도 막힘 (아무것도 안 바뀜)");
            Assert.AreEqual(baseline, Run(Expansion(withManual: true), learned: true, Probe.ReadUi, -1, out var learnedSim), "익혔지만 쓰지 않음 = 그대로 (글 읽기는 보이기만)");
            StringAssert.Contains("X", baseline, "시나리오에 대기 중 파괴가 있음");
            StringAssert.Contains("Q1", baseline, "대기열 길도 봄");
            Assert.AreNotEqual(baseline, Run(Expansion(withManual: true), learned: true, Probe.None, 20, out var usedSim), "원격을 쓰면 달라짐 (시나리오가 기능을 탐)");

            foreach (var sim in new[] { baseSim, lockedSim, learnedSim, usedSim })
            {
                foreach (var s in StationStateSerializer.Capture(sim).Systems)
                    Assert.AreNotEqual(RemoteRepairSystem.SystemKey, s.Key, "쓴 적이 없거나 다 기다렸으면 저장 칸 없음 (전과 같은 세이브)");
                Assert.AreEqual(0, sim.Experience.Count(ExperienceKeys.FieldRepair), "원격은 해 봄 기록을 남기지 않음");
            }
            Assert.AreEqual(Json(baseSim, dropExpansion: false), Json(lockedSim, dropExpansion: false), "세이브 글자 그대로 (현장 교범 전)");
            Assert.AreEqual(Json(baseSim, dropExpansion: true), Json(learnedSim, dropExpansion: true), "세이브 그대로 (익힌 연계 이름 칸만 다름)");
        }

        private string Run(ResearchExpansionConfig expansion, bool learned, Probe probe, int remoteAt, out StationSimulation sim)
        {
            sim = Sim(expansion);
            var mods = new[] { Place(sim, _block, 1), Place(sim, _block, 2), Place(sim, _block, 3), Place(sim, _block, -1) };
            if (learned)
                Done(sim, _manual);
            sim.Tick(0f);
            var sb = new StringBuilder(16 * 1024);
            for (int t = 0; t < 120; t++)
            {
                if (t == 1)
                    sim.Damage.Damage(mods[0]); // 손대지 않음 → 61초쯤 파괴
                if (t == 5)
                {
                    sim.Damage.Damage(mods[1]);
                    sim.Damage.Damage(mods[2]);
                    sim.Damage.Damage(mods[3]);
                }
                if (t == 8)
                {
                    sim.TryRepair(mods[1]); // 슬롯 1 = 수리 중
                    sim.TryRepair(mods[2]); // 대기 1번째
                }
                if (t == remoteAt)
                    sim.TryRemoteFieldRepair(mods[3]);
                foreach (var m in mods)
                {
                    if (!Alive(sim, m))
                        continue;
                    if (probe == Probe.PressAll)
                        sim.TryRemoteFieldRepair(m);
                    else if (probe == Probe.ReadUi)
                    {
                        RemoteRepairUi.Shown(sim, m);
                        RemoteRepairUi.CanUse(sim, m);
                        RemoteRepairUi.ButtonText(sim, m);
                    }
                }
                if (probe == Probe.ReadUi)
                    RemoteRepairUi.CardLines(sim);
                sim.Tick(1f);
                sb.Append(t);
                foreach (var type in new[] { ResourceType.Oxygen, ResourceType.Water, ResourceType.Food, ResourceType.Metal })
                    sb.Append(' ').Append(sim.Resources.GetStock(type).ToString("R", CultureInfo.InvariantCulture));
                sb.Append(" c").Append((sim.RemoteRepair != null ? sim.RemoteRepair.CooldownLeft : 0f).ToString("R", CultureInfo.InvariantCulture));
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

        // ---------------- 결과 = 1인칭 현장 수리 ----------------

        [Test]
        public void Remote_SameResultAsFieldRepair_NoExperienceMark()
        {
            // 경우마다 두 정거장: (가) 1인칭 현장 수리 완료 (TryFieldRepair) / (나) 원격 — 자원 · 무료 수리권 · 파손 · 대기열 · 수리 중이 같고, 해 봄 기록만 (가)에 +1
            foreach (var kind in new[] { "plain", "queued", "repairing", "ticket" })
            {
                var a = Prepare(kind, out var ma);
                var b = Prepare(kind, out var mb);
                float metal = a.Resources.GetStock(ResourceType.Metal);
                var cost = a.GetFieldRepairCost(ma);
                int before = a.Experience.Count(ExperienceKeys.FieldRepair);
                Assert.AreEqual(RepairResult.Completed, a.TryFieldRepair(ma), kind);
                Assert.AreEqual(RemoteRepairStatus.Done, b.TryRemoteFieldRepair(mb), kind);
                Assert.AreEqual(Snapshot(a, ma), Snapshot(b, mb), kind + ": 결과가 1인칭 현장 수리 완료와 같음");
                Assert.IsFalse(b.Damage.IsDamaged(mb), kind + ": 바로 복구");
                Assert.AreEqual(before + 1, a.Experience.Count(ExperienceKeys.FieldRepair), kind + ": 1인칭 = 해 봄 기록");
                Assert.AreEqual(before, b.Experience.Count(ExperienceKeys.FieldRepair), kind + ": 원격은 해 봄 기록을 남기지 않음");
                if (kind == "plain")
                {
                    Assert.AreEqual(1, cost.Count);
                    Assert.Greater(cost[0].Amount, 0f);
                    Assert.AreEqual(b.Damage.GetRepairCost(mb)[0].Amount * _config.FieldRepairCostRate, cost[0].Amount, Eps, "현장 수리 비용 = 수리비 × 현장 비율 (BALANCE 28)");
                    Assert.AreEqual(metal - cost[0].Amount, b.Resources.GetStock(ResourceType.Metal), Eps);
                }
                else
                {
                    Assert.AreEqual(0, cost.Count, kind + ": 이미 냄 · 수리권 = 추가 비용 없음");
                    Assert.AreEqual(metal, b.Resources.GetStock(ResourceType.Metal), Eps, kind);
                }
                if (kind == "ticket")
                    Assert.AreEqual(1, b.Supply.FreeRepairs, "무료 수리권 한 장을 씀 (1인칭과 같음)");
            }
        }

        /// <summary>현장 교범을 익힌 정거장 + 파손 둘 (target · 다른 하나) — 경우: 손대지 않음 / 대기 중 (다른 것이 수리 중) / 수리 중 / 무료 수리권 둘.</summary>
        private StationSimulation Prepare(string kind, out ModuleInstance target)
        {
            var sim = Sim(Expansion(withManual: true));
            var other = Place(sim, _block, 1);
            target = Place(sim, _block, 2);
            Done(sim, _manual);
            sim.Tick(0f);
            sim.Damage.Damage(other);
            sim.Damage.Damage(target);
            switch (kind)
            {
                case "queued":
                    Assert.AreEqual(RepairResult.Started, sim.TryRepair(other));
                    Assert.AreEqual(RepairResult.Queued, sim.TryRepair(target));
                    break;
                case "repairing":
                    Assert.AreEqual(RepairResult.Started, sim.TryRepair(target));
                    break;
                case "ticket":
                    sim.Supply.SetCounts(sim.Supply.ResearchPoints, 2);
                    break;
            }
            sim.Tick(1f);
            return sim;
        }

        private static string Snapshot(StationSimulation sim, ModuleInstance target)
        {
            var sb = new StringBuilder();
            foreach (var type in new[] { ResourceType.Oxygen, ResourceType.Water, ResourceType.Food, ResourceType.Metal })
                sb.Append(sim.Resources.GetStock(type).ToString("R", CultureInfo.InvariantCulture)).Append(' ');
            sb.Append("free ").Append(sim.Supply.FreeRepairs)
              .Append(" damaged ").Append(sim.Damage.DamagedCount)
              .Append(" queue ").Append(sim.Damage.Queue.Count)
              .Append(" repairing ").Append(sim.Damage.RepairingCount)
              .Append(" target ").Append(sim.Damage.IsDamaged(target));
            return sb.ToString();
        }

        // ---------------- 다시 쓰기까지 · 막는 까닭 ----------------

        [Test]
        public void Cooldown_FromData_GameTime_BlocksThenReady()
        {
            SetDestroyAfter(1000f); // 기다리는 동안 파괴되지 않게
            var sim = Sim(Expansion(withManual: true, cooldown: 90f));
            var a = Place(sim, _block, 1);
            var b = Place(sim, _block, 2);
            var c = Place(sim, _block, 3);
            sim.Tick(0f);
            sim.Damage.Damage(a);
            Assert.AreEqual(RemoteRepairStatus.Locked, sim.TryRemoteFieldRepair(a), "현장 교범 전 = 막힘");
            Assert.IsTrue(sim.Damage.IsDamaged(a), "막히면 아무것도 안 바뀜");
            Assert.IsFalse(RemoteRepairUi.Shown(sim, a), "현장 교범 전 = 정보 창에 줄 없음");

            Done(sim, _manual);
            var remote = sim.RemoteRepair;
            Assert.IsTrue(remote.Unlocked);
            Assert.AreEqual(90f, remote.CooldownSeconds, Eps, "판 데이터 (연구 확장 설정)");
            Assert.AreEqual(RemoteRepairStatus.NotDamaged, remote.Check(c));
            Assert.IsFalse(RemoteRepairUi.Shown(sim, c), "파손이 아니면 줄 없음");
            Assert.AreEqual(RemoteRepairStatus.Ready, remote.Check(a));
            Assert.IsTrue(RemoteRepairUi.Shown(sim, a));
            Assert.IsTrue(RemoteRepairUi.CanUse(sim, a));

            Assert.AreEqual(RemoteRepairStatus.Done, sim.TryRemoteFieldRepair(a));
            Assert.IsFalse(sim.Damage.IsDamaged(a), "바로 복구 (수리 슬롯 · 시간 없이)");
            Assert.AreEqual(90f, remote.CooldownLeft, Eps);

            sim.Damage.Damage(b);
            float metal = sim.Resources.GetStock(ResourceType.Metal);
            Assert.AreEqual(RemoteRepairStatus.CoolingDown, sim.TryRemoteFieldRepair(b), "다시 쓰기까지 기다림");
            Assert.IsTrue(sim.Damage.IsDamaged(b));
            Assert.AreEqual(metal, sim.Resources.GetStock(ResourceType.Metal), Eps, "기다리는 동안 누르면 아무것도 안 바뀜");
            Assert.IsTrue(RemoteRepairUi.Shown(sim, b), "기다리는 동안도 줄은 보임 (흐린 단추 + 남은 시간)");
            Assert.IsFalse(RemoteRepairUi.CanUse(sim, b));

            for (int i = 0; i < 89; i++)
                sim.Tick(1f);
            Assert.AreEqual(1f, remote.CooldownLeft, Eps, "게임 시간만큼 줄어듦");
            Assert.AreEqual(RemoteRepairStatus.CoolingDown, remote.Check(b));
            sim.Tick(0f);
            Assert.AreEqual(1f, remote.CooldownLeft, Eps, "0초 틱 (불러오기 · 일시 정지) = 그대로");
            sim.Tick(1f);
            Assert.AreEqual(0f, remote.CooldownLeft, Eps);
            Assert.AreEqual(RemoteRepairStatus.Done, sim.TryRemoteFieldRepair(b), "90초 뒤 다시 씀");

            // 비용 부족 = 아무것도 안 바뀜 · 기다림도 시작하지 않음, 무료 수리권이 있으면 비용 없이
            remote.DevClearCooldown();
            sim.Damage.Damage(c);
            sim.Resources.SetStock(ResourceType.Metal, 1f);
            Assert.AreEqual(RemoteRepairStatus.InsufficientResources, sim.TryRemoteFieldRepair(c));
            Assert.IsTrue(sim.Damage.IsDamaged(c));
            Assert.AreEqual(1f, sim.Resources.GetStock(ResourceType.Metal), Eps);
            Assert.AreEqual(0f, remote.CooldownLeft, Eps, "못 하면 기다림 없음");
            sim.Supply.SetCounts(sim.Supply.ResearchPoints, 1);
            Assert.AreEqual(RemoteRepairStatus.Done, sim.TryRemoteFieldRepair(c), "무료 수리권 먼저 (1인칭과 같음)");
            Assert.AreEqual(0, sim.Supply.FreeRepairs);
            Assert.AreEqual(1f, sim.Resources.GetStock(ResourceType.Metal), Eps);

            // 설정 0초 = 기다림 없음
            var quick = Sim(Expansion(withManual: true, cooldown: 0f));
            var q1 = Place(quick, _block, 1);
            var q2 = Place(quick, _block, 2);
            Done(quick, _manual);
            quick.Tick(0f);
            quick.Damage.Damage(q1);
            quick.Damage.Damage(q2);
            Assert.AreEqual(RemoteRepairStatus.Done, quick.TryRemoteFieldRepair(q1));
            Assert.AreEqual(RemoteRepairStatus.Done, quick.TryRemoteFieldRepair(q2), "0초 = 바로 또 씀");

            // 연구 확장 설정이 없는 판 = 시스템 없음 → 막힘
            var plain = Sim(null);
            Assert.IsNull(plain.RemoteRepair, "연구 확장 설정이 없으면 시스템 없음 (틱 · 세이브 그대로)");
            var p = Place(plain, _block, 1);
            plain.Damage.Damage(p);
            Assert.AreEqual(RemoteRepairStatus.Locked, plain.TryRemoteFieldRepair(p));
            Assert.IsFalse(RemoteRepairUi.Shown(plain, p));
            Assert.IsTrue(plain.Damage.IsDamaged(p));
        }

        // ---------------- 세이브 ----------------

        [Test]
        public void Save_OnlyWhileCoolingDown_RoundTrip()
        {
            var sim = Sim(Expansion(withManual: true));
            var a = Place(sim, _block, 1);
            Place(sim, _block, 2);
            Done(sim, _manual);
            sim.Tick(0f);
            Assert.IsNull(Entry(StationStateSerializer.Capture(sim)), "익혔지만 안 씀 = 칸 없음");

            sim.Damage.Damage(a);
            Assert.AreEqual(RemoteRepairStatus.Done, sim.TryRemoteFieldRepair(a));
            for (int i = 0; i < 30; i++)
                sim.Tick(1f);
            var state = StationStateSerializer.Capture(sim);
            Assert.IsNotNull(Entry(state), "기다리는 중 = 칸");
            string json = JsonUtility.ToJson(state);

            var copy = Sim(Expansion(withManual: true));
            Assert.AreEqual(0, StationStateSerializer.Restore(copy, JsonUtility.FromJson<StationState>(json)), "빠진 항목 없음");
            Assert.IsTrue(copy.RemoteRepair.Unlocked, "현장 교범도 불러옴");
            Assert.AreEqual(60f, copy.RemoteRepair.CooldownLeft, Eps, "남은 초 그대로 (불러오기의 0초 틱은 줄이지 않음)");
            for (int i = 0; i < 60; i++)
                copy.Tick(1f);
            Assert.AreEqual(0f, copy.RemoteRepair.CooldownLeft, Eps);
            Assert.IsNull(Entry(StationStateSerializer.Capture(copy)), "다 기다렸으면 칸 없음 (전과 같은 세이브)");

            var shorter = Sim(Expansion(withManual: true, cooldown: 20f));
            StationStateSerializer.Restore(shorter, JsonUtility.FromJson<StationState>(json));
            Assert.AreEqual(20f, shorter.RemoteRepair.CooldownLeft, Eps, "설정이 줄면 그 초까지");

            var old = JsonUtility.FromJson<StationState>(json);
            old.Systems.RemoveAll(s => s.Key == RemoteRepairSystem.SystemKey);
            var oldSim = Sim(Expansion(withManual: true));
            Assert.AreEqual(0, StationStateSerializer.Restore(oldSim, old));
            Assert.AreEqual(0f, oldSim.RemoteRepair.CooldownLeft, Eps, "옛 세이브 (칸 없음) = 바로 쓸 수 있음");
        }

        private static SystemState Entry(StationState state) => state.Systems.Find(s => s.Key == RemoteRepairSystem.SystemKey);

        // ---------------- 글 ----------------

        [Test]
        public void Ui_ButtonNoticeCard_Texts()
        {
            SetDestroyAfter(1000f);
            var sim = Sim(Expansion(withManual: true));
            var a = Place(sim, _block, 1);
            var b = Place(sim, _block, 2);
            var c = Place(sim, _block, 3);
            Done(sim, _manual);
            sim.Tick(0f);
            sim.Damage.Damage(a);
            sim.Damage.Damage(b);
            sim.Damage.Damage(c);
            Assert.AreEqual(RepairResult.Started, sim.TryRepair(b)); // 수리 중 = 수리비 이미 냄
            var texts = new List<string>();

            string ready = RemoteRepairUi.ButtonText(sim, a);
            texts.Add(ready);
            StringAssert.StartsWith(RemoteRepairUi.Title + "\n", ready, "첫 줄 = 이름");
            StringAssert.Contains("<size=84%>", ready, "둘째 줄 = 16 px × 84 % = 13.4 px (최소 13 px)");
            StringAssert.Contains(HudText.Cost(sim.GetFieldRepairCost(a)), ready, "현장 수리 비용");
            StringAssert.Contains("바로 복구", ready);
            string paid = RemoteRepairUi.ButtonText(sim, b);
            texts.Add(paid);
            StringAssert.Contains("수리비 이미 냄", paid);
            sim.Supply.SetCounts(sim.Supply.ResearchPoints, 1);
            string ticket = RemoteRepairUi.ButtonText(sim, a);
            texts.Add(ticket);
            StringAssert.Contains("무료 수리권", ticket);
            sim.Supply.SetCounts(sim.Supply.ResearchPoints, 0);

            float metal = sim.Resources.GetStock(ResourceType.Metal);
            sim.Resources.SetStock(ResourceType.Metal, 0f);
            string poor = RemoteRepairUi.ButtonText(sim, a);
            texts.Add(poor);
            StringAssert.Contains("부족", poor, "비용 부족 = 글로 (색만으로 X)");
            string poorFail = RemoteRepairUi.FailText(sim, a, RemoteRepairStatus.InsufficientResources);
            texts.Add(poorFail);
            StringAssert.Contains("비용이 부족합니다", poorFail);
            sim.Resources.SetStock(ResourceType.Metal, metal);

            var card = new ResearchLinkedNode { Linked = _manual, State = LinkedNodeState.Active };
            Assert.IsTrue(RemoteRepairUi.IsGiver(_manual));
            Assert.IsTrue(RemoteRepairUi.CardShown(sim, card), "익힌 현장 교범 카드");
            string cardReady = ResearchNodeCard.LinkedContent(sim, null, card, true, false);
            texts.Add(cardReady);
            StringAssert.Contains("지금 쓸 수 있음", cardReady);
            StringAssert.Contains("정보 창 수리 단추 아래", cardReady, "쓰는 곳");

            string name = a.Data.DisplayName;
            Assert.AreEqual(RemoteRepairStatus.Done, sim.TryRemoteFieldRepair(a));
            string done = RemoteRepairUi.DoneText(name, sim.RemoteRepair.CooldownLeft);
            texts.Add(done);
            Assert.AreEqual($"{name} 원격 현장 수리 완료 · 다시 쓰기까지 1:30", done);
            Assert.AreEqual($"{name} 원격 현장 수리 완료", RemoteRepairUi.DoneText(name, 0f), "기다림 없음 = 남은 시간 글 없음");

            string cooling = RemoteRepairUi.ButtonText(sim, c);
            texts.Add(cooling);
            StringAssert.Contains("다시 쓰기까지 1:30", cooling, "남은 다시 쓰기 시간");
            string coolingFail = RemoteRepairUi.FailText(sim, c, RemoteRepairStatus.CoolingDown);
            texts.Add(coolingFail);
            StringAssert.Contains("다시 쓰기까지 1:30", coolingFail);
            string cardCooling = RemoteRepairUi.CardLines(sim);
            texts.Add(cardCooling);
            StringAssert.Contains("다시 쓰기까지", cardCooling);
            StringAssert.Contains("<b>1:30</b>", cardCooling, "남은 시간 = 굵게 (색만으로 X)");
            texts.Add(RemoteRepairUi.FailText(sim, c, RemoteRepairStatus.NotDamaged));
            texts.Add(RemoteRepairUi.FailText(sim, c, RemoteRepairStatus.Locked));

            card.State = LinkedNodeState.ExperienceWaiting;
            Assert.IsFalse(RemoteRepairUi.CardShown(sim, card), "켜지기 전 카드엔 없음");
            StringAssert.DoesNotContain("지금 쓸 수 있음", ResearchNodeCard.LinkedContent(sim, null, card, true, false));
            var other = Create<LinkedResearchData>();
            other.EditorSet("다른 연구", ResearchCategory.Maintenance, null, new ResearchLevel
            {
                StartCost = new List<ResourceAmount>(), Description = "x",
                Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = ResearchStat.IncidentForecast, Value = 1f } },
            });
            Assert.IsFalse(RemoteRepairUi.IsGiver(other));

            var names = new List<string>(Enum.GetNames(typeof(RemoteRepairStatus)));
            foreach (var t in texts)
            {
                Assert.IsFalse(t.Contains("\u00A0"), "U+00A0 (글꼴에 없음): " + t);
                Assert.IsFalse(t.Contains("\u2014"), "U+2014 (글꼴에 없음): " + t);
                foreach (var n in names)
                    StringAssert.DoesNotContain(n, t, $"enum 이름 '{n}'이 화면 글에 나옴");
            }
        }

        // ---------------- 도우미 ----------------

        private static bool Alive(StationSimulation sim, ModuleInstance module)
        {
            foreach (var m in sim.Grid.Modules)
                if (m == module)
                    return true;
            return false;
        }

        private static void Done(StationSimulation sim, LinkedResearchData linked)
            => sim.ResearchExpansion.Restore("{\"Researched\":[],\"LinkedDone\":[\"" + linked.name + "\"],\"Recipes\":[],\"LinkedProjects\":[]}", _ => null);

        private static string Json(StationSimulation sim, bool dropExpansion)
        {
            var state = StationStateSerializer.Capture(sim);
            if (dropExpansion)
                state.Systems.RemoveAll(s => s.Key == ResearchExpansionSystem.SystemKey);
            return JsonUtility.ToJson(state);
        }

        private void SetDestroyAfter(float seconds)
        {
            var so = new SerializedObject(_config);
            so.FindProperty("_destroyAfterSeconds").floatValue = seconds;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>연구 확장 설정 (연계 = 현장 교범 하나 또는 없음) + 다시 쓰기까지 초.</summary>
        private ResearchExpansionConfig Expansion(bool withManual, float cooldown = 90f)
        {
            var c = Create<ResearchExpansionConfig>();
            c.EditorSet(new List<RecipeResearchCost>(), withManual ? new List<LinkedResearchData> { _manual } : new List<LinkedResearchData>());
            c.EditorSetRemoteRepairCooldown(cooldown);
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
