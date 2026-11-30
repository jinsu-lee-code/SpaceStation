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
    /// 연구 화면 ⑧ (docs/DESIGN_research_screen.md 2-3 · 2-4, 사용자 결정 2026-11-29 Q12) 공통 몫:
    /// 해 봄 기록 (키별 횟수 · 이벤트 · 세이브 왕복 · 옛 세이브 = 빈 기록) · 해 봄형 연계 연구 (기록이 있으면 무료 · 바로 + 알림, 레벨과 상관없이 /
    /// 없으면 줄 레벨 + 바깥 비용 (구간 표) + 시간 + 일반 연구소 슬롯 / 연구 중에 해 보면 끝나고 비용을 돌려받음 / 여러 키 = 모두) ·
    /// 준비 중 = 시작 불가 · 효과 없음 · 옛 에셋 (새 칸 없음) = 모듈 가동형 그대로 · 옛 세이브 · 줄 계산 · 가지 끊김 · 현장 수리 기록 · 시작 가능 수.
    /// 판 전용 데이터 (첫 묶음 에셋 8개)는 <c>LinkedResearchTycoonTests</c> (타이쿤판).
    /// </summary>
    public class ResearchExperienceTests
    {
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ResearchCategoryData _maintenance, _production;
        private ModuleData _core, _lab, _eco, _farm, _block;
        private RecipeData _ecoRecipe;
        private LinkedResearchData _manual, _drill, _soon, _loop;
        private ResearchExpansionConfig _expansion;

        private const int Mid = 2;
        private const float BracketMetal = 120f, BracketDuration = 30f;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 10;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 800), R(ResourceType.Metal, 900), R(ResourceType.Food, 800), R(ResourceType.Water, 800));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 1000), R(ResourceType.Metal, 1000), R(ResourceType.Food, 1000), R(ResourceType.Water, 1000));
            Fill(b.FindProperty("_consumptionPerResident"), R(ResourceType.Oxygen, 0.1f), R(ResourceType.Water, 0.1f));
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module("MD_TestCore", 0);
            var cso = new SerializedObject(_core);
            cso.FindProperty("_removable").boolValue = false;
            cso.FindProperty("_housingCapacity").intValue = 100;
            cso.ApplyModifiedPropertiesWithoutUndo();
            _lab = Module("MD_TestLab", 1);
            _eco = Module("MD_TestEco", 0);
            _farm = Module("MD_TestFarm", 0);
            _block = Module("MD_TestBlock", 0);

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minPopulation").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minModules").intValue = 0;
            g.ApplyModifiedPropertiesWithoutUndo();

            _maintenance = Category("RC_TestMaintenance", ResearchCategory.Maintenance);
            _production = Category("RC_TestProduction", ResearchCategory.Production);
            _ecoRecipe = Recipe("RC_TestEco", _eco, 1);

            _manual = Experience("LR_TestManual", "현장 교범", ResearchCategory.Maintenance, ExperienceKeys.FieldRepair, Mid, ResearchStat.RemoteFieldRepair);
            _drill = Experience("LR_TestDrill", "사고 대응 훈련", ResearchCategory.Maintenance,
                ExperienceKeys.Incident(IncidentKind.Leak) + "," + ExperienceKeys.Incident(IncidentKind.Fire), Mid, ResearchStat.IncidentForecast);
            _soon = Experience("LR_TestSoon", "근접 방어", ResearchCategory.Maintenance, ExperienceKeys.DroneOff, Mid, ResearchStat.ResidentComplaintCause);
            _soon.EditorSetLinkKind(LinkedResearchKind.Experience, ExperienceKeys.DroneOff, 1, "침입 드론 직접 끔", 0, true, Mid);

            _loop = Create<LinkedResearchData>(); // 옛 에셋처럼 새 칸을 정하지 않음 = 모듈 가동형 · 구간 없음 (비용은 에셋 값)
            _loop.name = "LR_TestLoop";
            _loop.EditorSet("폐쇄 순환", ResearchCategory.Production, _eco, new ResearchLevel
            {
                StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 100) },
                Duration = 20f,
                PowerDemand = 0f,
                Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = ResearchStat.ResidentLifeConsumption, Value = 0.9f } },
            });

            _expansion = Config(false);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null)
                    Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- 해 봄 기록 ----------------

        [Test]
        public void ExperienceLog_MarkCount_EventAndSaveRoundTrip()
        {
            var sim = Sim(_expansion);
            var log = sim.Experience;
            Assert.IsNotNull(log, "기록은 늘 있음");
            Assert.AreSame(log, sim.GetSystem(ExperienceLog.SystemKey));
            Assert.AreEqual(0, log.Count(ExperienceKeys.FieldRepair));
            Assert.IsNull(log.Capture(_ => -1), "기록이 없으면 저장 칸 없음 (전과 같음)");

            var events = new List<string>();
            log.Marked += (key, count) => events.Add($"{key}={count}");
            log.Mark("a-key");
            log.Mark("a-key");
            log.Mark("b-key", 3);
            log.Mark("", 1);
            log.Mark("c-key", 0);
            log.Mark(null);
            Assert.AreEqual(2, log.Count("a-key"));
            Assert.AreEqual(3, log.Count("b-key"));
            Assert.AreEqual(0, log.Count("c-key"), "0번은 무시");
            CollectionAssert.AreEqual(new[] { "a-key=1", "a-key=2", "b-key=3" }, events);
            Assert.AreEqual("incident:leak", ExperienceKeys.Incident(IncidentKind.Leak));
            Assert.AreEqual("game:starfall", ExperienceKeys.Game("starfall"));

            // 세이브 왕복 (전체 세이브 틀)
            var state = StationStateSerializer.Capture(sim);
            bool found = false;
            foreach (var s in state.Systems)
                found |= s.Key == ExperienceLog.SystemKey;
            Assert.IsTrue(found, "기록이 있으면 저장 칸 experience");
            var json = JsonUtility.ToJson(state);
            var copy = Sim(_expansion);
            Assert.AreEqual(0, StationStateSerializer.Restore(copy, JsonUtility.FromJson<StationState>(json)), "빠진 항목 없음");
            Assert.AreEqual(2, copy.Experience.Count("a-key"));
            Assert.AreEqual(3, copy.Experience.Count("b-key"));

            // 옛 세이브 (experience 칸 없음) = 빈 기록
            var old = JsonUtility.FromJson<StationState>(json);
            old.Systems.RemoveAll(s => s.Key == ExperienceLog.SystemKey);
            var oldSim = Sim(_expansion);
            Assert.DoesNotThrow(() => StationStateSerializer.Restore(oldSim, old));
            Assert.AreEqual(0, oldSim.Experience.Count("a-key"));
            Assert.AreEqual(0, oldSim.Experience.Counts.Count);
        }

        // ---------------- 해 봄형 연계 연구 ----------------

        [Test]
        public void Experience_Recorded_TurnsOnFreeAndInstant_WithNotice_RegardlessOfLevel()
        {
            var sim = Sim(_expansion);
            var ex = sim.ResearchExpansion;
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            var reports = new List<string>();
            sim.EffectReported += (m, _) => reports.Add(m);
            var byExperience = new List<LinkedResearchData>();
            ex.LinkedByExperience += l => byExperience.Add(l);
            float metal = sim.Resources.GetStock(ResourceType.Metal);
            Assert.AreEqual(0, sim.Research.GetLevel(_maintenance), "분야 Lv.0 (줄 Lv.3 전)");
            Assert.AreEqual(LinkedState.LevelTooLow, ex.StateOf(_manual));

            sim.Experience.Mark(ExperienceKeys.FieldRepair); // 내부에서 현장 수리 1회
            Assert.IsTrue(ex.IsDone(_manual), "기록이 늘면 바로 켜짐 (틱을 기다리지 않음)");
            Assert.IsTrue(ex.IsActive(_manual), "해 봄형 = 모듈 없이 늘 켜짐");
            Assert.AreEqual(LinkedState.Active, ex.StateOf(_manual));
            Assert.IsNull(ex.ProjectOf(_manual));
            Assert.AreEqual(metal, sim.Resources.GetStock(ResourceType.Metal), 1e-3f, "무료");
            Assert.IsTrue(sim.Research.HasFreeSlot, "연구소 슬롯을 쓰지 않음");
            Assert.AreEqual(1f, sim.Effects.Get(ResearchStat.RemoteFieldRepair, 0f), 1e-4f, "효과 값이 연계 층에 들어감");
            Assert.That(reports, Has.Some.Contains("체험 완료: 현장 교범 켜짐"), "알림");
            CollectionAssert.AreEqual(new[] { _manual }, byExperience);
            Assert.AreEqual(ExpansionStartResult.AlreadyDone, ex.CanStart(_manual));

            sim.Tick(1f);
            Assert.IsTrue(ex.IsActive(_manual), "틱이 지나도 그대로");
            Assert.IsFalse(ex.IsDone(_drill), "다른 키의 연구는 그대로");
        }

        [Test]
        public void Experience_NotRecorded_NeedsRowLevel_PaysBracketCostTimeAndGeneralSlot()
        {
            var sim = Sim(_expansion);
            var ex = sim.ResearchExpansion;
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            Assert.AreEqual(3, ex.RowOf(_manual), "해 봄형 줄 = 구간 (중형) 줄");
            sim.Research.SetLevel(_maintenance, 2);
            Assert.AreEqual(ExpansionStartResult.LevelTooLow, ex.CanStart(_manual), "그 분야가 줄 레벨 전");
            sim.Research.SetLevel(_maintenance, 3);
            Assert.AreEqual(ExpansionStartResult.Ok, ex.CanStart(_manual));
            Assert.AreEqual(LinkedState.Startable, ex.StateOf(_manual));
            Assert.AreEqual(BracketMetal, Amount(ex.StartCost(_manual), ResourceType.Metal), 1e-4f, "바깥 비용 = 구간 표");
            Assert.AreEqual(BracketDuration, ex.DurationOf(_manual), 1e-4f);

            float metal = sim.Resources.GetStock(ResourceType.Metal);
            float oxygen = sim.Resources.GetStock(ResourceType.Oxygen);
            Assert.AreEqual(ExpansionStartResult.Ok, ex.TryStart(_manual));
            Assert.AreEqual(metal - BracketMetal, sim.Resources.GetStock(ResourceType.Metal), 0.5f);
            Assert.Less(sim.Resources.GetStock(ResourceType.Oxygen), oxygen - 59f, "산소 60");
            Assert.IsFalse(sim.Research.HasFreeSlot, "일반 연구소 슬롯을 씀");
            Assert.AreEqual(1, sim.Research.ReservedSlots);
            Assert.AreEqual(ExpansionStartResult.NoFreeSlot, ex.CanStart(_drill), "슬롯 1 = 하나씩");
            Assert.AreEqual(LinkedState.Blocked, ex.StateOf(_drill), "조건은 됐지만 지금 못 함");

            sim.Tick(BracketDuration - 2f);
            Assert.IsFalse(ex.IsDone(_manual), "시간이 걸림");
            Assert.AreEqual(LinkedState.Researching, ex.StateOf(_manual));
            sim.Tick(3f);
            Assert.IsTrue(ex.IsDone(_manual));
            Assert.IsTrue(ex.IsActive(_manual), "켜지면 늘 켜짐");
            Assert.IsTrue(sim.Research.HasFreeSlot);
        }

        [Test]
        public void Experience_MarkedWhileResearching_FinishesAndRefundsStartCost()
        {
            var sim = Sim(_expansion);
            var ex = sim.ResearchExpansion;
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            sim.Research.SetLevel(_maintenance, 3);
            float metal = sim.Resources.GetStock(ResourceType.Metal);
            var reports = new List<string>();
            sim.EffectReported += (m, _) => reports.Add(m);
            Assert.AreEqual(ExpansionStartResult.Ok, ex.TryStart(_manual));
            sim.Tick(10f);
            Assert.Greater(ex.ProjectOf(_manual).Progress, 0.2f);

            sim.Experience.Mark(ExperienceKeys.FieldRepair);
            Assert.IsTrue(ex.IsDone(_manual), "해 보면 진행 중이던 연구가 끝남");
            Assert.IsNull(ex.ProjectOf(_manual));
            Assert.AreEqual(metal, sim.Resources.GetStock(ResourceType.Metal), 0.5f, "시작 비용을 돌려받음");
            Assert.AreEqual(0, sim.Research.ReservedSlots, "슬롯이 풀림");
            Assert.IsTrue(sim.Research.HasFreeSlot);
            Assert.That(reports, Has.Some.Contains("돌려받음"));
        }

        [Test]
        public void Experience_MultiKey_NeedsEveryKind_ProgressCountsEach()
        {
            var sim = Sim(_expansion);
            var ex = sim.ResearchExpansion;
            ex.ExperienceProgress(_drill, out int have, out int need);
            Assert.AreEqual(0, have);
            Assert.AreEqual(2, need, "키 둘 × 1회");
            sim.Experience.Mark(ExperienceKeys.Incident(IncidentKind.Leak));
            sim.Experience.Mark(ExperienceKeys.Incident(IncidentKind.Leak));
            ex.ExperienceProgress(_drill, out have, out need);
            Assert.AreEqual(1, have, "같은 종류를 두 번 해도 그 키 몫은 1");
            Assert.IsFalse(ex.IsDone(_drill));
            sim.Experience.Mark(ExperienceKeys.Incident(IncidentKind.Fire));
            ex.ExperienceProgress(_drill, out have, out need);
            Assert.AreEqual(2, have);
            Assert.IsTrue(ex.IsDone(_drill), "모든 종류를 해 봄 = 켜짐");

            ex.ExperienceProgress(_loop, out have, out need);
            Assert.AreEqual(0, need, "모듈 가동형은 해 봄 진행 없음");
        }

        [Test]
        public void ComingSoon_CannotStart_NoEffect_EvenWithRecord()
        {
            var sim = Sim(_expansion);
            var ex = sim.ResearchExpansion;
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            sim.Research.SetLevel(_maintenance, 8);
            Assert.AreEqual(ExpansionStartResult.ComingSoon, ex.CanStart(_soon));
            Assert.AreEqual(ExpansionStartResult.ComingSoon, ex.TryStart(_soon));
            Assert.AreEqual(LinkedState.ComingSoon, ex.StateOf(_soon));
            sim.Experience.Mark(ExperienceKeys.DroneOff);
            sim.Tick(1f);
            Assert.IsFalse(ex.IsDone(_soon), "준비 중은 해 봐도 켜지지 않음");
            Assert.IsFalse(ex.IsActive(_soon));
            Assert.AreEqual(0f, sim.Effects.Get(ResearchStat.ResidentComplaintCause, 0f), 1e-4f, "효과 없음");

            int expected = 0;
            foreach (var c in sim.Research.Categories)
                if (sim.CanStartResearch(c) == ResearchStartResult.Ok)
                    expected++;
            foreach (var l in ex.Linked)
                if (ex.CanStart(l) == ExpansionStartResult.Ok)
                    expected++;
            Assert.AreEqual(expected, ResearchStartable.Count(sim), "시작 가능 수 = 판정과 같음 (준비 중 · 레벨 전은 빼고)");
        }

        [Test]
        public void ExperienceWaitsForRow_Option_WaitsUntilLevelThenTurnsOn()
        {
            var sim = Sim(Config(true));
            var ex = sim.ResearchExpansion;
            sim.Experience.Mark(ExperienceKeys.FieldRepair);
            Assert.IsFalse(ex.IsDone(_manual), "설정 켬 = 줄 레벨까지 기다림");
            sim.Research.SetLevel(_maintenance, 3);
            sim.Tick(0.1f);
            Assert.IsTrue(ex.IsDone(_manual), "닿는 틱에 켜짐 (무료)");
        }

        // ---------------- 옛 에셋 · 옛 세이브 · 모듈 가동형 ----------------

        [Test]
        public void OldAsset_DefaultsToModuleKind_ModuleLinkedWorksAsBefore_OldSaveLoads()
        {
            var plain = Create<LinkedResearchData>();
            Assert.AreEqual(LinkedResearchKind.Module, plain.Kind, "새 칸이 없는 옛 에셋 = 모듈 가동형");
            Assert.IsFalse(plain.IsExperience);
            Assert.AreEqual(1, plain.ExperienceCount);
            Assert.AreEqual(0, plain.Row);
            Assert.AreEqual(0, plain.Bracket);
            Assert.IsFalse(plain.ComingSoon);
            Assert.AreEqual(0, plain.ExperienceKeyList.Count);

            var sim = Sim(_expansion);
            var ex = sim.ResearchExpansion;
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            Assert.AreEqual(ExpansionStartResult.ModuleMissing, ex.CanStart(_loop));
            Assert.AreEqual(LinkedState.NeedsModule, ex.StateOf(_loop));
            var eco = Place(sim, _eco, new Vector3Int(1, 0, 0));
            Assert.AreEqual(100f, Amount(ex.StartCost(_loop), ResourceType.Metal), 1e-4f, "구간 없음 = 에셋 값 그대로");
            Assert.AreEqual(20f, ex.DurationOf(_loop), 1e-4f);
            float metal = sim.Resources.GetStock(ResourceType.Metal);
            Assert.AreEqual(ExpansionStartResult.Ok, ex.TryStart(_loop));
            Assert.AreEqual(metal - 100f, sim.Resources.GetStock(ResourceType.Metal), 0.5f);
            sim.Tick(21f);
            Assert.IsTrue(ex.IsActive(_loop));
            Assert.AreEqual(0.9f, sim.Effects.ResidentLifeConsumption, 1e-4f);
            Assert.IsTrue(sim.TryRemove(eco));
            sim.Tick(0.1f);
            Assert.AreEqual(LinkedState.Inactive, ex.StateOf(_loop), "모듈을 잃으면 효과 꺼짐 (지금 그대로)");
            Assert.AreEqual(1f, sim.Effects.ResidentLifeConsumption, 1e-4f);

            // 옛 세이브 (⑧ 전 칸만) — 그대로 읽힘
            var loaded = Sim(_expansion);
            Assert.DoesNotThrow(() => loaded.ResearchExpansion.Restore(
                "{\"Researched\":[],\"LinkedDone\":[\"LR_TestLoop\"],\"Recipes\":[],\"LinkedProjects\":[{\"Name\":\"LR_TestManual\",\"Progress\":0.5}]}", _ => null));
            Assert.IsTrue(loaded.ResearchExpansion.IsDone(_loop));
            Assert.AreEqual(0.5f, loaded.ResearchExpansion.ProjectOf(_manual).Progress, 1e-3f, "해 봄형 진행도 같은 칸으로 저장 · 복원");
            Assert.AreEqual(BracketDuration, loaded.ResearchExpansion.ProjectOf(_manual).Duration, 1e-4f, "시간 = 구간 표");
        }

        [Test]
        public void ExperienceDone_SaveRoundTrip_StaysOn()
        {
            var sim = Sim(_expansion);
            sim.Experience.Mark(ExperienceKeys.FieldRepair);
            Assert.IsTrue(sim.ResearchExpansion.IsDone(_manual));
            var json = JsonUtility.ToJson(StationStateSerializer.Capture(sim));
            var copy = Sim(_expansion);
            Assert.AreEqual(0, StationStateSerializer.Restore(copy, JsonUtility.FromJson<StationState>(json)));
            Assert.IsTrue(copy.ResearchExpansion.IsDone(_manual));
            Assert.IsTrue(copy.ResearchExpansion.IsActive(_manual));
            Assert.AreEqual(1, copy.Experience.Count(ExperienceKeys.FieldRepair));
            Assert.AreEqual(1f, copy.Effects.Get(ResearchStat.RemoteFieldRepair, 0f), 1e-4f, "불러와도 효과 켜짐");
        }

        // ---------------- 줄 ----------------

        [Test]
        public void RowOf_ModuleRecipeRevealLevel_ExperienceBracketRow_ExplicitRowWins()
        {
            var sim = Sim(_expansion);
            var ex = sim.ResearchExpansion;
            Assert.AreSame(_ecoRecipe, ex.RecipeFor(_eco));
            Assert.AreEqual(ex.RevealLevel(_ecoRecipe), ex.RowOf(_loop), "모듈 가동형 = 그 모듈 레시피의 공개 레벨");
            Assert.AreEqual(5, ex.RowOf(_loop), "설정 공개 오프셋 4 + 1단계");
            Assert.AreEqual(3, ex.RowOf(_manual), "해 봄형 = 구간 줄 (중형 Lv.3)");

            var noBracket = Experience("LR_TestNoBracket", "구간 없음", ResearchCategory.Maintenance, "x", 0, ResearchStat.RemoteFieldRepair);
            Assert.AreEqual(1, ex.RowOf(noBracket), "구간이 없으면 1");
            var fixedRow = Experience("LR_TestRow", "정한 줄", ResearchCategory.Maintenance, "x", Mid, ResearchStat.RemoteFieldRepair);
            fixedRow.EditorSetLinkKind(LinkedResearchKind.Experience, "x", 1, "", 6, false, Mid);
            Assert.AreEqual(6, ex.RowOf(fixedRow), "에셋에 정한 줄이 먼저");
            var orphan = Create<LinkedResearchData>();
            orphan.EditorSet("레시피 없는 모듈", ResearchCategory.Production, _farm, new ResearchLevel());
            orphan.EditorSetLinkKind(LinkedResearchKind.Module, "", 1, "", 0, false, Mid);
            Assert.AreEqual(3, ex.RowOf(orphan), "모듈 레시피가 없으면 구간 줄");
        }

        // ---------------- 기록 고리 ----------------

        [Test]
        public void BranchCut_CountsOncePerCut_NotOnPlaceOrReconnect()
        {
            var sim = Sim(_expansion);
            var a = Place(sim, _block, new Vector3Int(1, 0, 0));
            Place(sim, _block, new Vector3Int(2, 0, 0));
            sim.Tick(1f);
            Assert.AreEqual(0, sim.Experience.Count(ExperienceKeys.BranchCut), "놓기만 하면 없음");
            Assert.IsTrue(sim.Grid.Remove(a)); // 가운데를 뺌 → 바깥 모듈이 끊김 (파괴 · 철거와 같은 길)
            sim.Tick(1f);
            Assert.AreEqual(1, sim.Experience.Count(ExperienceKeys.BranchCut), "가동 중이던 모듈이 끊김 = 1");
            sim.Tick(1f);
            Assert.AreEqual(1, sim.Experience.Count(ExperienceKeys.BranchCut), "끊긴 채로는 더 세지 않음");
            Place(sim, _block, new Vector3Int(1, 0, 0)); // 다시 이음
            sim.Tick(1f);
            Assert.AreEqual(1, sim.Experience.Count(ExperienceKeys.BranchCut), "다시 이어도 그대로");
        }

        [Test]
        public void FieldRepair_MarksExperience_TurnsOnLinked()
        {
            var sim = Sim(_expansion);
            var a = Place(sim, _block, new Vector3Int(1, 0, 0));
            sim.Tick(0.1f);
            sim.Damage.Damage(a);
            Assert.AreEqual(RepairResult.Completed, sim.TryFieldRepair(a));
            Assert.AreEqual(1, sim.Experience.Count(ExperienceKeys.FieldRepair), "현장 긴급 수리 완료 = 1");
            Assert.IsTrue(sim.ResearchExpansion.IsDone(_manual), "현장 수리 1회 → 현장 교범 켜짐");
            Assert.AreEqual(RepairResult.NotDamaged, sim.TryFieldRepair(a));
            Assert.AreEqual(1, sim.Experience.Count(ExperienceKeys.FieldRepair), "못 한 수리는 세지 않음");
        }

        // ---------------- 도우미 ----------------

        private ResearchExpansionConfig Config(bool waitsForRow)
        {
            var c = Create<ResearchExpansionConfig>();
            c.EditorSet(new List<RecipeResearchCost>
            {
                new RecipeResearchCost { StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 150) }, ResearchPoints = 1, PowerDemand = 0f, Duration = 30f },
            }, new List<LinkedResearchData> { _loop, _manual, _drill, _soon });
            c.EditorSetLinkedBrackets(new List<LinkedBracket>
            {
                new LinkedBracket
                {
                    Grade = Mid, Row = 3, PowerDemand = 0f, Duration = BracketDuration,
                    StartCost = new List<ResourceAmount> { R(ResourceType.Oxygen, 60), R(ResourceType.Water, 60), R(ResourceType.Metal, BracketMetal) },
                },
            }, waitsForRow);
            return c;
        }

        private LinkedResearchData Experience(string file, string name, ResearchCategory category, string key, int bracket, ResearchStat stat)
        {
            var l = Create<LinkedResearchData>();
            l.name = file;
            l.EditorSet(name, category, null, new ResearchLevel
            {
                Description = name,
                Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = stat, Value = 1f } },
            });
            l.EditorSetLinkKind(LinkedResearchKind.Experience, key, 1, name + " 해 보기", 0, false, bracket);
            return l;
        }

        private StationSimulation Sim(ResearchExpansionConfig expansion) => new StationSimulation(new StationSimulationSettings
        {
            Balance = _config,
            Grades = _grades,
            CoreModule = _core,
            Events = new List<GameEventData>(),
            Random01 = () => 0.5f,
            HazardRandom01 = () => 0.5f,
            ResearchCategories = new List<ResearchCategoryData> { _maintenance, _production },
            Recipes = new List<RecipeData> { _ecoRecipe },
            ResearchExpansion = expansion,
        });

        private static ModuleInstance Place(StationSimulation sim, ModuleData data, Vector3Int at)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, at, 0, out var m));
            return m;
        }

        /// <summary>레벨 1 ~ 8 (비용 작게 · 전력 0 = 전력 효율이 늘 100%).</summary>
        private ResearchCategoryData Category(string name, ResearchCategory category)
        {
            var c = Create<ResearchCategoryData>();
            c.name = name;
            var levels = new List<ResearchLevel>();
            for (int i = 1; i <= 8; i++)
                levels.Add(new ResearchLevel { StartCost = new List<ResourceAmount> { R(ResourceType.Metal, i) }, PowerDemand = 0f, Duration = 10f });
            c.EditorSet(category, name, "research", levels);
            return c;
        }

        private ModuleData Module(string name, int researchSlots)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = true;
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            so.FindProperty("_researchSlots").intValue = researchSlots;
            so.ApplyModifiedPropertiesWithoutUndo();
            return m;
        }

        private RecipeData Recipe(string name, ModuleData result, int stage)
        {
            var r = Create<RecipeData>();
            r.name = name;
            var so = new SerializedObject(r);
            so.FindProperty("_result").objectReferenceValue = result;
            var ing = so.FindProperty("_ingredients");
            ing.arraySize = 1;
            ing.GetArrayElementAtIndex(0).FindPropertyRelative("Module").objectReferenceValue = _farm;
            ing.GetArrayElementAtIndex(0).FindPropertyRelative("Count").intValue = 1;
            so.FindProperty("_stage").intValue = stage;
            so.FindProperty("_unlockGrade").intValue = 0;
            so.FindProperty("_unlockedByDefault").boolValue = false;
            var cat = so.FindProperty("_researchCategory");
            cat.enumValueIndex = System.Array.IndexOf(cat.enumNames, "Production");
            so.ApplyModifiedPropertiesWithoutUndo();
            return r;
        }

        private static float Amount(IReadOnlyList<ResourceAmount> cost, ResourceType type)
        {
            float sum = 0f;
            foreach (var a in cost)
                if (a.Type == type)
                    sum += a.Amount;
            return sum;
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
