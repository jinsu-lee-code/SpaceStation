using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using SpaceStation.UI;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 연구 화면 ③-가 (docs/DESIGN_research_screen.md 1-4 · 1-6 · 3장 ③ · ③ 모양 결정):
    /// NodeLook 표 (상태끼리 밝기 15 % 넘게 또는 움직임 · 배지가 다름) · 줄기 모델 (상태 · 까닭 · 대표 비용이 옛 창 판정과 같음) ·
    /// 시작 · 취소 · 할인 (옛 창과 같은 비용 · 결과) · 자리 (줄기 · 이웃 · 카드가 화면 안이고 탭 머리 · 경보 배너 칸 · 자원 창과 안 겹침) · 층 미끄러짐 · 아이콘.
    /// </summary>
    public class ResearchTreeTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private ModuleData _core, _lab;
        private StationGradeConfig _grades;
        private ResearchLevelCapConfig _caps;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 4;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 200), R(ResourceType.Water, 200), R(ResourceType.Food, 200), R(ResourceType.Metal, 200));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 1000), R(ResourceType.Water, 1000), R(ResourceType.Food, 1000), R(ResourceType.Metal, 1000));
            b.FindProperty("_minPowerEfficiency").floatValue = 0.25f;
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0f;
            b.FindProperty("_startingSatisfaction").floatValue = 70f;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module(removable: false);
            _lab = Module();
            var l = new SerializedObject(_lab);
            l.FindProperty("_researchSlots").intValue = 1;
            l.ApplyModifiedPropertiesWithoutUndo();

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 2;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_displayName").stringValue = "소형";
            list.GetArrayElementAtIndex(1).FindPropertyRelative("_displayName").stringValue = "중형";
            list.GetArrayElementAtIndex(1).FindPropertyRelative("_minPopulation").intValue = 999; // 등급 1은 도달 불가
            g.ApplyModifiedPropertiesWithoutUndo();

            _caps = Caps(4, 15);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null)
                    Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- NodeLook 표 ----------------

        [Test]
        public void NodeLook_StatesDifferByBrightness()
        {
            // 설계 3장 ③: 상태끼리 밝기 15 % 넘게 차이 또는 움직임 · 배지가 다름 (색약 — 흑백으로 바꿔도 구분). 이웃한 상태만이 아니라 모든 쌍을 봄
            var all = NodeLooks.All;
            for (int i = 0; i < all.Length; i++)
            {
                for (int j = i + 1; j < all.Length; j++)
                {
                    var a = all[i].Look;
                    var b = all[j].Look;
                    bool bright = Mathf.Abs(a.Brightness - b.Brightness) > 0.15f + 1e-4f;
                    bool other = a.Motion != b.Motion || a.Badge != b.Badge;
                    Assert.IsTrue(bright || other, $"{all[i].Name} ↔ {all[j].Name}: 밝기 {a.Brightness:0.00} / {b.Brightness:0.00} · 움직임 · 배지 같음");
                }
            }
            // 1-4 표 순서 (빈자리 · 아직 · 시작 가능 · 진행 중 · 멈춤 · 켜짐)의 이웃끼리도 따로
            var order = new[] { NodeLooks.Empty, NodeLooks.LockedCondition, NodeLooks.Startable, NodeLooks.Researching, NodeLooks.Paused, NodeLooks.Lit };
            for (int i = 0; i + 1 < order.Length; i++)
                Assert.IsTrue(Mathf.Abs(order[i].Brightness - order[i + 1].Brightness) > 0.15f || order[i].Motion != order[i + 1].Motion || order[i].Badge != order[i + 1].Badge, $"표 {i} ↔ {i + 1}");
        }

        [Test]
        public void NodeLook_TableMatchesDesign()
        {
            Assert.AreEqual(NodeOutline.Dashed, NodeLooks.Empty.Outline);
            Assert.AreEqual(0.2f, NodeLooks.Empty.Brightness, Eps);
            Assert.AreEqual(NodeOutline.Thin, NodeLooks.LockedCondition.Outline);
            Assert.AreEqual(NodeBadge.Lock, NodeLooks.LockedCondition.Badge, "조건 미달 = 자물쇠");
            Assert.AreEqual(NodeBadge.None, NodeLooks.Locked.Badge, "앞 레벨만 남음 = 배지 없음 (자물쇠가 줄줄이 붙지 않게)");
            Assert.AreEqual(NodeMotion.Breathe, NodeLooks.Startable.Motion);
            Assert.AreEqual(0.7f, NodeLooks.Startable.At(0f), Eps, "숨쉬기 시작 = 70 %");
            Assert.AreEqual(0.85f, NodeLooks.Startable.At(NodeLooks.BreatheSeconds * 0.5f), Eps, "반 주기 = 85 %");
            Assert.AreEqual(0.7f, NodeLooks.Startable.At(NodeLooks.BreatheSeconds), Eps, "2초 주기");
            Assert.IsTrue(NodeLooks.Researching.Ring && NodeLooks.Paused.Ring, "진행 중 · 멈춤 = 둘레 테");
            Assert.AreEqual(NodeMotion.Flow, NodeLooks.Researching.Motion);
            Assert.AreEqual(NodeBadge.Pause, NodeLooks.Paused.Badge);
            Assert.AreEqual(0.6f, NodeLooks.Paused.At(0.3f), Eps, "깜빡임 켜짐 = 60 %");
            Assert.Less(NodeLooks.Paused.At(0.8f), 0.35f, "깜빡임 꺼짐");
            Assert.AreEqual(0.6f, NodeLooks.Paused.At(1.3f), Eps, "1초 주기");
            Assert.AreEqual(NodeOutline.Thick, NodeLooks.Lit.Outline);
            Assert.IsTrue(NodeLooks.Lit.Filled);
            Assert.AreEqual(1f, NodeLooks.Lit.Brightness, Eps);
            Assert.Greater(NodeLooks.Lit.Glow, NodeLooks.Researching.Glow, "켜짐 = 가장 큰 빛 번짐");
            Assert.AreEqual(NodeMotion.Breathe, NodeLooks.NeighborStartable.Motion, "시작 가능한 것이 있는 이웃 = 숨쉬기");

            // 밝기 → 색: 한 색에 밝기만 곱함 (흑백 밝기도 같은 순서)
            float Lum(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            Assert.Less(Lum(NodeLooks.Tint(NodeLooks.Empty.Brightness)), Lum(NodeLooks.Tint(NodeLooks.Locked.Brightness)));
            Assert.Less(Lum(NodeLooks.Tint(NodeLooks.Paused.Brightness)), Lum(NodeLooks.Tint(NodeLooks.Researching.Brightness)));
            Assert.Less(Lum(NodeLooks.Tint(NodeLooks.Researching.Brightness)), Lum(NodeLooks.Tint(NodeLooks.Lit.Brightness)));
        }

        // ---------------- 줄기 모델 ----------------

        [Test]
        public void Tree_Level0_NoLab_StartableButNotNow_SameReasonAsOldWindow()
        {
            var c = Category(R(ResourceType.Metal, 30));
            var sim = Sim(c);
            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Maintenance);

            var n1 = model.Node(1);
            Assert.AreEqual(ResearchNodeState.Startable, n1.State, "조건 (등급 · 인구)은 채움");
            Assert.IsFalse(n1.CanStartNow);
            Assert.AreEqual(sim.CanStartResearch(c), n1.Check);
            Assert.AreEqual(ResearchStartResult.NoFreeLab, n1.Check);
            Assert.AreEqual(ResearchView.Reason(sim, n1.Check, c, 1), n1.Reason, "옛 창과 같은 글");
            Assert.AreEqual("연구소 필요", n1.Reason);
            Assert.AreEqual(NodeLooks.StartableWaiting.Motion, NodeLooks.For(n1).Motion, "지금 못 하면 숨쉬지 않음");

            var n2 = model.Node(2);
            Assert.AreEqual(ResearchNodeState.Locked, n2.State);
            Assert.IsTrue(n2.ConditionUnmet, "Lv.2 = 등급 1 필요 (도달 불가)");
            Assert.AreEqual(ResearchActions.Reason(sim, ResearchStartResult.GradeTooLow, c, 2), n2.Reason);
            Assert.AreEqual("중형 등급 필요", n2.Reason);
            for (int level = 3; level <= ResearchTreeModel.Levels; level++)
                Assert.AreEqual(ResearchNodeState.Empty, model.Node(level).State, $"Lv.{level} = 데이터에 없음 = 빈자리");
            Assert.AreEqual(1, model.NextLevel);
        }

        [Test]
        public void Tree_WithLab_Startable_KeyCostIsBiggest()
        {
            var c = Category(R(ResourceType.Oxygen, 20), R(ResourceType.Metal, 30));
            var sim = Sim(c);
            Assert.IsTrue(sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out _));
            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Maintenance);
            var n1 = model.Node(1);
            Assert.AreEqual(ResearchStartResult.Ok, sim.CanStartResearch(c));
            Assert.AreEqual(ResearchNodeState.Startable, n1.State);
            Assert.IsTrue(n1.CanStartNow);
            Assert.IsNull(n1.Reason);
            Assert.IsTrue(n1.HasKeyCost);
            Assert.AreEqual(ResourceType.Metal, n1.KeyCost.Type, "모자란 것이 없으면 가장 큰 비용");
            Assert.AreEqual(30f, n1.KeyCost.Amount, Eps);
            Assert.IsFalse(n1.KeyCostShort);
            Assert.AreEqual(1, ResearchStartable.CountIn(sim, c), "이웃 숨쉬기 판정 = 배지와 같은 판정");
            Assert.IsTrue(ResearchTreeModel.Neighbor(sim, ResearchCategory.Maintenance).HasStartable);
            Assert.IsFalse(ResearchTreeModel.Neighbor(sim, ResearchCategory.Maintenance, tutorialAllowed: false).HasStartable, "튜토리얼이 막으면 숨쉬지 않음");
        }

        [Test]
        public void Tree_InsufficientResources_KeyCostIsMostLacking()
        {
            var c = Category(R(ResourceType.Metal, 500), R(ResourceType.Oxygen, 300), R(ResourceType.Water, 100));
            var sim = Sim(c);
            sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out _);
            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Maintenance);
            var n1 = model.Node(1);
            Assert.AreEqual(ResearchStartResult.InsufficientResources, sim.CanStartResearch(c));
            Assert.AreEqual(ResearchStartResult.InsufficientResources, n1.Check);
            Assert.AreEqual(ResearchNodeState.Startable, n1.State);
            Assert.IsFalse(n1.CanStartNow);
            Assert.AreEqual("자원 부족", n1.Reason);
            Assert.AreEqual(ResearchView.Reason(sim, n1.Check, c, 1), n1.Reason);
            Assert.AreEqual(ResourceType.Metal, n1.KeyCost.Type, "금속 200 / 500 = 가장 모자람 (산소 200 / 300보다)");
            Assert.IsTrue(n1.KeyCostShort);
            Assert.AreEqual(0, ResearchStartable.CountIn(sim, c));
        }

        [Test]
        public void Tree_KeyCost_MergesRowsAndPicksLowestCover()
        {
            var res = Sim(Category()).Resources; // 재고 200씩
            var cost = new List<ResourceAmount> { R(ResourceType.Oxygen, 150), R(ResourceType.Metal, 120), R(ResourceType.Oxygen, 100) };
            Assert.IsTrue(ResearchTreeModel.KeyCost(cost, res, out var key, out bool shortfall));
            Assert.AreEqual(ResourceType.Oxygen, key.Type, "같은 자원 두 줄 = 250 → 모자람");
            Assert.AreEqual(250f, key.Amount, Eps);
            Assert.IsTrue(shortfall);
            Assert.IsFalse(ResearchTreeModel.KeyCost(new List<ResourceAmount>(), res, out _, out _), "비용 없음");
        }

        [Test]
        public void Tree_PopulationTooLow_Locked()
        {
            _caps = Caps(10, 15);
            var c = Category(R(ResourceType.Metal, 30));
            var sim = Sim(c);
            sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out _);
            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Maintenance);
            var n1 = model.Node(1);
            Assert.AreEqual(ResearchStartResult.PopulationTooLow, sim.CanStartResearch(c));
            Assert.AreEqual(ResearchNodeState.Locked, n1.State);
            Assert.IsTrue(n1.ConditionUnmet);
            Assert.IsFalse(n1.PopulationMet);
            Assert.AreEqual(ResearchView.Reason(sim, ResearchStartResult.PopulationTooLow, c, 1), n1.Reason);
            Assert.AreEqual("인구 10명 필요 (현재 4)", n1.Reason);
            Assert.AreEqual(NodeBadge.Lock, NodeLooks.For(n1).Badge);
        }

        [Test]
        public void Tree_Researching_Paused_Lit()
        {
            var c = Category(R(ResourceType.Metal, 30));
            var sim = Sim(c);
            sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out var lab);
            Assert.AreEqual(ResearchStartResult.Ok, ResearchActions.Start(sim, c, false));
            for (int i = 0; i < 10; i++)
                sim.Tick(1f);
            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Maintenance);
            var project = sim.Research.GetProject(c);
            var n1 = model.Node(1);
            Assert.AreEqual(ResearchNodeState.Researching, n1.State);
            Assert.AreEqual(project.Progress, n1.Progress, Eps);
            Assert.AreEqual(project.RemainingSeconds, n1.RemainingSeconds, Eps);
            Assert.Greater(n1.Progress, 0f);

            sim.Damage.Damage(lab);
            for (int i = 0; i < 5; i++)
                sim.Tick(1f);
            model.Refresh(sim, ResearchCategory.Maintenance);
            n1 = model.Node(1);
            Assert.AreEqual(ResearchNodeState.Paused, n1.State, "연구소가 파손 = 멈춤");
            Assert.AreEqual(project.Progress, n1.Progress, Eps, "진행률 유지");
            Assert.IsTrue(float.IsInfinity(n1.RemainingSeconds));
            Assert.AreEqual(NodeBadge.Pause, NodeLooks.For(n1).Badge);

            sim.Research.SetLevel(c, 1);
            sim.Research.Cancel(c);
            model.Refresh(sim, ResearchCategory.Maintenance);
            Assert.AreEqual(ResearchNodeState.Lit, model.Node(1).State);
            Assert.AreEqual(1f, model.Node(1).Progress, Eps);
            var n2 = model.Node(2);
            Assert.AreEqual(sim.CanStartResearch(c), n2.Check, "다음 레벨 = 옛 창 판정 그대로");
            Assert.AreEqual(ResearchStartResult.GradeTooLow, n2.Check);
            Assert.AreEqual(ResearchNodeState.Locked, n2.State);
            Assert.AreEqual(ResearchView.Reason(sim, n2.Check, c, 2), n2.Reason);
            Assert.AreEqual(2, model.NextLevel);
        }

        [Test]
        public void Tree_FutureLevel_NeedsPrevious()
        {
            _caps = Caps(4, 4); // Lv.2도 등급 0 · 인구 4 → 앞 레벨만 남음
            var c = Category(R(ResourceType.Metal, 30));
            var sim = Sim(c);
            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Maintenance);
            var n2 = model.Node(2);
            Assert.AreEqual(ResearchNodeState.Locked, n2.State);
            Assert.IsFalse(n2.ConditionUnmet, "자기 조건은 채움");
            Assert.IsFalse(n2.PreviousDone);
            Assert.AreEqual("Lv.1 먼저", n2.Reason);
            Assert.AreEqual(NodeBadge.None, NodeLooks.For(n2).Badge);
        }

        [Test]
        public void Tree_MissingCategory_AllEmpty()
        {
            var sim = Sim(Category(R(ResourceType.Metal, 30)));
            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Energy); // 판에 없는 분야
            Assert.IsNull(model.Data);
            for (int level = 1; level <= ResearchTreeModel.Levels; level++)
                Assert.AreEqual(ResearchNodeState.Empty, model.Node(level).State);
            Assert.AreEqual(0, model.NextLevel);
            Assert.IsNull(ResearchTreeModel.Neighbor(sim, ResearchCategory.Energy).Data);
        }

        // ---------------- 시작 · 취소 · 할인 (옛 창과 같음) ----------------

        [Test]
        public void Actions_StartCancel_SameAsOldWindow()
        {
            var c = Category(R(ResourceType.Metal, 30));
            var sim = Sim(c);
            Assert.AreEqual(ResearchStartResult.NoFreeLab, ResearchActions.Start(sim, c, false), "연구소 없음");
            sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out _);
            float metal = sim.Resources.GetStock(ResourceType.Metal);
            Assert.AreEqual(ResearchStartResult.Ok, ResearchActions.Start(sim, c, wantPoint: true), "포인트가 없으면 할인 없이 시작");
            Assert.AreEqual(metal - 30f, sim.Resources.GetStock(ResourceType.Metal), Eps, "시작 비용 = 금속 30 (옛 창과 같음)");
            Assert.IsNotNull(sim.Research.GetProject(c));
            Assert.AreEqual(ResearchStartResult.AlreadyResearching, ResearchActions.Start(sim, c, false));

            Assert.IsTrue(ResearchActions.Cancel(sim, c));
            Assert.IsNull(sim.Research.GetProject(c));
            Assert.AreEqual(metal - 30f, sim.Resources.GetStock(ResourceType.Metal), Eps, "취소해도 돌려받지 않음");
            Assert.IsFalse(ResearchActions.Cancel(sim, c), "진행 중이 아니면 취소 없음");
            Assert.IsFalse(ResearchActions.Cancel(sim, null));
            Assert.AreEqual(ResearchStartResult.Unknown, ResearchActions.Start(sim, null, false));
        }

        [Test]
        public void Actions_PointDiscount_SameAsOldWindow()
        {
            var c = Category(R(ResourceType.Metal, 30));
            var sim = Sim(c);
            sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out _);
            Assert.IsFalse(ResearchActions.PointUsable(sim, true), "포인트 0 = 할인 못 씀");
            Assert.AreEqual("", ResearchActions.DiscountNote(sim, true));
            GivePoint(sim);
            Assert.AreEqual(1, sim.Supply.ResearchPoints);
            Assert.IsTrue(ResearchActions.PointUsable(sim, true));
            Assert.IsFalse(ResearchActions.PointUsable(sim, false), "꺼 두면 안 씀");
            StringAssert.Contains("-20%", ResearchActions.DiscountNote(sim, true));
            StringAssert.Contains("보유 1", ResearchActions.PointButtonText(sim, true));

            // 모델의 다음 레벨 비용 = 할인 반영 (옛 창 비용 줄과 같은 GetResearchStartCost)
            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Maintenance, usePoint: true);
            Assert.AreEqual(24f, model.Node(1).Cost[0].Amount, Eps, "금속 30 × 0.8");
            Assert.AreEqual(sim.GetResearchStartCost(c, true)[0].Amount, model.Node(1).Cost[0].Amount, Eps);

            float metal = sim.Resources.GetStock(ResourceType.Metal);
            Assert.AreEqual(ResearchStartResult.Ok, ResearchActions.Start(sim, c, wantPoint: true));
            Assert.AreEqual(metal - 24f, sim.Resources.GetStock(ResourceType.Metal), Eps);
            Assert.AreEqual(0, sim.Supply.ResearchPoints, "포인트 1개 사용");
        }

        [Test]
        public void Actions_ReasonAndTime_SameText()
        {
            var a = Category(R(ResourceType.Metal, 30));
            var b = CategoryIn(ResearchCategory.Defense, R(ResourceType.Metal, 30));
            var sim = Sim(a, b);
            foreach (ResearchStartResult r in System.Enum.GetValues(typeof(ResearchStartResult)))
                Assert.AreEqual(ResearchView.Reason(sim, r, a, 1), ResearchActions.Reason(sim, r, a, 1), r.ToString());
            Assert.AreEqual("연구소 필요", ResearchActions.Reason(sim, ResearchStartResult.NoFreeLab, a, 1));
            sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out _);
            ResearchActions.Start(sim, a, false);
            Assert.AreEqual(ResearchStartResult.NoFreeLab, sim.CanStartResearch(b));
            Assert.AreEqual("빈 연구소 없음", ResearchActions.Reason(sim, ResearchStartResult.NoFreeLab, b, 1));
            Assert.AreEqual("자원 부족", ResearchActions.Reason(sim, ResearchStartResult.InsufficientResources, b, 1));
            Assert.IsNull(ResearchActions.Reason(sim, ResearchStartResult.Ok, b, 1));
            foreach (float s in new[] { 0f, 0.2f, 59.5f, 61f, 600f, 99 * 60f + 1f, float.PositiveInfinity })
                Assert.AreEqual(ResearchView.FormatTime(s), ResearchActions.FormatTime(s), s.ToString());
            Assert.AreEqual("1:01", ResearchActions.FormatTime(61f));
            Assert.AreEqual("-", ResearchActions.FormatTime(float.PositiveInfinity));
        }

        // ---------------- 자리 ----------------

        private static readonly Vector2[] Canvases =
        {
            new Vector2(1920f, 1080f), new Vector2(1440f, 1080f), new Vector2(2560f, 1080f),
            new Vector2(1663f, 1247f), // 4:3 화면 (CanvasScaler 가로 · 세로 반반)
            new Vector2(1477f, 831f),  // UI 크기 130 %
        };

        [Test]
        public void Layout_StemAndNeighbors_InsideScreen_NoOverlap()
        {
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                string at = $"{canvas.x}×{canvas.y}";
                var screen = new Rect(-canvas.x * 0.5f + 8f, -canvas.y * 0.5f + 8f, canvas.x - 16f, canvas.y - 16f);
                float half = l.NodeHeight * 0.5f;
                for (int level = 1; level <= ResearchTreeModel.Levels; level++)
                {
                    var p = l.Level(level);
                    Assert.IsTrue(Inside(screen, new Rect(p.x - l.NodeHalfWidth, p.y - half, 2f * l.NodeHalfWidth, 2f * half)), $"{at} Lv.{level} 화면 안");
                    if (level > 1)
                        Assert.GreaterOrEqual(p.y - l.Level(level - 1).y, l.NodeHeight * 1.1f, $"{at} Lv.{level} 노드끼리 안 겹침 (사이 선이 보임)");
                }
                var resource = l.ResourceNominal();
                float rightY = l.RightNeighborY(resource.yMin);
                var stem = l.StemRect;
                var others = new List<(string, Rect)> { ("탭 머리", l.TabHead), ("경보 배너 칸", l.NoticeColumn), ("Esc", l.Esc), ("안내 줄", l.Hint) };
                foreach (var (name, rect) in others)
                    Assert.IsFalse(stem.Overlaps(rect), $"{at} 줄기 ↔ {name}");
                Assert.IsFalse(stem.Overlaps(resource), $"{at} 줄기 ↔ 자원 창");
                foreach (var side in ResearchScreenLayout.Sides)
                {
                    var center = side == ResearchScreenSide.Right ? new Vector2(l.SideX, rightY) : l.Neighbor(side);
                    var n = ResearchTreeLayout.NeighborRect(side, center);
                    Assert.IsTrue(Inside(screen, n), $"{at} {side} 이웃 (이름 칸 포함) 화면 안");
                    Assert.IsFalse(n.Overlaps(stem), $"{at} {side} 이웃 ↔ 줄기");
                    Assert.IsFalse(n.Overlaps(resource), $"{at} {side} 이웃 ↔ 자원 창");
                    foreach (var (name, rect) in others)
                        Assert.IsFalse(n.Overlaps(rect), $"{at} {side} 이웃 ↔ {name}");
                }
                // 가운데 분야 이름 글 (줄기 왼쪽 Lv.1 ~ 2)
                var title = l.TitleRect;
                Assert.IsTrue(Inside(screen, title), $"{at} 분야 이름 화면 안");
                Assert.IsFalse(title.Overlaps(stem), $"{at} 분야 이름 ↔ 줄기");
                Assert.IsFalse(title.Overlaps(resource), $"{at} 분야 이름 ↔ 자원 창");
                foreach (var (name, rect) in others)
                    Assert.IsFalse(title.Overlaps(rect), $"{at} 분야 이름 ↔ {name}");
                foreach (var side in ResearchScreenLayout.Sides)
                    Assert.IsFalse(title.Overlaps(ResearchTreeLayout.NeighborRect(side, side == ResearchScreenSide.Right ? new Vector2(l.SideX, rightY) : l.Neighbor(side))), $"{at} 분야 이름 ↔ {side} 이웃");
                Assert.Less(title.yMax, l.Level(3).y - l.NodeHeight * 0.5f + 1f, $"{at} 분야 이름은 Lv.3 줄 (⑧ 연계 가지) 아래");
                // 줄기 끝 ↔ 이웃 사이 = 다리 마름모 자리 (⑥)
                Assert.GreaterOrEqual(l.Gap, ResearchTreeLayout.MinGap * l.Scale - Eps, $"{at} 다리 자리");
                foreach (var side in ResearchScreenLayout.Sides)
                {
                    l.NeighborLink(side, rightY, out var from, out var to);
                    var slot = l.BridgeSlot(side, rightY);
                    Assert.GreaterOrEqual(Vector2.Distance(slot, from), ResearchTreeLayout.BridgeGap * 0.5f, $"{at} {side} 다리 자리 ↔ 줄기 끝");
                    Assert.GreaterOrEqual(Vector2.Distance(slot, to), ResearchTreeLayout.BridgeGap * 0.5f, $"{at} {side} 다리 자리 ↔ 이웃");
                }
            }
            var full = ResearchTreeLayout.Compute(new Vector2(1920f, 1080f));
            Assert.AreEqual(1f, full.Scale, Eps, "1080에서는 줄이지 않음");
            Assert.AreEqual(56f, full.NodeHeight, Eps);
            Assert.That(full.Spacing, Is.InRange(70f, ResearchTreeLayout.MaxSpacing), "간격 약 78 (1-1)");
            Assert.AreEqual(ResearchTreeLayout.MaxSpacing, ResearchTreeLayout.Compute(new Vector2(1663f, 1247f)).Spacing, Eps, "높은 화면 = 78");
            Assert.Less(ResearchTreeLayout.Compute(new Vector2(1477f, 831f)).Scale, 1f, "낮은 화면 = 줄기를 줄임");
        }

        [Test]
        public void Layout_Cards_InsideScreen_AvoidHudAndNodes()
        {
            var pinnedSize = new Vector2(ResearchNodeCard.Width, 340f);
            var hoverSize = new Vector2(ResearchNodeCard.Width, 260f);
            var avoid = new List<Rect>();
            var extra = new List<Rect>();
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                string at = $"{canvas.x}×{canvas.y}";
                var resource = l.ResourceNominal();
                float rightY = l.RightNeighborY(resource.yMin);
                var screen = new Rect(-canvas.x * 0.5f + ResearchTreeLayout.Margin - 0.5f, -canvas.y * 0.5f + ResearchTreeLayout.Margin - 0.5f,
                    canvas.x - 2f * ResearchTreeLayout.Margin + 1f, canvas.y - 2f * ResearchTreeLayout.Margin + 1f);
                for (int level = 1; level <= ResearchTreeModel.Levels; level++)
                {
                    extra.Clear();
                    extra.Add(resource);
                    l.AvoidRects(avoid, rightY, extra);
                    var p = ResearchTreeLayout.PlaceCard(l.Level(level), l.NodeHalfWidth, pinnedSize, canvas, avoid);
                    var card = ResearchTreeLayout.CardRect(p, pinnedSize);
                    Assert.IsTrue(Inside(screen, card), $"{at} Lv.{level} 고정 카드 화면 안");
                    foreach (var a in avoid)
                        Assert.IsFalse(a.Overlaps(card), $"{at} Lv.{level} 고정 카드가 {a}와 겹침");
                    Assert.Less(Mathf.Abs(p.y - l.Level(level).y), canvas.y * 0.5f, $"{at} Lv.{level} 카드가 노드 가까이");
                    if (canvas.y < 1000f)
                        continue; // 아주 낮은 화면 (UI 130 %)은 카드 둘이 함께 들어갈 자리가 없을 수 있음 — 하나만 봄
                    // 안내 카드 (다른 노드) = 고정 카드도 피함
                    int other = level < ResearchTreeModel.Levels ? level + 1 : level - 1;
                    extra.Add(card);
                    l.AvoidRects(avoid, rightY, extra);
                    var h = ResearchTreeLayout.CardRect(ResearchTreeLayout.PlaceCard(l.Level(other), l.NodeHalfWidth, hoverSize, canvas, avoid), hoverSize);
                    Assert.IsTrue(Inside(screen, h), $"{at} Lv.{other} 안내 카드 화면 안");
                    foreach (var a in avoid)
                        Assert.IsFalse(a.Overlaps(h), $"{at} Lv.{other} 안내 카드가 {a}와 겹침 (고정 카드 Lv.{level})");
                }
            }
        }

        [Test]
        public void Layout_OctaModelAndChips_InsideScreen_NoOverlap()
        {
            // ③-나: 정팔면체 모형 (오른쪽 아래) · 연구 칩 줄 (분야 이름 아래)이 화면 안 · 다른 칸과 안 겹침
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                string at = $"{canvas.x}×{canvas.y}";
                var screen = new Rect(-canvas.x * 0.5f + 8f, -canvas.y * 0.5f + 8f, canvas.x - 16f, canvas.y - 16f);
                var resource = l.ResourceNominal();
                float rightY = l.RightNeighborY(resource.yMin);
                var octa = l.OctaRect;
                var chips = l.ChipRowRect;
                Assert.GreaterOrEqual(octa.width, ResearchTreeLayout.OctaMinSize * l.Scale - Eps, $"{at} 모형 최소 크기");
                Assert.LessOrEqual(octa.width, ResearchTreeLayout.OctaSize * l.Scale + Eps, $"{at} 모형 최대 260 × 배율");
                Assert.AreEqual(octa.width * (1f + ResearchTreeLayout.OctaCaption / ResearchTreeLayout.OctaSize), octa.height, 1e-3f, $"{at} 정사각 그림 + 이름 줄");
                Assert.AreEqual(octa.width / ResearchTreeLayout.OctaSize, l.OctaScale, Eps);
                Assert.IsTrue(Inside(screen, octa), $"{at} 모형 화면 안 {octa}");
                Assert.IsTrue(Inside(screen, chips), $"{at} 칩 줄 화면 안 {chips}");
                Assert.IsTrue(Inside(octa, l.OctaImage), $"{at} 그림 칸은 모형 칸 안");
                var others = new List<(string, Rect)>
                {
                    ("탭 머리", l.TabHead), ("경보 배너 칸", l.NoticeColumn), ("Esc", l.Esc), ("안내 줄", l.Hint), ("줄기", l.StemRect),
                    ("분야 이름", l.TitleRect), ("자원 창", resource), ("아래 알림 줄 띠", l.StatusBand),
                };
                foreach (var side in ResearchScreenLayout.Sides)
                {
                    var center = side == ResearchScreenSide.Right ? new Vector2(l.SideX, rightY) : l.Neighbor(side);
                    others.Add(($"{side} 이웃", ResearchTreeLayout.NeighborRect(side, center)));
                    var slot = l.BridgeSlot(side, rightY);
                    float r = ResearchTreeLayout.BridgeReserve * 0.5f;
                    others.Add(($"{side} 다리 자리", new Rect(slot.x - r, slot.y - r, 2f * r, 2f * r)));
                }
                foreach (var (name, rect) in others)
                {
                    Assert.IsFalse(octa.Overlaps(rect), $"{at} 모형 ↔ {name} ({octa} / {rect})");
                    if (name != "분야 이름")
                        Assert.IsFalse(chips.Overlaps(rect), $"{at} 칩 줄 ↔ {name} ({chips} / {rect})");
                }
                Assert.IsFalse(chips.Overlaps(l.TitleRect), $"{at} 칩 줄은 분야 이름 바로 아래");
                Assert.AreEqual(l.TitleRect.yMin - ResearchTreeLayout.ChipRowGap, chips.yMax, Eps);
                Assert.AreEqual(l.TitleRect.xMax, chips.xMax, Eps, $"{at} 칩 줄 오른쪽 끝 = 분야 이름 오른쪽 끝");
                Assert.IsFalse(octa.Overlaps(chips), $"{at} 모형 ↔ 칩 줄");
                Assert.Less(chips.yMax, l.Level(3).y - l.NodeHeight * 0.5f, $"{at} 칩 줄은 Lv.3 줄 (⑧ 연계 가지) 아래");

                // 자원 창이 길어져 오른쪽 이웃이 내려와도 모형과 안 겹침 (Esc 위에 둔 화면 = 모형 위에 섬)
                foreach (float height in new[] { 520f, 650f, 800f })
                {
                    float y = l.RightNeighborY(l.ResourceNominal(height).yMin);
                    var n = ResearchTreeLayout.NeighborRect(ResearchScreenSide.Right, new Vector2(l.SideX, y));
                    Assert.IsFalse(n.Overlaps(octa), $"{at} 자원 창 {height} → 오른쪽 이웃 {n} ↔ 모형 {octa}");
                    Assert.IsFalse(n.Overlaps(l.Esc), $"{at} 자원 창 {height} → 오른쪽 이웃 ↔ Esc");
                }
            }
            var full = ResearchTreeLayout.Compute(new Vector2(1920f, 1080f));
            Assert.AreEqual(ResearchTreeLayout.OctaPlacement.BesideEsc, full.OctaWhere, "16:9 = Esc 왼쪽");
            Assert.AreEqual(ResearchTreeLayout.OctaSize, full.OctaImageSize, Eps, "16:9 = 260");
            Assert.AreEqual(full.Esc.xMin - ResearchTreeLayout.OctaGap, full.OctaRect.xMax, Eps);
            Assert.IsFalse(full.OctaRect.Overlaps(full.CardColumn), "16:9 = 줄기 오른쪽 카드 칸을 비움");
            var four = ResearchTreeLayout.Compute(new Vector2(1440f, 1080f));
            Assert.AreEqual(ResearchTreeLayout.OctaPlacement.AboveEsc, four.OctaWhere, "4:3 = Esc 위 (Esc 왼쪽은 카드 칸과 겹침)");
            Assert.IsFalse(four.OctaRect.Overlaps(four.CardColumn), "4:3도 카드 칸을 비움");
            Assert.GreaterOrEqual(four.OctaImageSize, 200f, "4:3도 200 넘게");
        }

        [Test]
        public void Chips_LabRecipePoint_WarnWhenFull()
        {
            var c = Category(R(ResourceType.Metal, 30));
            var sim = Sim(c);
            var chips = new ResearchChip[ResearchChipRow.MaxChips];
            Assert.AreEqual(2, ResearchChipRow.Fill(sim, chips), "레시피 연구 슬롯이 없으면 칩 둘 (연구소 · 포인트)");
            Assert.AreEqual("연구소", chips[0].Label);
            Assert.AreEqual("없음", chips[0].Value);
            Assert.IsTrue(chips[0].Warn, "연구소가 없음 = 경고");
            Assert.AreEqual("포인트", chips[1].Label);
            Assert.AreEqual("0", chips[1].Value);
            Assert.IsFalse(chips[1].Warn);

            sim.Grid.TryPlace(_lab, Vector3Int.left, 0, out _);
            ResearchChipRow.Fill(sim, chips);
            Assert.AreEqual("0/1", chips[0].Value, "연구소 1 · 쓰는 것 0");
            Assert.IsFalse(chips[0].Warn);
            StringAssert.DoesNotContain(HudTheme.Icon("warning"), ResearchChipRow.Text(chips[0]));
            Assert.AreEqual(ResearchStartResult.Ok, ResearchActions.Start(sim, c, false));
            ResearchChipRow.Fill(sim, chips);
            Assert.AreEqual("1/1", chips[0].Value);
            Assert.IsTrue(chips[0].Warn, "꽉 참 = 경고");
            string warned = ResearchChipRow.Text(chips[0]);
            StringAssert.StartsWith(HudTheme.Icon("warning"), warned, "경고는 아이콘으로 (색만 X)");
            StringAssert.Contains(HudTheme.Icon("research"), warned);

            GivePoint(sim);
            ResearchChipRow.Fill(sim, chips);
            Assert.AreEqual(sim.Supply.ResearchPoints.ToString(), chips[1].Value);
            Assert.AreEqual("1", chips[1].Value);
            foreach (var chip in chips)
                if (chip.Label != null)
                    StringAssert.DoesNotContain(" ", ResearchChipRow.Text(chip), "글꼴에 없는 U+00A0 금지");
            Assert.AreEqual(0, ResearchChipRow.Fill(null, chips));
        }

        [Test]
        public void Chips_RecipeSlotChip_OnlyWhenSlotsExist()
        {
            var c = Category(R(ResourceType.Metal, 30));
            var expansion = Create<ResearchExpansionConfig>();
            expansion.EditorSet(new List<RecipeResearchCost>(), new List<LinkedResearchData>());
            var recipeLab = Module();
            var so = new SerializedObject(recipeLab);
            so.FindProperty("_recipeSlots").intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
            var sim = new StationSimulation(new StationSimulationSettings
            {
                Balance = _config,
                Grades = _grades,
                CoreModule = _core,
                Events = null,
                Random01 = () => 0f,
                ResearchCategories = new[] { c },
                ResearchCaps = _caps,
                Recipes = new List<RecipeData>(),
                ResearchExpansion = expansion,
            });
            var chips = new ResearchChip[ResearchChipRow.MaxChips];
            sim.Tick(0.1f);
            Assert.AreEqual(0, sim.ResearchExpansion.RecipeSlots);
            Assert.AreEqual(2, ResearchChipRow.Fill(sim, chips), "레시피 슬롯 0 = 레시피 칩 없음");
            Assert.IsTrue(sim.Grid.TryPlace(recipeLab, Vector3Int.right, 0, out _));
            sim.Tick(0.1f);
            Assert.AreEqual(1, sim.ResearchExpansion.RecipeSlots);
            Assert.AreEqual(3, ResearchChipRow.Fill(sim, chips), "레시피 슬롯이 생기면 칩 셋");
            Assert.AreEqual("레시피", chips[1].Label, "연구소 · 레시피 · 포인트 순서");
            Assert.AreEqual("0/1", chips[1].Value);
            Assert.IsFalse(chips[1].Warn);
            Assert.AreEqual("포인트", chips[2].Label);
        }

        [Test]
        public void Layout_LeftNeighborBelowNoticeColumn()
        {
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                Assert.Less(l.NeighborRect(ResearchScreenSide.Left).yMax, l.NoticeColumn.yMin, $"{canvas} 왼쪽 이웃은 경보 배너 칸 아래");
                Assert.AreEqual(l.MidY + ResearchTreeLayout.NeighborRadius - canvas.y * 0.5f, ResearchScreen.LeftNeighborTop(canvas.y), Eps);
            }
        }

        [Test]
        public void Layout_TopLeftRowSlot_StackAndNoticeColumn()
        {
            // ⑤ 공통 끼움 자리: 줄이 없거나 접혀 있으면 경보 배너는 ② 그대로, 펼친 목록이 내려오면 그 아래로 · 왼쪽 이웃 위에 들어가게 줄임
            var row = new Vector2(416f, 40f);
            var line = new Vector2(538f, 30f);
            var list = new Vector2(560f, 354f);
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                string at = $"{canvas.x}×{canvas.y}";
                Assert.AreEqual(l.NoticeColumn, l.NoticeColumnAt(l.Top), at + ": 줄 없음 = ② 그대로");
                ResearchScreen.NoticeColumn(canvas.x, out float left, out float right, out float top);
                ResearchScreen.NoticeColumn(canvas.x, 0f, out float left0, out float right0, out float top0);
                Assert.AreEqual(top, top0, Eps);
                Assert.AreEqual(left, left0, Eps);
                Assert.AreEqual(right, right0, Eps);
                EarlyWarningView.ResearchFit(canvas.x, out float s, out var o);
                EarlyWarningView.ResearchFit(canvas.x, 0f, ResearchScreen.LeftNeighborTop(canvas.y), out float s0, out var o0);
                Assert.AreEqual(s, s0, Eps, at + ": 줄 없음 = 배너 배율 그대로");
                Assert.AreEqual(o.x, o0.x, Eps);
                Assert.AreEqual(o.y, o0.y, Eps);
                Assert.AreEqual(ResearchScreen.LeftNeighborTop(canvas.y), l.LeftNeighborTopFromTop, Eps);

                var collapsed = l.StackTopRow(row, Vector2.zero, Vector2.zero);
                Assert.AreEqual(l.TopRowX, collapsed.Row.xMin, Eps, at + ": 왼쪽 위");
                Assert.AreEqual(l.TopRowY, collapsed.Row.yMax, Eps);
                Assert.LessOrEqual(collapsed.Row.xMax, l.TopRowRight + Eps, at + ": 사건 배너 · 탭 머리 왼쪽에서 끝남");
                Assert.LessOrEqual(collapsed.Scale, l.Scale + Eps, at + ": 줄기 배율 이하");
                Assert.AreEqual(collapsed.Row.yMin, collapsed.Bottom, Eps);
                Assert.Greater(collapsed.Bottom, l.TabHead.yMax, at + ": 접힌 줄은 탭 머리 (경고 카드 줄)보다 위");
                Assert.AreEqual(l.NoticeColumn, l.NoticeColumnAt(collapsed.Bottom), at + ": 접힌 줄 = 배너 제자리");
                var withLine = l.StackTopRow(row, line, Vector2.zero);
                Assert.AreEqual(l.NoticeColumn, l.NoticeColumnAt(withLine.Bottom), at + ": 둘째 줄까지도 배너 제자리");
                Assert.AreEqual(collapsed.Row.yMin - ResearchTreeLayout.TopRowGap * withLine.Scale, withLine.Line.yMax, Eps, at + ": 둘째 줄 = 줄 바로 아래");

                var open = l.StackTopRow(row, line, list);
                Assert.AreEqual(withLine.Line.yMin - ResearchTreeLayout.TopRowGap * open.Scale, open.List.yMax, Eps, at + ": 목록 = 둘째 줄 아래");
                var notice = l.NoticeColumnAt(open.Bottom);
                Assert.LessOrEqual(notice.yMax, open.Bottom - ResearchScreen.RowNoticeGap + Eps, at + ": 펼치면 배너 칸은 목록 아래");
                Assert.Greater(notice.yMin, l.NeighborRect(ResearchScreenSide.Left).yMax, at + ": 배너 칸은 왼쪽 이웃 위에서 끝남");
                Assert.IsFalse(open.List.Overlaps(notice));
                var parts = new List<Rect>();
                open.AddRects(parts, withList: false);
                Assert.AreEqual(2, parts.Count, "목록 뺌 = 줄 · 둘째 줄");
                open.AddRects(parts);
                Assert.AreEqual(5, parts.Count);

                // 경고 카드 줄 (위 가운데) 넷 = 목록이 그 왼쪽에서 끝남
                var bar = new Rect(-395f, l.Top + WarningCards.BarY - 40f, 790f, 40f);
                var avoided = l.StackTopRow(row, line, list, bar);
                if (bar.xMin - ResearchTreeLayout.TopRowGap - avoided.List.xMin >= ResearchTreeLayout.TopRowListMinWidth * avoided.Scale)
                    Assert.IsFalse(avoided.List.Overlaps(bar), at + ": 목록 ↔ 경고 카드 줄");
                Assert.LessOrEqual(avoided.List.width, open.List.width + Eps);
            }
        }

        [Test]
        public void Slide_OppositeOfPressedSide_FortyPercent()
        {
            var canvas = new Vector2(1920f, 1080f);
            ResearchScreen.SlideOffsets(ResearchScreenSide.Right, 0f, canvas, out var inc, out var outg);
            Assert.AreEqual(new Vector2(768f, 0f), inc, "새 층 = 누른 쪽 (오른쪽) 화면 폭 40 %에서 들어옴");
            Assert.AreEqual(Vector2.zero, outg);
            ResearchScreen.SlideOffsets(ResearchScreenSide.Right, 1f, canvas, out inc, out outg);
            Assert.AreEqual(Vector2.zero, inc);
            Assert.AreEqual(new Vector2(-768f, 0f), outg, "지금 층 = 누른 쪽 반대로 40 %");
            ResearchScreen.SlideOffsets(ResearchScreenSide.Up, 0.5f, canvas, out inc, out outg);
            Assert.AreEqual(new Vector2(0f, 216f), inc, "위아래 = 화면 높이 40 %, 같은 진행값");
            Assert.AreEqual(new Vector2(0f, -216f), outg);
            ResearchScreen.SlideOffsets(ResearchScreenSide.Left, 0.25f, canvas, out inc, out _);
            Assert.Less(inc.x, 0f, "왼쪽을 누르면 왼쪽에서 들어옴");
        }

        // ---------------- 아이콘 ----------------

        [Test]
        public void Icons_AreExistingHudIcons()
        {
            var names = HudIconNames();
            Assert.Greater(names.Count, 20, "HUD 아이콘 목록을 읽음");
            foreach (ResearchStat stat in System.Enum.GetValues(typeof(ResearchStat)))
                Assert.IsTrue(names.Contains(ResearchStatIcons.Icon(stat, "research")), $"{stat} → {ResearchStatIcons.Icon(stat, "research")} 없는 아이콘");
            foreach (ResearchCategory category in System.Enum.GetValues(typeof(ResearchCategory)))
                Assert.IsTrue(names.Contains(ResearchStatIcons.Field(null, category)), $"{category} 분야 아이콘");
            foreach (var icon in new[] { "warning", "grade", "population", "pause", "power" })
                Assert.IsTrue(names.Contains(icon), icon);
        }

        private static HashSet<string> HudIconNames()
        {
            var set = new HashSet<string>();
            var field = typeof(SpaceStation.Editor.HudArtBuilder).GetField("Icons", BindingFlags.NonPublic | BindingFlags.Static);
            if (field?.GetValue(null) is System.Array array)
                foreach (var item in array)
                    if (item?.GetType().GetField("Item1")?.GetValue(item) is string name)
                        set.Add(name);
            return set;
        }

        // ---------------- 도우미 ----------------

        private static bool Inside(Rect outer, Rect inner)
            => inner.xMin >= outer.xMin - 1e-3f && inner.xMax <= outer.xMax + 1e-3f && inner.yMin >= outer.yMin - 1e-3f && inner.yMax <= outer.yMax + 1e-3f;

        private void GivePoint(StationSimulation sim)
        {
            var supply = ScriptableObject.CreateInstance<SupplyShipEventData>();
            for (int i = 0; i < 30 && sim.Supply.ResearchPoints == 0; i++)
            {
                foreach (var crate in new List<SupplyCrate>(sim.Supply.Crates))
                    sim.TryPickupCrate(crate.Id, out _);
                sim.Events.Trigger(supply);
            }
            Object.DestroyImmediate(supply);
        }

        private StationSimulation Sim(params ResearchCategoryData[] categories)
            => new StationSimulation(new StationSimulationSettings
            {
                Balance = _config,
                Grades = _grades,
                CoreModule = _core,
                Events = null,
                Random01 = () => 0f,
                ResearchCategories = categories,
                ResearchCaps = _caps,
            });

        /// <summary>유지보수 분야, 레벨 2개 (Lv.1 = 주어진 비용 · 60초, Lv.2 = 금속 10 · 60초), Lv.3 ~ 8은 데이터 없음 (빈자리).</summary>
        private ResearchCategoryData Category(params ResourceAmount[] cost) => CategoryIn(ResearchCategory.Maintenance, cost);

        private ResearchCategoryData CategoryIn(ResearchCategory category, params ResourceAmount[] cost)
        {
            var data = Create<ResearchCategoryData>();
            var lv1 = new ResearchLevel { StartCost = new List<ResourceAmount>(cost), PowerDemand = 5f, Duration = 60f, Description = "Lv1" };
            lv1.Modifiers.Add(new ResearchModifier { Stat = ResearchStat.RepairCostRate, Value = 0.25f });
            var lv2 = new ResearchLevel { StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 10) }, PowerDemand = 5f, Duration = 60f, Description = "Lv2" };
            data.EditorSet(category, "테스트", "repair", new List<ResearchLevel> { lv1, lv2 });
            return data;
        }

        private ResearchLevelCapConfig Caps(int lv1Population, int lv2Population)
        {
            var caps = Create<ResearchLevelCapConfig>();
            caps.EditorSet(new List<ResearchLevelCapConfig.Requirement>
            {
                new ResearchLevelCapConfig.Requirement { Grade = 0, MinPopulation = lv1Population },
                new ResearchLevelCapConfig.Requirement { Grade = lv2Population == lv1Population ? 0 : 1, MinPopulation = lv2Population },
            });
            return caps;
        }

        private ModuleData Module(bool removable = true)
        {
            var m = Create<ModuleData>();
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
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
