using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Editor;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 연구 화면 ① 데이터 틀 (docs/DESIGN_research_screen.md 2-1 · 2-2 · 2-7 · 2-8):
    /// 정팔면체 (이웃 4 · 마주 보는 쌍 · 지구본 배치 · 옮겼다 돌아오면 제자리) · 다리 정의 7 (이웃 쌍만 · 단계 규칙) ·
    /// 다리 조건 (둘 다 Lv.3 전엔 못 시작 · 2차는 1차 뒤 + Lv.6) · 비용 = Lv.4 / Lv.7 값 · 일반 연구소 슬롯 · 다리 효과 층 · 세이브 왕복 · 옛 세이브 · ResearchStat 끝에만 덧붙임.
    /// ② 후속 (2026-11-29): [관리] 연구 칸 숫자 배지 = 지금 시작할 수 있는 연구 수 (<see cref="ResearchStartable"/>: 슬롯 꽉 참 = 0 · 다음 레벨 + 다리 · 진행 중은 뺌).
    /// </summary>
    public class ResearchBridgeTests
    {
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ResearchCategoryData _construction, _production, _defense;
        private ModuleData _core, _lab, _lab2;
        private List<BridgeResearchData> _bridges;
        private ResearchExpansionConfig _expansion;

        private static ResearchOctahedron O => ResearchOctahedron.Default;

        [SetUp]
        public void SetUp()
        {
            _config = Balance(60f, 20f);

            _core = Module("MD_TestCore", 0);
            var cso = new SerializedObject(_core);
            cso.FindProperty("_removable").boolValue = false;
            cso.FindProperty("_housingCapacity").intValue = 100;
            cso.ApplyModifiedPropertiesWithoutUndo();
            _lab = Module("MD_TestLab", 1);
            _lab2 = Module("MD_TestLab2", 2);

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minPopulation").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minModules").intValue = 0;
            g.ApplyModifiedPropertiesWithoutUndo();

            _construction = Category("RC_TestConstruction", ResearchCategory.Construction);
            _production = Category("RC_TestProduction", ResearchCategory.Production);
            _defense = Category("RC_TestDefense", ResearchCategory.Defense);

            _bridges = BridgeResearchSetup.CreateInMemory(); // 메뉴가 굽는 것과 같은 7개 (저장하지 않음)
            _created.AddRange(_bridges);
            _expansion = Create<ResearchExpansionConfig>();
            _expansion.EditorSet(new List<RecipeResearchCost>(), new List<LinkedResearchData>());
            _expansion.EditorSetBridges(new List<BridgeResearchData>(_bridges));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null)
                    Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- 정팔면체 ----------------

        [Test]
        public void Octahedron_FourNeighborsEach_OppositeNeverNeighbor()
        {
            Assert.AreEqual(6, O.Fields.Count);
            Assert.IsFalse(O.Contains(ResearchCategory.Automation), "자동화는 정팔면체 밖 (자동화 줄)");
            foreach (var c in O.Fields)
            {
                var n = O.Neighbors(c);
                Assert.AreEqual(4, n.Length, c.ToString());
                CollectionAssert.AllItemsAreUnique(n);
                CollectionAssert.DoesNotContain(n, c);
                CollectionAssert.DoesNotContain(n, O.Opposite(c), $"{c}의 정반대는 이웃이 아님");
                Assert.AreEqual(c, O.Opposite(O.Opposite(c)));
                foreach (var x in n)
                    Assert.IsTrue(O.AreNeighbors(c, x) && O.AreNeighbors(x, c), $"{c} · {x}");
            }
            Assert.AreEqual(12, O.NeighborPairs.Count, "다리 자리 12 = 정반대가 아닌 쌍");
            foreach (var (a, b) in O.NeighborPairs)
                Assert.IsTrue(O.AreNeighbors(a, b));
        }

        [Test]
        public void Octahedron_OppositePairs_AreDecidedAxes()
        {
            Assert.AreEqual(ResearchCategory.Defense, O.Opposite(ResearchCategory.Production), "생산 ↔ 방어");
            Assert.AreEqual(ResearchCategory.Habitation, O.Opposite(ResearchCategory.Energy), "에너지 ↔ 거주환경");
            Assert.AreEqual(ResearchCategory.Maintenance, O.Opposite(ResearchCategory.Construction), "건설 ↔ 유지보수");
            Assert.IsTrue(O.AreOpposite(ResearchCategory.Maintenance, ResearchCategory.Construction));
            Assert.IsFalse(O.AreNeighbors(ResearchCategory.Production, ResearchCategory.Defense));
            Assert.IsFalse(O.AreNeighbors(ResearchCategory.Production, ResearchCategory.Production));

            // 모형 방향: 2-1 표 그대로, 정반대 = 반대 방향
            Assert.AreEqual(Vector3Int.up, O.Direction(ResearchCategory.Construction));
            Assert.AreEqual(Vector3Int.down, O.Direction(ResearchCategory.Maintenance));
            Assert.AreEqual(new Vector3Int(0, 0, 1), O.Direction(ResearchCategory.Production));
            Assert.AreEqual(new Vector3Int(-1, 0, 0), O.Direction(ResearchCategory.Habitation));
            Assert.AreEqual(new Vector3Int(0, 0, -1), O.Direction(ResearchCategory.Defense));
            Assert.AreEqual(new Vector3Int(1, 0, 0), O.Direction(ResearchCategory.Energy));
            foreach (var c in O.Fields)
                Assert.AreEqual(Vector3Int.zero, O.Direction(c) + O.Direction(O.Opposite(c)), c.ToString());
        }

        [Test]
        public void Octahedron_GlobeLayout_MatchesDesignTable()
        {
            var C = ResearchCategory.Construction;
            var M = ResearchCategory.Maintenance;
            var P = ResearchCategory.Production;
            var H = ResearchCategory.Habitation;
            var D = ResearchCategory.Defense;
            var E = ResearchCategory.Energy;
            // 2-1 "상하좌우 자리 규칙" 표
            AssertLayout(O.Layout(P), P, C, M, E, H);
            AssertLayout(O.Layout(H), H, C, M, P, D);
            AssertLayout(O.Layout(D), D, C, M, H, E);
            AssertLayout(O.Layout(E), E, C, M, D, P);
            AssertLayout(O.Layout(C, P), C, D, P, E, H); // 생산에서 들어온 건설: 위 방어 · 아래 생산
            AssertLayout(O.Layout(M, P), M, P, D, E, H); // 생산에서 들어온 유지보수: 위 생산 · 아래 방어
            Assert.AreEqual(O.Layout(C, P), O.Layout(C), "처음 열 때 극 = 생산에서 들어온 것");
            Assert.AreEqual(O.Layout(M, P), O.Layout(M));

            // 어떤 배치든 상하좌우 = 이웃 넷, 정반대는 보이지 않음
            foreach (var center in O.Fields)
            {
                foreach (var via in O.Ring)
                {
                    var l = O.Layout(center, via);
                    var shown = new[] { l.Up, l.Down, l.Left, l.Right };
                    CollectionAssert.AreEquivalent(O.Neighbors(center), shown, l.ToString());
                    Assert.IsFalse(l.TryFind(O.Opposite(center), out _), "정반대 분야는 상하좌우에 없음");
                }
            }
        }

        [Test]
        public void Octahedron_StepAndBack_ReturnsSameLayout()
        {
            foreach (var c in O.Ring)
            {
                var start = O.Layout(c);
                Assert.AreEqual(start, O.Step(O.Step(start, ResearchScreenSide.Right), ResearchScreenSide.Left), $"{c} 오른쪽 → 왼쪽");
                Assert.AreEqual(start, O.Step(O.Step(start, ResearchScreenSide.Left), ResearchScreenSide.Right), $"{c} 왼쪽 → 오른쪽");
                Assert.AreEqual(start, O.Step(O.Step(start, ResearchScreenSide.Up), ResearchScreenSide.Down), $"{c} 위 → 아래");
                Assert.AreEqual(start, O.Step(O.Step(start, ResearchScreenSide.Down), ResearchScreenSide.Up), $"{c} 아래 → 위");
                var loop = start;
                for (int i = 0; i < 4; i++)
                    loop = O.Step(loop, ResearchScreenSide.Right);
                Assert.AreEqual(start, loop, $"{c} 오른쪽 네 번 = 한 바퀴");

                var up = O.Step(start, ResearchScreenSide.Up);
                Assert.AreEqual(ResearchCategory.Construction, up.Center, "위 = 늘 건설");
                Assert.AreEqual(c, up.Via);
                Assert.AreEqual(c, up.Down, "들어온 분야가 가까운 쪽 (건설에선 아래)");
                var down = O.Step(start, ResearchScreenSide.Down);
                Assert.AreEqual(ResearchCategory.Maintenance, down.Center, "아래 = 늘 유지보수");
                Assert.AreEqual(c, down.Up, "들어온 분야가 가까운 쪽 (유지보수에선 위)");
            }
        }

        // ---------------- 다리 정의 ----------------

        [Test]
        public void BridgeDefinitions_SevenNeighborPairs_TierRules()
        {
            Assert.AreEqual(7, _bridges.Count);
            var pairs = new HashSet<string>();
            var owner = new Dictionary<ResearchStat, string>();
            foreach (var b in _bridges)
            {
                Assert.IsTrue(O.AreNeighbors(b.A, b.B), $"{b.name}: 이웃 쌍만 ({b.A} × {b.B})");
                Assert.IsTrue(pairs.Add(Key(b.A, b.B)), $"{b.name}: 쌍이 겹침");
                Assert.AreEqual(2, b.TierCount, b.name);
                Assert.AreEqual(3, b.GetTier(1).RequiredLevel, b.name + " 1차 = 두 분야 Lv.3");
                Assert.AreEqual(4, b.GetTier(1).CostLevel, b.name + " 1차 비용 = Lv.4 값");
                Assert.AreEqual(6, b.GetTier(2).RequiredLevel, b.name + " 2차 = 두 분야 Lv.6");
                Assert.AreEqual(7, b.GetTier(2).CostLevel, b.name + " 2차 비용 = Lv.7 값");
                for (int t = 1; t <= 2; t++)
                {
                    Assert.IsNotEmpty(b.GetTier(t).Modifiers, $"{b.name} {t}차 효과");
                    Assert.IsFalse(string.IsNullOrEmpty(b.GetTier(t).Description), $"{b.name} {t}차 설명");
                    foreach (var m in b.GetTier(t).Modifiers)
                    {
                        if (owner.TryGetValue(m.Stat, out var other))
                            Assert.AreEqual(b.name, other, $"{m.Stat}: 다리끼리 값이 겹침");
                        owner[m.Stat] = b.name;
                    }
                }
            }
            // 메뉴로 이미 구운 에셋도 이웃 쌍만
            foreach (var guid in AssetDatabase.FindAssets("t:BridgeResearchData"))
            {
                var b = AssetDatabase.LoadAssetAtPath<BridgeResearchData>(AssetDatabase.GUIDToAssetPath(guid));
                if (b != null)
                    Assert.IsTrue(O.AreNeighbors(b.A, b.B), $"{b.name}: 이웃 쌍만");
            }
        }

        // ---------------- 다리 조건 · 비용 · 슬롯 ----------------

        [Test]
        public void Bridge_NeedsBothLevel3_UsesGeneralSlot_ThenEffect()
        {
            var sim = Sim();
            var ex = sim.ResearchExpansion;
            var mining = Bridge("BR_RemoteMining"); // 건설 × 생산
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            Assert.AreEqual(ExpansionStartResult.LevelTooLow, ex.CanStart(mining), "둘 다 Lv.0");
            sim.Research.SetLevel(_construction, 3);
            sim.Research.SetLevel(_production, 2);
            Assert.AreEqual(ExpansionStartResult.LevelTooLow, ex.CanStart(mining), "한쪽만 Lv.3");
            Assert.AreEqual(ExpansionStartResult.LevelTooLow, ex.TryStart(mining));
            Assert.IsNull(ex.ProjectOf(mining));
            sim.Research.SetLevel(_production, 3);
            Assert.AreEqual(ExpansionStartResult.Ok, ex.CanStart(mining), "둘 다 Lv.3");

            Assert.AreEqual(ExpansionStartResult.Ok, ex.TryStart(mining));
            Assert.IsFalse(sim.Research.HasFreeSlot, "통합 연구가 일반 연구소 슬롯을 씀 (레벨 연구를 더 못 시작)");
            Assert.AreEqual(ExpansionStartResult.AlreadyResearching, ex.CanStart(mining));
            Assert.AreEqual(0, sim.Effects.OreVeinReach, "마치기 전엔 효과 없음");
            sim.Tick(_construction.GetLevel(4).Duration + 1f);
            Assert.AreEqual(1, ex.StageOf(mining));
            Assert.IsTrue(ex.IsDone(mining, 1));
            Assert.IsNull(ex.ProjectOf(mining));
            Assert.IsTrue(sim.Research.HasFreeSlot, "마치면 슬롯을 돌려줌");
            Assert.AreEqual(1, sim.Effects.OreVeinReach, "원거리 채굴 1차 = 1칸");

            // 정반대 쌍 · 정팔면체 밖 분야는 다리가 아님
            var opposite = Create<BridgeResearchData>();
            opposite.EditorSet("정반대", "research", ResearchCategory.Production, ResearchCategory.Defense, BridgeAnswer.None, StationRule.None,
                new List<BridgeTier> { new BridgeTier { RequiredLevel = 0, CostLevel = 1 } });
            Assert.AreEqual(ExpansionStartResult.Unknown, ex.CanStart(opposite));
        }

        /// <summary>판 고리 (서사판 기록 복원)가 다리를 숨기면: 목록이 비고 · 조건을 채워도 시작 안 됨 · 고리를 떼면 그대로 (2026-11-30 M-408 뒤 사용자 결정).</summary>
        private sealed class HideBridgesGate : IResearchGate
        {
            public bool IsOpen => true;
            public string ClosedReason => null;
            public string Title => null;
            public string Status => null;
            public string BlockReason(ResearchCategoryData category, int level) => null;
            public void OnStarted(ResearchCategoryData category, int level) { }
            public IReadOnlyList<ResearchModifier> Modifiers(ResearchCategoryData category, int level, IReadOnlyList<ResearchModifier> defaults) => defaults;
            public string Note(ResearchCategoryData category, int level) => null;
            public bool ShowLinked => true;
            public bool ShowBridges => false;
        }

        [Test]
        public void Gate_HidesBridges_EmptyList_CannotStart()
        {
            var sim = Sim();
            var ex = sim.ResearchExpansion;
            var mining = Bridge("BR_RemoteMining");
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            sim.Research.SetLevel(_construction, 3);
            sim.Research.SetLevel(_production, 3);
            Assert.AreEqual(ExpansionStartResult.Ok, ex.CanStart(mining), "고리 없음 = 다리 그대로");
            int all = ex.Bridges.Count;
            Assert.Greater(all, 0);
            sim.Research.Gate = new HideBridgesGate();
            Assert.AreEqual(0, ex.Bridges.Count, "숨기면 목록이 빔 (화면 · 셈 · 봇)");
            Assert.AreEqual(ExpansionStartResult.Unknown, ex.CanStart(mining));
            Assert.AreEqual(ExpansionStartResult.Unknown, ex.TryStart(mining));
            Assert.IsNull(ex.ProjectOf(mining));
            sim.Research.Gate = null;
            Assert.AreEqual(all, ex.Bridges.Count);
        }

        [Test]
        public void Bridge_CostIsLevel4AndLevel7Values_NoResearchPoints()
        {
            var sim = Sim();
            var ex = sim.ResearchExpansion;
            var mining = Bridge("BR_RemoteMining");
            Assert.AreSame(_construction.GetLevel(4), ex.CostLevelOf(mining, 1), "1차 = 분야 A (건설) Lv.4 연구 값 그대로");
            Assert.AreSame(_construction.GetLevel(7), ex.CostLevelOf(mining, 2), "2차 = Lv.7");
            AssertSameCost(_construction.GetLevel(4).StartCost, ex.StartCost(mining, 1));
            AssertSameCost(_construction.GetLevel(7).StartCost, ex.StartCost(mining, 2));

            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            sim.Research.SetLevel(_construction, 3);
            sim.Research.SetLevel(_production, 3);
            sim.Supply.SetCounts(0, 0);
            float metal = sim.Resources.GetStock(ResourceType.Metal);
            Assert.AreEqual(ExpansionStartResult.Ok, ex.TryStart(mining), "연구 포인트 없이 시작");
            Assert.AreEqual(metal - Amount(_construction.GetLevel(4).StartCost, ResourceType.Metal), sim.Resources.GetStock(ResourceType.Metal), 0.5f);
            var p = ex.ProjectOf(mining);
            Assert.AreEqual(1, p.Tier);
            Assert.AreEqual(_construction.GetLevel(4).Duration, p.Duration, 1e-4f);
            Assert.AreEqual(_construction.GetLevel(4).PowerDemand, p.PowerDemand, 1e-4f);
            Assert.AreEqual(0, sim.Supply.ResearchPoints);
        }

        [Test]
        public void Bridge_Tier2_AfterTier1_AndBothLevel6()
        {
            var sim = Sim();
            var ex = sim.ResearchExpansion;
            var mining = Bridge("BR_RemoteMining");
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            sim.Research.SetLevel(_construction, 6);
            sim.Research.SetLevel(_production, 6);
            Assert.AreEqual(ExpansionStartResult.PreviousTierMissing, ex.CanStart(mining, 2), "2차는 1차 뒤");
            Assert.AreEqual(1, ex.NextTier(mining));

            sim.Research.SetLevel(_construction, 3);
            sim.Research.SetLevel(_production, 3);
            Assert.AreEqual(ExpansionStartResult.Ok, ex.TryStart(mining));
            sim.Tick(_construction.GetLevel(4).Duration + 1f);
            Assert.AreEqual(1, ex.StageOf(mining));
            Assert.AreEqual(ExpansionStartResult.AlreadyDone, ex.CanStart(mining, 1));
            sim.Research.SetLevel(_production, 5);
            Assert.AreEqual(ExpansionStartResult.LevelTooLow, ex.CanStart(mining), "2차 = 두 분야 Lv.6");

            sim.Research.SetLevel(_construction, 6);
            sim.Research.SetLevel(_production, 6);
            Assert.AreEqual(ExpansionStartResult.Ok, ex.TryStart(mining));
            Assert.AreEqual(2, ex.ProjectOf(mining).Tier);
            Assert.AreEqual(_construction.GetLevel(7).Duration, ex.ProjectOf(mining).Duration, 1e-4f);
            sim.Tick(_construction.GetLevel(7).Duration + 1f);
            Assert.AreEqual(2, ex.StageOf(mining));
            Assert.AreEqual(2, sim.Effects.OreVeinReach, "2차 = 같은 값을 키움 (2칸)");
            Assert.AreEqual(ExpansionStartResult.AlreadyDone, ex.CanStart(mining));
        }

        // ---------------- 다리 효과 층 ----------------

        [Test]
        public void Effects_BridgeLayer_NeutralByDefault_NotMaskedByLevelValues()
        {
            var e = new ResearchEffects(_config);
            Assert.AreEqual(0, e.OreVeinReach);
            Assert.AreEqual(4f, e.WarmRangeMax(4f));
            Assert.AreEqual(0, e.GridRangeBonus);
            Assert.IsFalse(e.PowerPriorityAuto);
            Assert.AreEqual(60f, e.SpreadAfterSeconds, 1e-4f, "다리가 없으면 밸런스 값 그대로");
            Assert.AreEqual(20f, e.SpreadDurabilityDamage, 1e-4f);
            Assert.AreEqual(0f, e.EvacuationShare);
            Assert.AreEqual(0, e.ServiceHubRelay);
            Assert.AreEqual(1f, e.FrameExposureScale);

            // 레벨 층이 같은 값을 정해도 다리 층은 따로 읽음 (Get은 레벨 값이 있으면 다른 층을 무시하는 구조)
            var cat = Category("RC_TestMask", ResearchCategory.Maintenance);
            cat.GetLevel(1).Modifiers.Add(new ResearchModifier { Stat = ResearchStat.SpreadDelaySeconds, Value = 30f });
            e.Recalculate(new List<ResearchCategoryData> { cat }, _ => 1);
            e.SetBridges(new[]
            {
                new ResearchModifier { Stat = ResearchStat.SpreadDelaySeconds, Value = 90f },
                new ResearchModifier { Stat = ResearchStat.SpreadDamage, Value = 10f },
                new ResearchModifier { Stat = ResearchStat.WarmRangeMax, Value = 6f },
                new ResearchModifier { Stat = ResearchStat.FrameExposureScale, Value = 0.5f },
            });
            Assert.AreEqual(30f, e.Get(ResearchStat.SpreadDelaySeconds, 0f), "레벨 층 값");
            Assert.AreEqual(90f, e.SpreadAfterSeconds, 1e-4f, "다리 층 값");
            Assert.AreEqual(10f, e.SpreadDurabilityDamage, 1e-4f);
            Assert.AreEqual(6f, e.WarmRangeMax(4f));
            Assert.AreEqual(7f, e.WarmRangeMax(7f), "다리는 올리기만");
            Assert.AreEqual(0.5f, e.FrameExposureScale);

            var noSpread = new ResearchEffects(Balance(0f, 20f));
            noSpread.SetBridges(new[] { new ResearchModifier { Stat = ResearchStat.SpreadDelaySeconds, Value = 90f } });
            Assert.AreEqual(0f, noSpread.SpreadAfterSeconds, "확산 없음(0)은 그대로");
        }

        // ---------------- 세이브 ----------------

        [Test]
        public void Bridge_SaveRoundTrip_KeepsStageAndProject()
        {
            var sim = Sim();
            var ex = sim.ResearchExpansion;
            var mining = Bridge("BR_RemoteMining");
            var hull = Bridge("BR_HullDesign"); // 건설 × 방어
            Place(sim, _lab2, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            sim.Research.SetLevel(_construction, 6);
            sim.Research.SetLevel(_production, 6);
            sim.Research.SetLevel(_defense, 3);
            ex.SetStage(mining, 1);
            Assert.AreEqual(ExpansionStartResult.Ok, ex.TryStart(mining), "2차");
            Assert.AreEqual(ExpansionStartResult.Ok, ex.TryStart(hull), "1차 (슬롯 2)");
            sim.Tick(10f);
            Assert.AreEqual(1, sim.Effects.OreVeinReach);
            float miningProgress = ex.ProjectOf(mining).Progress;
            float hullProgress = ex.ProjectOf(hull).Progress;
            Assert.Greater(miningProgress, 0f);

            string json = JsonUtility.ToJson(StationStateSerializer.Capture(sim));
            var loaded = Sim();
            StationStateSerializer.Restore(loaded, JsonUtility.FromJson<StationState>(json));
            var lx = loaded.ResearchExpansion;
            Assert.AreEqual(1, lx.StageOf(mining));
            Assert.AreEqual(0, lx.StageOf(hull));
            Assert.AreEqual(2, lx.ProjectOf(mining).Tier);
            Assert.AreEqual(miningProgress, lx.ProjectOf(mining).Progress, 1e-3f);
            Assert.AreEqual(_construction.GetLevel(7).Duration, lx.ProjectOf(mining).Duration, 1e-4f);
            Assert.AreEqual(1, lx.ProjectOf(hull).Tier);
            Assert.AreEqual(hullProgress, lx.ProjectOf(hull).Progress, 1e-3f);
            Assert.AreEqual(2, loaded.Research.ReservedSlots, "진행 중인 다리 둘 = 일반 슬롯 둘");
            Assert.AreEqual(1, loaded.Effects.OreVeinReach, "마친 단계 효과도 복원");
        }

        [Test]
        public void Bridge_OldSaveWithoutBridgeFields_StillLoads()
        {
            var sim = Sim();
            var ex = sim.ResearchExpansion;
            Assert.IsNull(ex.Capture(_ => -1), "다리 · 레시피 · 연계 진행이 없으면 저장 칸 없음 (전과 같음)");
            Assert.DoesNotThrow(() => ex.Restore("{\"Researched\":[],\"LinkedDone\":[],\"Recipes\":[],\"LinkedProjects\":[]}", _ => null));
            foreach (var b in _bridges)
            {
                Assert.AreEqual(0, ex.StageOf(b), b.name);
                Assert.IsNull(ex.ProjectOf(b), b.name);
            }
            Assert.AreEqual(0, ex.BridgeProjects.Count);
            Assert.AreEqual(0, sim.Effects.OreVeinReach);
            Assert.AreEqual(60f, sim.Effects.SpreadAfterSeconds, 1e-4f);
        }

        // ---------------- [관리] 연구 칸 숫자 배지 (② 후속 2026-11-29) ----------------

        [Test]
        public void StartableCount_NoFreeLabSlot_IsZero()
        {
            var sim = Sim();
            sim.Tick(0.1f);
            Assert.AreEqual(0, sim.Research.LabSlots);
            Assert.AreEqual(0, ResearchStartable.Count(sim), "연구소가 없으면 배지 없음");

            Place(sim, _lab, new Vector3Int(-1, 0, 0)); // 슬롯 1
            sim.Tick(0.1f);
            Assert.AreEqual(3, ResearchStartable.Count(sim), "세 분야 모두 Lv.1 시작 가능");
            Assert.AreEqual(0, ResearchStartable.Count(sim, tutorialAllowed: false), "튜토리얼이 막으면 0");

            Assert.AreEqual(ResearchStartResult.Ok, sim.TryStartResearch(_construction));
            Assert.IsFalse(sim.Research.HasFreeSlot);
            Assert.AreEqual(ResearchStartResult.NoFreeLab, sim.CanStartResearch(_production));
            Assert.AreEqual(0, ResearchStartable.Count(sim), "슬롯이 꽉 차면 0 (배지 없음)");
        }

        [Test]
        public void StartableCount_NextLevelsAndBridges_SameAsCanStart()
        {
            var sim = Sim();
            Place(sim, _lab, new Vector3Int(-1, 0, 0)); // 슬롯 1
            sim.Tick(0.1f);
            sim.Research.SetLevel(_defense, _defense.MaxLevel); // 최고 레벨 = 다음 레벨 없음
            Assert.AreEqual(2, ResearchStartable.Count(sim), "시작 가능 둘 (건설 · 생산 Lv.1) = 2");

            var two = Sim();
            Place(two, _lab2, new Vector3Int(-1, 0, 0)); // 슬롯 2
            two.Tick(0.1f);
            two.Research.SetLevel(_construction, 3);
            two.Research.SetLevel(_production, 3);
            two.Research.SetLevel(_defense, _defense.MaxLevel);
            var ex = two.ResearchExpansion;
            var mining = Bridge("BR_RemoteMining"); // 건설 × 생산
            var hull = Bridge("BR_HullDesign");     // 건설 × 방어
            Assert.AreEqual(ExpansionStartResult.Ok, ex.CanStart(mining));
            Assert.AreEqual(ExpansionStartResult.Ok, ex.CanStart(hull));
            Assert.AreEqual(2, ResearchStartable.Count(two, includeBridges: false), "다리를 빼면 건설 · 생산 Lv.4만");
            Assert.AreEqual(4, ResearchStartable.Count(two, includeBridges: true), "건설 · 생산 Lv.4 + 다리 둘 (나머지 다리는 분야가 없어 못 시작)");
            Assert.AreEqual(4, ResearchStartable.Count(two), "⑥ 기본값 = 다리도 셈 (새 화면에 다리 마름모가 생김)");

            Assert.AreEqual(ExpansionStartResult.Ok, ex.TryStart(mining)); // 슬롯 하나를 씀 → 하나 남음
            Assert.IsTrue(two.Research.HasFreeSlot);
            Assert.AreEqual(3, ResearchStartable.Count(two, includeBridges: true), "진행 중인 다리는 빼고 셈");
            Assert.AreEqual(ExpansionStartResult.Ok, ex.TryStart(hull));
            Assert.AreEqual(0, ResearchStartable.Count(two, includeBridges: true), "다리 둘이 슬롯 둘을 다 씀 = 0");

            // 판정이 옛 창과 같은지: 분야마다 CanStartResearch, 다리마다 CanStart를 센 값과 같음
            var three = Sim();
            Place(three, _lab2, new Vector3Int(-1, 0, 0));
            three.Tick(0.1f);
            three.Research.SetLevel(_construction, 6);
            three.Research.SetLevel(_production, 2);
            int expected = 0;
            foreach (var c in three.Research.Categories)
                if (three.CanStartResearch(c) == ResearchStartResult.Ok)
                    expected++;
            foreach (var b in three.ResearchExpansion.Bridges)
                if (three.ResearchExpansion.CanStart(b) == ExpansionStartResult.Ok)
                    expected++;
            Assert.AreEqual(expected, ResearchStartable.Count(three, includeBridges: true));
        }

        // ---------------- ResearchStat 번호 ----------------

        /// <summary>에셋에 정수로 저장되므로 끝에만 덧붙임 (2-7). 28 ~ 30 = main M-127 자리 (main과 번호를 맞춤), 31 ~ 39 = 다리, 40 ~ 47 = 연계 연구 첫 묶음 (⑧), 48 ~ 50 = 자동화 줄 (⑨).</summary>
        [Test]
        public void ResearchStat_AppendOnly()
        {
            string[] expected =
            {
                "RepairCostRate", "RepairDuration", "DecayMultiplier", "DurabilityEfficiencyFloor", "RebuildCostMultiplier",
                "DefenseRadiusBonus", "HitImmunityChance", "RicochetChance", "TurretInterceptMultiplier", "TurretMaxIntercept",
                "LifeSupportProductionMultiplier", "AdjacencyBonusBoost", "MiningBonus",
                "MinPowerEfficiency", "SolarMultiplier", "BatteryMultiplier",
                "SatisfactionCapBonus", "ServiceRadiusBonus", "HousingBonus",
                "BuildCostMultiplier", "DemolishRefundRate", "StorageBonusAdd",
                "MaintenanceAutomation", "EarlyWarningSeconds", "MeteorTargetPreview",
                "ResidentLifeConsumption", "RelayPowerBonus", "ServiceRadiusExtra",
                "HeatOutputMultiplier", "SecurityRadiusExtra", "TensionCalmBonus",
                "OreVeinReach", "WarmRangeMax", "GridRangeBonus", "SpreadDelaySeconds", "SpreadDamage",
                "EvacuationShare", "ServiceHubRelay", "FrameExposureScale", "PowerPriorityAuto",
                // 연구 화면 ⑧ 연계 연구 첫 묶음 (40 ~ 47)
                "VeinRespawnDelay", "DisconnectGrace", "DemolishRefundExtra", "RebuildCostExtra", "EarlyWarningExtra",
                "RemoteFieldRepair", "IncidentForecast", "ResidentComplaintCause",
                // 연구 화면 ⑨ 자동화 줄 (48 ~ 50)
                "AutomationRuleSlots", "AutoRepair", "ResearchQueueSlots",
                // 연구 화면 ⑩-3 수리 순서 (51)
                "RepairPriorityRules",
                // 연구 화면 ⑩-5 정시 운행 (52)
                "ImmigrationForecast",
                // 연구 화면 ⑩-7 요격 교범 (53)
                "DefensePriorityRules",
                // 연구 화면 ⑩-8 정거장 행사 (54) · 명소 등록 (55)
                "StationEvents", "ImmigrantPerRide",
                // 연구 화면 ⑪-1 항로 개설 (56) · 전문가 조합 (57)
                "CargoIntervalMultiplier", "SpecialistAdjacentShare",
            };
            var values = (ResearchStat[])Enum.GetValues(typeof(ResearchStat));
            Assert.GreaterOrEqual(values.Length, expected.Length, "값을 지우지 않음");
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.IsTrue(Enum.TryParse(expected[i], out ResearchStat stat), expected[i]);
                Assert.AreEqual(i, (int)stat, $"{expected[i]}의 정수 번호가 바뀜 (새 값은 끝에만)");
            }
            Assert.AreEqual(22, (int)ResearchStat.MaintenanceAutomation, "RC_Automation 에셋 값");
            Assert.AreEqual(27, (int)ResearchStat.ServiceRadiusExtra, "LR_PublicWelfare 에셋 값");
            Assert.AreEqual(48, (int)ResearchStat.AutomationRuleSlots, "LR_AutoRuleExpansion 에셋 값 (⑨)");
            Assert.AreEqual(49, (int)ResearchStat.AutoRepair, "LR_AutoRepair 에셋 값 (⑨)");
            Assert.AreEqual(50, (int)ResearchStat.ResearchQueueSlots, "LR_LearningPath 에셋 값 (⑨)");
            Assert.AreEqual(51, (int)ResearchStat.RepairPriorityRules, "LR_RepairOrder 에셋 값 (⑩-3)");
            Assert.AreEqual(52, (int)ResearchStat.ImmigrationForecast, "LR_OnTimeService 에셋 값 (⑩-5)");
            Assert.AreEqual(53, (int)ResearchStat.DefensePriorityRules, "LR_InterceptManual 에셋 값 (⑩-7)");
            Assert.AreEqual(54, (int)ResearchStat.StationEvents, "LR_StationEvents 에셋 값 (⑩-8)");
            Assert.AreEqual(55, (int)ResearchStat.ImmigrantPerRide, "LR_LandmarkRegistry 에셋 값 (⑩-8)");
            Assert.AreEqual(56, (int)ResearchStat.CargoIntervalMultiplier, "LR_TradeRoute 에셋 값 (⑪-1)");
            Assert.AreEqual(57, (int)ResearchStat.SpecialistAdjacentShare, "LR_SpecialistGuild 에셋 값 (⑪-1)");
        }

        // ---------------- 도우미 ----------------

        private BridgeResearchData Bridge(string file)
        {
            foreach (var b in _bridges)
                if (b.name == file)
                    return b;
            Assert.Fail(file + " 없음");
            return null;
        }

        private static string Key(ResearchCategory a, ResearchCategory b) => a < b ? $"{a}-{b}" : $"{b}-{a}";

        private static void AssertLayout(ResearchScreenLayout l, ResearchCategory center, ResearchCategory up, ResearchCategory down, ResearchCategory left, ResearchCategory right)
        {
            Assert.AreEqual(center, l.Center, "가운데");
            Assert.AreEqual(up, l.Up, $"{center} 위");
            Assert.AreEqual(down, l.Down, $"{center} 아래");
            Assert.AreEqual(left, l.Left, $"{center} 왼쪽");
            Assert.AreEqual(right, l.Right, $"{center} 오른쪽");
        }

        private static void AssertSameCost(IReadOnlyList<ResourceAmount> expected, IReadOnlyList<ResourceAmount> actual)
        {
            Assert.AreEqual(expected.Count, actual.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.AreEqual(expected[i].Type, actual[i].Type);
                Assert.AreEqual(expected[i].Amount, actual[i].Amount, 1e-4f);
            }
        }

        private static float Amount(IReadOnlyList<ResourceAmount> cost, ResourceType type)
        {
            float sum = 0f;
            foreach (var a in cost)
                if (a.Type == type)
                    sum += a.Amount;
            return sum;
        }

        private StationSimulation Sim() => new StationSimulation(new StationSimulationSettings
        {
            Balance = _config,
            Grades = _grades,
            CoreModule = _core,
            Events = new List<GameEventData>(),
            Random01 = () => 0.5f,
            HazardRandom01 = () => 0.5f,
            ResearchCategories = new List<ResearchCategoryData> { _construction, _production, _defense },
            Recipes = new List<RecipeData>(),
            ResearchExpansion = _expansion,
        });

        private static ModuleInstance Place(StationSimulation sim, ModuleData data, Vector3Int at)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, at, 0, out var m));
            return m;
        }

        /// <summary>레벨 1 ~ 8, 레벨마다 다른 비용 · 시간 (Lv.4와 Lv.7을 가려낼 수 있게). 전력 0 = 전력 효율이 늘 100%.</summary>
        private ResearchCategoryData Category(string name, ResearchCategory category)
        {
            var c = Create<ResearchCategoryData>();
            c.name = name;
            var levels = new List<ResearchLevel>();
            for (int i = 1; i <= 8; i++)
            {
                levels.Add(new ResearchLevel
                {
                    StartCost = new List<ResourceAmount> { R(ResourceType.Oxygen, i), R(ResourceType.Metal, 10f * i) },
                    PowerDemand = 0f,
                    Duration = 10f * i,
                });
            }
            c.EditorSet(category, name, "research", levels);
            return c;
        }

        private BalanceConfig Balance(float spreadAfter, float spreadDamage)
        {
            var config = Create<BalanceConfig>();
            var b = new SerializedObject(config);
            b.FindProperty("_startingPopulation").intValue = 10;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 800), R(ResourceType.Metal, 900), R(ResourceType.Food, 800), R(ResourceType.Water, 800));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 1000), R(ResourceType.Metal, 1000), R(ResourceType.Food, 1000), R(ResourceType.Water, 1000));
            Fill(b.FindProperty("_consumptionPerResident"), R(ResourceType.Oxygen, 0.1f), R(ResourceType.Water, 0.1f)); // 2차까지 120초 넘게 돌려도 산소가 남게
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.FindProperty("_spreadAfterSeconds").floatValue = spreadAfter;
            b.FindProperty("_spreadDurabilityDamage").floatValue = spreadDamage;
            b.ApplyModifiedPropertiesWithoutUndo();
            return config;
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
