using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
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
    /// 연구 화면 ⑥ 다리 그리기 + 효과 셋 (docs/DESIGN_research_screen.md 1-4 · 1-5 ④ · 2-2, 사용자 결정 Q5 · Q7 · Q8):
    /// 마름모 모양 (밝기 · 움직임 · 배지 — 아직 = 자물쇠 없음) · 마름모 상태 (아직 → 시작 가능 → 진행 중 → 멈춤 → 켜짐, 2차는 1차 뒤 · Lv.6) · 선 모양 ·
    /// 다리 카드 (글 · 단추) · 효과 규칙 닫힘 = 효과 없음 · 열 회수 (온기 위 끝 4 → 6 → 8) · 피해 통제 (확산 60 → 90초 · 번진 피해 20 → 10) · 다리 없음 = 밸런스 값 ·
    /// 빈 다리 자리의 지나는 레시피 (계산 기준 · 실제 데이터) · 자리 (마름모 · 지나는 레시피 그림 · 카드가 화면 안이고 다른 칸과 안 겹침) · 시작 가능 배지.
    /// 원거리 채굴 (광맥, 타이쿤 전용)은 OreVeinTests.
    /// </summary>
    public class ResearchBridgeScreenTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ResearchCategoryData _construction, _production, _defense;
        private ModuleData _core, _lab, _lab2, _plain;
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
            _plain = Module("MD_TestPlain", 0);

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

        // ---------------- 마름모 모양 ----------------

        [Test]
        public void BridgeLook_StatesDifferWithoutColor_LockedHasNoLock()
        {
            var all = NodeLooks.BridgeAll;
            for (int i = 0; i < all.Length; i++)
            {
                for (int j = i + 1; j < all.Length; j++)
                {
                    var a = all[i].Look;
                    var b = all[j].Look;
                    bool bright = Mathf.Abs(a.Brightness - b.Brightness) > 0.15f + 1e-4f;
                    bool other = a.Motion != b.Motion || a.Badge != b.Badge;
                    Assert.IsTrue(bright || other, $"{all[i].Name} ↔ {all[j].Name}: 밝기 · 움직임 · 배지 같음 (흑백에서 구분 안 됨)");
                }
            }
            Assert.AreEqual(NodeLooks.Empty, NodeLooks.ForBridge(null), "다리 없음 = 빈자리 점선");
            var t = new ResearchBridgeTier { Tier = 1, State = ResearchNodeState.Empty };
            Assert.AreEqual(NodeOutline.Dashed, NodeLooks.ForBridge(t).Outline);
            Assert.AreEqual(0.2f, NodeLooks.ForBridge(t).Brightness, Eps, "빈자리 20 %");
            t.State = ResearchNodeState.Locked;
            Assert.AreEqual(NodeOutline.Thin, NodeLooks.ForBridge(t).Outline, "아직 = 가는 실선");
            Assert.AreEqual(NodeBadge.None, NodeLooks.ForBridge(t).Badge, "아직 = 자물쇠 없이 (설계 1-5 ④)");
            t.State = ResearchNodeState.Startable;
            t.CanStartNow = true;
            Assert.AreEqual(NodeMotion.Breathe, NodeLooks.ForBridge(t).Motion, "시작 가능 = 숨쉬기");
            t.CanStartNow = false;
            Assert.AreEqual(NodeMotion.None, NodeLooks.ForBridge(t).Motion, "지금은 못 함 = 멈춘 70 %");
            t.State = ResearchNodeState.Researching;
            Assert.IsTrue(NodeLooks.ForBridge(t).Ring, "진행 중 = 테 차오름");
            Assert.AreEqual(NodeMotion.Flow, NodeLooks.ForBridge(t).Motion);
            t.State = ResearchNodeState.Paused;
            Assert.AreEqual(NodeBadge.Pause, NodeLooks.ForBridge(t).Badge, "멈춤 = 깜빡임 + 멈춤 배지");
            Assert.AreEqual(NodeMotion.Blink, NodeLooks.ForBridge(t).Motion);
            t.State = ResearchNodeState.Lit;
            Assert.AreEqual(NodeOutline.Thick, NodeLooks.ForBridge(t).Outline, "켜짐 = 굵은 실선 + 채움");
            Assert.IsTrue(NodeLooks.ForBridge(t).Filled);

            // 빈 다리 자리의 지나는 레시피 그림: 공개 전 · 그림자 · 해금이 밝기로 갈림 (움직임 없음 — 길잡이)
            var cross = new[] { NodeLooks.ForCross(RecipeState.Hidden), NodeLooks.ForCross(RecipeState.Shadow), NodeLooks.ForCross(RecipeState.Unlocked) };
            for (int i = 0; i + 1 < cross.Length; i++)
                Assert.Greater(cross[i + 1].Brightness - cross[i].Brightness, 0.15f, $"지나는 레시피 그림 {i} ↔ {i + 1}");
            Assert.IsFalse(cross[0].Silhouette, "공개 전 = 그림 없음");
            Assert.IsTrue(cross[1].Silhouette, "그림자 = 실루엣");
            foreach (var c in cross)
                Assert.AreEqual(NodeMotion.None, c.Motion);
        }

        // ---------------- 마름모 상태 = 확장 연구 판정 ----------------

        [Test]
        public void Model_InnerThenOuter_LockedStartableResearchingPausedLit()
        {
            var sim = Sim();
            var model = new ResearchBridgeModel();
            var layout = O.Layout(ResearchCategory.Production); // 위 건설 · 아래 유지보수 · 왼 에너지 · 오른 거주환경
            sim.Tick(0.1f);
            model.Refresh(sim, layout);
            var up = model.Node(ResearchScreenSide.Up);
            Assert.AreEqual(ResearchCategory.Production, up.Center);
            Assert.AreEqual(ResearchCategory.Construction, up.Neighbor);
            Assert.AreSame(Bridge("BR_RemoteMining"), up.Bridge, "건설 × 생산 = 원거리 채굴");
            Assert.AreEqual(ResearchNodeState.Locked, up.Inner.State, "둘 다 Lv.0 = 아직");
            Assert.AreEqual(ExpansionStartResult.LevelTooLow, up.Inner.Check);
            StringAssert.Contains("Lv.3", up.Inner.Reason);
            Assert.AreEqual(ResearchNodeState.Locked, up.Outer.State, "2차 = 1차 뒤");
            Assert.IsFalse(up.Outer.PreviousDone);
            StringAssert.Contains("1차 먼저", up.Outer.Reason);
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Future, ResearchBridgeView.LinkLook(up, true), "아직 = 흐린 점선");
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Future, ResearchBridgeView.LinkLook(up, false));

            sim.Research.SetLevel(_production, 3);
            model.Refresh(sim, layout);
            Assert.IsTrue(up.Inner.CenterMet, "가운데 (생산) Lv.3");
            Assert.IsFalse(up.Inner.NeighborMet);
            Assert.AreEqual(ResearchNodeState.Locked, up.Inner.State, "한쪽만 Lv.3 = 아직");
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Waiting, ResearchBridgeView.LinkLook(up, true), "조건을 채운 쪽 선만 실선");
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Future, ResearchBridgeView.LinkLook(up, false));

            sim.Research.SetLevel(_construction, 3);
            model.Refresh(sim, layout);
            Assert.AreEqual(ResearchNodeState.Startable, up.Inner.State, "둘 다 Lv.3 = 안쪽 시작 가능");
            Assert.IsFalse(up.Inner.CanStartNow, "연구소 없음 = 지금은 못 함");
            Assert.AreEqual(ExpansionStartResult.NoFreeSlot, up.Inner.Check);
            Assert.AreEqual("연구소 필요", up.Inner.Reason);
            Assert.AreEqual(NodeLooks.StartableWaiting, NodeLooks.ForBridge(up.Inner));

            var lab = Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            model.Refresh(sim, layout);
            Assert.IsTrue(up.Inner.CanStartNow);
            Assert.AreEqual(NodeLooks.Startable, NodeLooks.ForBridge(up.Inner), "숨쉬기");
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Breathe, ResearchBridgeView.LinkLook(up, true));
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Breathe, ResearchBridgeView.LinkLook(up, false));
            Assert.AreSame(up.Inner, up.Next);
            Assert.AreEqual(_construction.GetLevel(4).Duration, up.Inner.Duration, Eps, "1차 비용 = 분야 A (건설) Lv.4 값");
            Assert.AreEqual(Amount(_construction.GetLevel(4).StartCost, ResourceType.Metal), Amount(up.Inner.Cost, ResourceType.Metal), Eps);
            Assert.AreEqual(ResearchNodeState.Locked, up.Outer.State);

            Assert.AreEqual(ExpansionStartResult.Ok, ResearchActions.StartBridge(sim, up.Bridge));
            model.Refresh(sim, layout);
            Assert.AreEqual(ResearchNodeState.Researching, up.Inner.State, "진행 중 = 안쪽 테 차오름");
            Assert.AreSame(up.Inner, up.Running);
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Active, ResearchBridgeView.LinkLook(up, true));
            sim.Tick(5f);
            model.Refresh(sim, layout);
            Assert.That(up.Inner.Progress, Is.InRange(0.05f, 0.95f), "진행률");

            Assert.IsTrue(sim.Grid.Remove(lab));
            sim.Tick(0.1f);
            model.Refresh(sim, layout);
            Assert.AreEqual(ResearchNodeState.Paused, up.Inner.State, "연구소를 잃음 = 멈춤 (진행률 유지)");
            Assert.AreEqual("연구소 부족", up.Inner.Reason);
            Assert.AreEqual(NodeBadge.Pause, NodeLooks.ForBridge(up.Inner).Badge);
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Paused, ResearchBridgeView.LinkLook(up, true));

            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(_construction.GetLevel(4).Duration + 1f);
            model.Refresh(sim, layout);
            Assert.AreEqual(1, up.Stage);
            Assert.AreEqual(ResearchNodeState.Lit, up.Inner.State, "1차 완료 = 안쪽 켜짐");
            Assert.AreEqual(NodeLooks.Lit, NodeLooks.ForBridge(up.Inner));
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Lit, ResearchBridgeView.LinkLook(up, true), "켜진 쪽 = 밝은 선 + 흐르는 빛");
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Lit, ResearchBridgeView.LinkLook(up, false));
            Assert.AreEqual(1, sim.Effects.OreVeinReach, "원거리 채굴 1차 = 1칸");
            Assert.AreSame(up.Outer, up.Next);
            Assert.AreEqual(ResearchNodeState.Locked, up.Outer.State, "2차 = 두 분야 Lv.6");
            Assert.AreEqual(ExpansionStartResult.LevelTooLow, up.Outer.Check);
            StringAssert.Contains("Lv.6", up.Outer.Reason);
            Assert.IsTrue(up.Outer.PreviousDone);

            sim.Research.SetLevel(_construction, 6);
            sim.Research.SetLevel(_production, 6);
            model.Refresh(sim, layout);
            Assert.AreEqual(ResearchNodeState.Startable, up.Outer.State, "Lv.6 + 1차 완료 = 바깥 테 시작 가능");
            Assert.IsTrue(up.Outer.CanStartNow);
            Assert.AreEqual(_construction.GetLevel(7).Duration, up.Outer.Duration, Eps, "2차 비용 = Lv.7 값");
            Assert.AreEqual(ExpansionStartResult.Ok, ResearchActions.StartBridge(sim, up.Bridge));
            model.Refresh(sim, layout);
            Assert.AreEqual(ResearchNodeState.Researching, up.Outer.State, "바깥 테 차오름");
            Assert.AreEqual(ResearchNodeState.Lit, up.Inner.State);
            sim.Tick(_construction.GetLevel(7).Duration + 1f);
            model.Refresh(sim, layout);
            Assert.AreEqual(2, up.Stage);
            Assert.AreEqual(ResearchNodeState.Lit, up.Outer.State);
            Assert.IsNull(up.Next, "다 마침");
            Assert.AreEqual(2, sim.Effects.OreVeinReach);

            // 빈 다리 자리 (생산 × 거주환경) · 판에 없는 분야 (에너지)
            var right = model.Node(ResearchScreenSide.Right);
            Assert.AreEqual(ResearchCategory.Habitation, right.Neighbor);
            Assert.IsTrue(right.IsEmpty);
            Assert.AreEqual(ResearchNodeState.Empty, right.Inner.State);
            Assert.AreEqual(ResearchNodeState.Empty, right.Outer.State);
            Assert.AreEqual(NodeLooks.Empty, NodeLooks.ForBridge(right.Inner));
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Empty, ResearchBridgeView.LinkLook(right, true, hasNeighbor: false));
            var left = model.Node(ResearchScreenSide.Left);
            Assert.AreSame(Bridge("BR_HeatRecovery"), left.Bridge, "생산 × 에너지 = 열 회수");
            Assert.IsFalse(left.HasNeighbor);
            Assert.AreEqual(ResearchNodeState.Locked, left.Inner.State);
            Assert.AreEqual("이 판에 없는 분야", left.Inner.Reason);
        }

        [Test]
        public void Card_BridgeText_ConditionsCostButtons_EmptySlotInfoOnly()
        {
            var sim = Sim();
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            sim.Research.SetLevel(_construction, 3);
            sim.Research.SetLevel(_production, 2);
            var model = new ResearchBridgeModel();
            var layout = O.Layout(ResearchCategory.Production);
            model.Refresh(sim, layout);
            var up = model.Node(ResearchScreenSide.Up);
            string text = ResearchNodeCard.BridgeContent(sim, up, true, false);
            StringAssert.Contains("원거리 채굴", text);
            StringAssert.Contains("넓게", text, "답 칩");
            StringAssert.Contains(up.Bridge.GetTier(1).Description, text, "1차 효과 글");
            StringAssert.Contains(up.Bridge.GetTier(2).Description, text, "2차 효과 글");
            StringAssert.Contains("Lv.3 (지금 2)", text, "조건 칩 (못 채운 쪽)");
            StringAssert.Contains(HudTheme.Icon("warning"), text, "못 채운 조건 · 까닭 = 경고 아이콘 + 글 (색만 X)");
            StringAssert.Contains(TimeText.Clock(_construction.GetLevel(4).Duration), text, "비용 칩 = Lv.4 시간");
            StringAssert.DoesNotContain(((char)0xA0).ToString(), text, "글꼴에 없는 U+00A0 금지");
            var buttons = ResearchNodeCard.BridgeButtons(up, false);
            Assert.IsTrue(buttons.Start);
            Assert.IsFalse(buttons.StartEnabled, "레벨 미달 = 시작 못 함");
            Assert.AreEqual("1차 연구 시작", buttons.StartText);
            Assert.IsFalse(buttons.Cancel);
            Assert.IsFalse(buttons.Point, "연구 포인트 단추 없음");
            Assert.AreEqual($"<color={HudText.Muted}>{ResearchNodeCard.BridgeNoRefundLine}</color>", ResearchNodeCard.BridgeNote(up, false));
            StringAssert.Contains("연구 포인트 없음", ResearchNodeCard.BridgeNoRefundLine, "비용 = 자원 · 전력 · 시간 (연구 포인트 받지 않음)");

            sim.Research.SetLevel(_production, 3);
            model.Refresh(sim, layout);
            Assert.IsTrue(ResearchNodeCard.BridgeButtons(up, false).StartEnabled);
            Assert.AreEqual(ExpansionStartResult.Ok, ResearchActions.StartBridge(sim, up.Bridge));
            model.Refresh(sim, layout);
            var running = ResearchNodeCard.BridgeButtons(up, true);
            Assert.IsFalse(running.Start);
            Assert.IsTrue(running.Cancel && running.CancelArmed, "진행 중 = [취소] (두 번째 Enter = 취소)");
            StringAssert.Contains("한 번 더 Enter", ResearchNodeCard.BridgeNote(up, true));
            Assert.IsTrue(ResearchActions.CancelBridge(sim, up.Bridge));
            model.Refresh(sim, layout);
            Assert.IsNull(up.Running);
            Assert.AreEqual(0, up.Stage, "취소 = 마친 단계 그대로");

            var right = model.Node(ResearchScreenSide.Right); // 생산 × 거주환경 = 빈자리
            string empty = ResearchNodeCard.BridgeContent(sim, right, true, false);
            StringAssert.Contains("빈 다리 자리", empty);
            StringAssert.Contains("아직 없습니다", empty);
            var none = ResearchNodeCard.BridgeButtons(right, false);
            Assert.IsFalse(none.Start || none.Cancel || none.Point, "빈자리 = 안내만 (시작 없음)");
            Assert.IsNull(ResearchNodeCard.BridgeNote(right, false));
        }

        // ---------------- 효과 셋 · 규칙 닫힘 · 다리 없음 ----------------

        [Test]
        public void Effects_NoBridge_BalanceValues()
        {
            var sim = Sim();
            Assert.AreEqual(0, sim.Effects.OreVeinReach);
            Assert.AreEqual(4f, sim.Effects.WarmRangeMax(4f));
            Assert.AreEqual(60f, sim.Effects.SpreadAfterSeconds, Eps);
            Assert.AreEqual(20f, sim.Effects.SpreadDurabilityDamage, Eps);
            Assert.AreEqual(StationRule.None, sim.Effects.BridgeRule(ResearchStat.WarmRangeMax));
            Assert.IsTrue(sim.EffectRuleOpen(StationRule.None));
        }

        [Test]
        public void Effects_RuleClosed_NoEffect_ThenOpenOn()
        {
            var sim = Sim();
            var ex = sim.ResearchExpansion;
            var heat = Bridge("BR_HeatRecovery");
            var control = Bridge("BR_DamageControl");
            Assert.AreEqual(StationRule.Heat, heat.RequiredRule, "열 회수 = 칸 단위 열 규칙");
            var rules = new Rules();
            sim.SetRules(rules);
            ex.SetStage(heat, 1);
            Assert.AreEqual(StationRule.Heat, sim.Effects.BridgeRule(ResearchStat.WarmRangeMax));
            Assert.IsFalse(sim.EffectRuleOpen(StationRule.Heat));
            Assert.AreEqual(4f, sim.Effects.WarmRangeMax(4f), "규칙 닫힘 = 효과 없음 (판 설정값 그대로)");
            var model = new ResearchBridgeModel();
            var layout = O.Layout(ResearchCategory.Production);
            model.Refresh(sim, layout);
            var left = model.Node(ResearchScreenSide.Left);
            Assert.AreSame(heat, left.Bridge);
            Assert.AreEqual(ResearchNodeState.Lit, left.Inner.State, "연구는 마친 채로 남음");
            Assert.IsTrue(left.RuleClosed, "효과 규칙 닫힘 배지");
            StringAssert.Contains(StationRules.DisplayName(StationRule.Heat), ResearchNodeCard.BridgeContent(sim, left, false, false), "규칙이 열리면 켜진다는 한 줄");

            rules.Open = StationRule.Heat;
            Assert.AreEqual(6f, sim.Effects.WarmRangeMax(4f), "규칙이 열리면 바로 켜짐 (다시 넣지 않음)");
            model.Refresh(sim, layout);
            Assert.IsFalse(model.Node(ResearchScreenSide.Left).RuleClosed);
            ex.SetStage(heat, 2);
            Assert.AreEqual(8f, sim.Effects.WarmRangeMax(4f), "2차 = 8 (과열 바로 아래까지)");
            Assert.AreEqual(9f, sim.Effects.WarmRangeMax(9f), "판 설정보다 낮추지 않음");

            rules.Open = StationRule.None;
            Assert.AreEqual(4f, sim.Effects.WarmRangeMax(4f), "다시 닫히면 다시 지금 값");
            ex.SetStage(control, 1);
            Assert.AreEqual(90f, sim.Effects.SpreadAfterSeconds, Eps, "규칙이 없는 다리 (피해 통제)는 늘 켜짐");
        }

        [Test]
        public void HeatRecovery_WarmBandTop_4To6To8_ReadByHeatSystem()
        {
            var sim = HeatSim(out var hot, out var warm);
            var ex = sim.ResearchExpansion;
            var heat = Bridge("BR_HeatRecovery");
            sim.Heat.Comfort = Comfort(warm);
            Place(sim, hot, new Vector3Int(1, 0, 0));
            Place(sim, hot, new Vector3Int(3, 0, 0));
            var between = Place(sim, warm, new Vector3Int(2, 0, 0)); // 2 + 2 + 2칸 1 = 5
            var hotter = Place(sim, warm, new Vector3Int(2, 0, 1));  // 세 발열원 모두 1칸 = 6 (= 한도, 과열 아님)
            Place(sim, hot, new Vector3Int(2, 0, 2));
            sim.Tick(1f);
            Assert.AreEqual(5f, sim.Heat.HeatOf(between), 1e-4f);
            Assert.AreEqual(6f, sim.Heat.HeatOf(hotter), 1e-4f);
            Assert.AreEqual(4f, sim.Heat.WarmMax, Eps, "다리 없음 = 판 설정 0.5 ~ 4");
            Assert.IsFalse(sim.Heat.IsWarm(between));
            StringAssert.Contains("온기보다 더움", sim.Heat.StateText(between));
            StringAssert.Contains("0.5~4", sim.Heat.PreferenceChip(warm));

            ex.SetStage(heat, 1);
            sim.Tick(1f);
            Assert.AreEqual(6f, sim.Heat.WarmMax, Eps, "열 회수 1차 = 위 끝 6");
            Assert.IsTrue(sim.Heat.IsWarm(between), "열 5 = 온기");
            Assert.IsTrue(sim.Heat.IsWarm(hotter), "열 6 = 온기 (끝 포함)");
            StringAssert.Contains("♨ 온기", sim.Heat.StateText(between), "상태 글도 같은 값");
            StringAssert.Contains("0.5~6", sim.Heat.PreferenceChip(warm), "건설 칩도 같은 값");
            Assert.IsTrue(sim.Heat.InWarmBand(6f) && !sim.Heat.InWarmBand(6.5f));

            ex.SetStage(heat, 2);
            Assert.AreEqual(8f, sim.Heat.WarmMax, Eps, "2차 = 8");
            Assert.IsTrue(sim.Heat.InWarmBand(7.9f));
        }

        [Test]
        public void DamageControl_Spread60To90_SpreadDamage20To10()
        {
            // 다리 없음: 확산 60초 · 번진 모듈 피해 20 (밸런스 값 그대로)
            var plain = Sim();
            SpreadCase(plain, out float after0, out float durability0);
            Assert.AreEqual(60f, after0, Eps);
            Assert.AreEqual(80f, durability0, Eps, "번진 피해 20");

            // 1차: 확산 90초 · 피해 그대로
            var first = Sim();
            first.ResearchExpansion.SetStage(Bridge("BR_DamageControl"), 1);
            SpreadCase(first, out float after1, out float durability1);
            Assert.AreEqual(90f, after1, Eps, "피해 통제 1차 = 90초");
            Assert.AreEqual(80f, durability1, Eps, "1차는 피해를 줄이지 않음");

            // 2차: 확산 90초 + 번진 피해 10
            var second = Sim();
            second.ResearchExpansion.SetStage(Bridge("BR_DamageControl"), 2);
            SpreadCase(second, out float after2, out float durability2);
            Assert.AreEqual(90f, after2, Eps);
            Assert.AreEqual(90f, durability2, Eps, "피해 통제 2차 = 번진 피해 10");
        }

        /// <summary>A (코어 옆) 파손 → 확산 타이머 · 확산될 때까지 돌려 번진 이웃 B의 내구도.</summary>
        private void SpreadCase(StationSimulation sim, out float spreadAfter, out float spreadDurability)
        {
            var a = Place(sim, _plain, new Vector3Int(1, 0, 0));
            var b = Place(sim, _plain, new Vector3Int(2, 0, 0));
            sim.Tick(0.1f);
            Assert.IsTrue(sim.Damage.Damage(a));
            Assert.IsTrue(sim.Damage.TryGetInfo(a, out var info));
            spreadAfter = info.TimeUntilSpread;
            for (int i = 0; i < 100 && !sim.Damage.IsDamaged(b); i++)
                sim.Tick(1f);
            Assert.IsTrue(sim.Damage.IsDamaged(b), "확산됨");
            Assert.IsTrue(sim.Durability.TryGetInfo(b, out var d));
            spreadDurability = d.Current;
        }

        // ---------------- 빈 다리 자리 = 지나는 레시피 ----------------

        [Test]
        public void Cross_HomeFieldByUse_TieFirstRecipe_FindsBothFields_SymbolLeftOut()
        {
            var dock = Module("MD_TestDock", 0);
            var refinery = Module("MD_TestRefinery", 0);
            var bay = Module("MD_TestBay", 0);
            var cargo = Module("MD_TestCargo", 0);
            var evoMineral = Module("MD_Evo_TestMineral", 0);
            var evoWorks = Module("MD_Evo_TestWorks", 0);
            var evoReclaim = Module("MD_Evo_TestReclaim", 0);
            var evoShip = Module("MD_Evo_TestShip", 0);
            var evoDepot = Module("MD_Evo_TestDepot", 0);
            var evoMix = Module("MD_Evo_TestMix", 0);
            var evoSymbol = Module("MD_Evo_TestSymbol", 0);
            var M = ResearchCategory.Maintenance;
            var P = ResearchCategory.Production;
            var C = ResearchCategory.Construction;
            // 계통표 순서 (단계 → 목록): 제련소 = 생산 · 유지보수 · 건설 레시피에 하나씩 → 먼저 쓰는 레시피 (광물 처리 = 생산)
            var mineral = Recipe("RC_TestMineral", evoMineral, P, 1, (dock, 1), (refinery, 1));
            var mix = Recipe("RC_TestMix", evoMix, C, 2, (evoMineral, 1), (evoWorks, 1)); // 2단계가 목록 앞에 있어도 단계 순서
            var works = Recipe("RC_TestWorks", evoWorks, M, 1, (bay, 3));
            var reclaim = Recipe("RC_TestReclaim", evoReclaim, M, 1, (bay, 1), (refinery, 1));
            var ship = Recipe("RC_TestShip", evoShip, C, 1, (cargo, 1), (refinery, 1), (bay, 1));
            var depot = Recipe("RC_TestDepot", evoDepot, M, 2, (evoWorks, 2));
            var symbol = Recipe("RC_TestSymbol", evoSymbol, M, ResearchBridgeCross.SymbolStage, (evoReclaim, 1), (evoMineral, 1)); // 지구급 = 유지보수 + 생산을 지나도 뺌
            var recipes = new List<RecipeData> { mineral, mix, symbol, works, reclaim, ship, depot };

            var cross = new ResearchBridgeCross();
            cross.Ensure(recipes);
            Assert.IsTrue(cross.HomeOf(refinery, out var field) && field == P, "제련소 = 동점 → 먼저 쓰는 레시피 (광물 처리 = 생산)");
            Assert.IsTrue(cross.HomeOf(bay, out field) && field == M, "정비 베이 = 유지보수 4 · 건설 1");
            Assert.IsTrue(cross.HomeOf(cargo, out field) && field == C);
            Assert.IsTrue(cross.HomeOf(evoMineral, out field) && field == P, "진화 모듈 = 만드는 레시피의 분야");
            Assert.AreEqual(ResearchBridgeCross.Bit(M) | ResearchBridgeCross.Bit(P), cross.Mask(reclaim), "자재 재생 = 유지보수 + 제련소 (생산)");
            Assert.AreEqual(ResearchBridgeCross.Bit(P), cross.Mask(mineral), "광물 처리 = 생산만");
            Assert.AreEqual(ResearchBridgeCross.Bit(M) | ResearchBridgeCross.Bit(P), cross.Mask(symbol), "지구급도 분야는 셈");

            var found = new List<RecipeData>();
            cross.Find(M, P, found, 5);
            CollectionAssert.AreEqual(new[] { reclaim, ship, mix }, found, "유지보수 × 생산 = 자재 재생 · 조선소 (1단계, 목록 순서) → 2단계, 지구급 (4단계) 뺌 (사용자 결정 2026-11-30)");
            cross.Find(P, M, found, 2);
            CollectionAssert.AreEqual(new[] { reclaim, ship }, found, "순서 상관없음 · 최대 수");
            cross.Find(P, P, found, 3);
            Assert.AreEqual(0, found.Count);
            cross.Find(ResearchCategory.Defense, ResearchCategory.Energy, found, 3);
            Assert.AreEqual(0, found.Count, "지나는 레시피가 없는 쌍 = 그림 없음");

            // 화면 모델: 빈 다리 자리 (생산 × 유지보수) = 계산한 레시피, 공개 전이면 그림 없음 · 이름 숨김
            var sim = Sim(recipes);
            var model = new ResearchBridgeModel();
            model.Refresh(sim, O.Layout(P));
            var down = model.Node(ResearchScreenSide.Down);
            Assert.AreEqual(M, down.Neighbor);
            Assert.IsTrue(down.IsEmpty);
            CollectionAssert.AreEqual(new[] { reclaim, ship, mix }, down.Cross);
            CollectionAssert.AreEqual(new[] { RecipeState.Hidden, RecipeState.Hidden, RecipeState.Hidden }, down.CrossState, "분야 레벨 전 = 공개 전");
            string text = ResearchNodeCard.BridgeContent(sim, down, false, false);
            StringAssert.Contains("공개 전 레시피 3", text);
            StringAssert.DoesNotContain(ship.DisplayName, text);
            var pictures = new List<ModuleData>();
            ResearchNodeCard.BridgePictures(down, pictures);
            Assert.AreEqual(0, pictures.Count, "공개 전 = 그림 칩 없음");
            sim.Research.SetLevel(_construction, sim.ResearchExpansion.RevealLevel(ship)); // 조선소 (건설) 그림자 공개
            model.Refresh(sim, O.Layout(P));
            Assert.AreEqual(RecipeState.Shadow, down.CrossState[1]);
            StringAssert.Contains(ship.DisplayName, ResearchNodeCard.BridgeContent(sim, down, false, false));
            ResearchNodeCard.BridgePictures(down, pictures);
            CollectionAssert.AreEqual(new[] { evoShip }, pictures);

            // 다리가 있는 쌍 (건설 × 생산)도 지나는 레시피를 계산 (카드 한 줄), 다리 데이터에 목록이 있으면 그것
            var up = model.Node(ResearchScreenSide.Up);
            CollectionAssert.AreEqual(new[] { ship, mix }, up.Cross);
            var mining = Bridge("BR_RemoteMining");
            var so = new SerializedObject(mining);
            var listed = so.FindProperty("_crossRecipes");
            listed.arraySize = 1;
            listed.GetArrayElementAtIndex(0).objectReferenceValue = mineral;
            so.ApplyModifiedPropertiesWithoutUndo();
            var fresh = new ResearchBridgeModel();
            fresh.Refresh(sim, O.Layout(P));
            CollectionAssert.AreEqual(new[] { mineral }, fresh.Node(ResearchScreenSide.Up).Cross, "다리 데이터의 목록이 먼저");
        }

        [Test]
        public void Cross_RealRecipes_EmptyPairs()
        {
            // 실제 판 데이터 (Main 장면의 레시피 목록 순서 = 계통표 순서): 설계 Q8 예 "유지보수 × 생산 = 자재 재생 플랜트 · 조선소",
            // 지구급 (항성 프리즘 · 심우주 통신기지)은 어느 쌍에도 없음 (사용자 결정 2026-11-30) → 생산 × 거주환경 · 유지보수 × 거주환경 = 점선만
            var recipes = SceneRecipes("Assets/_Project/Scenes/Main.unity");
            if (recipes.Count < 10)
                Assert.Inconclusive("Main 장면 레시피 목록을 읽지 못함");
            var cross = new ResearchBridgeCross();
            cross.Ensure(recipes);
            var found = new List<RecipeData>();
            cross.Find(ResearchCategory.Maintenance, ResearchCategory.Production, found, ResearchBridgeNode.MaxCross);
            Assert.GreaterOrEqual(found.Count, 2);
            Assert.AreEqual("RC_MaterialReclaimer", found[0].name);
            Assert.AreEqual("RC_Shipyard", found[1].name);
            // 정반대가 아닌 쌍 12 모두 계산됨 (그림 최대 3), 지구급 없음
            foreach (var (a, b) in O.NeighborPairs)
            {
                cross.Find(a, b, found, 16);
                foreach (var r in found)
                    Assert.Less(r.Stage, ResearchBridgeCross.SymbolStage, $"{a} × {b}: {r.name}");
                cross.Find(a, b, found, ResearchBridgeNode.MaxCross);
                Assert.LessOrEqual(found.Count, ResearchBridgeNode.MaxCross, $"{a} × {b}");
            }
            bool prism = false;
            foreach (var r in recipes)
                prism |= r != null && r.name == "RC_StellarPrism";
            if (prism)
            {
                cross.Find(ResearchCategory.Production, ResearchCategory.Habitation, found, 16);
                Assert.AreEqual(0, found.Count, "생산 × 거주환경 = 항성 프리즘뿐이었음 → 점선만");
                cross.Find(ResearchCategory.Maintenance, ResearchCategory.Habitation, found, 16);
                Assert.AreEqual(0, found.Count, "유지보수 × 거주환경 = 점선만");
                cross.Find(ResearchCategory.Production, ResearchCategory.Energy, found, 16);
                CollectionAssert.AreEqual(new[] { "RC_EcoModule", "RC_HydrogenPlant" }, found.ConvertAll(r => r.name), "열 회수 = 생태 모듈 · 수소 플랜트");
            }
        }

        // ---------------- 시작 가능 배지 ----------------

        [Test]
        public void Startable_CountsBridgesByDefault_NeighborBreathes()
        {
            var sim = Sim();
            Place(sim, _lab2, new Vector3Int(-1, 0, 0)); // 슬롯 2
            sim.Tick(0.1f);
            sim.Research.SetLevel(_construction, 3);
            sim.Research.SetLevel(_production, 3);
            sim.Research.SetLevel(_defense, _defense.MaxLevel);
            // 건설 · 생산 Lv.4 + 원거리 채굴 (건설 × 생산) + 외곽 설계 (건설 × 방어) — 나머지 다리는 분야가 판에 없음
            Assert.AreEqual(4, ResearchStartable.Count(sim), "⑥ 기본 = 다리도 셈");
            Assert.AreEqual(2, ResearchStartable.Count(sim, includeBridges: false));
            Assert.AreEqual(3, ResearchStartable.CountIn(sim, _construction), "건설 = Lv.4 + 그 분야가 낀 다리 둘");
            Assert.AreEqual(1, ResearchStartable.CountIn(sim, _construction, includeBridges: false));
            Assert.AreEqual(1, ResearchStartable.CountIn(sim, _defense), "방어 = 외곽 설계만 (최고 레벨)");
            Assert.IsTrue(ResearchTreeModel.Neighbor(sim, ResearchCategory.Defense).HasStartable, "이웃 노드 숨쉬기에 다리 포함");
            Assert.AreEqual(ExpansionStartResult.Ok, sim.ResearchExpansion.TryStart(Bridge("BR_HullDesign")));
            Assert.IsFalse(ResearchTreeModel.Neighbor(sim, ResearchCategory.Defense).HasStartable, "진행 중인 다리는 빼고 셈");
        }

        // ---------------- 자리 ----------------

        private static readonly Vector2[] Canvases =
        {
            new Vector2(1920f, 1080f), new Vector2(1440f, 1080f), new Vector2(2560f, 1080f),
            new Vector2(1663f, 1247f), // 4:3 화면 (CanvasScaler 가로 · 세로 반반)
            new Vector2(1477f, 831f),  // UI 크기 130 %
        };

        /// <summary>왼쪽 위 판 전용 줄 (해금 줄) 어림 크기: 접힌 줄 416 × 40 · 펼친 목록 560 × 9칸 (⑤ 메모).</summary>
        private static readonly Vector2 TopRow = new Vector2(416f, 40f), TopList = new Vector2(560f, 9f * 40f);

        [Test]
        public void Layout_BridgesAndCrossPictures_InsideScreen_NoOverlap()
        {
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                var screen = new Rect(-canvas.x * 0.5f + 14f, -canvas.y * 0.5f + 14f, canvas.x - 28f, canvas.y - 28f); // 모서리 꺾쇠 안
                float s = l.Scale;
                foreach (float height in new[] { ResearchTreeLayout.ResourceNominalHeight, 520f, 650f })
                {
                    var resource = l.ResourceNominal(height);
                    float rightY = l.RightNeighborY(resource.yMin);
                    string at = $"{canvas.x}×{canvas.y} 자원 창 {height}";
                    // ③-나부터 남은 겹침: 4:3에서 자원 창이 아주 길면 오른쪽 이웃이 모형 위에 서느라 자원 창 밑으로 들어감 → 그때는 그 쪽 다리도 자원 창을 따지지 않음
                    bool rightUnderResource = ResearchTreeLayout.NeighborRect(ResearchScreenSide.Right, new Vector2(l.SideX, rightY)).Overlaps(resource);
                    var others = Others(l, resource, rightY);
                    var rows = new List<ResearchTreeLayout.RecipeRowFit>();
                    foreach (var variant in Variants)
                        rows.AddRange(Rows(l, resource, rightY, variant.Offset, variant.Full));
                    var parts = new List<(string, Rect)>();
                    foreach (var side in ResearchScreenLayout.Sides)
                    {
                        var slot = l.BridgeSlot(side, rightY);
                        var reserve = l.BridgeRect(side, rightY);
                        float half = ResearchTreeLayout.BridgeSize * s * 0.5f;
                        var diamond = new Rect(slot.x - half, slot.y - half, 2f * half, 2f * half);
                        Assert.IsTrue(Inside(reserve, diamond), $"{at} {side} 마름모 ({diamond})는 다리 자리 안");
                        Assert.Less(ResearchTreeLayout.BridgeInnerSize, ResearchTreeLayout.BridgeSize - 8f, "안 마름모 · 바깥 테가 두 겹으로 보임");
                        // 마름모 꼭짓점은 줄기 끝 · 이웃 노드에 닿지 않음 (선 위 가운데)
                        l.NeighborLink(side, rightY, out var from, out var to);
                        Assert.GreaterOrEqual(Vector2.Distance(slot, from), half - Eps, $"{at} {side} 마름모 ↔ 줄기 끝");
                        Assert.GreaterOrEqual(Vector2.Distance(slot, to), half - Eps, $"{at} {side} 마름모 ↔ 이웃");
                        Assert.AreEqual(ResearchTreeLayout.MaxCross, ResearchBridgeNode.MaxCross);
                        var full3 = l.CrossRect(side, rightY);
                        for (int k = 0; k < ResearchTreeLayout.MaxCross; k++)
                        {
                            var c = l.CrossNode(side, rightY, k);
                            float ch = ResearchTreeLayout.CrossSize * s * 0.5f;
                            Assert.IsTrue(Inside(full3, new Rect(c.x - ch, c.y - ch, 2f * ch, 2f * ch)), $"{at} {side} 그림 {k}는 그림 칸 안");
                        }
                        Assert.IsFalse(full3.Overlaps(reserve), $"{at} {side} 그림 칸 ↔ 마름모 자리");
                        // 실제로 그릴 수 (모형 · 자원 창 · Esc에 닿지 않는 만큼) — 1080 이상 · 자원 창 보통이면 늘 셋
                        int n = l.CrossFit(side, rightY, resource);
                        if (canvas.y >= 1000f && height <= ResearchTreeLayout.ResourceNominalHeight)
                            Assert.AreEqual(ResearchTreeLayout.MaxCross, n, $"{at} {side} 그림 셋이 다 들어감");
                        // 레시피 가지는 마름모 자리 (44, 배율 없음 — ③ 그대로) · 그림 칸 셋 자리를 비켜 둠
                        foreach (var row in rows)
                        {
                            Assert.IsFalse(reserve.Overlaps(row.Rect), $"{at} {side} 마름모 자리 {reserve} ↔ 레시피 가지 Lv.{row.Level} {row.Rect}");
                            Assert.IsFalse(full3.Overlaps(row.Rect), $"{at} {side} 그림 칸 {full3} ↔ 레시피 가지 Lv.{row.Level} {row.Rect}");
                        }
                        parts.Add(($"{side} 마름모", diamond)); // 실제 그림 (배율 반영 — 낮은 화면에서는 예약 칸보다 작음)
                        if (n > 0)
                            parts.Add(($"{side} 지나는 레시피 그림", l.CrossRect(side, rightY, n)));
                    }
                    foreach (var (name, rect) in parts)
                    {
                        Assert.IsTrue(Inside(screen, rect), $"{at} {name} 화면 안 {rect}");
                        foreach (var (other, o) in others)
                        {
                            if (rightUnderResource && name.StartsWith("Right") && other == "자원 창")
                                continue;
                            Assert.IsFalse(rect.Overlaps(o), $"{at} {name} {rect} ↔ {other} {o}");
                        }
                        foreach (var row in rows)
                            Assert.IsFalse(rect.Overlaps(row.Rect), $"{at} {name} {rect} ↔ 레시피 가지 Lv.{row.Level} {row.Rect}");
                        foreach (var (name2, rect2) in parts)
                            if (name2 != name)
                                Assert.IsFalse(rect.Overlaps(rect2), $"{at} {name} ↔ {name2}");
                    }
                }
            }
            // 1080: 줄기 끝 ↔ 위 · 아래 이웃 52 안에 마름모 40 (설계 ③-가 메모의 다리 자리)
            var full = ResearchTreeLayout.Compute(new Vector2(1920f, 1080f));
            Assert.AreEqual(new Vector2(0f, 218f), full.BridgeSlot(ResearchScreenSide.Up));
            Assert.AreEqual(new Vector2(0f, -434f), full.BridgeSlot(ResearchScreenSide.Down));
            Assert.AreEqual(new Vector2(-405f, -108f), full.BridgeSlot(ResearchScreenSide.Left));
            Assert.AreEqual(new Vector2(405f, -108f), full.BridgeSlot(ResearchScreenSide.Right));
            Assert.LessOrEqual(ResearchTreeLayout.BridgeSize, full.Gap, "마름모가 줄기 끝 ↔ 이웃 사이에 들어감");
        }

        [Test]
        public void Layout_BridgeCards_InsideScreen_AvoidAll()
        {
            // 다리 카드 어림: 이름 · 두 분야와 답 · 단계 둘 (상태 + 효과 글) · 조건 · 비용 · 까닭 · 지나는 레시피 · 키 줄 + 작은 줄 · 단추 (빈자리 카드는 이보다 짧음)
            var pinned = new Vector2(ResearchNodeCard.Width, 280f);
            var hover = new Vector2(ResearchNodeCard.Width, 220f);
            var avoid = new List<Rect>();
            var extra = new List<Rect>();
            var withBridges = new List<Rect>();
            int coveredDiamond = 0, total = 0;
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                var resource = l.ResourceNominal();
                float rightY = l.RightNeighborY(resource.yMin);
                var screen = new Rect(-canvas.x * 0.5f + ResearchTreeLayout.Margin - 0.5f, -canvas.y * 0.5f + ResearchTreeLayout.Margin - 0.5f,
                    canvas.x - 2f * ResearchTreeLayout.Margin + 1f, canvas.y - 2f * ResearchTreeLayout.Margin + 1f);
                bool tall = canvas.y >= 1000f; // 아주 낮은 화면 (UI 130 %)은 카드 둘이 함께 들어갈 자리가 없을 수 있음 — 하나만 봄

                // 화면 (ResearchScreen.SpotAvoidingBridges)과 같이: 다리 칸까지 피해 보고, 자리가 없으면 다리 칸만 덮어도 됨
                Rect Place(ResearchScreenSide side, Vector2 size)
                {
                    withBridges.Clear();
                    withBridges.AddRange(extra);
                    foreach (var s2 in ResearchScreenLayout.Sides)
                    {
                        withBridges.Add(l.BridgeRect(s2, rightY));
                        withBridges.Add(l.CrossRect(s2, rightY)); // 그림 칸 (화면은 빈자리일 때만 — 여기는 늘 = 더 빡빡하게)
                    }
                    var area = ResearchTreeLayout.Union(l.BridgeRect(side, rightY), l.CrossRect(side, rightY));
                    l.AvoidRects(avoid, rightY, withBridges);
                    var r = ResearchTreeLayout.CardRect(l.PlaceBridgeCard(side, l.BridgeSlot(side, rightY), area, size, avoid), size);
                    total++;
                    if (ResearchTreeLayout.IsClear(r, avoid))
                        return r;
                    coveredDiamond++;
                    withBridges.Clear();
                    withBridges.AddRange(extra);
                    withBridges.Add(area); // 제 마름모 · 그림은 늘 피함 (AssertCard가 avoid로 봄)
                    l.AvoidRects(avoid, rightY, withBridges);
                    return ResearchTreeLayout.CardRect(l.PlaceBridgeCard(side, l.BridgeSlot(side, rightY), area, size, avoid), size);
                }

                foreach (var variant in Variants)
                {
                    var rows = Rows(l, resource, rightY, variant.Offset, variant.Full);
                    foreach (var side in ResearchScreenLayout.Sides)
                    {
                        string at = $"{canvas.x}×{canvas.y} {(variant.Full ? "모든 줄 5개" : $"공개 Lv.{variant.Offset}+단계")} {side} 다리";
                        extra.Clear();
                        extra.Add(resource);
                        foreach (var r in rows)
                            extra.Add(r.Rect); // 화면이 넘기는 가지 줄 상자 (ResearchTreeLayer.BranchRects)
                        var card = Place(side, pinned);
                        if (!tall)
                        {
                            // UI 130 % (831): 왼쪽 다리 둘레 (이웃 노드 · 경보 배너 칸 사이 약 200, 화면 끝 ↔ 마름모 352 < 카드 너비 420)엔 카드가 다 들어갈 자리가 없음
                            // — 가장 덜 겹치는 자리 (남는 겹침, 보고에 적음). 그래도 화면 안 · 탭 머리 · Esc · 안내 줄 · 자원 창은 덮지 않음
                            Assert.IsTrue(Inside(screen, card), $"{at} 고정 카드 화면 안 {card}");
                            foreach (var (name, r) in new[] { ("탭 머리", l.TabHead), ("Esc", l.Esc), ("안내 줄", l.Hint), ("자원 창", resource) })
                                Assert.IsFalse(card.Overlaps(r), $"{at} 고정 카드 {card} ↔ {name} {r}");
                            continue;
                        }
                        AssertCard(screen, card, avoid, $"{at} 고정 카드");
                        var other = (ResearchScreenSide)(((int)side + 1) % 4);
                        extra.Add(card);
                        var h = Place(other, hover);
                        if (!ResearchTreeLayout.IsClear(h, avoid)) // 화면과 같이: 고정 카드를 피할 자리가 없으면 고정 카드만 덮어도 됨
                        {
                            extra.RemoveAt(extra.Count - 1);
                            h = Place(other, hover);
                        }
                        AssertCard(screen, h, avoid, $"{at} → {other} 안내 카드");
                    }
                }
            }
            Assert.Less(coveredDiamond * 2, total, $"다리 카드 {total}번 중 다른 다리 칸을 덮어야 했던 것 {coveredDiamond}번 — 대부분은 다리 칸도 피함");
        }

        /// <summary>레시피 가지 모양: 타이쿤 (공개 Lv.1 + 단계) · main (Lv.4 + 단계) · 모든 줄 5개.</summary>
        private static readonly (int Offset, bool Full)[] Variants = { (1, false), (4, false), (4, true) };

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
                float r = ResearchTreeLayout.NeighborRadius;
                others.Add(($"{side} 이웃 노드", new Rect(center.x - r, center.y - r, 2f * r, 2f * r)));
                var label = center + ResearchTreeLayout.LabelOffset(side);
                var size = ResearchTreeLayout.LabelBeside(side) ? ResearchTreeLayout.SideLabel : ResearchTreeLayout.BelowLabel;
                others.Add(($"{side} 이웃 이름", new Rect(label.x - size.x * 0.5f, label.y - size.y * 0.5f, size.x, size.y)));
            }
            // ⑤ 왼쪽 위 줄 (접힘 · 펼침) + 펼치면 내려오는 경보 배너 칸
            foreach (var list in new[] { Vector2.zero, TopList })
            {
                var stack = l.StackTopRow(TopRow, Vector2.zero, list);
                var parts = new List<Rect>();
                stack.AddRects(parts);
                foreach (var p in parts)
                    others.Add(("왼쪽 위 줄", p));
                others.Add(("경보 배너 칸 (옮김)", l.NoticeColumnAt(stack.Bottom)));
            }
            return others;
        }

        /// <summary>레시피 가지 한 모양의 줄 상자 (full = 모든 줄 5개, 아니면 공개 Lv.(offset + 단계) · 단계별 5 · 4 · 2 · 1개 — 지금 데이터와 비슷).</summary>
        private static List<ResearchTreeLayout.RecipeRowFit> Rows(ResearchTreeLayout l, Rect resource, float rightY, int offset, bool full)
        {
            var rows = new List<ResearchTreeLayout.RecipeRowFit>();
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
            for (int level = 1; level <= ResearchTreeModel.Levels; level++)
                if (fits[level].Count > 0)
                    rows.Add(fits[level]);
            return rows;
        }

        private static void AssertCard(Rect screen, Rect card, List<Rect> avoid, string what)
        {
            Assert.IsTrue(Inside(screen, card), $"{what} 화면 안 {card}");
            foreach (var a in avoid)
                Assert.IsFalse(a.Overlaps(card), $"{what} {card} ↔ {a}");
        }

        private static bool Inside(Rect outer, Rect inner)
            => inner.xMin >= outer.xMin - 1e-3f && inner.xMax <= outer.xMax + 1e-3f && inner.yMin >= outer.yMin - 1e-3f && inner.yMax <= outer.yMax + 1e-3f;

        // ---------------- 도우미 ----------------

        private sealed class Rules : IStationRules
        {
            public StationRule Open = StationRule.None;
            public bool Allows(StationRule rule) => (Open & rule) == rule;
        }

        /// <summary>장면 파일의 SimulationHost 레시피 목록 (장면 순서 그대로, 에셋을 GUID로 불러옴).</summary>
        private static List<RecipeData> SceneRecipes(string scenePath)
        {
            var list = new List<RecipeData>();
            if (!File.Exists(scenePath))
                return list;
            string text = File.ReadAllText(scenePath);
            int at = text.IndexOf("\n  _recipes:", StringComparison.Ordinal);
            if (at < 0)
                return list;
            foreach (var line in text.Substring(at + 1).Split('\n'))
            {
                if (line.StartsWith("  _recipes:"))
                    continue;
                if (!line.StartsWith("  - "))
                    break;
                var m = Regex.Match(line, "guid: ([0-9a-f]+)");
                if (!m.Success)
                    continue;
                var r = AssetDatabase.LoadAssetAtPath<RecipeData>(AssetDatabase.GUIDToAssetPath(m.Groups[1].Value));
                if (r != null)
                    list.Add(r);
            }
            return list;
        }

        private BridgeResearchData Bridge(string file)
        {
            foreach (var b in _bridges)
                if (b.name == file)
                    return b;
            Assert.Fail(file + " 없음");
            return null;
        }

        private StationSimulation Sim(List<RecipeData> recipes = null) => new StationSimulation(new StationSimulationSettings
        {
            Balance = _config,
            Grades = _grades,
            CoreModule = _core,
            Events = new List<GameEventData>(),
            Random01 = () => 0.5f,
            HazardRandom01 = () => 0.5f,
            ResearchCategories = new List<ResearchCategoryData> { _construction, _production, _defense },
            Recipes = recipes ?? new List<RecipeData>(),
            ResearchExpansion = _expansion,
        });

        /// <summary>열 시험용 (HeatTests와 같은 값 — 열 규칙 0등급부터 · 한도 6 · 1칸 50 % · 2칸 25 %) + 다리 설정.</summary>
        private StationSimulation HeatSim(out ModuleData hot, out ModuleData warm)
        {
            var config = Balance(60f, 20f);
            var b = new SerializedObject(config);
            b.FindProperty("_heatMinGrade").intValue = 0;
            b.FindProperty("_heatLimit").floatValue = 6f;
            b.FindProperty("_heatFalloff1").floatValue = 0.5f;
            b.FindProperty("_heatFalloff2").floatValue = 0.25f;
            b.FindProperty("_heatMaxPenalty").floatValue = 0.5f;
            b.FindProperty("_heatDangerRatio").floatValue = 1.5f;
            b.FindProperty("_heatDamageSeconds").floatValue = 60f;
            b.ApplyModifiedPropertiesWithoutUndo();
            hot = Module("MD_TestHot", 0);
            var h = new SerializedObject(hot);
            h.FindProperty("_heatOutput").floatValue = 4f;
            h.ApplyModifiedPropertiesWithoutUndo();
            warm = Module("MD_TestWarm", 0);
            return new StationSimulation(new StationSimulationSettings
            {
                Balance = config,
                Grades = _grades,
                CoreModule = _core,
                Events = new List<GameEventData>(),
                Random01 = () => 0.5f,
                HazardRandom01 = () => 0.5f,
                ResearchCategories = new List<ResearchCategoryData>(),
                Recipes = new List<RecipeData>(),
                ResearchExpansion = _expansion,
            });
        }

        private HeatPowerConfig Comfort(ModuleData warm)
        {
            var c = HeatPowerConfig.CreateForTest(new[] { warm }, new ModuleData[0]);
            _created.Add(c);
            return c;
        }

        private static ModuleInstance Place(StationSimulation sim, ModuleData data, Vector3Int at)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, at, 0, out var m), $"{data.name} @ {at}");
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
            Fill(b.FindProperty("_consumptionPerResident"), R(ResourceType.Oxygen, 0.1f), R(ResourceType.Water, 0.1f));
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.FindProperty("_destroyAfterSeconds").floatValue = 100000f; // 확산 시험: 번지기 전에 파괴되지 않게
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
            so.FindProperty("_displayName").stringValue = name.Replace("MD_Test", "시험 ").Replace("MD_Evo_Test", "진화 ");
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            so.FindProperty("_researchSlots").intValue = researchSlots;
            so.ApplyModifiedPropertiesWithoutUndo();
            return m;
        }

        private RecipeData Recipe(string name, ModuleData result, ResearchCategory category, int stage, params (ModuleData Module, int Count)[] ingredients)
        {
            var r = Create<RecipeData>();
            r.name = name;
            var so = new SerializedObject(r);
            so.FindProperty("_displayName").stringValue = name.Replace("RC_Test", "시험 레시피 ");
            so.FindProperty("_result").objectReferenceValue = result;
            var ing = so.FindProperty("_ingredients");
            ing.arraySize = ingredients.Length;
            for (int i = 0; i < ingredients.Length; i++)
            {
                ing.GetArrayElementAtIndex(i).FindPropertyRelative("Module").objectReferenceValue = ingredients[i].Module;
                ing.GetArrayElementAtIndex(i).FindPropertyRelative("Count").intValue = ingredients[i].Count;
            }
            so.FindProperty("_stage").intValue = stage;
            so.FindProperty("_unlockedByDefault").boolValue = false;
            var cat = so.FindProperty("_researchCategory");
            cat.enumValueIndex = Array.IndexOf(cat.enumNames, category.ToString());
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
