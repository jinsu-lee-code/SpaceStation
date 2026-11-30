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
    /// 연구 화면 ⑨ 자동화 줄 + AutomationSystem (docs/DESIGN_research_screen.md 2-5 · 3장 ⑨ · 사용자 결정 9):
    /// 옛 자동화 단계 자리 · 규칙 하나 = 지금과 같은 결과 (같은 입력 → 같은 시계열) · 규칙 칸 수 (기본 1 · 자동화 센터 + 정비 규칙 확장 = 3) · 분류 규칙 ·
    /// 자동 수리 등록 (급한 순서 · 자원 보호선) · 닿는 거리 · 세이브 (기본 = 칸 없음 · 왕복 · 옛 세이브) · 자동화 줄 칸 상태 · 카드 글 · 자리 (1920 · 4:3 · UI 130 % 겹침 없음).
    /// 판 전용 에셋 (LR_AutoRuleExpansion · LR_AutoRepair · LR_LearningPath)은 <c>LinkedResearchTycoonTests</c> (타이쿤판).
    /// </summary>
    public class AutomationSystemTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ResearchCategoryData _automation;
        private ModuleData _core, _lab, _power, _life, _industry, _center, _works, _hub;
        private LinkedResearchData _ruleExpansion, _autoRepair, _learning;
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
            b.FindProperty("_maintenanceCostRate").floatValue = 1f;
            b.FindProperty("_maintenanceMaxLoss").floatValue = 15f;
            b.FindProperty("_maxDurabilityFloor").floatValue = 25f;
            b.FindProperty("_repairCostRate").floatValue = 0.3f;
            b.FindProperty("_repairDuration").floatValue = 30f;
            b.FindProperty("_destroyAfterSeconds").floatValue = 600f;
            b.FindProperty("_spreadAfterSeconds").floatValue = 0f; // 번짐 없음 (등록 순서만 봄)
            b.FindProperty("_baseRepairSlots").intValue = 1;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module("MD_TestCore", ModuleCategory.Life, removable: false);
            _lab = Module("MD_TestLab", ModuleCategory.Industry, researchSlots: 1);
            _power = Module("MD_TestPower", ModuleCategory.Power);
            _life = Module("MD_TestLife", ModuleCategory.Life);
            _industry = Module("MD_TestIndustry", ModuleCategory.Industry);
            _center = Module("MD_TestAutomationCenter", ModuleCategory.Industry);
            _works = Module("MD_TestMaintenanceWorks", ModuleCategory.Industry);
            _hub = Module("MD_TestAICore", ModuleCategory.Industry);

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minPopulation").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minModules").intValue = 0;
            var unlocks = list.GetArrayElementAtIndex(0).FindPropertyRelative("_unlocks"); // 재건축은 해금된 모듈만
            var kinds = new[] { _power, _life, _industry };
            unlocks.arraySize = kinds.Length;
            for (int i = 0; i < kinds.Length; i++)
                unlocks.GetArrayElementAtIndex(i).objectReferenceValue = kinds[i];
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

            _ruleExpansion = Linked("LR_TestRuleExpansion", "정비 규칙 확장", LinkedResearchKind.Module, _center, "", ResearchStat.AutomationRuleSlots, 2f);
            _autoRepair = Linked("LR_TestAutoRepair", "자동 수리", LinkedResearchKind.Module, _works, "", ResearchStat.AutoRepair, 1f);
            _learning = Linked("LR_TestLearning", "학습 경로", LinkedResearchKind.Experience, _hub,
                ExperienceKeys.Game("maze-run") + "," + ExperienceKeys.Game("synapse"), ResearchStat.ResearchQueueSlots, 3f); // 뇌 미로 · 시냅스 둘 다
            _expansion = Expansion(0, null);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null)
                    Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- 틀 · 자리 ----------------

        [Test]
        public void System_SitsInOldAutomationStep_WrapsMaintenance()
        {
            var sim = Sim(_expansion);
            var rules = sim.AutomationRules;
            Assert.IsNotNull(rules, "늘 있음");
            Assert.AreSame(sim.Automation, rules.Maintenance, "정비 규칙 = 지금 정비 자동화 그대로");
            Assert.AreSame(rules, sim.GetSystem(TickStepNames.Automation), "키 = 옛 자동화 단계 이름");
            Assert.AreEqual(5, rules.Rules.Count, "정비 규칙 · 분류 규칙 둘 · 자동 수리 · ⑩-1 연구 대기열");
            Assert.AreSame(rules.MaintenanceRule, rules.Rules[0]);
            Assert.AreSame(rules.ResearchQueue, rules.Rules[4], "연구 대기열 = 목록 끝");
            Assert.AreEqual(AutomationSystem.CheckSeconds, 1f, "처리 속도 = 1초 (정비 규칙과 같음)");
            var names = new List<string>();
            foreach (var s in sim.TickSteps)
                names.Add(s.Name);
            int cargo = names.IndexOf(TickStepNames.Cargo);
            Assert.AreEqual(cargo + 1, names.IndexOf(TickStepNames.Automation), "화물 바로 뒤 (옛 자리)");
            Assert.AreEqual(1, names.FindAll(n => n == TickStepNames.Automation).Count, "자동화 단계는 하나");
            Assert.AreEqual(TickStepNames.Needs, names[names.IndexOf(TickStepNames.Automation) + 1], "레시피 없는 판 = 다음이 요구 (옛 순서)");
            Assert.AreEqual(1, rules.RuleSlots, "기본 칸 1");
            Assert.IsNull(sim.Automation.ThresholdFor, "분류 규칙이 없으면 고리 없음 = 지금 계산 그대로");
        }

        [Test]
        public void OneRule_SameInput_SameTimeseries()
        {
            // 설계 ⑨ 확인 방법 "규칙 하나일 때 자동화 연구 전후 봇 timeseries 같음"의 EditMode판: 같은 정거장 · 같은 마모 · 같은 파손을
            // (가) 아무것도 안 함 / (나) 분류 규칙을 골라 두었지만 칸이 닫힘 / (다) 정비 규칙 확장 완료 · 센터 가동 (칸 3)인데 분류 규칙 없음 /
            // (라) 자동 수리 연구 완료 · 정비 공창 가동인데 끔 — 넷 다 시계열이 글자 하나까지 같아야 함 (분류 규칙 · 자동 수리가 돌지 않으면 정비 규칙만 지금 코드로 돎)
            string baseline = Run(null, false, false);
            Assert.AreEqual(baseline, Run(null, false, false), "같은 입력 = 같은 결과 (결정적)");
            Assert.AreEqual(baseline, Run(r => { r.SetCategory(2, ModuleCategory.Life); r.RuleAt(2).Threshold = 85f; }, false, false), "칸이 닫혀 있으면 골라 둔 규칙은 돌지 않음");
            Assert.AreEqual(baseline, Run(null, true, false), "칸 3이어도 고른 분류가 없으면 그대로");
            Assert.AreEqual(baseline, Run(r => r.AutoRepair.Enabled = false, false, true), "자동 수리를 끄면 그대로");
            StringAssert.Contains("정비 ", baseline, "시나리오가 실제로 정비를 함 (비교가 의미 있음)");
        }

        [Test]
        public void RuleSlots_BaseOne_CenterAndExpansionThree_CategoryThreshold()
        {
            var sim = Sim(_expansion);
            var rules = sim.AutomationRules;
            sim.Research.SetLevel(_automation, 1);
            var power = Place(sim, _power, 1);
            var life = Place(sim, _life, 2);
            sim.Tick(0f);
            Assert.AreEqual(1, rules.RuleSlots, "기본 1");
            Done(sim, _ruleExpansion);
            sim.Tick(0f);
            Assert.AreEqual(1, rules.RuleSlots, "연구를 마쳐도 자동화 센터가 없으면 1 (모듈 가동형)");
            var center = Place(sim, _center, 3);
            sim.Tick(0f);
            Assert.AreEqual(3, rules.RuleSlots, "자동화 센터 가동 + 정비 규칙 확장 = 3");
            Assert.IsTrue(rules.RuleAt(2).HasSlot && rules.RuleAt(3).HasSlot);

            // 생활 모듈만 기준 80 % (정비 규칙 1 = 55 %): 내구도 75 → 생활만 대상
            Assert.IsTrue(rules.SetCategory(2, ModuleCategory.Life));
            rules.RuleAt(2).Threshold = 80f;
            Assert.IsNotNull(sim.Automation.ThresholdFor, "분류 규칙이 돌면 고리가 들어감");
            sim.Durability.ApplyImpact(power, 25f);
            sim.Durability.ApplyImpact(life, 25f);
            var jobs = sim.Automation.Plan();
            Assert.AreEqual(1, jobs.Count, "75 < 80 (생활 규칙) · 75 ≥ 55 (규칙 1)");
            Assert.AreSame(life, jobs[0].Module);
            Assert.AreEqual(80f, rules.ThresholdOf(life), Eps);
            Assert.AreEqual(55f, rules.ThresholdOf(power), Eps);
            Assert.AreEqual(2, rules.RuleSlotOf(life));
            Assert.AreEqual(1, rules.RuleSlotOf(power));
            for (int i = 0; i < 2; i++)
                sim.Tick(1f);
            Assert.IsTrue(sim.Durability.TryGetInfo(life, out var d));
            Assert.AreEqual(85f, d.Current, Eps, "생활 모듈 정비됨 (최대 100 - 15)");
            Assert.IsTrue(sim.Durability.TryGetInfo(power, out var p));
            Assert.AreEqual(75f, p.Current, Eps, "생산 모듈은 그대로");

            // 고를 수 있는 분류: 다른 칸이 고른 것은 건너뜀, 끝까지 가면 빈 칸
            Assert.IsFalse(rules.SetCategory(3, ModuleCategory.Life), "같은 분류를 두 칸에 X");
            rules.CycleCategory(3);
            Assert.AreEqual(ModuleCategory.Power, rules.RuleAt(3).Category, "빈 칸 → 생산");
            rules.CycleCategory(3);
            Assert.AreEqual(ModuleCategory.Industry, rules.RuleAt(3).Category, "생활은 칸 2가 씀 → 건너뜀");
            rules.CycleCategory(3);
            Assert.AreEqual(ModuleCategory.Defense, rules.RuleAt(3).Category);
            rules.CycleCategory(3);
            Assert.IsFalse(rules.RuleAt(3).Enabled, "끝 → 빈 칸");

            // 자동화 센터를 잃으면 칸 1로 (고른 규칙은 남지만 멈춤 — 다시 지으면 돎)
            Assert.IsTrue(sim.TryRemove(center));
            sim.Tick(0f);
            Assert.AreEqual(1, rules.RuleSlots);
            Assert.IsTrue(rules.RuleAt(2).Enabled, "고른 것은 남음");
            Assert.IsFalse(rules.RuleAt(2).Running);
            Assert.IsNull(sim.Automation.ThresholdFor, "돌지 않으면 고리 없음");
            Assert.AreEqual(55f, rules.ThresholdOf(life), Eps);
        }

        [Test]
        public void AutoRepair_RegistersUrgentFirst_KeepsReserve_NeedsModuleAndToggle()
        {
            var sim = Sim(_expansion);
            var rules = sim.AutomationRules;
            sim.Research.SetLevel(_automation, 1);
            var a = Place(sim, _power, 1);
            var bModule = Place(sim, _life, 2);
            var works = Place(sim, _works, 3);
            Done(sim, _autoRepair);
            sim.Tick(0f);
            Assert.IsTrue(rules.AutoRepair.Researched, "연구 완료 + 정비 공창 가동");
            Assert.IsTrue(rules.AutoRepair.Running);

            // 보호선: 수리비 금속 12 (건설비 40 × 30 %), 저장 한도 1000 × 40 % = 400 → 재고 405면 못 냄
            sim.Resources.SetStock(ResourceType.Metal, 405f);
            sim.Damage.Damage(a);
            sim.Tick(1f);
            sim.Tick(1f);
            Assert.IsTrue(sim.Damage.TryGetInfo(a, out var ia));
            Assert.IsFalse(ia.IsRepairing || ia.IsQueued, "보호선 아래라 등록하지 않음");
            Assert.IsTrue(rules.AutoRepair.Waiting);
            Assert.AreEqual(ResourceType.Metal, rules.AutoRepair.WaitingResource);
            Assert.AreEqual(7f, rules.AutoRepair.WaitingShortfall, 0.01f, "400 + 12 - 405");
            StringAssert.Contains("400개를 남겨 두느라 멈춤", AutomationSystem.WaitLine(sim.Automation, ResourceType.Metal, 7f, "수리"));

            // 보호선을 낮추면 급한 순서대로 (파괴까지 남은 시간이 짧은 것 먼저)
            sim.Tick(1f);
            sim.Damage.Damage(bModule); // b는 나중에 맞음 = 남은 시간이 더 김
            sim.Automation.ReserveRatio = 0f;
            sim.Tick(1f);
            sim.Tick(1f);
            Assert.IsTrue(sim.Damage.TryGetInfo(a, out ia) && ia.IsRepairing, "먼저 맞은 a = 빈 수리 칸에서 수리 시작");
            Assert.IsTrue(sim.Damage.TryGetInfo(bModule, out var ib) && ib.IsQueued, "b = 대기열 (수리 칸 1)");
            Assert.AreEqual(2, rules.AutoRepair.Count);
            Assert.IsFalse(rules.AutoRepair.Waiting);

            // 끄면 등록 안 함 · 정비 공창을 잃으면 연구 효과가 꺼져 등록 안 함 (c = 코어 반대쪽 — 공창을 치워도 끊기지 않게)
            var c = Place(sim, _industry, -1);
            rules.AutoRepair.Enabled = false;
            sim.Damage.Damage(c);
            sim.Tick(1f);
            sim.Tick(1f);
            Assert.IsTrue(sim.Damage.TryGetInfo(c, out var ic) && !ic.IsQueued && !ic.IsRepairing, "끔");
            rules.AutoRepair.Enabled = true;
            Assert.IsTrue(sim.TryRemove(works));
            sim.Tick(1f);
            sim.Tick(1f);
            Assert.IsFalse(rules.AutoRepair.Researched, "정비 공창 없음 = 효과 꺼짐");
            Assert.IsTrue(sim.Damage.TryGetInfo(c, out ic) && !ic.IsQueued && !ic.IsRepairing, "공창 없음");
            Assert.AreEqual(2, rules.AutoRepair.Count);
        }

        /// <summary>결정 2026-11-30: 서사판 M-125 자동 수리를 이 규칙으로 합침 — 판이 연구 없이 엶 (정거장 전체) · 보호선 지킴이 기본, 판이 옛 방식 (무시)을 고를 수 있음.</summary>
        [Test]
        public void AutoRepair_GrantedWithoutResearch_WholeStation_ReserveChoice()
        {
            var sim = Sim(Expansion(6, _hub));
            var rules = sim.AutomationRules;
            sim.Research.SetLevel(_automation, 1);
            var a = Place(sim, _power, 1);
            sim.Tick(0f);
            Assert.IsFalse(rules.AutoRepair.Available, "연구 · 판 고리 없음");
            rules.AutoRepairGranted = true;
            Assert.IsTrue(rules.AutoRepair.Available && rules.AutoRepair.Running, "판이 엶 = 정비 공창 · 연구 없이");
            Assert.IsTrue(rules.RepairReaches(a), "판이 연 자동 수리 = 정거장 전체 (닿는 거리 6이어도)");

            sim.Resources.SetStock(ResourceType.Metal, 405f); // 보호선 400 + 수리비 12 > 405
            sim.Damage.Damage(a);
            sim.Tick(1f);
            sim.Tick(1f);
            Assert.IsTrue(sim.Damage.TryGetInfo(a, out var ia) && !ia.IsQueued && !ia.IsRepairing, "기본 = 보호선 지킴 (옛 M-125는 여기서 등록했음)");
            Assert.IsTrue(rules.AutoRepair.Waiting);

            rules.AutoRepairKeepsReserve = false; // 옛 M-125 방식
            sim.Tick(1f);
            sim.Tick(1f);
            Assert.IsTrue(sim.Damage.TryGetInfo(a, out ia) && ia.IsRepairing, "보호선 무시 = 낼 수 있으면 등록");
            Assert.AreEqual(1, rules.AutoRepair.Count);
            StringAssert.Contains("보호선 무시", AutomationSettingsCard.StatusText(sim, sim.Automation.Plan()));
        }

        [Test]
        public void AutoRepair_NotBeforeMaintenanceAutomation()
        {
            var sim = Sim(_expansion);
            var a = Place(sim, _power, 1);
            Place(sim, _works, 2);
            Done(sim, _autoRepair);
            sim.Tick(0f);
            Assert.IsTrue(sim.AutomationRules.AutoRepair.Researched, "연구 · 공창은 됨");
            sim.Damage.Damage(a);
            sim.Tick(1f);
            sim.Tick(1f);
            Assert.IsFalse(sim.AutomationRules.AutoRepair.Running, "정비 자동화 (①) 전에는 돌지 않음");
            Assert.IsTrue(sim.Damage.TryGetInfo(a, out var ia) && !ia.IsQueued && !ia.IsRepairing);
        }

        [Test]
        public void Reach_ZeroIsWholeStation_RadiusLimits_HubMakesWhole()
        {
            var expansion = Expansion(6, _hub); // 둘레 6칸 · AI 중추 = 정거장 전체 (사용자 결정 2026-11-30)
            var sim = Sim(expansion);
            var rules = sim.AutomationRules;
            sim.Research.SetLevel(_automation, 1);
            var near = Place(sim, _life, 1);
            Place(sim, _center, 2);
            for (int x = 3; x <= 7; x++)
                Place(sim, _industry, x);
            var edge = Place(sim, _life, 8); // 센터 (x 2)에서 6칸
            var far = Place(sim, _life, 9);  // 7칸
            Done(sim, _ruleExpansion);
            sim.Tick(0f);
            Assert.IsTrue(rules.SetCategory(2, ModuleCategory.Life));
            Assert.IsFalse(rules.WholeStation);
            Assert.AreEqual(6, rules.Reach);
            Assert.IsTrue(rules.RuleReaches(near));
            Assert.IsTrue(rules.RuleReaches(edge), "둘레 6칸 = 닿음");
            Assert.IsFalse(rules.RuleReaches(far), "7칸 = 밖");
            Assert.AreEqual(2, rules.RuleSlotOf(near));
            Assert.AreEqual(1, rules.RuleSlotOf(far), "닿지 않으면 정비 규칙 1");
            StringAssert.Contains("센터 둘레 6칸", AutomationSettingsCard.RuleLine(rules, rules.RuleAt(2)));
            Place(sim, _hub, 10);
            rules.RefreshRules();
            Assert.IsTrue(rules.WholeStation, "AI 중추 가동 = 정거장 전체");
            Assert.AreEqual(2, rules.RuleSlotOf(far));
            StringAssert.DoesNotContain("둘레", AutomationSettingsCard.RuleLine(rules, rules.RuleAt(2)), "정거장 전체면 둘레 글 없음");

            var whole = Sim(_expansion); // 닿는 거리 0 (기본)
            Assert.IsTrue(whole.AutomationRules.WholeStation, "0 = 정거장 전체 (지금 정비 규칙과 같음)");
        }

        // ---------------- 세이브 ----------------

        [Test]
        public void Save_DefaultNoState_RoundTrip_OldSaveReadsDefaults()
        {
            var sim = Sim(_expansion);
            sim.Automation.Threshold = 70f;
            sim.Automation.ReserveRatio = 0.3f;
            sim.Automation.AutoRebuild = false;
            var state = StationStateSerializer.Capture(sim);
            foreach (var s in state.Systems)
                Assert.AreNotEqual(AutomationSystem.SystemKey, s.Key, "기본값 = 저장 칸 없음 (전과 같은 세이브)");
            string oldJson = JsonUtility.ToJson(state); // = 옛 세이브 (⑨ 전 판도 이 모양)

            var old = Sim(_expansion);
            Assert.AreEqual(0, StationStateSerializer.Restore(old, JsonUtility.FromJson<StationState>(oldJson)));
            Assert.AreEqual(70f, old.Automation.Threshold, Eps, "정비 규칙 = 지금 칸 (AutomationState) 그대로");
            Assert.AreEqual(0.3f, old.Automation.ReserveRatio, Eps);
            Assert.IsFalse(old.Automation.AutoRebuild);
            Assert.IsTrue(old.AutomationRules.AutoRepair.Enabled, "옛 세이브 = 자동 수리 켬 (기본)");
            Assert.IsFalse(old.AutomationRules.RuleAt(2).Enabled);
            Assert.AreEqual(0, old.AutomationRules.AutoRepair.Count);

            var rules = sim.AutomationRules;
            rules.SetCategory(2, ModuleCategory.Defense);
            rules.RuleAt(2).Threshold = 75f;
            rules.SetCategory(3, ModuleCategory.Power);
            rules.AutoRepair.Enabled = false;
            var json = JsonUtility.ToJson(StationStateSerializer.Capture(sim));
            var loaded = Sim(_expansion);
            Assert.AreEqual(0, StationStateSerializer.Restore(loaded, JsonUtility.FromJson<StationState>(json)), "빠진 항목 없음");
            var lr = loaded.AutomationRules;
            Assert.IsTrue(lr.RuleAt(2).Enabled);
            Assert.AreEqual(ModuleCategory.Defense, lr.RuleAt(2).Category);
            Assert.AreEqual(75f, lr.RuleAt(2).Threshold, Eps);
            Assert.AreEqual(ModuleCategory.Power, lr.RuleAt(3).Category);
            Assert.AreEqual(55f, lr.RuleAt(3).Threshold, Eps);
            Assert.IsFalse(lr.AutoRepair.Enabled);
            Assert.AreEqual(70f, loaded.Automation.Threshold, Eps);
        }

        // ---------------- 자동화 줄 칸 · 카드 글 ----------------

        [Test]
        public void Row_Cells_StatesModulesAndOrder()
        {
            var sim = Sim(_expansion);
            Place(sim, _lab, 1);
            var row = new ResearchAutomationRow();
            row.Refresh(sim);
            Assert.IsTrue(row.Visible);
            Assert.IsFalse(row.AutomationDone);
            Assert.AreEqual(AutomationCellKind.Research, row.Cell(0).Kind, "① 정비 자동화");
            Assert.AreEqual(ResearchNodeState.Startable, row.Cell(0).Level.State);
            Assert.IsTrue(row.Cell(0).CanStartNow);
            Assert.IsNull(row.Cell(0).Module, "① 칸 아래 그림 없음");
            Assert.AreSame(_ruleExpansion, row.Cell(1).Linked.Linked, "② = 목록 순서");
            Assert.AreSame(_autoRepair, row.Cell(2).Linked.Linked, "③");
            Assert.AreSame(_learning, row.Cell(3).Linked.Linked, "④");
            for (int i = 1; i < ResearchAutomationRow.Cells; i++)
                Assert.AreEqual(LinkedNodeState.LevelTooLow, row.Cell(i).Linked.State, $"{i + 1}번 칸: 정비 자동화 전 = 아직");
            Assert.AreSame(_center, row.Cell(1).Module);
            Assert.AreSame(_works, row.Cell(2).Module);
            Assert.AreSame(_hub, row.Cell(3).Module, "④ 해 봄형도 처리 모듈 그림 (AI 중추)");
            Assert.AreEqual("정비 자동화 연구 뒤에 시작 가능", row.Cell(1).Linked.Reason);

            sim.Research.SetLevel(_automation, 1);
            row.Refresh(sim);
            Assert.IsTrue(row.AutomationDone);
            Assert.IsTrue(row.Cell(0).Lit);
            Assert.AreEqual(LinkedNodeState.NeedsModule, row.Cell(1).Linked.State, "자동화 센터를 짓지 않으면 아직 (자물쇠)");
            Assert.IsFalse(row.Cell(1).ModuleRunning);
            Assert.AreEqual(LinkedNodeState.NeedsModule, row.Cell(3).Linked.State, "학습 경로도 AI 중추가 있어야");
            Place(sim, _center, 2);
            row.Refresh(sim);
            Assert.IsTrue(row.Cell(1).ModuleRunning);
            Assert.AreEqual(LinkedNodeState.Startable, row.Cell(1).Linked.State);
            Assert.AreEqual(ExpansionStartResult.Ok, sim.ResearchExpansion.TryStart(_ruleExpansion));
            for (int i = 0; i < 6; i++)
                sim.Tick(1f);
            row.Refresh(sim);
            Assert.IsTrue(row.Cell(1).Lit, "정비 규칙 확장 켜짐");
            Assert.AreEqual(3, sim.AutomationRules.RuleSlots);

            // 해 봄 (뇌 미로 · 시냅스 둘 다) = 무료 · 바로 (AI 중추가 있을 때 효과)
            sim.Experience.Mark(ExperienceKeys.Game("maze-run"));
            sim.Tick(0f);
            Assert.IsFalse(sim.ResearchExpansion.IsDone(_learning), "뇌 미로만 = 아직 (둘 다 해 봐야)");
            sim.ResearchExpansion.ExperienceProgress(_learning, out int have, out int need);
            Assert.AreEqual(1, have);
            Assert.AreEqual(2, need);
            sim.Experience.Mark(ExperienceKeys.Game("synapse"));
            sim.Tick(0f);
            Assert.IsTrue(sim.ResearchExpansion.IsDone(_learning), "둘 다 해 보면 무료로 켜짐");
            Assert.IsFalse(sim.ResearchExpansion.IsActive(_learning), "AI 중추가 없으면 효과 꺼짐");
            Assert.AreEqual(0, sim.Effects.ResearchQueueSlots);
            Place(sim, _hub, 3);
            sim.Tick(0f);
            Assert.IsTrue(sim.ResearchExpansion.IsActive(_learning));
            Assert.AreEqual(3, sim.Effects.ResearchQueueSlots, "연구 대기열 3칸 (값만 — 새 기능 ⑩)");

            // 정비 자동화가 없는 판 = 줄 없음, 연구 확장이 없는 판 = ② ~ ④ 빈자리
            var none = new StationSimulation(Settings(null, new List<ResearchCategoryData>()));
            row.Refresh(none);
            Assert.IsFalse(row.Visible);
            var noExpansion = Sim(null);
            row.Refresh(noExpansion);
            Assert.IsTrue(row.Visible);
            for (int i = 1; i < ResearchAutomationRow.Cells; i++)
                Assert.AreEqual(AutomationCellKind.Empty, row.Cell(i).Kind);
        }

        [Test]
        public void Linked_ModuleKindWithRow_WaitsForRow_ExperienceWithModule()
        {
            var sim = Sim(_expansion);
            var ex = sim.ResearchExpansion;
            Place(sim, _lab, 1);
            Place(sim, _center, 2);
            Assert.AreEqual(ExpansionStartResult.LevelTooLow, ex.CanStart(_ruleExpansion), "줄 1 = 정비 자동화를 마친 뒤 (모듈이 있어도)");
            sim.Research.SetLevel(_automation, 1);
            Assert.AreEqual(ExpansionStartResult.Ok, ex.CanStart(_ruleExpansion));
            Assert.AreEqual(ExpansionStartResult.ModuleMissing, ex.CanStart(_learning), "처리 모듈 (AI 중추)을 정한 해 봄형 = 그 모듈이 있어야 바깥 비용 연구");
            Assert.IsFalse(ResearchExpansionSystem.NeedsModule(null));
            Assert.IsTrue(ResearchExpansionSystem.NeedsModule(_ruleExpansion), "모듈 가동형");
            Assert.IsTrue(ResearchExpansionSystem.NeedsModule(_learning), "모듈을 정한 해 봄형");
            var plain = Linked("LR_TestPlain", "옛 해 봄", LinkedResearchKind.Experience, null, "x", ResearchStat.RemoteFieldRepair, 1f);
            Assert.IsFalse(ResearchExpansionSystem.NeedsModule(plain), "옛 해 봄형 (모듈 없음) = 지금 그대로");
        }

        [Test]
        public void CardText_RuleLines_Status_Title()
        {
            var sim = Sim(_expansion);
            var rules = sim.AutomationRules;
            sim.Research.SetLevel(_automation, 1);
            sim.Tick(0f);
            StringAssert.Contains("정비 규칙 1칸", AutomationSettingsCard.TitleText(sim));
            StringAssert.Contains("닫힘", AutomationSettingsCard.RuleLine(rules, rules.RuleAt(2)), "칸이 닫혀 있으면 닫힘 + 여는 법");
            StringAssert.Contains("자동화 센터", AutomationSettingsCard.RuleLine(rules, rules.RuleAt(2)));
            Assert.IsFalse(AutomationSettingsCard.RulesShown(rules), "칸이 닫혀 있으면 규칙 2 · 3 두 줄 대신 닫힘 한 줄");
            StringAssert.Contains("닫힘", AutomationSettingsCard.ClosedLine());
            Place(sim, _center, 1);
            Done(sim, _ruleExpansion);
            sim.Tick(0f);
            StringAssert.Contains("정비 규칙 3칸", AutomationSettingsCard.TitleText(sim));
            Assert.IsTrue(AutomationSettingsCard.RulesShown(rules), "칸이 열리면 규칙 2 · 3 줄");
            StringAssert.Contains("비어 있음", AutomationSettingsCard.RuleLine(rules, rules.RuleAt(2)));
            rules.SetCategory(2, ModuleCategory.Life);
            rules.RuleAt(2).Threshold = 70f;
            StringAssert.Contains("<b>70%</b>", AutomationSettingsCard.RuleLine(rules, rules.RuleAt(2)));
            Assert.AreEqual("생활 모듈", AutomationSettingsCard.RuleName(rules.RuleAt(2)));
            string status = AutomationSettingsCard.StatusText(sim, sim.Automation.Plan());
            StringAssert.Contains("기준 미만 모듈 없음", status, "옛 창과 같은 글");
            StringAssert.Contains("일괄 정비는 보호선 무시", AutomationSettingsCard.FooterText(sim));
            StringAssert.DoesNotContain("자동 수리", status, "자동 수리 연구 전엔 그 줄 없음");
            Place(sim, _works, 2);
            Done(sim, _autoRepair);
            sim.Tick(0f);
            status = AutomationSettingsCard.StatusText(sim, sim.Automation.Plan());
            StringAssert.Contains("자동 수리 · ", status);
            StringAssert.Contains("수리 0", AutomationSettingsCard.FooterText(sim), "자동 수리를 익히면 처리 횟수에 수리도");
            StringAssert.Contains("· 자동 수리", AutomationSettingsCard.TitleText(sim));
            StringAssert.Contains("자원 보호선 <b>40%</b>", AutomationSettingsCard.ReserveText(sim, sim.Automation, sim.Automation.Plan()));
            StringAssert.Contains("정비 규칙 3칸", AutomationRowView.CaptionText(sim, Row(sim)));
            foreach (var text in new[] { AutomationSettingsCard.TitleText(sim), status, AutomationSettingsCard.FooterText(sim), AutomationSettingsCard.ClosedLine(), AutomationRowView.EmptyContent(1), AutomationRowView.ResearchNote(Row(sim).Cell(0)) })
            {
                StringAssert.DoesNotContain(((char)0xA0).ToString(), text, "U+00A0 (글꼴에 없음)");
                StringAssert.DoesNotContain(((char)0x2014).ToString(), text, "U+2014 (글꼴에 없음)");
            }
        }

        // ---------------- 자리 (순수 계산) ----------------

        private static readonly Vector2[] Canvases =
        {
            new Vector2(1920f, 1080f), new Vector2(1440f, 1080f), new Vector2(2560f, 1080f),
            new Vector2(1663f, 1247f), // 4:3 화면 (게임 창 1178 × 885 = CanvasScaler 가로 · 세로 반반)
            new Vector2(1477f, 831f),  // UI 크기 130 %
        };

        /// <summary>⑤ 타이쿤 해금 줄 크기 (UnlockRowView — 공통 시험이라 숫자로, ResearchLinkedScreenTests와 같음).</summary>
        private static readonly Vector2 TopRow = new Vector2(416f, 40f), TopLine = new Vector2(538f, 30f), TopList = new Vector2(560f, 16f + 9f * 38f);

        [Test]
        public void Layout_AutomationRow_BottomLeft_InsideScreen_NoOverlap()
        {
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                string at = $"{canvas.x}×{canvas.y}";
                var row = l.AutomationRow;
                var screen = new Rect(-canvas.x * 0.5f + 8f, -canvas.y * 0.5f + 8f, canvas.x - 16f, canvas.y - 16f);
                Assert.IsTrue(Inside(screen, row), $"{at} 자동화 줄 화면 안 {row}");
                Assert.Less(row.center.x, -canvas.x * 0.25f, $"{at} 왼쪽");
                Assert.Less(row.center.y, l.MidY, $"{at} 아래 (줄기 가운데보다 아래)");
                Assert.AreEqual(-canvas.x * 0.5f + ResearchTreeLayout.HintInset.x, row.xMin, Eps, $"{at} 왼쪽 끝 = 키 안내 왼쪽 끝");
                Assert.AreEqual(l.Scale, l.AutomationScale, Eps, $"{at} 줄기 배율 그대로 (더 줄이지 않음)");
                var resource = l.ResourceNominal();
                float rightY = l.RightNeighborY(resource.yMin);
                var others = new List<(string, Rect)>
                {
                    ("키 안내", l.Hint), ("칩 줄", l.ChipRowRect), ("분야 이름", l.TitleRect), ("줄기", l.StemRect), ("알림 줄 띠", l.StatusBand),
                    ("경보 배너가 설 수 있는 곳", l.NoticeReach), ("탭 머리", l.TabHead), ("Esc", l.Esc), ("모형", l.OctaRect), ("자원 창", resource),
                };
                foreach (var side in ResearchScreenLayout.Sides)
                {
                    var center = side == ResearchScreenSide.Right ? new Vector2(l.SideX, rightY) : l.Neighbor(side);
                    others.Add(($"이웃 {side}", ResearchTreeLayout.NeighborRect(side, center)));
                    others.Add(($"다리 {side}", l.BridgeRect(side, rightY)));
                    others.Add(($"지나는 레시피 {side}", l.CrossRect(side, rightY)));
                }
                for (int lv = ResearchLinkedBranch.MinRow; lv <= ResearchTreeModel.Levels; lv++)
                    others.Add(($"연계 Lv.{lv} 셋", l.FitLinkedRow(lv, ResearchLinkedBranch.MaxPerRow).Rect));
                var stack = l.StackTopRow(TopRow, TopLine, TopList);
                others.Add(("해금 줄 · 펼친 목록", stack.Row));
                others.Add(("해금 목록", stack.List));
                others.Add(("내려간 경보 배너 칸", l.NoticeColumnAt(stack.Bottom)));
                foreach (var (what, r) in others)
                    Assert.IsFalse(r.Overlaps(row), $"{at} 자동화 줄 {row} ↔ {what} {r}");

                // 칸 넷: 줄 안 · 왼쪽 → 오른쪽 · 마우스 칸 (끝 · 홈을 뺀 가운데)은 서로 안 겹침 · 그림은 칸 아래
                var extent = ResearchNodeGraphic.ArrowExtent(ResearchTreeLayout.AutoCellSize) * l.AutomationScale;
                float hit = extent.x - 2f * ResearchNodeGraphic.ArrowTipDepth(ResearchTreeLayout.AutoCellSize) * l.AutomationScale;
                for (int i = 0; i < ResearchAutomationRow.Cells; i++)
                {
                    var c = l.AutomationCell(i);
                    var cell = ResearchTreeLayout.CardRect(c, extent);
                    Assert.IsTrue(Inside(row, cell), $"{at} 칸 {i} 줄 안");
                    var pic = l.AutomationPicture(i);
                    Assert.AreEqual(c.x, pic.x, Eps);
                    Assert.Less(pic.y + ResearchTreeLayout.AutoPicture * 0.5f * l.AutomationScale, cell.yMin + Eps, $"{at} 그림은 칸 아래");
                    if (i == 0)
                        continue;
                    var prev = l.AutomationCell(i - 1);
                    Assert.Greater(c.x, prev.x, $"{at} 칸 차례 = 왼쪽 → 오른쪽 (화살이 가리키는 쪽)");
                    Assert.GreaterOrEqual(c.x - prev.x, hit - Eps, $"{at} 마우스 칸 {i - 1} · {i} 안 겹침");
                    Assert.Less(c.x - prev.x, extent.x, $"{at} 앞 칸 끝이 다음 칸 홈에 들어감 (이어짐)");
                }
                Assert.IsTrue(Inside(row, l.AutomationCaption), $"{at} 제목 줄 = 줄 위");
            }
        }

        [Test]
        public void Layout_AutomationCards_ClearOfHardRects_AllScreens()
        {
            var sizes = new[]
            {
                new Vector2(AutomationSettingsCard.Width, AutomationSettingsCard.Height), // ① 설정 카드
                new Vector2(ResearchNodeCard.Width, 300f), new Vector2(ResearchNodeCard.Width, 220f), // 연계 · 레벨 카드 (고정 · 안내)
            };
            Assert.AreEqual(327f, AutomationSettingsCard.Height, Eps, "설정 카드 높이 (자리 계산이 이 값으로 들어감)");
            var hard = new List<Rect>();
            var soft = new List<Rect>();
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                string at = $"{canvas.x}×{canvas.y}";
                var resource = l.ResourceNominal();
                float rightY = l.RightNeighborY(resource.yMin);
                var extra = new List<Rect> { resource };
                var stack = l.StackTopRow(TopRow, TopLine, TopList);
                stack.AddRects(extra, withList: false); // 접힌 해금 줄 (타이쿤)
                l.AutomationCardAvoid(hard, rightY, extra);
                soft.Clear();
                foreach (var side in ResearchScreenLayout.Sides)
                {
                    soft.Add(l.BridgeRect(side, rightY));
                    soft.Add(l.CrossRect(side, rightY));
                }
                for (int lv = ResearchLinkedBranch.MinRow; lv <= ResearchTreeModel.Levels; lv++)
                    soft.Add(l.FitLinkedRow(lv, ResearchLinkedBranch.MaxPerRow).Rect);
                var screen = new Rect(-canvas.x * 0.5f + ResearchTreeLayout.Margin - 0.5f, -canvas.y * 0.5f + ResearchTreeLayout.Margin - 0.5f,
                    canvas.x - 2f * ResearchTreeLayout.Margin + 1f, canvas.y - 2f * ResearchTreeLayout.Margin + 1f);
                foreach (var size in sizes)
                {
                    for (int i = 0; i < ResearchAutomationRow.Cells; i++)
                    {
                        var card = ResearchTreeLayout.CardRect(l.PlaceAutomationCard(l.AutomationCell(i), size, hard, soft), size);
                        Assert.IsTrue(Inside(screen, card), $"{at} {size} 칸 {i} 카드 화면 안");
                        foreach (var a in hard)
                            Assert.IsFalse(a.Overlaps(card), $"{at} {size} 칸 {i} 카드 {card} ↔ {a} (꼭 피할 칸)");
                        Assert.IsFalse(card.Overlaps(l.AutomationRow), $"{at} 카드가 자동화 줄을 덮지 않음");
                    }
                }
            }
        }

        [Test]
        public void ArrowShape_TipAndNotch()
        {
            float r = ResearchNodeSprites.ShapeRadius;
            float w = ResearchNodeSprites.ArrowHalfWidth * r, h = ResearchNodeSprites.ArrowHalfHeight * r;
            Assert.Less(ResearchNodeSprites.ArrowDistance(0f, 0f), -h * 0.5f, "가운데 = 안 (가장 가까운 곳 = 왼쪽 홈 꼭짓점)");
            Assert.AreEqual(0f, ResearchNodeSprites.ArrowDistance(w, 0f), 0.01f, "오른쪽 끝 = 윤곽 위");
            Assert.AreEqual(0f, ResearchNodeSprites.ArrowDistance(0f, h), 0.01f, "위 변");
            Assert.Greater(ResearchNodeSprites.ArrowDistance(-w + 1f, 0f), 0f, "왼쪽 가운데 = 홈 (밖)");
            Assert.Less(ResearchNodeSprites.ArrowDistance(-w + 3f, h - 2f), 0f, "왼쪽 위 모서리 = 안");
            Assert.Greater(ResearchNodeSprites.ArrowDistance(w - 1f, h - 1f), 0f, "오른쪽 위 모서리 = 끝 바깥 (밖)");
            var e = ResearchNodeGraphic.ArrowExtent(ResearchTreeLayout.AutoCellSize);
            Assert.AreEqual(ResearchTreeLayout.AutoCellSize * ResearchNodeSprites.ArrowHalfWidth, e.x, Eps);
            Assert.Greater(ResearchNodeGraphic.ArrowTipDepth(ResearchTreeLayout.AutoCellSize), 0f);
        }

        // ---------------- 시나리오 ----------------

        /// <summary>
        /// 같은 정거장 (생산 · 생활 · 산업 둘씩 + 자동화 센터 + 정비 공창, 정비 자동화 완료)에 같은 마모 · 파손을 주고 240초 시계열 (매 초: 금속 · 모듈마다 내구도 · 최대 · 파손 · 자동 처리 수).
        /// ruleDone / repairDone = 정비 규칙 확장 · 자동 수리 연구를 마친 채로 시작, configure = 시작 전 규칙을 고침.
        /// </summary>
        private string Run(Action<AutomationSystem> configure, bool ruleDone, bool repairDone)
        {
            var sim = Sim(_expansion);
            sim.Research.SetLevel(_automation, 1);
            var modules = new List<ModuleInstance>();
            var kinds = new[] { _power, _life, _industry, _power, _life, _industry };
            for (int i = 0; i < kinds.Length; i++)
                modules.Add(Place(sim, kinds[i], i + 1));
            Place(sim, _center, kinds.Length + 1);
            Place(sim, _works, kinds.Length + 2);
            if (ruleDone)
                Done(sim, _ruleExpansion);
            if (repairDone)
                Done(sim, _autoRepair);
            configure?.Invoke(sim.AutomationRules);
            sim.Tick(0f); // 모든 판이 같은 0초 틱 (마친 연구의 효과가 들어오는 자리)
            var sb = new StringBuilder(64 * 1024);
            for (int t = 0; t < 240; t++)
            {
                if (t % 20 == 0)
                {
                    var m = modules[(t / 20) % modules.Count];
                    if (Has(sim, m))
                        sim.Durability.ApplyImpact(m, 26f + t % 7); // 모듈마다 돌아가며 마모 (두 번째에 기준 아래 → 정비 · 보호선 대기가 생김)
                }
                if (t == 30 || t == 130)
                {
                    var m = modules[t == 30 ? 1 : 4];
                    if (Has(sim, m))
                        sim.Damage.Damage(m); // 파손 (자동 수리가 돌면 결과가 달라질 자리)
                }
                if (t == 60)
                    sim.Resources.SetStock(ResourceType.Metal, 430f); // 보호선 (400) 근처
                sim.Tick(1f);
                sb.Append(t).Append(' ').Append(F(sim.Resources.GetStock(ResourceType.Metal)));
                foreach (var m in sim.Grid.Modules)
                {
                    if (sim.Durability.TryGetInfo(m, out var d))
                        sb.Append(' ').Append(F(d.Current)).Append('/').Append(F(d.Max));
                    if (sim.Damage.TryGetInfo(m, out var info))
                        sb.Append(info.IsRepairing ? "R" : info.IsQueued ? "Q" : "D");
                }
                var a = sim.Automation;
                sb.Append(" 정비 ").Append(a.AutoMaintainCount).Append(" 재건축 ").Append(a.AutoRebuildCount).Append(" 대기 ").Append(a.WaitingForReserve ? 1 : 0)
                  .Append(" 수리 ").Append(sim.AutomationRules.AutoRepair.Count).Append('\n');
            }
            Assert.IsNull(sim.Automation.ThresholdFor, "분류 규칙이 돌지 않음 = 고리 없음 (지금 코드 그대로)");
            Assert.AreEqual(0, sim.AutomationRules.AutoRepair.Count, "자동 수리가 돌지 않음");
            Assert.Greater(sim.Automation.AutoMaintainCount, 0, "정비가 실제로 일어남");
            return sb.ToString();
        }

        private static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

        private static bool Has(StationSimulation sim, ModuleInstance module)
        {
            foreach (var m in sim.Grid.Modules)
                if (m == module)
                    return true;
            return false;
        }

        // ---------------- 도우미 ----------------

        private ResearchAutomationRow Row(StationSimulation sim)
        {
            var row = new ResearchAutomationRow();
            row.Refresh(sim);
            return row;
        }

        /// <summary>그 연계 연구를 마친 상태로 (세이브 복원 칸 — 효과는 다음 틱에 들어옴).</summary>
        private static void Done(StationSimulation sim, LinkedResearchData linked)
            => sim.ResearchExpansion.Restore("{\"Researched\":[],\"LinkedDone\":[\"" + linked.name + "\"],\"Recipes\":[],\"LinkedProjects\":[]}", _ => null);

        private ResearchExpansionConfig Expansion(int reach, ModuleData hub)
        {
            var c = Create<ResearchExpansionConfig>();
            c.EditorSet(new List<RecipeResearchCost>
            {
                new RecipeResearchCost { StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 150) }, ResearchPoints = 1, PowerDemand = 0f, Duration = 30f },
            }, new List<LinkedResearchData> { _ruleExpansion, _autoRepair, _learning });
            c.EditorSetAutomation(reach, hub);
            return c;
        }

        private LinkedResearchData Linked(string file, string name, LinkedResearchKind kind, ModuleData module, string key, ResearchStat stat, float value)
        {
            var l = Create<LinkedResearchData>();
            l.name = file;
            l.EditorSet(name, ResearchCategory.Automation, module, new ResearchLevel
            {
                StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 10) },
                PowerDemand = 0f,
                Duration = 5f,
                Description = name,
                Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = stat, Value = value } },
            });
            bool experience = kind == LinkedResearchKind.Experience;
            l.EditorSetLinkKind(kind, experience ? key : "", 1, experience ? name + " 해 보기" : "", 1, false, 0); // 줄 1 = 정비 자동화 뒤, 구간 없음 (비용 = 에셋 값)
            return l;
        }

        private StationSimulationSettings Settings(ResearchExpansionConfig expansion, List<ResearchCategoryData> categories) => new StationSimulationSettings
        {
            Balance = _config,
            Grades = _grades,
            CoreModule = _core,
            Events = new List<GameEventData>(),
            Random01 = () => 0.5f,
            HazardRandom01 = () => 0.5f,
            ResearchCategories = categories,
            ResearchExpansion = expansion,
            CrateSeed = 1,
        };

        private StationSimulation Sim(ResearchExpansionConfig expansion)
            => new StationSimulation(Settings(expansion, new List<ResearchCategoryData> { _automation }));

        private static ModuleInstance Place(StationSimulation sim, ModuleData data, int x)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, new Vector3Int(x, 0, 0), 0, out var m), data.name);
            return m;
        }

        private ModuleData Module(string name, ModuleCategory category, bool removable = true, int researchSlots = 0)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
            so.FindProperty("_category").enumValueIndex = (int)category;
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
