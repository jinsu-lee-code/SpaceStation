using System;
using System.Collections.Generic;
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
    /// 연구 화면 ④ (docs/DESIGN_research_screen.md 1-1 · 1-4 · 1-5 ② · 1-7 · 사용자 결정 Q2): 레시피 네모 상태가 합성 창 판정 (<see cref="ResearchExpansionSystem"/>)과 같음 ·
    /// NodeLook 네모 모양 (밝기 · 윤곽 · 실루엣) · 해금 선택 배지 = 공통 규칙 판정 · 가지 자리 (화면 안 · 모형 · 이웃 · 칩 · 경보 배너 칸 · 알림 줄 띠 · 자원 창과 안 겹침, 한 줄 5개) ·
    /// 카드 (가지를 덮지 않음) · [합성] 탭 합성 창 자리 · 탭 오가기 (T · K · Backspace · 더블클릭) · 실제 레시피 한 줄 5개 이하.
    /// </summary>
    public class ResearchRecipeTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ResearchCategoryData _production;
        private ModuleData _core, _complex, _eco, _farm;
        private RecipeData _auto, _eco1, _eco2, _eco3, _complexRecipe;
        private ResearchExpansionConfig _expansion;

        [SetUp]
        public void SetUp()
        {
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
            _complex = Module("MD_TestComplex", 1); // 레시피 연구 슬롯 1 (연구 단지처럼)
            _eco = Module("MD_TestEco", 0);
            _farm = Module("MD_TestFarm", 0);

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 2;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_displayName").stringValue = "소형";
            list.GetArrayElementAtIndex(1).FindPropertyRelative("_displayName").stringValue = "중형";
            list.GetArrayElementAtIndex(1).FindPropertyRelative("_minPopulation").intValue = 999; // 등급 1은 도달 불가
            g.ApplyModifiedPropertiesWithoutUndo();

            _production = Create<ResearchCategoryData>();
            _production.name = "RC_TestProduction";
            var levels = new List<ResearchLevel>();
            for (int i = 0; i < 5; i++)
                levels.Add(new ResearchLevel { Duration = 10f, PowerDemand = 0f });
            _production.EditorSet(ResearchCategory.Production, "생산", "production", levels);

            _auto = Recipe("RC_TestAuto", _eco, auto: true, stage: 1);
            _eco1 = Recipe("RC_TestEco1", _eco, auto: false, stage: 1);
            _eco2 = Recipe("RC_TestEco2", _eco, auto: false, stage: 1);
            _eco3 = Recipe("RC_TestEco3", _eco, auto: false, stage: 2);
            _complexRecipe = Recipe("RC_TestComplex", _complex, auto: true, stage: 1, category: "Construction");

            _expansion = Create<ResearchExpansionConfig>(); // 그림자 공개 = Lv.(4 + 단계) (기본값)
            _expansion.EditorSet(new List<RecipeResearchCost>
            {
                new RecipeResearchCost { StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 150) }, ResearchPoints = 1, PowerDemand = 0f, Duration = 30f },
                new RecipeResearchCost { StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 300) }, ResearchPoints = 2, PowerDemand = 8f, Duration = 60f },
            }, new List<LinkedResearchData>());
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null)
                    Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- NodeLook 네모 ----------------

        [Test]
        public void RecipeLook_StatesDifferByBrightnessOrShape()
        {
            var all = NodeLooks.RecipeAll;
            for (int i = 0; i < all.Length; i++)
            {
                for (int j = i + 1; j < all.Length; j++)
                {
                    var a = all[i].Look;
                    var c = all[j].Look;
                    bool bright = Mathf.Abs(a.Brightness - c.Brightness) > 0.15f + 1e-4f;
                    bool other = a.Motion != c.Motion || a.Badge != c.Badge;
                    Assert.IsTrue(bright || other, $"{all[i].Name} ↔ {all[j].Name}: 밝기 · 움직임 · 배지 같음 (흑백에서 구분 안 됨)");
                }
            }
            Assert.AreEqual(NodeOutline.Dashed, NodeLooks.RecipeHidden.Outline, "공개 전 = 빈자리 점선");
            Assert.IsFalse(NodeLooks.RecipeHidden.Silhouette, "공개 전 = 그림 없음");
            Assert.AreEqual(NodeOutline.Dashed, NodeLooks.RecipeShadow.Outline, "그림자 = 점선");
            Assert.IsTrue(NodeLooks.RecipeShadow.Silhouette, "그림자 = 검은 실루엣");
            Assert.AreEqual(0.5f, NodeLooks.RecipeShadow.Brightness, Eps, "1-4 표: 그림자 50 %");
            Assert.AreEqual(NodeMotion.Breathe, NodeLooks.RecipeStartable.Motion, "해금 연구 가능 = 숨쉬기");
            Assert.IsTrue(NodeLooks.RecipeResearching.Ring && NodeLooks.RecipePaused.Ring, "연구 중 · 멈춤 = 둘레 테");
            Assert.AreEqual(NodeBadge.Pause, NodeLooks.RecipePaused.Badge);
            Assert.AreEqual(NodeOutline.Thick, NodeLooks.RecipeLit.Outline);
            Assert.IsTrue(NodeLooks.RecipeLit.Filled);
            Assert.IsFalse(NodeLooks.RecipeLit.Silhouette, "켜짐 = 결과 모듈 그림 그대로");
            Assert.AreEqual(1f, NodeLooks.RecipeLit.Brightness, Eps);
            foreach (RecipeNodeState s in Enum.GetValues(typeof(RecipeNodeState)))
                Assert.AreEqual(Array.Find(NodeLooks.RecipeAll, x => x.Look.Equals(NodeLooks.For(s))).Look, NodeLooks.For(s), s.ToString());
            Assert.AreEqual(NodeLooks.RecipeShadow, NodeLooks.For(RecipeNodeState.Shadow));
            Assert.AreEqual(NodeLooks.RecipeLit, NodeLooks.For(RecipeNodeState.Unlocked));
            Assert.IsFalse(NodeLooks.Lit.Silhouette, "레벨 노드 모양은 그대로 (실루엣 없음)");
        }

        // ---------------- 상태 = 합성 창 판정 ----------------

        [Test]
        public void Branch_RowsAndHidden_BeforeRevealLevel()
        {
            var sim = Sim(_expansion);
            var ex = sim.ResearchExpansion;
            sim.Research.SetLevel(_production, 4);
            var branch = Refresh(sim);
            Assert.AreEqual(4, branch.Count, "생산 레시피 넷 (건설 분야 레시피는 빠짐)");
            Assert.AreEqual(3, branch.RowCount(5), "1단계 셋 = Lv.5 줄 (4 + 1)");
            Assert.AreEqual(1, branch.RowCount(6), "2단계 = Lv.6 줄");
            Assert.AreEqual(0, branch.RowCount(4));
            var eco1 = Node(branch, _eco1);
            Assert.AreEqual(ex.RevealLevel(_eco1), eco1.RevealLevel);
            Assert.AreEqual(5, eco1.Row);
            Assert.AreEqual(RecipeState.Hidden, ex.StateOf(_eco1));
            Assert.AreEqual(RecipeNodeState.Hidden, eco1.State, "Lv.4 = 아직 공개 전");
            Assert.AreEqual(RecipeNodeState.Unlocked, Node(branch, _auto).State, "자동 해금 = 켜짐");
            Assert.AreEqual(0, Node(branch, _auto).Slot, "한 줄 순서 = 목록 순서");
            Assert.AreEqual(1, eco1.Slot);
            Assert.AreEqual(3, eco1.RowCount);
            Assert.AreEqual(ExpansionStartResult.Unknown, eco1.Check, "공개 전은 시작 판정 없음");

            // 연구 확장이 없는 판 (12-3) · 판에 없는 분야 = 가지 없음
            var none = new ResearchRecipeBranch();
            none.Refresh(Sim(null), ResearchCategory.Production);
            Assert.AreEqual(0, none.Count);
            none.Refresh(sim, ResearchCategory.Energy);
            Assert.AreEqual(0, none.Count);
            none.Refresh(null, ResearchCategory.Production);
            Assert.AreEqual(0, none.Count);
        }

        [Test]
        public void Branch_ShadowStartResearchUnlock_SameAsExpansionSystem()
        {
            var sim = Sim(_expansion);
            var ex = sim.ResearchExpansion;
            sim.Research.SetLevel(_production, 5);
            sim.Tick(0.1f);
            var branch = Refresh(sim);
            var n = Node(branch, _eco1);
            Assert.AreEqual(RecipeState.Shadow, ex.StateOf(_eco1));
            Assert.AreEqual(RecipeNodeState.Shadow, n.State, "Lv.5 = 그림자");
            Assert.AreEqual(ex.CanStart(_eco1), n.Check);
            Assert.AreEqual(ExpansionStartResult.NoFreeSlot, n.Check);
            Assert.AreEqual(0, ex.RecipeSlots);
            Assert.IsTrue(n.NoSlots, "슬롯 0 = 슬롯을 주는 모듈 그림");
            Assert.AreEqual(ResearchActions.RecipeReason(n.Check, ex.CostOf(_eco1), sim.Supply.ResearchPoints), n.Reason);
            StringAssert.StartsWith("레시피 연구 슬롯 없음", n.Reason, "합성 창과 같은 글");
            Assert.AreSame(ex.CostOf(_eco1), n.Cost, "해금 연구 비용 = 단계별 비용 그대로");
            Assert.AreEqual(RecipeNodeState.Hidden, Node(branch, _eco3).State, "2단계 = Lv.6 전이라 공개 전");

            // 슬롯을 주는 모듈 (데이터에서): 레시피 결과 가운데 RecipeSlots > 0
            var slots = new List<ModuleData>();
            ResearchRecipeBranch.SlotModules(sim, slots);
            CollectionAssert.AreEqual(new[] { _complex }, slots);

            // 슬롯 생김 → 연구 포인트 없음
            var complex = Place(sim, _complex, new Vector3Int(1, 0, 0));
            sim.Tick(0.1f);
            n = Node(Refresh(sim), _eco1);
            Assert.AreEqual(ExpansionStartResult.NoResearchPoints, n.Check);
            Assert.AreEqual(ex.CanStart(_eco1), n.Check);
            Assert.AreEqual(RecipeNodeState.Shadow, n.State);
            Assert.IsFalse(n.NoSlots, "슬롯이 있으면 그림 없음");
            StringAssert.Contains("연구 포인트 1 필요", n.Reason);

            // 포인트 생김 → 해금 연구 가능 (숨쉬기)
            sim.Supply.SetCounts(3, 0);
            n = Node(Refresh(sim), _eco1);
            Assert.AreEqual(ExpansionStartResult.Ok, n.Check);
            Assert.IsTrue(n.CanStartNow);
            Assert.AreEqual(RecipeNodeState.Startable, n.State);
            Assert.IsNull(n.Reason);

            // 시작 = 합성 창과 같은 비용 · 결과
            float metal = sim.Resources.GetStock(ResourceType.Metal);
            Assert.AreEqual(ExpansionStartResult.Ok, ResearchActions.StartRecipe(sim, _eco1));
            Assert.AreEqual(metal - 150f, sim.Resources.GetStock(ResourceType.Metal), 0.5f, "해금 연구 시작 비용");
            Assert.AreEqual(2, sim.Supply.ResearchPoints, "연구 포인트 1 사용");
            sim.Tick(10f);
            branch = Refresh(sim);
            n = Node(branch, _eco1);
            Assert.AreEqual(RecipeNodeState.Researching, n.State);
            Assert.AreEqual(ex.ProjectOf(_eco1).Progress, n.Progress, Eps);
            Assert.AreEqual(ex.ProjectOf(_eco1).RemainingSeconds, n.RemainingSeconds, 0.01f);
            var other = Node(branch, _eco2);
            Assert.AreEqual(ExpansionStartResult.NoFreeSlot, other.Check, "슬롯 1 = 하나씩");
            Assert.AreEqual(RecipeNodeState.Shadow, other.State);
            Assert.IsFalse(other.NoSlots, "슬롯은 있음 (꽉 찼을 뿐)");

            // 슬롯을 잃으면 멈춤 (진행률 유지)
            float progress = ex.ProjectOf(_eco1).Progress;
            Assert.IsTrue(sim.TryRemove(complex));
            sim.Tick(1f);
            n = Node(Refresh(sim), _eco1);
            Assert.AreEqual(RecipeNodeState.Paused, n.State);
            Assert.AreEqual(progress, n.Progress, Eps);
            Assert.IsTrue(n.NoSlots);
            Assert.AreEqual(NodeBadge.Pause, NodeLooks.For(n.State).Badge);

            // 취소 = 합성 창과 같음 (환급 없음)
            metal = sim.Resources.GetStock(ResourceType.Metal);
            Assert.IsTrue(ResearchActions.CancelRecipe(sim, _eco1));
            Assert.IsNull(ex.ProjectOf(_eco1));
            Assert.AreEqual(metal, sim.Resources.GetStock(ResourceType.Metal), 0.5f, "취소해도 돌려받지 않음");
            Assert.IsFalse(ResearchActions.CancelRecipe(sim, _eco1));

            // 다시 시작 → 해금 → 켜짐 + 정거장 개수
            Place(sim, _complex, new Vector3Int(1, 0, 0));
            sim.Tick(0.1f);
            Assert.AreEqual(ExpansionStartResult.Ok, ResearchActions.StartRecipe(sim, _eco1));
            sim.Tick(31f);
            n = Node(Refresh(sim), _eco1);
            Assert.AreEqual(RecipeState.Unlocked, ex.StateOf(_eco1));
            Assert.AreEqual(RecipeNodeState.Unlocked, n.State);
            Assert.AreEqual(1f, n.Progress, Eps);
            Assert.IsTrue(sim.Synthesis.IsUnlocked(_eco1));
            Assert.IsFalse(n.RuleClosed, "합성 가능 = 배지 없음");
            Assert.AreEqual(0, n.Count);
            Place(sim, _eco, new Vector3Int(-1, 0, 0));
            Place(sim, _eco, new Vector3Int(0, 0, 1));
            Assert.AreEqual(2, Node(Refresh(sim), _eco1).Count, "정거장에 결과 모듈 둘 = ×2");
        }

        [Test]
        public void Branch_RuleBadge_UsesCommonRuleCheck()
        {
            // 규칙을 정하는 쪽이 없으면 레시피 등급 조건 (합성 창 IsUnlocked와 같음)
            var graded = Recipe("RC_TestGraded", _eco, auto: true, stage: 1, unlockGrade: 1);
            var sim = Sim(_expansion, graded);
            var n = Node(Refresh(sim), graded);
            Assert.AreEqual(RecipeNodeState.Unlocked, n.State, "자동 해금");
            Assert.IsTrue(n.RuleClosed, "등급 1 (도달 불가) = 합성 잠김 배지");
            Assert.IsFalse(n.RuleByChooser);
            Assert.AreEqual(!sim.Synthesis.IsUnlocked(graded), n.RuleClosed);
            Assert.IsFalse(Node(Refresh(sim), _auto).RuleClosed, "등급 0 = 열림");

            // 규칙을 정하는 쪽 (타이쿤 해금 선택 · 서사판 장): 합성 N단계 규칙 = 공통 판정 StationSimulation.RuleOpen
            var rules = new Rules();
            sim.SetRules(rules);
            var branch = Refresh(sim);
            foreach (var r in new[] { _auto, _eco1, _eco3, graded })
            {
                var node = Node(branch, r);
                Assert.IsTrue(node.RuleClosed, $"{r.name}: 규칙 닫힘 = 해금 선택 필요");
                Assert.IsTrue(node.RuleByChooser);
                Assert.AreEqual(!sim.RuleOpen(StationRules.ForSynthesisStage(r.Stage), true), node.RuleClosed);
            }
            Assert.AreEqual(!sim.Synthesis.IsUnlocked(_auto), Node(branch, _auto).RuleClosed);
            rules.Open = StationRule.Synthesis;
            branch = Refresh(sim);
            Assert.IsFalse(Node(branch, _auto).RuleClosed, "합성 1단계가 열리면 1단계 배지 없음");
            Assert.IsFalse(Node(branch, graded).RuleClosed, "규칙이 있으면 레시피 등급은 보지 않음 (합성 창과 같음)");
            Assert.IsTrue(Node(branch, _eco3).RuleClosed, "2단계는 아직");
            Assert.AreEqual(sim.Synthesis.IsUnlocked(_auto), !Node(branch, _auto).RuleClosed);
            Assert.AreEqual("'합성 2단계' 시스템이 열리면", ResearchActions.RecipeLockText(sim, _eco3), "합성 창 잠김 글과 같음");
        }

        [Test]
        public void Branch_GatedBy_StageRuleMarksSquares()
        {
            // ⑤ 해금 줄 칩에 마우스 → 그 규칙이 막는 네모 (합성 1단계 → 1단계 레시피 네모, ④ "해금 선택 필요" 배지가 붙는 것)
            var sim = Sim(_expansion);
            var rules = new Rules();
            sim.SetRules(rules);
            sim.Research.SetLevel(_production, 5);
            var branch = Refresh(sim);
            var gated = new List<int>();
            branch.GatedBy(StationRule.Synthesis, gated);
            CollectionAssert.AreEquivalent(new[] { branch.IndexOf(_auto), branch.IndexOf(_eco1), branch.IndexOf(_eco2) }, gated, "1단계 셋");
            foreach (int i in gated)
                Assert.IsTrue(branch.Node(i).RuleClosed, "막는 네모 = 해금 선택 필요 배지가 붙은 네모");
            branch.GatedBy(StationRule.SynthesisStage2, gated);
            CollectionAssert.AreEqual(new[] { branch.IndexOf(_eco3) }, gated, "2단계 하나");
            branch.GatedBy(StationRule.Synthesis | StationRule.SynthesisStage2, gated);
            Assert.AreEqual(4, gated.Count, "여러 규칙 = 합침");
            branch.GatedBy(StationRule.Heat, gated);
            Assert.AreEqual(0, gated.Count, "합성이 아닌 규칙 = 이 분야엔 막는 네모 없음");
            branch.GatedBy(StationRule.None, gated);
            Assert.AreEqual(0, gated.Count);
            rules.Open = StationRule.Synthesis;
            branch = Refresh(sim);
            branch.GatedBy(StationRule.Synthesis, gated);
            Assert.AreEqual(3, gated.Count, "열린 뒤에도 같은 목록 (그 칩이 연 네모)");
            Assert.IsFalse(branch.Node(gated[0]).RuleClosed);
        }

        [Test]
        public void Card_RecipeText_CostReasonButtons()
        {
            var sim = Sim(_expansion);
            sim.Research.SetLevel(_production, 5);
            sim.Tick(0.1f);
            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Production);
            var n = Node(model.Recipes, _eco1);
            string text = ResearchNodeCard.RecipeContent(sim, model, n, true, false);
            StringAssert.Contains(_eco1.DisplayName, text, "그림자 = 이름은 보임");
            StringAssert.Contains("해금 연구", text);
            StringAssert.Contains("포인트", text, "해금 연구 비용 = 자원 + 연구 포인트 + 전력 + 시간");
            StringAssert.Contains(TimeText.Clock(30f), text);
            StringAssert.Contains(n.Reason, text, "막힌 까닭 (슬롯 없음)");
            StringAssert.Contains(HudTheme.Icon("warning"), text, "까닭은 경고 아이콘 + 글 (색만 X)");
            StringAssert.DoesNotContain(_farm.DisplayName, text, "그림자 = 재료는 해금 뒤 공개 (합성 창과 같음)");
            StringAssert.DoesNotContain("\u00A0", text, "글꼴에 없는 U+00A0 금지");
            var buttons = ResearchNodeCard.RecipeButtons(n, false);
            Assert.IsTrue(buttons.Start);
            Assert.IsFalse(buttons.StartEnabled, "슬롯 없음 = 시작 못 함");
            Assert.AreEqual("해금 연구 시작", buttons.StartText);
            Assert.IsFalse(buttons.Cancel);
            Assert.IsTrue(buttons.Point, "셋째 단추 = [합성 탭]");
            StringAssert.StartsWith("합성 탭", buttons.PointText);

            var hidden = Node(model.Recipes, _eco3);
            string hiddenText = ResearchNodeCard.RecipeContent(sim, model, hidden, false, false);
            StringAssert.DoesNotContain(_eco3.DisplayName, hiddenText, "공개 전 = 이름도 숨김 (합성 창 목록에 없음)");
            StringAssert.Contains("Lv.6", hiddenText, "공개되는 레벨");
            Assert.IsFalse(ResearchNodeCard.RecipeButtons(hidden, false).Point, "공개 전 = 합성 탭 단추 없음");

            var unlocked = Node(model.Recipes, _auto);
            string lit = ResearchNodeCard.RecipeContent(sim, model, unlocked, true, false);
            StringAssert.Contains(_farm.DisplayName, lit, "해금 = 재료 보임");
            Assert.IsFalse(ResearchNodeCard.RecipeButtons(unlocked, false).Start, "해금 = 시작 단추 없음");
        }

        // ---------------- 자리 ----------------

        private static readonly Vector2[] Canvases =
        {
            new Vector2(1920f, 1080f), new Vector2(1440f, 1080f), new Vector2(2560f, 1080f),
            new Vector2(1663f, 1247f), // 4:3 화면 (CanvasScaler 가로 · 세로 반반)
            new Vector2(1477f, 831f),  // UI 크기 130 %
        };

        private static List<(string, Rect)> Others(ResearchTreeLayout l, Rect resource, float rightY)
        {
            var others = new List<(string, Rect)>
            {
                ("모형", l.OctaRect), ("자원 창", resource), ("탭 머리", l.TabHead), ("경보 배너 칸", l.NoticeColumn), ("Esc", l.Esc), ("안내 줄", l.Hint),
                ("알림 줄 띠", l.StatusBand), ("칩 줄", l.ChipRowRect), ("분야 이름", l.TitleRect), ("줄기", l.StemRect),
            };
            foreach (var side in ResearchScreenLayout.Sides)
            {
                var center = side == ResearchScreenSide.Right ? new Vector2(l.SideX, rightY) : l.Neighbor(side);
                others.Add(($"{side} 이웃", ResearchTreeLayout.NeighborRect(side, center)));
                var slot = l.BridgeSlot(side, rightY);
                float r = ResearchTreeLayout.BridgeReserve * 0.5f;
                others.Add(($"{side} 다리 자리", new Rect(slot.x - r, slot.y - r, 2f * r, 2f * r)));
            }
            return others;
        }

        /// <summary>가지 통째: full = 모든 줄 5개, 아니면 공개 Lv.(offset + 단계) · 단계별 5 · 4 · 2 · 1개 (지금 데이터와 비슷).</summary>
        private static List<ResearchTreeLayout.RecipeRowFit> Rows(ResearchTreeLayout l, int offset, Rect resource, float rightY, bool full)
        {
            var counts = new int[ResearchTreeModel.Levels + 1];
            if (full)
                for (int level = 1; level <= ResearchTreeModel.Levels; level++)
                    counts[level] = ResearchRecipeBranch.MaxPerRow;
            else
            {
                int[] perStage = { 5, 4, 2, 1 };
                for (int stage = 1; stage <= 4; stage++)
                    counts[ResearchRecipeBranch.ClampRow(offset + stage)] += perStage[stage - 1];
            }
            var fits = new ResearchTreeLayout.RecipeRowFit[ResearchTreeModel.Levels + 1];
            l.FitRecipeRows(counts, resource, rightY, fits);
            var rows = new List<ResearchTreeLayout.RecipeRowFit>();
            for (int level = 1; level <= ResearchTreeModel.Levels; level++)
                if (fits[level].Count > 0)
                    rows.Add(fits[level]);
            return rows;
        }

        [Test]
        public void Layout_RecipeRows_InsideScreen_NoOverlap_FiveInRow()
        {
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                var screen = new Rect(-canvas.x * 0.5f + 8f, -canvas.y * 0.5f + 8f, canvas.x - 16f, canvas.y - 16f);
                float s = l.Scale;
                foreach (float height in new[] { ResearchTreeLayout.ResourceNominalHeight, 520f, 650f }) // 자원 창이 길어져도
                {
                    var resource = l.ResourceNominal(height);
                    float rightY = l.RightNeighborY(resource.yMin);
                    var others = Others(l, resource, rightY);
                    string at = $"{canvas.x}×{canvas.y} 자원 창 {height}";
                    for (int level = 1; level <= ResearchTreeModel.Levels; level++)
                    {
                        for (int count = 1; count <= ResearchRecipeBranch.MaxPerRow; count++)
                        {
                            var fit = l.FitRecipeRow(level, count, resource, rightY);
                            string w = $"{at} Lv.{level} × {count}";
                            Assert.IsTrue(Inside(screen, fit.Rect), $"{w} 화면 안 {fit.Rect}");
                            foreach (var (name, rect) in others)
                                Assert.IsFalse(fit.Rect.Overlaps(rect), $"{w} ↔ {name} ({fit.Rect} / {rect})");
                            Assert.GreaterOrEqual(fit.Pitch, fit.Size + ResearchTreeLayout.RecipeMinGap * s - Eps, $"{w} 네모끼리 틈");
                            Assert.GreaterOrEqual(fit.NodeRect(0).xMin, l.NodeHalfWidth + ResearchTreeLayout.RecipeMinLead * s - Eps, $"{w} 줄기와 틈");
                            Assert.AreEqual(l.Level(level).y, fit.Y, Eps, $"{w} 그 레벨 줄 (공개 레벨)");
                            // 줄기 비용 칩: 그 줄에 네모가 있으면 아래 줄 사이 틈 → 이 줄 · 아래 줄 네모와 안 겹침 (맞닿기 0.5까지)
                            var anchor = l.CostChipAnchor(level, rowBusy: true);
                            var chip = new Rect(anchor.x, anchor.y - 13f * s, 150f * s, 26f * s);
                            for (int k = 0; k < count; k++)
                                Assert.IsFalse(Touches(chip, fit.NodeRect(k)), $"{w} 비용 칩 ↔ 이 줄 네모 {k}");
                            if (level > 1)
                            {
                                var below = l.FitRecipeRow(level - 1, ResearchRecipeBranch.MaxPerRow, resource, rightY);
                                for (int k = 0; k < below.Count; k++)
                                    Assert.IsFalse(Touches(chip, below.NodeRect(k)), $"{w} 비용 칩 ↔ 아래 줄 네모 {k}");
                            }
                        }
                    }
                    // 가지 통째: 모든 줄이 같은 틈 · 사이 (세로로 줄 맞춤), 그래도 피할 칸과 안 겹침
                    foreach (var (offset, full) in new[] { (4, false), (1, false), (4, true) })
                    {
                        float x0 = float.NaN, pitch = float.NaN;
                        foreach (var fit in Rows(l, offset, resource, rightY, full))
                        {
                            string w = $"{at} 가지 {(full ? "모든 줄 5개" : $"Lv.{offset}+단계")} Lv.{fit.Level} × {fit.Count}";
                            Assert.IsTrue(Inside(screen, fit.Rect), $"{w} 화면 안");
                            foreach (var (name, rect) in others)
                                Assert.IsFalse(fit.Rect.Overlaps(rect), $"{w} ↔ {name} ({fit.Rect} / {rect})");
                            if (!float.IsNaN(x0))
                                Assert.AreEqual(x0, fit.X0, Eps, $"{w} 첫 네모 줄 맞춤");
                            if (!float.IsNaN(pitch) && fit.Count > 1)
                                Assert.AreEqual(pitch, fit.Pitch, Eps, $"{w} 네모 사이 같음");
                            x0 = fit.X0;
                            if (fit.Count > 1)
                                pitch = fit.Pitch;
                        }
                    }
                }
            }
            var wide = ResearchTreeLayout.Compute(new Vector2(1920f, 1080f)).FitRecipeRow(5, 5);
            Assert.AreEqual(ResearchTreeLayout.RecipePitch, wide.Pitch, Eps, "16:9 = 넉넉한 사이 60");
            Assert.AreEqual(ResearchTreeLayout.RecipeSize, wide.Size, Eps);
        }

        [Test]
        public void Layout_Cards_AvoidRecipeBranch()
        {
            var levelPinned = new Vector2(ResearchNodeCard.Width, 340f);
            var levelHover = new Vector2(ResearchNodeCard.Width, 260f);
            var recipePinned = new Vector2(ResearchNodeCard.Width, 310f); // 레시피 카드는 효과 · 조건 줄이 없어 레벨 카드보다 짧음
            var recipeHover = new Vector2(ResearchNodeCard.Width, 220f);
            var avoid = new List<Rect>();
            var extra = new List<Rect>();
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                var resource = l.ResourceNominal();
                float rightY = l.RightNeighborY(resource.yMin);
                var screen = new Rect(-canvas.x * 0.5f + ResearchTreeLayout.Margin - 0.5f, -canvas.y * 0.5f + ResearchTreeLayout.Margin - 0.5f,
                    canvas.x - 2f * ResearchTreeLayout.Margin + 1f, canvas.y - 2f * ResearchTreeLayout.Margin + 1f);
                bool tall = canvas.y >= 1000f; // 아주 낮은 화면 (UI 130 %)은 카드 둘이 함께 들어갈 자리가 없을 수 있음 — 하나만 봄
                foreach (var (offset, full) in new[] { (4, false), (1, false), (4, true) })
                {
                    var rows = Rows(l, offset, resource, rightY, full);
                    string at = $"{canvas.x}×{canvas.y} {(full ? "모든 줄 5개" : $"공개 Lv.{offset}+단계")}";
                    void Base()
                    {
                        extra.Clear();
                        extra.Add(resource);
                        foreach (var r in rows)
                            extra.Add(r.Rect); // 화면이 넘기는 가지 줄 상자 (ResearchTreeLayer.BranchRects)
                    }
                    for (int level = 1; level <= ResearchTreeModel.Levels; level++)
                    {
                        Base();
                        l.AvoidRects(avoid, rightY, extra);
                        var card = ResearchTreeLayout.CardRect(ResearchTreeLayout.PlaceCard(l.Level(level), l.NodeHalfWidth, levelPinned, canvas, avoid), levelPinned);
                        AssertCard(screen, card, avoid, $"{at} Lv.{level} 고정 카드");
                        if (!tall)
                            continue;
                        int other = level < ResearchTreeModel.Levels ? level + 1 : level - 1;
                        var h = Hover(l, a => ResearchTreeLayout.PlaceCard(l.Level(other), l.NodeHalfWidth, levelHover, canvas, a), levelHover, avoid, extra, rightY, card);
                        AssertCard(screen, h, avoid, $"{at} Lv.{other} 안내 카드 (고정 Lv.{level})");
                    }
                    if (full)
                        continue;
                    foreach (var row in rows)
                    {
                        for (int k = 0; k < row.Count; k++)
                        {
                            Base();
                            l.AvoidRects(avoid, rightY, extra);
                            var card = ResearchTreeLayout.CardRect(ResearchTreeLayout.PlaceRecipeCard(row.Node(k), row.Rect, l.NodeHalfWidth, recipePinned, canvas, avoid), recipePinned);
                            AssertCard(screen, card, avoid, $"{at} 레시피 Lv.{row.Level} #{k} 고정 카드");
                            if (!tall)
                                continue;
                            var o = row.Count > 1 ? (row, k + 1 < row.Count ? k + 1 : k - 1) : (rows[0], 0);
                            var h = Hover(l, a => ResearchTreeLayout.PlaceRecipeCard(o.Item1.Node(o.Item2), o.Item1.Rect, l.NodeHalfWidth, recipeHover, canvas, a), recipeHover, avoid, extra, rightY, card);
                            AssertCard(screen, h, avoid, $"{at} 레시피 Lv.{o.Item1.Level} #{o.Item2} 안내 카드");
                        }
                    }
                }
            }
        }

        /// <summary>화면 (ResearchScreen.PlaceCards)과 같은 안내 카드 자리: 고정 카드를 피할 자리가 없으면 고정 카드만 덮게 다시 (가지 · 줄기 · HUD는 늘 피함).</summary>
        private static Rect Hover(ResearchTreeLayout l, Func<List<Rect>, Vector2> place, Vector2 size, List<Rect> avoid, List<Rect> extra, float rightY, Rect pinned)
        {
            extra.Add(pinned);
            l.AvoidRects(avoid, rightY, extra);
            var h = ResearchTreeLayout.CardRect(place(avoid), size);
            if (ResearchTreeLayout.IsClear(h, avoid))
                return h;
            extra.RemoveAt(extra.Count - 1);
            l.AvoidRects(avoid, rightY, extra);
            return ResearchTreeLayout.CardRect(place(avoid), size);
        }

        private static void AssertCard(Rect screen, Rect card, List<Rect> avoid, string what)
        {
            Assert.IsTrue(Inside(screen, card), $"{what} 화면 안 {card}");
            foreach (var a in avoid)
                Assert.IsFalse(a.Overlaps(card), $"{what} {card} ↔ {a}");
        }

        [Test]
        public void Layout_SynthesisDock_InsideScreen_AvoidsHud()
        {
            var window = RecipePanel.WindowSize;
            Assert.AreEqual(new Vector2(980f, 748f), window, "합성 창 크기 (목록 + 상세)");
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                var screen = new Rect(-canvas.x * 0.5f + 8f, -canvas.y * 0.5f + 8f, canvas.x - 16f, canvas.y - 16f);
                foreach (float height in new[] { ResearchTreeLayout.ResourceNominalHeight, 650f })
                {
                    var resource = l.ResourceNominal(height);
                    l.SynthesisDock(window, resource, out var center, out float scale);
                    var rect = ResearchTreeLayout.DockRect(window, center, scale);
                    string at = $"{canvas.x}×{canvas.y} 자원 창 {height}";
                    Assert.IsTrue(Inside(screen, rect), $"{at} 합성 창 화면 안 {rect}");
                    foreach (var (name, r) in new[] { ("탭 머리", l.TabHead), ("경보 배너 칸", l.NoticeColumn), ("Esc", l.Esc), ("안내 줄", l.Hint), ("알림 줄 띠", l.StatusBand), ("자원 창", resource) })
                        Assert.IsFalse(rect.Overlaps(r), $"{at} 합성 창 ↔ {name} ({rect} / {r})");
                    Assert.That(scale, Is.InRange(0.6f, 1f), $"{at} 배율");
                }
            }
            ResearchTreeLayout.Compute(new Vector2(1663f, 1247f)).SynthesisDock(window, default, out _, out float tallScale);
            Assert.AreEqual(1f, tallScale, Eps, "높은 화면 = 줄이지 않음");
        }

        // ---------------- 탭 오가기 ----------------

        [Test]
        public void Nav_TKBackspaceDoubleClick()
        {
            var research = ResearchScreenTab.Research;
            var synthesis = ResearchScreenTab.Synthesis;
            // 닫힌 화면: T = 연구 탭, K = 합성 탭, Backspace = 그대로 닫힘
            Assert.AreEqual(research, ResearchScreenNav.Next(false, synthesis, ResearchScreenNav.Key.Research));
            Assert.AreEqual(synthesis, ResearchScreenNav.Next(false, research, ResearchScreenNav.Key.Recipes));
            Assert.IsNull(ResearchScreenNav.Next(false, synthesis, ResearchScreenNav.Key.Back));
            // 연구 탭: T = 닫기, K = 합성 탭, Backspace = 그대로
            Assert.IsNull(ResearchScreenNav.Next(true, research, ResearchScreenNav.Key.Research));
            Assert.AreEqual(synthesis, ResearchScreenNav.Next(true, research, ResearchScreenNav.Key.Recipes));
            Assert.AreEqual(research, ResearchScreenNav.Next(true, research, ResearchScreenNav.Key.Back));
            // 합성 탭: T · [연구] 탭 · Backspace = 연구 탭, K = 닫기
            Assert.AreEqual(research, ResearchScreenNav.Next(true, synthesis, ResearchScreenNav.Key.Research));
            Assert.AreEqual(research, ResearchScreenNav.Next(true, synthesis, ResearchScreenNav.Key.Back));
            Assert.IsNull(ResearchScreenNav.Next(true, synthesis, ResearchScreenNav.Key.Recipes));

            // 합성 탭으로 갈 때 고를 항목: 더블클릭 > 고른 레시피 노드 (K) > 없음 (합성 창이 고른 그대로)
            Assert.AreSame(_eco1, ResearchScreenNav.SynthesisPick(_eco1, _eco2));
            Assert.AreSame(_eco2, ResearchScreenNav.SynthesisPick(null, _eco2));
            Assert.IsNull(ResearchScreenNav.SynthesisPick(null, null));
            // 돌아올 때 고를 노드: 합성 탭에서 고른 것이 지금 분야면 그것, 아니면 떠날 때 고른 것 (분야는 그대로)
            Assert.AreSame(_eco2, ResearchScreenNav.ReturnPin(_eco2, _eco1, ResearchCategory.Production));
            Assert.AreSame(_eco1, ResearchScreenNav.ReturnPin(_complexRecipe, _eco1, ResearchCategory.Production), "다른 분야 레시피를 골랐으면 떠날 때 고른 것");
            Assert.IsNull(ResearchScreenNav.ReturnPin(_complexRecipe, null, ResearchCategory.Production));
            Assert.IsNull(ResearchScreenNav.ReturnPin(null, null, ResearchCategory.Production));

            // 더블클릭 = 두 번째 클릭만 (세 번째부터는 다시 한 번 클릭)
            Assert.IsFalse(ResearchNodeHit.IsDoubleClick(1));
            Assert.IsTrue(ResearchNodeHit.IsDoubleClick(2));
            Assert.IsFalse(ResearchNodeHit.IsDoubleClick(3));
            // 레시피 노드 번호는 레벨 노드 (1 ~ 8)와 겹치지 않음
            Assert.Greater(ResearchTreeLayer.RecipeKey, ResearchTreeModel.Levels);
            Assert.IsTrue(ResearchTreeLayer.IsRecipe(ResearchTreeLayer.RecipeKey + 3));
            Assert.AreEqual(3, ResearchTreeLayer.RecipeIndex(ResearchTreeLayer.RecipeKey + 3));
            Assert.IsFalse(ResearchTreeLayer.IsRecipe(ResearchTreeModel.Levels));
        }

        // ---------------- 실제 데이터 ----------------

        [Test]
        public void RecipeAssets_RowsFitFive()
        {
            // 설계 1-1: 기둥 오른쪽 한 줄 최대 5 (지금 데이터 최대 = 거주환경 1단계 5개) — 실제 레시피 · 설정 (그림자 공개 레벨)으로
            var config = AssetDatabase.LoadAssetAtPath<ResearchExpansionConfig>("Assets/_Project/Data/Research/ResearchExpansionConfig.asset");
            Assert.IsNotNull(config, "ResearchExpansionConfig");
            var rows = new Dictionary<(ResearchCategory, int), List<string>>();
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:RecipeData", new[] { "Assets/_Project/Data" }))
            {
                var r = AssetDatabase.LoadAssetAtPath<RecipeData>(AssetDatabase.GUIDToAssetPath(guid));
                var key = (r.ResearchCategory, ResearchRecipeBranch.ClampRow(config.ShadowLevelOffset + r.Stage));
                if (!rows.TryGetValue(key, out var list))
                    rows[key] = list = new List<string>();
                list.Add(r.name);
                n++;
            }
            Assert.Greater(n, 10, "레시피 에셋을 읽음");
            foreach (var pair in rows)
                Assert.LessOrEqual(pair.Value.Count, ResearchRecipeBranch.MaxPerRow, $"{pair.Key.Item1} Lv.{pair.Key.Item2} 줄: {string.Join(", ", pair.Value)}");
        }

        // ---------------- 도우미 ----------------

        private sealed class Rules : IStationRules
        {
            public StationRule Open = StationRule.None;
            public bool Allows(StationRule rule) => (Open & rule) != 0;
        }

        private static bool Inside(Rect outer, Rect inner)
            => inner.xMin >= outer.xMin - 1e-3f && inner.xMax <= outer.xMax + 1e-3f && inner.yMin >= outer.yMin - 1e-3f && inner.yMax <= outer.yMax + 1e-3f;

        /// <summary>겹침 (맞닿기 · 반 칸 밑은 겹침 아님).</summary>
        private static bool Touches(Rect a, Rect b)
            => a.xMin < b.xMax && a.xMax > b.xMin && a.yMin < b.yMax - 0.5f && a.yMax > b.yMin + 0.5f;

        private ResearchRecipeBranch Refresh(StationSimulation sim)
        {
            var branch = new ResearchRecipeBranch();
            branch.Refresh(sim, ResearchCategory.Production);
            return branch;
        }

        private static ResearchRecipeNode Node(ResearchRecipeBranch branch, RecipeData recipe)
        {
            int i = branch.IndexOf(recipe);
            Assert.GreaterOrEqual(i, 0, $"{recipe.name} 네모");
            return branch.Node(i);
        }

        private StationSimulation Sim(ResearchExpansionConfig expansion, params RecipeData[] more)
        {
            var recipes = new List<RecipeData> { _auto, _eco1, _eco2, _eco3, _complexRecipe };
            recipes.AddRange(more);
            return new StationSimulation(new StationSimulationSettings
            {
                Balance = _config,
                Grades = _grades,
                CoreModule = _core,
                Events = new List<GameEventData>(),
                Random01 = () => 0.5f,
                HazardRandom01 = () => 0.5f,
                ResearchCategories = new List<ResearchCategoryData> { _production },
                Recipes = recipes,
                ResearchExpansion = expansion,
            });
        }

        private static ModuleInstance Place(StationSimulation sim, ModuleData data, Vector3Int at)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, at, 0, out var m), $"{data.name} @ {at}");
            return m;
        }

        private ModuleData Module(string name, int recipeSlots)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = true;
            so.FindProperty("_displayName").stringValue = name.Replace("MD_Test", "시험 ");
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            so.FindProperty("_recipeSlots").intValue = recipeSlots;
            so.ApplyModifiedPropertiesWithoutUndo();
            return m;
        }

        private RecipeData Recipe(string name, ModuleData result, bool auto, int stage, string category = "Production", int unlockGrade = 0)
        {
            var r = Create<RecipeData>();
            r.name = name;
            var so = new SerializedObject(r);
            so.FindProperty("_displayName").stringValue = name.Replace("RC_Test", "시험 레시피 ");
            so.FindProperty("_result").objectReferenceValue = result;
            var ing = so.FindProperty("_ingredients");
            ing.arraySize = 1;
            ing.GetArrayElementAtIndex(0).FindPropertyRelative("Module").objectReferenceValue = _farm;
            ing.GetArrayElementAtIndex(0).FindPropertyRelative("Count").intValue = 1;
            so.FindProperty("_stage").intValue = stage;
            so.FindProperty("_unlockGrade").intValue = unlockGrade;
            so.FindProperty("_unlockedByDefault").boolValue = auto;
            var cat = so.FindProperty("_researchCategory");
            cat.enumValueIndex = Array.IndexOf(cat.enumNames, category);
            so.ApplyModifiedPropertiesWithoutUndo();
            return r;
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
