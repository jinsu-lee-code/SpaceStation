using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Editor;
using SpaceStation.Simulation;
using SpaceStation.UI;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 연구 화면 ⑪-3 패드 연구 탭 (docs/DESIGN_research_screen.md 1-10 · ⑪-3 메모): 통합 연구 (다리) 줄 · 연계 연구 줄의 글 · 단추 · 밝기
    /// (<see cref="ResearchPadText"/>, 판정 = 새 화면 모델 <see cref="ResearchBridgeModel.FillBridge"/> · <see cref="ResearchLinkedBranch"/>), 시작 = 같은 명령 (<see cref="ResearchActions"/>),
    /// 판 고리가 연계 칸 · 다리를 숨기면 줄이 없음, 글에 줄표 · 빼기 기호 · 물결 등호 · U+00A0 없음. 공통 (main · tycoon).
    /// </summary>
    public class ResearchPadTests
    {
        private const float Eps = 1e-3f;
        private const int Mid = 2;

        private readonly List<Object> _created = new List<Object>();
        private readonly List<string> _texts = new List<string>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ResearchCategoryData _construction, _production, _energy, _maintenance;
        private ModuleData _core, _lab, _eco;
        private List<BridgeResearchData> _bridges;
        private LinkedResearchData _drill, _soon, _fix;

        [SetUp]
        public void SetUp()
        {
            _texts.Clear();
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 10;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 800), R(ResourceType.Metal, 900), R(ResourceType.Food, 800), R(ResourceType.Water, 800));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 1000), R(ResourceType.Metal, 1000), R(ResourceType.Food, 1000), R(ResourceType.Water, 1000));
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

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minPopulation").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minModules").intValue = 0;
            g.ApplyModifiedPropertiesWithoutUndo();

            _construction = Category("RC_TestConstruction", "건설", ResearchCategory.Construction);
            _production = Category("RC_TestProduction", "생산", ResearchCategory.Production);
            _energy = Category("RC_TestEnergy", "에너지", ResearchCategory.Energy);
            _maintenance = Category("RC_TestMaintenance", "유지보수", ResearchCategory.Maintenance);

            _bridges = BridgeResearchSetup.CreateInMemory(); // 메뉴가 굽는 것과 같은 7개 (저장하지 않음)
            _created.AddRange(_bridges);

            // 연계 셋 (유지보수): 체험형 (키 둘 · 구간 줄 Lv.3) · 준비 중 · 모듈 가동형 (줄 Lv.2 · 시험 생태 모듈)
            _drill = Create<LinkedResearchData>();
            _drill.name = "LR_TestDrill";
            _drill.EditorSet("사고 대응 훈련", ResearchCategory.Maintenance, null, new ResearchLevel
            {
                Description = "사고 예보",
                Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = ResearchStat.IncidentForecast, Value = 1f } },
            });
            _drill.EditorSetLinkKind(LinkedResearchKind.Experience, "test-a,test-b", 1, "시험 사고 둘 겪기", 0, false, Mid);
            _soon = Create<LinkedResearchData>();
            _soon.name = "LR_TestSoon";
            _soon.EditorSet("근접 방어", ResearchCategory.Maintenance, null, new ResearchLevel { Description = "준비 중 칸" });
            _soon.EditorSetLinkKind(LinkedResearchKind.Experience, "test-soon", 1, "드론 끄기", 0, true, Mid);
            _fix = Create<LinkedResearchData>();
            _fix.name = "LR_TestFix";
            _fix.EditorSet("자재 회수", ResearchCategory.Maintenance, _eco, new ResearchLevel
            {
                StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 50) },
                Duration = 20f,
                PowerDemand = 0f,
                Description = "생태 모듈이 자재를 돌려줌",
                Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = ResearchStat.ResidentLifeConsumption, Value = 0.9f } },
            });
            _fix.EditorSetLinkKind(LinkedResearchKind.Module, "", 1, "", 2, false, 0);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null)
                    Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- 통합 연구 (다리) ----------------

        [Test]
        public void BridgeRows_StateButtonBrightness_SameJudgmentAsSystem()
        {
            var sim = Sim(Config(), new List<ResearchCategoryData> { _construction, _production, _energy, _maintenance });
            var ex = sim.ResearchExpansion;
            var mining = Bridge("BR_RemoteMining"); // 건설 × 생산
            var node = new ResearchBridgeNode();
            ResearchBridgeModel.FillBridge(node, sim, mining);
            Assert.AreSame(mining, node.Bridge);
            Assert.AreEqual(ResearchCategory.Construction, node.Center, "가운데 = 분야 A");
            Assert.AreEqual(ResearchCategory.Production, node.Neighbor);
            Assert.AreEqual(0, node.Stage);
            Assert.AreEqual(ex.CanStart(mining), node.Next.Check, "판정 = 시스템 그대로");

            string title = Text(ResearchPadText.BridgeTitle(sim, node));
            StringAssert.Contains("원거리 채굴", title);
            StringAssert.Contains("건설 × 생산", title, "두 분야 = 데이터 이름");
            StringAssert.Contains("단계 0/2", title);
            string state = Text(ResearchPadText.BridgeState(node));
            StringAssert.Contains("1차 두 분야 모두 Lv.3 필요 (지금 0 · 0)", state, "레벨 전 = 까닭 + 지금 레벨 (새 화면 카드와 같은 까닭)");
            Assert.AreEqual("1차 시작", ResearchPadText.BridgeButton(node, out bool enabled));
            Assert.IsFalse(enabled, "못 하면 흐린 단추");
            Assert.AreEqual(ResearchPadText.DimAlpha, ResearchPadText.BridgeAlpha(node), Eps, "아직 = 흐린 줄 (색만으로 가르지 않음)");
            var nodes = new List<ResearchBridgeNode> { node };
            StringAssert.Contains("두 분야가 Lv.3에 닿으면 시작", Text(ResearchPadText.BridgeListSub(nodes, 1)));

            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            sim.Research.SetLevel(_construction, 3);
            sim.Research.SetLevel(_production, 3);
            ResearchBridgeModel.FillBridge(node, sim, mining);
            Assert.AreEqual(ExpansionStartResult.Ok, node.Next.Check);
            Assert.IsTrue(node.Next.CanStartNow);
            state = Text(ResearchPadText.BridgeState(node));
            StringAssert.Contains("1차 시작 가능", state);
            StringAssert.Contains($"전력 +{_construction.GetLevel(4).PowerDemand:0}", state, "비용 = 분야 A의 Lv.4 값");
            StringAssert.Contains(TimeText.Clock(_construction.GetLevel(4).Duration), state);
            Assert.AreEqual("1차 시작", ResearchPadText.BridgeButton(node, out enabled));
            Assert.IsTrue(enabled);
            Assert.AreEqual(1f, ResearchPadText.BridgeAlpha(node), Eps);
            StringAssert.Contains("시작 가능 1", Text(ResearchPadText.BridgeListSub(nodes, 1)));
            StringAssert.Contains("단계 0/2", Text(ResearchPadText.BridgeListTitle(nodes, 1)));
            StringAssert.Contains("1차:", Text(ResearchPadText.BridgeDetail(node)), "셋째 줄 = 다음 단계 효과 글");

            // 단추 = 새 화면과 같은 명령
            Assert.AreEqual(ExpansionStartResult.Ok, ResearchActions.StartBridge(sim, mining));
            ResearchBridgeModel.FillBridge(node, sim, mining);
            StringAssert.Contains("1차 연구 중 0%", Text(ResearchPadText.BridgeState(node)));
            Assert.AreEqual("취소", ResearchPadText.BridgeButton(node, out enabled));
            Assert.IsTrue(enabled);
            StringAssert.Contains("연구 중 1", Text(ResearchPadText.BridgeListSub(nodes, 1)));

            sim.Tick(_construction.GetLevel(4).Duration + 1f);
            Assert.AreEqual(1, ex.StageOf(mining));
            ResearchBridgeModel.FillBridge(node, sim, mining);
            StringAssert.Contains("단계 1/2", Text(ResearchPadText.BridgeTitle(sim, node)));
            StringAssert.Contains("2차 두 분야 모두 Lv.6 필요 (지금 3 · 3)", Text(ResearchPadText.BridgeState(node)));
            Assert.AreEqual("2차 시작", ResearchPadText.BridgeButton(node, out enabled));
            Assert.IsFalse(enabled);
            Assert.AreEqual(1f, ResearchPadText.BridgeAlpha(node), Eps, "마친 단계가 있으면 밝게");

            ex.SetStage(mining, 2);
            ResearchBridgeModel.FillBridge(node, sim, mining);
            StringAssert.Contains("모든 단계 완료", Text(ResearchPadText.BridgeState(node)));
            Assert.IsNull(ResearchPadText.BridgeButton(node, out _), "다 마치면 단추 없음");
            StringAssert.Contains("2차:", Text(ResearchPadText.BridgeDetail(node)), "다 마치면 마지막 단계 효과 글");
            StringAssert.Contains("모든 단계 완료", Text(ResearchPadText.BridgeListSub(nodes, 1)));

            // 판에 없는 분야의 다리 = 까닭 글 (시작 안 됨)
            var evac = Bridge("BR_EvacuationDrill"); // 방어 × 거주환경 (이 판에 없음)
            ResearchBridgeModel.FillBridge(node, sim, evac);
            StringAssert.Contains("1차 이 판에 없는 분야", Text(ResearchPadText.BridgeState(node)));
            Assert.AreEqual("1차 시작", ResearchPadText.BridgeButton(node, out enabled));
            Assert.IsFalse(enabled);

            // 연구 확장이 없는 판 = 빈자리 (줄 글 없음)
            var none = Sim(null, new List<ResearchCategoryData> { _construction, _production });
            ResearchBridgeModel.FillBridge(node, none, mining);
            Assert.IsTrue(node.IsEmpty);
            Assert.AreEqual("", ResearchPadText.BridgeState(node));
            Assert.IsNull(ResearchPadText.BridgeButton(node, out _));
            AssertCleanTexts();
        }

        // ---------------- 연계 연구 ----------------

        [Test]
        public void LinkedRows_StateExperienceButtons_ComingSoonAndModule()
        {
            var sim = Sim(Config(), new List<ResearchCategoryData> { _maintenance, _production });
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            var branch = new ResearchLinkedBranch();
            branch.Refresh(sim, ResearchCategory.Maintenance);
            Assert.AreEqual(3, branch.Count, "유지보수 연계 셋 (준비 중 포함)");
            Assert.AreEqual("연계 3", ResearchPadText.LinkedTab(branch));

            var drill = branch.Node(branch.IndexOf(_drill));
            string title = Text(ResearchPadText.LinkedTitle(drill));
            StringAssert.Contains("사고 대응 훈련", title);
            StringAssert.Contains("체험형 · Lv.3 줄", title, "체험형 표기 = 체험 (해 봄 X)");
            string state = Text(ResearchPadText.LinkedState(drill));
            StringAssert.Contains("이 분야 Lv.3 필요", state);
            StringAssert.Contains("체험 0/2", state, "체험 n/m");
            Assert.AreEqual("연구 시작", ResearchPadText.LinkedButton(drill, out bool enabled));
            Assert.IsFalse(enabled);
            Assert.AreEqual(ResearchPadText.DimAlpha, ResearchPadText.LinkedAlpha(drill.State), Eps);
            string detail = Text(ResearchPadText.LinkedDetail(drill));
            StringAssert.Contains("전력 +", detail, "셋째 줄 = 비용");
            StringAssert.Contains("체험: 시험 사고 둘 겪기", detail, "체험형 = 해 볼 일");

            sim.Experience.Mark("test-a");
            branch.Refresh(sim, ResearchCategory.Maintenance);
            StringAssert.Contains("체험 1/2", Text(ResearchPadText.LinkedState(drill)));

            sim.Research.SetLevel(_maintenance, 3);
            branch.Refresh(sim, ResearchCategory.Maintenance);
            Assert.AreEqual(LinkedNodeState.Startable, drill.State);
            state = Text(ResearchPadText.LinkedState(drill));
            StringAssert.Contains("시작 가능", state);
            StringAssert.Contains("체험 1/2", state);
            Assert.AreEqual("연구 시작", ResearchPadText.LinkedButton(drill, out enabled));
            Assert.IsTrue(enabled);
            Assert.AreEqual(1f, ResearchPadText.LinkedAlpha(drill.State), Eps);
            StringAssert.Contains("시작 1", ResearchPadText.LinkedTab(branch), "칸 단추에 지금 시작할 수 있는 수");

            // 단추 = 새 화면과 같은 명령
            Assert.AreEqual(ExpansionStartResult.Ok, ResearchActions.StartLinked(sim, _drill));
            branch.Refresh(sim, ResearchCategory.Maintenance);
            StringAssert.Contains("연구 중 0%", Text(ResearchPadText.LinkedState(drill)));
            Assert.AreEqual("취소", ResearchPadText.LinkedButton(drill, out enabled));
            Assert.IsTrue(enabled);
            StringAssert.Contains("사고 예보", Text(ResearchPadText.LinkedDetail(drill)), "연구 중 셋째 줄 = 효과 글");

            sim.Experience.Mark("test-b"); // 체험을 마치면 무료로 켜짐 (연구 중이던 비용은 돌려받음)
            branch.Refresh(sim, ResearchCategory.Maintenance);
            Assert.AreEqual(LinkedNodeState.Active, drill.State);
            state = Text(ResearchPadText.LinkedState(drill));
            StringAssert.Contains("켜짐", state);
            StringAssert.DoesNotContain("체험 2/2", state, "켜지면 체험 n/m은 뺌");
            Assert.IsNull(ResearchPadText.LinkedButton(drill, out _));

            var soon = branch.Node(branch.IndexOf(_soon));
            Assert.AreEqual(LinkedNodeState.ComingSoon, soon.State);
            StringAssert.Contains("준비 중", Text(ResearchPadText.LinkedState(soon)));
            Assert.IsNull(ResearchPadText.LinkedButton(soon, out _), "준비 중 = 단추 없음");
            Assert.AreEqual(ResearchPadText.ComingSoonAlpha, ResearchPadText.LinkedAlpha(soon.State), Eps);

            var fix = branch.Node(branch.IndexOf(_fix));
            Assert.AreEqual(LinkedNodeState.NeedsModule, fix.State, "줄 Lv.2 지남 · 모듈 없음");
            StringAssert.Contains("모듈 가동형 · Lv.2 줄", Text(ResearchPadText.LinkedTitle(fix)));
            StringAssert.Contains("가동 중일 때 연구 가능", Text(ResearchPadText.LinkedState(fix)));
            StringAssert.DoesNotContain("체험", ResearchPadText.LinkedState(fix), "모듈 가동형 = 체험 n/m 없음");
            StringAssert.Contains("생태 모듈이 자재를 돌려줌", Text(ResearchPadText.LinkedDetail(fix)), "모듈 가동형 셋째 줄 = 비용 + 효과 글");
            Assert.AreEqual(ResearchPadText.DimAlpha, ResearchPadText.LinkedAlpha(fix.State), Eps);
            Text(ResearchPadText.LinkedNote);
            Text(ResearchPadText.BridgeNote);
            AssertCleanTexts();
        }

        // ---------------- 판 고리 ----------------

        [Test]
        public void Gate_HidesLinked_AndBridgesWhereGateHasThatRule()
        {
            var sim = Sim(Config(), new List<ResearchCategoryData> { _construction, _production, _energy, _maintenance });
            var branch = new ResearchLinkedBranch();
            branch.Refresh(sim, ResearchCategory.Maintenance);
            Assert.AreEqual(3, branch.Count);
            Assert.AreEqual(_bridges.Count, sim.ResearchExpansion.Bridges.Count, "고리 없음 = 다리 목록 그대로 (패드 '통합 연구' 줄 보임)");

            sim.Research.Gate = new PadGate { Linked = false, Bridges = false };
            branch.Refresh(sim, ResearchCategory.Maintenance);
            Assert.AreEqual(0, branch.Count, "판 고리가 연계 칸을 숨김 = 패드 [연계] 칸 없음 (새 화면과 같은 모델)");
            Assert.AreEqual("연계 0", ResearchPadText.LinkedTab(branch));
            // 판 고리 다리 숨김 (main M-430 — 서사판)이 있는 판: 다리 목록이 비어 패드 '통합 연구' 줄도 숨음. 그 고리가 아직 없는 판 (tycoon)은 목록 그대로.
            bool gateHasBridges = typeof(IResearchGate).GetProperty("ShowBridges") != null;
            Assert.AreEqual(gateHasBridges ? 0 : _bridges.Count, sim.ResearchExpansion.Bridges.Count);
        }

        // ---------------- 도우미 ----------------

        /// <summary>판 고리 (연계 칸 · 다리 숨김만). ShowBridges는 인터페이스에 그 칸이 있는 판 (main)에서만 고리 몫 — 없는 판에선 그냥 속성.</summary>
        private sealed class PadGate : IResearchGate
        {
            public bool Linked = true, Bridges = true;
            public bool IsOpen => true;
            public string ClosedReason => "닫힘";
            public string Title => null;
            public string Status => null;
            public string BlockReason(ResearchCategoryData category, int level) => null;
            public void OnStarted(ResearchCategoryData category, int level) { }
            public IReadOnlyList<ResearchModifier> Modifiers(ResearchCategoryData category, int level, IReadOnlyList<ResearchModifier> defaults) => defaults;
            public string Note(ResearchCategoryData category, int level) => null;
            public bool ShowLinked => Linked;
            public bool ShowBridges => Bridges;
        }

        private string Text(string text)
        {
            _texts.Add(text ?? "");
            return text ?? "";
        }

        /// <summary>패드 글에 줄표 (U+2014 · U+2013) · 빼기 기호 (U+2212) · 물결 등호 (U+2248) · U+00A0 없음 (글꼴 · 사용자 규칙).</summary>
        private void AssertCleanTexts()
        {
            foreach (var t in _texts)
                foreach (char c in new[] { '—', '–', '−', '≈', ' ' })
                    Assert.AreEqual(-1, t.IndexOf(c), $"글에 U+{(int)c:X4}: {t}");
        }

        private BridgeResearchData Bridge(string file) => _bridges.Find(b => b.name == file);

        private ResearchExpansionConfig Config()
        {
            var c = Create<ResearchExpansionConfig>();
            c.EditorSet(new List<RecipeResearchCost>(), new List<LinkedResearchData> { _drill, _soon, _fix });
            c.EditorSetLinkedBrackets(new List<LinkedBracket>
            {
                new LinkedBracket
                {
                    Grade = Mid, Row = 3, PowerDemand = 4f, Duration = 30f,
                    StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 120) },
                },
            }, false);
            c.EditorSetBridges(new List<BridgeResearchData>(_bridges));
            return c;
        }

        private StationSimulation Sim(ResearchExpansionConfig expansion, List<ResearchCategoryData> categories) => new StationSimulation(new StationSimulationSettings
        {
            Balance = _config,
            Grades = _grades,
            CoreModule = _core,
            Events = new List<GameEventData>(),
            Random01 = () => 0.5f,
            HazardRandom01 = () => 0.5f,
            ResearchCategories = categories,
            Recipes = new List<RecipeData>(),
            ResearchExpansion = expansion,
        });

        private static ModuleInstance Place(StationSimulation sim, ModuleData data, Vector3Int at)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, at, 0, out var m));
            return m;
        }

        /// <summary>레벨 1 ~ 8 (레벨마다 다른 비용 · 시간 — 다리 비용 = 분야 A의 Lv.4 / Lv.7), 전력 0 = 전력 효율이 늘 100%.</summary>
        private ResearchCategoryData Category(string file, string name, ResearchCategory category)
        {
            var c = Create<ResearchCategoryData>();
            c.name = file;
            var levels = new List<ResearchLevel>();
            for (int i = 1; i <= 8; i++)
                levels.Add(new ResearchLevel { StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 10f * i) }, PowerDemand = 0f, Duration = 10f * i });
            c.EditorSet(category, name, "research", levels);
            return c;
        }

        private ModuleData Module(string name, int researchSlots)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = true;
            so.FindProperty("_displayName").stringValue = name.Replace("MD_Test", "시험 ");
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            so.FindProperty("_researchSlots").intValue = researchSlots;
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
