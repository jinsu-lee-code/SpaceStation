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
    /// 연구 화면 ⑧ 연계 가지 (줄기 왼쪽, docs/DESIGN_research_screen.md 1-1 · 1-4 · 1-5 ③ · 2-3): 가지 모델 (그 분야만 · 줄 = 줄 레벨 · 한 줄 순서 · 상태 = 시스템 판정 ·
    /// 해 봄 n/m · 해 봄 완료 · 줄 레벨 대기 · 준비 중 = 빈자리 · 모듈 가동형 · 효과 꺼짐 · 시작 가능 수 = 배지) · NodeLook 방패 모양 (밝기 · 움직임 · 배지) ·
    /// 자리 (화면 안 · 해금 줄 · 경보 배너 칸 (옮긴 자리 포함) · 분야 이름 · 칩 줄 · 키 안내 · 왼쪽 이웃 · 다리 마름모와 안 겹침, 한 줄 3개, 1920 · 4:3 · UI 130 %) ·
    /// 카드 (가지를 덮지 않음, 화면과 같은 세 단계) · 카드 글 (enum 이름 · U+00A0 없음). 공통 (main · tycoon).
    /// </summary>
    public class ResearchLinkedScreenTests
    {
        private const float Eps = 1e-3f;
        private const int Mid = 2;
        private const float BracketMetal = 120f, BracketDuration = 30f;

        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ResearchCategoryData _maintenance, _production;
        private ModuleData _core, _lab, _eco, _farm;
        private RecipeData _ecoRecipe;
        private LinkedResearchData _manual, _drill, _soon, _loop, _prospect, _low, _auto;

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
            _lab = Module("MD_TestLab", 1);
            _eco = Module("MD_TestEco", 0);
            _farm = Module("MD_TestFarm", 0);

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

            _manual = Experience("LR_TestManual", "현장 교범", ResearchCategory.Maintenance, ExperienceKeys.FieldRepair, Mid, ResearchStat.RemoteFieldRepair, 1f);
            _drill = Experience("LR_TestDrill", "사고 대응 훈련", ResearchCategory.Maintenance,
                ExperienceKeys.Incident(IncidentKind.Leak) + "," + ExperienceKeys.Incident(IncidentKind.Fire), Mid, ResearchStat.IncidentForecast, 1f);
            _soon = Experience("LR_TestSoon", "근접 방어", ResearchCategory.Maintenance, ExperienceKeys.DroneOff, Mid, ResearchStat.ResidentComplaintCause, 1f);
            _soon.EditorSetLinkKind(LinkedResearchKind.Experience, ExperienceKeys.DroneOff, 1, "침입 드론 직접 끔", 0, true, Mid);
            _prospect = Experience("LR_TestProspect", "탐광", ResearchCategory.Production, ExperienceKeys.VeinExhausted, Mid, ResearchStat.VeinRespawnDelay, 180f);
            _low = Experience("LR_TestLow", "낮은 줄", ResearchCategory.Production, "test-low", Mid, ResearchStat.DisconnectGrace, 30f);
            _low.EditorSetLinkKind(LinkedResearchKind.Experience, "test-low", 1, "시험 키", 1, false, Mid); // 줄 Lv.1 = 분야 이름 자리 → Lv.2 줄에 그림
            _auto = Experience("LR_TestAuto", "자동화 줄", ResearchCategory.Automation, "test-auto", Mid, ResearchStat.MaintenanceAutomation, 1f); // ⑨ 자동화 줄 몫 (분야 화면에는 없음)

            _loop = Create<LinkedResearchData>(); // 옛 에셋처럼 = 모듈 가동형 · 구간 없음 (비용은 에셋 값) · 줄 = 그 모듈 레시피의 공개 레벨 (4 + 1)
            _loop.name = "LR_TestLoop";
            _loop.EditorSet("폐쇄 순환", ResearchCategory.Production, _eco, new ResearchLevel
            {
                StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 100) },
                Duration = 20f,
                PowerDemand = 0f,
                Description = "생태 모듈의 순환",
                Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = ResearchStat.ResidentLifeConsumption, Value = 0.9f } },
            });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null)
                    Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- NodeLook 방패 ----------------

        [Test]
        public void LinkedLook_StatesDifferByBrightnessOrShape()
        {
            var all = NodeLooks.LinkedAll;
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
            foreach (LinkedNodeState s in Enum.GetValues(typeof(LinkedNodeState)))
                Assert.IsTrue(Array.Exists(all, x => x.Look.Equals(NodeLooks.For(s))), $"{s} 모양이 표에 있음");
            Assert.AreEqual(NodeOutline.Dashed, NodeLooks.For(LinkedNodeState.ComingSoon).Outline, "준비 중 = 점선 빈자리");
            Assert.AreEqual(0.2f, NodeLooks.For(LinkedNodeState.ComingSoon).Brightness, Eps);
            Assert.AreEqual(NodeBadge.Lock, NodeLooks.For(LinkedNodeState.NeedsModule).Badge, "모듈 필요 = 자물쇠 (자기 조건 미달)");
            Assert.AreEqual(NodeBadge.None, NodeLooks.For(LinkedNodeState.LevelTooLow).Badge, "줄 레벨 전 = 자물쇠 없음 (줄기 '앞 레벨이 남음'과 같음)");
            Assert.AreEqual(NodeMotion.Breathe, NodeLooks.For(LinkedNodeState.Startable).Motion, "시작 가능 = 숨쉬기");
            Assert.AreEqual(NodeMotion.None, NodeLooks.For(LinkedNodeState.Blocked).Motion, "지금은 못 함 = 멈춘 채");
            Assert.IsTrue(NodeLooks.For(LinkedNodeState.Researching).Ring && NodeLooks.For(LinkedNodeState.Paused).Ring, "연구 중 · 멈춤 = 진행 테");
            Assert.AreEqual(NodeMotion.Blink, NodeLooks.For(LinkedNodeState.Paused).Motion);
            Assert.AreEqual(NodeBadge.Pause, NodeLooks.For(LinkedNodeState.Paused).Badge);
            Assert.AreEqual(NodeLooks.Lit, NodeLooks.For(LinkedNodeState.Active), "켜짐 = 줄기 켜짐과 같음 (굵은 실선 · 가득 · 번짐)");
            var off = NodeLooks.For(LinkedNodeState.Inactive);
            Assert.AreEqual(NodeBadge.Warning, off.Badge, "효과 꺼짐 = 경고 세모 (1-4 표)");
            Assert.IsTrue(off.Filled && off.Outline == NodeOutline.Thick);
            Assert.AreEqual(0.45f, off.Brightness, Eps);
            Assert.That(NodeLooks.For(LinkedNodeState.ExperienceWaiting).Brightness, Is.InRange(0.38f + 0.15f, 0.7f - 0.15f), "해 봄 대기 = 아직과 지금은 못 함 사이");
        }

        [Test]
        public void LinkLook_FollowsShieldState()
        {
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Lit, ResearchLinkedView.LinkLookOf(LinkedNodeState.Active), "켜짐 = 밝은 실선 + 흐르는 빛");
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Breathe, ResearchLinkedView.LinkLookOf(LinkedNodeState.Startable));
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Active, ResearchLinkedView.LinkLookOf(LinkedNodeState.Researching));
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Paused, ResearchLinkedView.LinkLookOf(LinkedNodeState.Paused));
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Empty, ResearchLinkedView.LinkLookOf(LinkedNodeState.ComingSoon));
            foreach (var s in new[] { LinkedNodeState.NeedsModule, LinkedNodeState.LevelTooLow })
                Assert.AreEqual(ResearchTreeLayer.LinkLook.Future, ResearchLinkedView.LinkLookOf(s), $"{s} = 흐린 점선 (조건 미달)");
            foreach (var s in new[] { LinkedNodeState.Blocked, LinkedNodeState.ExperienceWaiting, LinkedNodeState.Inactive })
                Assert.AreEqual(ResearchTreeLayer.LinkLook.Waiting, ResearchLinkedView.LinkLookOf(s), s.ToString());
        }

        [Test]
        public void NodeKeys_LinkedRangeSeparate()
        {
            for (int key = 0; key < 500; key++)
            {
                int kinds = (ResearchTreeLayer.IsRecipe(key) ? 1 : 0) + (ResearchTreeLayer.IsBridge(key) ? 1 : 0) + (ResearchTreeLayer.IsLinked(key) ? 1 : 0)
                            + (key >= 1 && key <= ResearchTreeModel.Levels ? 1 : 0);
                Assert.LessOrEqual(kinds, 1, $"노드 번호 {key}가 두 종류");
            }
            Assert.IsTrue(ResearchTreeLayer.IsLinked(ResearchTreeLayer.LinkedKey + 2));
            Assert.AreEqual(2, ResearchTreeLayer.LinkedIndex(ResearchTreeLayer.LinkedKey + 2));
        }

        // ---------------- 가지 모델 ----------------

        [Test]
        public void Branch_RowsAndSlots_FieldOnly()
        {
            var sim = Sim(Config(false));
            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Maintenance);
            var m = model.Linked;
            Assert.AreEqual(3, m.Count, "유지보수 연계 셋 (다른 분야 · 자동화 줄은 빠짐)");
            Assert.AreEqual(3, m.RowCount(3), "해 봄형 줄 = 구간 (중형) 줄 Lv.3");
            CollectionAssert.AreEqual(new[] { _manual, _drill, _soon }, new[] { m.Node(0).Linked, m.Node(1).Linked, m.Node(2).Linked }, "한 줄 순서 = 목록 순서");
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(i, m.Node(i).Slot, "줄기 옆부터 바깥으로");
                Assert.AreEqual(3, m.Node(i).Row);
                Assert.AreEqual(3, m.Node(i).RowCount);
                Assert.AreEqual(3, m.Node(i).RowLevel);
            }
            Assert.AreEqual(1, m.IndexOf(_drill));
            Assert.AreEqual(-1, m.IndexOf(_loop), "다른 분야");

            model.Refresh(sim, ResearchCategory.Production);
            var p = model.Linked;
            Assert.AreEqual(3, p.Count);
            Assert.AreEqual(_low, p.Node(0).Linked, "줄 오름차순 (Lv.2 → 3 → 5)");
            Assert.AreEqual(1, p.Node(0).RowLevel, "실제 줄 레벨 = 1");
            Assert.AreEqual(ResearchLinkedBranch.MinRow, p.Node(0).Row, "줄 Lv.1 = 분야 이름 자리 → Lv.2 줄에 그림");
            Assert.AreEqual(_prospect, p.Node(1).Linked);
            Assert.AreEqual(3, p.Node(1).Row);
            Assert.AreEqual(_loop, p.Node(2).Linked);
            Assert.AreEqual(5, p.Node(2).Row, "모듈 가동형 = 그 모듈 레시피의 공개 레벨 (4 + 1단계)");
            Assert.AreEqual(sim.ResearchExpansion.RowOf(_loop), p.Node(2).RowLevel);
            Assert.AreEqual(-1, p.IndexOf(_auto), "자동화 줄 연구는 분야 화면에 없음 (⑨)");

            model.Refresh(sim, ResearchCategory.Defense);
            Assert.AreEqual(0, model.Linked.Count, "판에 없는 분야 = 가지 없음");
            Assert.AreEqual(2, ResearchLinkedBranch.ClampRow(1));
            Assert.AreEqual(8, ResearchLinkedBranch.ClampRow(12));

            var none = Sim(null);
            model.Refresh(none, ResearchCategory.Maintenance);
            Assert.AreEqual(0, model.Linked.Count, "연구 확장 설정이 없는 판 = 가지 없음");
        }

        [Test]
        public void Branch_ExperienceProgress_NofM_ThenStartable_ThenFreeOn()
        {
            var sim = Sim(Config(false));
            var ex = sim.ResearchExpansion;
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Maintenance);
            var drill = model.Linked.Node(model.Linked.IndexOf(_drill));
            Assert.IsTrue(drill.IsExperience);
            Assert.AreEqual(0, drill.ExperienceHave);
            Assert.AreEqual(2, drill.ExperienceNeed, "키 둘 × 1회");
            Assert.AreEqual(LinkedNodeState.LevelTooLow, drill.State, "분야 Lv.0 < 줄 Lv.3");
            Assert.AreEqual(ExpansionStartResult.LevelTooLow, drill.Check);
            Assert.IsFalse(drill.CanStartNow);
            Assert.IsFalse(drill.RowReached);
            StringAssert.Contains("Lv.3", drill.Reason, "까닭 = 옛 창과 같은 글");
            Assert.AreEqual(BracketMetal, Amount(drill.Cost, ResourceType.Metal), Eps, "비용 = 구간 표");
            Assert.AreEqual(BracketDuration, drill.Duration, Eps);

            sim.Experience.Mark(ExperienceKeys.Incident(IncidentKind.Leak));
            model.Refresh(sim, ResearchCategory.Maintenance);
            Assert.AreEqual(1, drill.ExperienceHave, "해 봄 1/2");
            Assert.IsFalse(drill.HasExperience);
            Assert.AreEqual(LinkedNodeState.LevelTooLow, drill.State, "다 해 보기 전엔 그대로");
            string text = ResearchNodeCard.LinkedContent(sim, model, drill, true, false);
            StringAssert.Contains("해 봄 1/2", text);
            StringAssert.Contains(ResearchNodeCard.ExperienceFreeLine, text, "해 봄형 = '직접 해 보면 무료로 켜짐' 한 줄");

            sim.Research.SetLevel(_maintenance, 3);
            model.Refresh(sim, ResearchCategory.Maintenance);
            Assert.AreEqual(LinkedNodeState.Startable, drill.State, "줄 레벨에 닿음 + 빈 연구소 + 비용");
            Assert.IsTrue(drill.CanStartNow);
            Assert.AreEqual(ExpansionStartResult.Ok, ex.CanStart(_drill), "모델 = 시스템 판정");
            var buttons = ResearchNodeCard.LinkedButtons(drill, false);
            Assert.IsTrue(buttons.Start && buttons.StartEnabled, "[연구 시작]");
            Assert.IsFalse(buttons.Point, "연구 포인트 단추 없음");
            Assert.IsNotNull(ResearchNodeCard.LinkedNote(drill, false), "돌려받지 않음 줄");

            sim.Experience.Mark(ExperienceKeys.Incident(IncidentKind.Fire)); // 다 해 봄 → 무료 · 바로 (기본 설정)
            model.Refresh(sim, ResearchCategory.Maintenance);
            Assert.AreEqual(LinkedNodeState.Active, drill.State);
            Assert.IsTrue(drill.HasExperience, "알약 = 다 해 봄 (밝게 채움 + 체크)");
            Assert.AreEqual(1f, drill.Progress, Eps);
            Assert.IsFalse(ResearchNodeCard.LinkedButtons(drill, false).Start, "켜짐 = 단추 없음");
        }

        [Test]
        public void Branch_ExperienceDone_BeforeRow_WaitsThenLights()
        {
            var sim = Sim(Config(true)); // 사용자 결정 2026-11-30: 해 본 뒤 그 분야 레벨이 줄에 닿을 때 켜짐
            var ex = sim.ResearchExpansion;
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            sim.Experience.Mark(ExperienceKeys.FieldRepair);
            Assert.IsFalse(ex.IsDone(_manual), "줄 레벨 전 = 기다림");
            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Maintenance);
            var manual = model.Linked.Node(model.Linked.IndexOf(_manual));
            Assert.AreEqual(LinkedNodeState.ExperienceWaiting, manual.State, "해 봄 완료 · 레벨 대기");
            Assert.IsTrue(manual.HasExperience);
            Assert.IsFalse(manual.RowReached);
            Assert.IsFalse(manual.CanStartNow, "돈 내고 시작하지 않음 (무료로 켜지기를 기다림)");
            Assert.AreEqual(NodeLooks.LinkedWaiting, NodeLooks.For(manual.State));
            string text = ResearchNodeCard.LinkedContent(sim, model, manual, true, false);
            StringAssert.Contains("해 봄 완료", text);
            StringAssert.Contains("Lv.3에 닿으면 켜짐", text);
            StringAssert.DoesNotContain(ResearchNodeCard.ExperienceFreeLine, text, "이미 해 봄");
            Assert.IsFalse(ResearchNodeCard.LinkedButtons(manual, false).Start, "단추 없음");
            Assert.IsNull(ResearchNodeCard.LinkedNote(manual, false));

            sim.Research.SetLevel(_maintenance, 3);
            sim.Tick(0.1f);
            Assert.IsTrue(ex.IsDone(_manual), "레벨에 닿으면 켜짐");
            model.Refresh(sim, ResearchCategory.Maintenance);
            Assert.AreEqual(LinkedNodeState.Active, manual.State);
        }

        [Test]
        public void Branch_ComingSoon_EmptySlot_NoButtons()
        {
            var sim = Sim(Config(false));
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            sim.Research.SetLevel(_maintenance, 3);
            sim.Experience.Mark(ExperienceKeys.DroneOff); // 기록이 있어도
            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Maintenance);
            var soon = model.Linked.Node(model.Linked.IndexOf(_soon));
            Assert.AreEqual(LinkedNodeState.ComingSoon, soon.State);
            Assert.AreEqual(NodeLooks.Empty, NodeLooks.For(soon.State), "점선 빈자리");
            Assert.IsFalse(soon.CanStartNow);
            var buttons = ResearchNodeCard.LinkedButtons(soon, false);
            Assert.IsFalse(buttons.Start || buttons.Cancel || buttons.Point, "준비 중 = 단추 없음");
            Assert.IsNull(ResearchNodeCard.LinkedNote(soon, false));
            StringAssert.Contains("준비 중", ResearchNodeCard.LinkedContent(sim, model, soon, true, false));
            Assert.AreEqual(2, model.Linked.StartableCount, "준비 중은 시작 가능 수에 안 듦 (현장 교범 · 사고 대응 훈련만)");
        }

        [Test]
        public void Branch_ModuleType_NeedsModule_Research_Lit_ThenEffectOff()
        {
            var sim = Sim(Config(false));
            var ex = sim.ResearchExpansion;
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            var model = new ResearchTreeModel();
            model.Refresh(sim, ResearchCategory.Production);
            var loop = model.Linked.Node(model.Linked.IndexOf(_loop));
            Assert.IsFalse(loop.IsExperience);
            Assert.AreEqual(0, loop.ExperienceNeed, "모듈 가동형 = 해 봄 0/0");
            Assert.AreEqual(LinkedNodeState.NeedsModule, loop.State);
            Assert.IsFalse(loop.ModuleActive);
            Assert.AreEqual(NodeBadge.Lock, NodeLooks.For(loop.State).Badge);
            StringAssert.Contains(_eco.DisplayName, loop.Reason);
            string text = ResearchNodeCard.LinkedContent(sim, model, loop, true, false);
            StringAssert.Contains("가동 필요", text);
            StringAssert.DoesNotContain(ResearchNodeCard.ExperienceFreeLine, text, "모듈 가동형은 해 봄 줄 없음");
            Assert.IsTrue(ResearchNodeCard.LinkedButtons(loop, false).Start && !ResearchNodeCard.LinkedButtons(loop, false).StartEnabled, "[연구 시작] 흐림");

            var eco = Place(sim, _eco, new Vector3Int(1, 0, 0));
            sim.Tick(0.1f);
            model.Refresh(sim, ResearchCategory.Production);
            Assert.IsTrue(loop.ModuleActive);
            Assert.AreEqual(LinkedNodeState.Startable, loop.State);
            Assert.AreEqual(100f, Amount(loop.Cost, ResourceType.Metal), Eps, "구간 없는 옛 에셋 = 에셋 비용");

            Assert.AreEqual(ExpansionStartResult.Ok, ex.TryStart(_loop));
            model.Refresh(sim, ResearchCategory.Production);
            Assert.AreEqual(LinkedNodeState.Researching, loop.State);
            Assert.IsTrue(ResearchNodeCard.LinkedButtons(loop, false).Cancel, "[취소]");
            Assert.IsTrue(ResearchNodeCard.LinkedButtons(loop, true).CancelArmed);
            StringAssert.Contains("Enter", ResearchNodeCard.LinkedNote(loop, true), "취소 확인 줄");

            sim.Tick(25f);
            Assert.IsTrue(ex.IsActive(_loop));
            model.Refresh(sim, ResearchCategory.Production);
            Assert.AreEqual(LinkedNodeState.Active, loop.State);
            Assert.AreEqual(ResearchTreeLayer.LinkLook.Lit, ResearchLinkedView.LinkLookOf(loop.State));

            Assert.IsTrue(sim.Damage.Damage(eco)); // 모듈이 멈추면 효과 꺼짐
            model.Refresh(sim, ResearchCategory.Production);
            Assert.AreEqual(LinkedNodeState.Inactive, loop.State);
            Assert.AreEqual(NodeBadge.Warning, NodeLooks.For(loop.State).Badge);
            StringAssert.Contains("효과 꺼짐", ResearchNodeCard.LinkedContent(sim, model, loop, true, false));
        }

        [Test]
        public void Branch_StartableCount_MatchesBadge()
        {
            var sim = Sim(Config(false));
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            sim.Research.SetLevel(_maintenance, 3);
            sim.Research.SetLevel(_production, 3);
            int levels = 0, linked = 0;
            var branch = new ResearchLinkedBranch();
            foreach (var c in sim.Research.Categories)
            {
                bool level = sim.CanStartResearch(c) == ResearchStartResult.Ok;
                levels += level ? 1 : 0;
                branch.Refresh(sim, c.Category);
                linked += branch.StartableCount;
                Assert.AreEqual(ResearchStartable.CountIn(sim, c, true, includeBridges: false), (level ? 1 : 0) + branch.StartableCount, $"{c.name} 이웃 숨쉬기 수 = 화면 숨쉬는 수");
            }
            Assert.Greater(linked, 0, "시작 가능한 연계가 있는 상태");
            Assert.AreEqual(ResearchStartable.Count(sim, true, includeBridges: false), levels + linked, "[관리] 배지 = 화면에서 숨쉬는 레벨 + 연계 방패");
        }

        // ---------------- 카드 글 ----------------

        [Test]
        public void CardText_NoEnumNames_NoNbsp()
        {
            foreach (ResearchStat stat in Enum.GetValues(typeof(ResearchStat)))
            {
                Assert.IsTrue(ResearchStatText.HasLabel(stat), $"{stat}: 카드 칩에 쓸 짧은 이름이 없음 (enum 이름이 그대로 나옴)");
                string chip = ResearchStatText.Chip(new ResearchModifier { Stat = stat, Value = 1f }, "research");
                StringAssert.DoesNotContain(stat.ToString(), chip, stat.ToString());
                Assert.IsFalse(chip.Contains(" "), $"{stat}: U+00A0 (글꼴에 없음)");
                Assert.AreNotEqual("§", ResearchStatIcons.Icon(stat, "§"), $"{stat}: 아이콘이 없음 (분야 아이콘으로 대신 나옴)");
            }
            foreach (var stat in new[]
                     {
                         ResearchStat.VeinRespawnDelay, ResearchStat.DisconnectGrace, ResearchStat.DemolishRefundExtra, ResearchStat.RebuildCostExtra, ResearchStat.EarlyWarningExtra,
                         ResearchStat.RemoteFieldRepair, ResearchStat.IncidentForecast, ResearchStat.ResidentComplaintCause, ResearchStat.HeatOutputMultiplier,
                     })
                Assert.IsTrue(ResearchStatText.HasLabel(stat), stat.ToString());
            StringAssert.Contains("-10%p", ResearchStatText.Chip(new ResearchModifier { Stat = ResearchStat.RebuildCostExtra, Value = -0.1f }, "x"), "재건축비 -10%p (빼기 부호)");
            StringAssert.Contains("+20초", ResearchStatText.Chip(new ResearchModifier { Stat = ResearchStat.EarlyWarningExtra, Value = 20f }, "x"), "조기 경보 +20초 (더하는 초)");
            StringAssert.Contains("-25%", ResearchStatText.Chip(new ResearchModifier { Stat = ResearchStat.HeatOutputMultiplier, Value = 0.75f }, "x"), "발열 -25%");

            // 상태마다 카드 글 (안내 · 고정 · 취소 확인)
            var sim = Sim(Config(true));
            Place(sim, _lab, new Vector3Int(-1, 0, 0));
            sim.Tick(0.1f);
            sim.Experience.Mark(ExperienceKeys.FieldRepair); // 현장 교범 = 해 봄 대기
            sim.Experience.Mark(ExperienceKeys.Incident(IncidentKind.Leak)); // 사고 대응 훈련 = 1/2
            var model = new ResearchTreeModel();
            var texts = new List<string>();
            void Collect(ResearchCategory category)
            {
                model.Refresh(sim, category);
                for (int i = 0; i < model.Linked.Count; i++)
                {
                    var node = model.Linked.Node(i);
                    texts.Add(ResearchNodeCard.LinkedContent(sim, model, node, false, false));
                    texts.Add(ResearchNodeCard.LinkedContent(sim, model, node, true, false));
                    texts.Add(ResearchNodeCard.LinkedContent(sim, model, node, true, true));
                    texts.Add(ResearchNodeCard.LinkedNote(node, true) ?? "");
                }
            }
            Collect(ResearchCategory.Maintenance);
            Collect(ResearchCategory.Production);
            sim.Research.SetLevel(_production, 3);
            Place(sim, _eco, new Vector3Int(1, 0, 0));
            sim.Tick(0.1f);
            Assert.AreEqual(ExpansionStartResult.Ok, sim.ResearchExpansion.TryStart(_loop));
            Collect(ResearchCategory.Production); // 연구 중
            Assert.Greater(texts.Count, 20);
            var names = new List<string>();
            names.AddRange(Enum.GetNames(typeof(LinkedNodeState)));
            names.AddRange(Enum.GetNames(typeof(LinkedState)));
            names.AddRange(Enum.GetNames(typeof(ExpansionStartResult)));
            names.AddRange(Enum.GetNames(typeof(ResearchStat)));
            names.Remove("Ok"); // 두 글자 — 다른 글 속에 섞일 수 있어 뺌
            foreach (var t in texts)
            {
                Assert.IsFalse(t.Contains(" "), $"U+00A0 (글꼴에 없음): {t}");
                foreach (var n in names)
                    StringAssert.DoesNotContain(n, t, $"enum 이름 '{n}'이 카드에 나옴");
            }
        }

        // ---------------- 자리 ----------------

        private static readonly Vector2[] Canvases =
        {
            new Vector2(1920f, 1080f), new Vector2(1440f, 1080f), new Vector2(2560f, 1080f),
            new Vector2(1663f, 1247f), // 4:3 화면 (게임 창 1178 × 885 = CanvasScaler 가로 · 세로 반반)
            new Vector2(1477f, 831f),  // UI 크기 130 %
        };

        /// <summary>⑤ 타이쿤 해금 줄 크기 (UnlockRowView: 칩 9 = 416 × 40 · [고르기] 줄 538 × 30 · 펼친 목록 560 × (16 + 9 × 38)) — 공통 시험이라 숫자로.</summary>
        private static readonly Vector2 TopRow = new Vector2(416f, 40f), TopLine = new Vector2(538f, 30f), TopList = new Vector2(560f, 16f + 9f * 38f);

        private static List<(string, Rect)> Others(ResearchTreeLayout l, Rect resource, float rightY)
        {
            var others = new List<(string, Rect)>
            {
                ("모형", l.OctaRect), ("자원 창", resource), ("탭 머리", l.TabHead), ("경보 배너 칸", l.NoticeColumn), ("Esc", l.Esc), ("키 안내", l.Hint),
                ("알림 줄 띠", l.StatusBand), ("칩 줄", l.ChipRowRect), ("분야 이름", l.TitleRect), ("줄기", l.StemRect), ("경보 배너가 설 수 있는 곳", l.NoticeReach),
            };
            foreach (var side in ResearchScreenLayout.Sides)
            {
                var center = side == ResearchScreenSide.Right ? new Vector2(l.SideX, rightY) : l.Neighbor(side);
                others.Add(($"{side} 이웃", ResearchTreeLayout.NeighborRect(side, center)));
                others.Add(($"{side} 다리 자리", l.BridgeRect(side, rightY)));
                others.Add(($"{side} 지나는 레시피 그림", l.CrossRect(side, rightY)));
            }
            // ⑤ 왼쪽 위 줄 (접힘 · 고르는 중 · 펼침) + 펼치면 내려오는 경보 배너 칸 (⑤ 메모 "⑧ 왼쪽 연계 가지가 펼친 목록 · 내려간 배너 칸과 겹치는지")
            foreach (var (line, list) in new[] { (Vector2.zero, Vector2.zero), (TopLine, Vector2.zero), (Vector2.zero, TopList), (TopLine, TopList) })
            {
                var stack = l.StackTopRow(TopRow, line, list);
                var parts = new List<Rect>();
                stack.AddRects(parts);
                foreach (var p in parts)
                    others.Add(("왼쪽 위 줄", p));
                others.Add(("경보 배너 칸 (옮김)", l.NoticeColumnAt(stack.Bottom)));
            }
            return others;
        }

        [Test]
        public void Layout_LinkedRows_InsideScreen_NoOverlap_ThreeInRow()
        {
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                var screen = new Rect(-canvas.x * 0.5f + 8f, -canvas.y * 0.5f + 8f, canvas.x - 16f, canvas.y - 16f);
                float s = l.Scale;
                foreach (float height in new[] { ResearchTreeLayout.ResourceNominalHeight, 520f, 650f }) // 자원 창이 길어져도 (가지는 오른쪽 것과 상관없음)
                {
                    var resource = l.ResourceNominal(height);
                    float rightY = l.RightNeighborY(resource.yMin);
                    var others = Others(l, resource, rightY);
                    string at = $"{canvas.x}×{canvas.y} 자원 창 {height}";
                    for (int level = ResearchLinkedBranch.MinRow; level <= ResearchTreeModel.Levels; level++)
                    {
                        for (int count = 1; count <= ResearchLinkedBranch.MaxPerRow; count++)
                        {
                            var fit = l.FitLinkedRow(level, count);
                            string w = $"{at} Lv.{level} × {count}";
                            Assert.IsTrue(Inside(screen, fit.Rect), $"{w} 화면 안 {fit.Rect}");
                            foreach (var (name, rect) in others)
                                Assert.IsFalse(fit.Rect.Overlaps(rect), $"{w} ↔ {name} ({fit.Rect} / {rect})");
                            Assert.AreEqual(l.Level(level).y, fit.Y, Eps, $"{w} 그 레벨 줄");
                            Assert.GreaterOrEqual(fit.Pitch, 2f * fit.HalfWidth + ResearchTreeLayout.LinkedMinGap * s - Eps, $"{w} 방패끼리 틈");
                            Assert.LessOrEqual(fit.X0 + fit.HalfWidth, l.LinkedStemX - ResearchTreeLayout.LinkedMinLead * s + Eps, $"{w} 줄기 Lv 글과 틈");
                            Assert.LessOrEqual(fit.X0 + fit.Side, l.LinkedStemX + Eps, $"{w} 상태 배지가 Lv 글에 닿지 않음");
                            Assert.AreEqual(l.LinkedStemX, fit.StemX, Eps, "선 시작 = 줄기 Lv 글 왼쪽 끝");
                            for (int k = 1; k < count; k++)
                                Assert.Less(fit.Node(k).x, fit.Node(k - 1).x, $"{w} 바깥 (왼쪽)으로");
                        }
                    }
                }
                // 1080 화면은 넉넉한 사이 (지금 데이터 = 한 줄 둘까지)
                if (canvas.y >= 1000f)
                    Assert.AreEqual(ResearchTreeLayout.LinkedPitch * s, l.FitLinkedRow(3, 2).Pitch, Eps, $"{canvas} 둘 = 사이 60");
            }
        }

        [Test]
        public void Layout_LinkedBranch_ColumnsAlign_RowsApart_ClearOfLeftLine()
        {
            var variants = new[]
            {
                new[] { 0, 0, 1, 2, 0, 1, 0, 0, 0 }, // 타이쿤 (Lv.2 모듈 가동형 · Lv.3 해 봄형 · Lv.5 심우주 청취)
                new[] { 0, 0, 0, 1, 0, 1, 1, 1, 1 }, // main (Lv.3 해 봄형 · Lv.5 ~ 8 모듈 가동형)
                new[] { 0, 0, 3, 3, 3, 3, 3, 3, 3 }, // 모든 줄 셋
            };
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                var resource = l.ResourceNominal();
                var others = Others(l, resource, l.RightNeighborY(resource.yMin));
                foreach (var counts in variants)
                {
                    var fits = new ResearchTreeLayout.LinkedRowFit[ResearchTreeModel.Levels + 1];
                    l.FitLinkedRows(counts, fits);
                    float x0 = float.NaN, pitch = float.NaN;
                    for (int level = 1; level <= ResearchTreeModel.Levels; level++)
                    {
                        var f = fits[level];
                        if (f.Count <= 0)
                            continue;
                        string w = $"{canvas.x}×{canvas.y} [{string.Join(",", counts)}] Lv.{level}";
                        foreach (var (name, rect) in others)
                            Assert.IsFalse(f.Rect.Overlaps(rect), $"{w} ↔ {name}");
                        if (!float.IsNaN(x0))
                            Assert.AreEqual(x0, f.X0, Eps, $"{w} 첫 방패 줄 맞춤");
                        if (!float.IsNaN(pitch) && f.Count > 1)
                            Assert.AreEqual(pitch, f.Pitch, Eps, $"{w} 방패 사이 같음");
                        x0 = f.X0;
                        if (f.Count > 1)
                            pitch = f.Pitch;
                        if (level > 1 && fits[level - 1].Count > 0)
                            Assert.IsFalse(f.Rect.Overlaps(fits[level - 1].Rect), $"{w} 아래 줄과 안 겹침");
                    }
                }
                // 왼쪽 이웃으로 가는 선 (줄기 가운데 높이)은 Lv.4 · Lv.5 줄 사이로 지나감
                Assert.Less(l.FitLinkedRow(4, 1).Rect.yMax, l.MidY - 1f, $"{canvas} Lv.4 줄 ↔ 왼쪽 이웃 선");
                Assert.Greater(l.FitLinkedRow(5, 1).Rect.yMin, l.MidY + 1f, $"{canvas} Lv.5 줄 ↔ 왼쪽 이웃 선");
            }
        }

        [Test]
        public void Layout_Title_BelowLv2Row_ChipsAboveHint_NoticeReachCoversMovedBanners()
        {
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                string at = $"{canvas.x}×{canvas.y}";
                var screen = new Rect(-canvas.x * 0.5f + 8f, -canvas.y * 0.5f + 8f, canvas.x - 16f, canvas.y - 16f);
                var lv2 = l.FitLinkedRow(ResearchLinkedBranch.MinRow, ResearchLinkedBranch.MaxPerRow);
                Assert.LessOrEqual(l.TitleRect.yMax, lv2.Rect.yMin + Eps, $"{at} 분야 이름은 Lv.2 연계 줄 아래 (타이쿤 모듈 가동형 다섯)");
                Assert.IsTrue(Inside(screen, l.TitleRect) && Inside(screen, l.ChipRowRect), $"{at} 분야 이름 · 칩 줄 화면 안");
                Assert.IsFalse(l.ChipRowRect.Overlaps(l.Hint), $"{at} 칩 줄 ↔ 키 안내 (⑨ 자동화 줄 자리)");
                Assert.IsFalse(l.ChipRowRect.Overlaps(l.StatusBand), $"{at} 칩 줄 ↔ 알림 줄 띠");
                Assert.IsFalse(l.TitleRect.Overlaps(l.StemRect), $"{at} 분야 이름 ↔ 줄기");
                // 경보 배너가 설 수 있는 곳 전부 = 제자리 + 해금 줄 목록을 펼쳐 내려간 자리 + 그 위 줄 · 목록
                foreach (var (line, list) in new[] { (Vector2.zero, Vector2.zero), (TopLine, Vector2.zero), (Vector2.zero, TopList), (TopLine, TopList) })
                {
                    var stack = l.StackTopRow(TopRow, line, list);
                    Assert.IsTrue(Inside(l.NoticeReach, l.NoticeColumnAt(stack.Bottom)), $"{at} 옮긴 경보 배너 칸 {l.NoticeColumnAt(stack.Bottom)} ⊂ {l.NoticeReach}");
                    var parts = new List<Rect>();
                    stack.AddRects(parts);
                    foreach (var p in parts)
                        Assert.IsTrue(Inside(l.NoticeReach, p), $"{at} 왼쪽 위 줄 {p} ⊂ {l.NoticeReach}");
                }
                Assert.IsTrue(Inside(l.NoticeReach, l.NoticeColumn), $"{at} 제자리 경보 배너 칸");
            }
        }

        [Test]
        public void Layout_Cards_AvoidLinkedBranch_ThreePasses()
        {
            // 화면 (ResearchScreen.SpotAvoidingBridges)과 같은 세 단계: ① 가지 · 다리 · 연계 줄 모두 피함 ② 다리는 덮어도 됨 ③ 다른 연계 줄도 덮어도 됨 (연계 카드는 제 줄은 피함)
            var levelPinned = new Vector2(ResearchNodeCard.Width, 340f);
            var recipePinned = new Vector2(ResearchNodeCard.Width, 310f);
            var linkedPinned = new Vector2(ResearchNodeCard.Width, 300f);
            var linkedHover = new Vector2(ResearchNodeCard.Width, 230f);
            var sets = new[]
            {
                new[] { 0, 0, 1, 1, 0, 0, 0, 0, 0 }, // 타이쿤 생산 · 거주 · 건설
                new[] { 0, 0, 0, 2, 0, 0, 0, 0, 0 }, // 타이쿤 유지보수
                new[] { 0, 0, 1, 0, 0, 1, 0, 0, 0 }, // 타이쿤 방어
                new[] { 0, 0, 0, 1, 0, 0, 0, 0, 1 }, // main 방어 (해 봄 · 심우주 청취)
            };
            var avoid = new List<Rect>();
            var work = new List<Rect>();
            var extra = new List<Rect>();
            var linkedRects = new List<Rect>();
            var bridges = new List<Rect>();
            int pass3 = 0, total = 0;
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                var resource = l.ResourceNominal();
                float rightY = l.RightNeighborY(resource.yMin);
                var screen = new Rect(-canvas.x * 0.5f + ResearchTreeLayout.Margin - 0.5f, -canvas.y * 0.5f + ResearchTreeLayout.Margin - 0.5f,
                    canvas.x - 2f * ResearchTreeLayout.Margin + 1f, canvas.y - 2f * ResearchTreeLayout.Margin + 1f);
                bool tall = canvas.y >= 1000f; // UI 130 %는 연계 카드가 왼쪽 이웃 이름 칸 끝 · 경보 배너 칸을 조금 덮을 수 있음 (남는 겹침 — 레벨 · 레시피 카드는 늘 봄)
                bridges.Clear();
                foreach (var side in ResearchScreenLayout.Sides)
                {
                    bridges.Add(l.BridgeRect(side, rightY));
                    bridges.Add(l.CrossRect(side, rightY));
                }
                foreach (int offset in new[] { 1, 4 })
                {
                    var rc = new int[ResearchTreeModel.Levels + 1];
                    int[] perStage = { 5, 4, 2, 1 };
                    for (int stage = 1; stage <= 4; stage++)
                        rc[ResearchRecipeBranch.ClampRow(offset + stage)] += perStage[stage - 1];
                    var rfits = new ResearchTreeLayout.RecipeRowFit[ResearchTreeModel.Levels + 1];
                    l.FitRecipeRows(rc, resource, rightY, rfits);
                    foreach (var counts in sets)
                    {
                        var lfits = new ResearchTreeLayout.LinkedRowFit[ResearchTreeModel.Levels + 1];
                        l.FitLinkedRows(counts, lfits);
                        linkedRects.Clear();
                        float linkedLeft = float.NaN;
                        for (int lv = 1; lv <= ResearchTreeModel.Levels; lv++)
                            if (lfits[lv].Count > 0)
                            {
                                linkedRects.Add(lfits[lv].Rect);
                                linkedLeft = float.IsNaN(linkedLeft) ? lfits[lv].Rect.xMin : Mathf.Min(linkedLeft, lfits[lv].Rect.xMin);
                            }
                        extra.Clear();
                        extra.Add(resource);
                        for (int lv = 1; lv <= ResearchTreeModel.Levels; lv++)
                            if (rfits[lv].Count > 0)
                                extra.Add(rfits[lv].Rect);
                        string at = $"{canvas.x}×{canvas.y} 레시피 Lv.{offset}+단계 연계 [{string.Join(",", counts)}]";

                        Rect Spot(Func<List<Rect>, Vector2> place, Vector2 size, Rect own, string what, bool mustClear)
                        {
                            if (tall)
                                total++;
                            for (int pass = 0; pass < 3; pass++)
                            {
                                work.Clear();
                                work.AddRange(extra);
                                if (pass < 2)
                                    work.AddRange(linkedRects);
                                if (pass == 0)
                                    work.AddRange(bridges);
                                if (pass == 2 && own.width > 0f)
                                    work.Add(own);
                                l.AvoidRects(avoid, rightY, work);
                                var c = ResearchTreeLayout.CardRect(place(avoid), size);
                                bool clear = Inside(screen, c) && ResearchTreeLayout.IsClear(c, avoid);
                                if (clear || pass == 2)
                                {
                                    if (pass == 2 && tall)
                                        pass3++;
                                    if (mustClear)
                                    {
                                        Assert.IsTrue(Inside(screen, c), $"{at} {what} 화면 안 {c}");
                                        foreach (var a in avoid)
                                            Assert.IsFalse(a.Overlaps(c), $"{at} {what} {c} ↔ {a}");
                                    }
                                    return c;
                                }
                            }
                            return default;
                        }

                        for (int level = 1; level <= ResearchTreeModel.Levels; level++)
                        {
                            int lvl = level;
                            Spot(a => ResearchTreeLayout.PlaceCard(l.Level(lvl), l.NodeHalfWidth, levelPinned, canvas, a, linkedLeft), levelPinned, default, $"줄기 Lv.{level} 고정 카드", true);
                        }
                        for (int lv = 1; lv <= ResearchTreeModel.Levels; lv++)
                            for (int k = 0; k < rfits[lv].Count; k++)
                            {
                                var fit = rfits[lv];
                                int kk = k;
                                Spot(a => ResearchTreeLayout.PlaceRecipeCard(fit.Node(kk), fit.Rect, l.NodeHalfWidth, recipePinned, canvas, a, linkedLeft), recipePinned, default,
                                    $"레시피 Lv.{lv} #{k} 고정 카드", true);
                            }
                        for (int lv = 1; lv <= ResearchTreeModel.Levels; lv++)
                            for (int k = 0; k < lfits[lv].Count; k++)
                                foreach (var size in new[] { linkedPinned, linkedHover })
                                {
                                    var fit = lfits[lv];
                                    int kk = k;
                                    var sz = size;
                                    var c = Spot(a => ResearchTreeLayout.PlaceLinkedCard(fit.Node(kk), fit.Rect, l.NodeHalfWidth, sz, canvas, a), size, fit.Rect,
                                        $"연계 Lv.{lv} #{k} 카드 (높이 {size.y})", tall);
                                    Assert.IsFalse(c.Overlaps(fit.Rect), $"{at} 연계 카드는 제 줄을 덮지 않음");
                                }
                    }
                }
            }
            Assert.Less(pass3 * 10, total, $"높은 화면 카드 {total}번 중 연계 줄을 덮어야 했던 것 {pass3}번 — 대부분은 연계 가지도 피함");
        }

        // ---------------- 도우미 ----------------

        private static bool Inside(Rect outer, Rect inner)
            => inner.xMin >= outer.xMin - Eps && inner.xMax <= outer.xMax + Eps && inner.yMin >= outer.yMin - Eps && inner.yMax <= outer.yMax + Eps;

        private ResearchExpansionConfig Config(bool waitsForRow)
        {
            var c = Create<ResearchExpansionConfig>();
            c.EditorSet(new List<RecipeResearchCost>
            {
                new RecipeResearchCost { StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 150) }, ResearchPoints = 1, PowerDemand = 0f, Duration = 30f },
            }, new List<LinkedResearchData> { _loop, _manual, _drill, _soon, _prospect, _low, _auto });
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

        private LinkedResearchData Experience(string file, string name, ResearchCategory category, string key, int bracket, ResearchStat stat, float value)
        {
            var l = Create<LinkedResearchData>();
            l.name = file;
            l.EditorSet(name, category, null, new ResearchLevel
            {
                Description = name + " 효과",
                Modifiers = new List<ResearchModifier> { new ResearchModifier { Stat = stat, Value = value } },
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
            cat.enumValueIndex = Array.IndexOf(cat.enumNames, "Production");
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
