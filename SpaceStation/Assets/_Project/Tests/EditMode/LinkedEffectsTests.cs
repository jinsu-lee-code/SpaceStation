using System.Collections.Generic;
using System.Linq;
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
    /// 연구 화면 ⑧ 연계 연구 첫 묶음의 효과 (공통 몫, docs/DESIGN_research_screen.md 2-3 · 2-7, 사용자 결정 2026-11-30) — 켜짐 / 꺼짐 (= 지금 그대로):
    /// 비상 연결 (끊긴 쪽 유예 · 다시 이으면 끝 · 철거 · 새 모듈은 유예 없음) · 자재 회수 (환급 + · 상한 · 재건축 -) · 궤도 감시 (예보가 있을 때만 +) ·
    /// 냉각 순환 (발열 배율) · 상담 창구 (불만 원인) · 해 봄 대기 설정 (레벨에 닿을 때 켜짐 + 알림 · 옛 창 조건 글).
    /// 효과 값은 연계 층에 바로 넣음 (<see cref="ResearchEffects.SetLinked"/> — 연구 확장이 켜는 것과 같은 자리). 탐광 (타이쿤)은 <see cref="OreVeinTests"/>.
    /// </summary>
    public class LinkedEffectsTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ModuleData _core, _block, _habitat, _lab, _hot;
        private ResidentConfig _residents;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 10;
            b.FindProperty("_startingSatisfaction").floatValue = 100f;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 800), R(ResourceType.Water, 800), R(ResourceType.Food, 800), R(ResourceType.Metal, 900));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 1000), R(ResourceType.Water, 1000), R(ResourceType.Food, 1000), R(ResourceType.Metal, 1000));
            b.FindProperty("_demolishRefundRate").floatValue = 0.5f;
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0f;
            b.FindProperty("_destroyAfterSeconds").floatValue = 100000f;
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module("MD_TestCore", housing: 4, removable: false);
            _block = Module("MD_TestBlock", metal: 100f);
            _habitat = Module("MD_TestHabitat", housing: 6, metal: 100f);
            _lab = Module("MD_TestLab", researchSlots: 1);
            _hot = Module("MD_TestHot", heat: 4f);
            _residents = Create<ResidentConfig>();

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minPopulation").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minModules").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_eventIntervalMultiplier").floatValue = 1f;
            g.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null)
                    Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- 비상 연결 (DisconnectGrace) ----------------

        [Test]
        public void EmergencyLink_Off_CutModuleStopsAtOnce_SameAsBefore()
        {
            var sim = Sim();
            var a = Place(sim, _block, 1);
            var home = Place(sim, _habitat, 2);
            sim.Tick(1f);
            Assert.AreEqual(10, sim.Resources.HousingCapacity, "코어 4 + 집 6");
            var reports = Reports(sim);

            Assert.IsTrue(sim.Grid.Remove(a)); // 가운데를 뺌 → 집이 끊김 (철거 · 파괴와 같은 길)
            Assert.IsFalse(sim.Connectivity.IsActive(home), "연결 판정 그대로");
            Assert.IsFalse(sim.IsRunning(home), "비상 연결 없음 = 끊기면 바로 멈춤 (지금 그대로)");
            Assert.IsFalse(sim.InDisconnectGrace(home));
            Assert.AreEqual(0, sim.DisconnectGraceCount);
            Assert.AreEqual(4, sim.Resources.HousingCapacity, "수용이 바로 빠짐");
            Assert.AreEqual(0f, sim.GetModuleEfficiency(home), "효율 0");
            sim.Tick(1f);
            Assert.That(reports, Has.None.Contains("비상 연결"), "꺼짐 = 비상 연결 글 없음");
        }

        [Test]
        public void EmergencyLink_On_CutBranchKeepsRunning_ResidentsStay_ThenStops()
        {
            UseTraits(Def(ResidentTrait.Optimist, 1f, 10f));
            var sim = Sim(residents: true);
            Grace(sim, 30f);
            var a = Place(sim, _block, 1);
            var home = Place(sim, _habitat, 2);
            sim.Tick(1f);
            Assert.AreEqual(6, sim.Residents.GetOccupantCount(home), "집에 6명");
            var reports = Reports(sim);
            var ended = new List<ModuleInstance>();
            sim.DisconnectGraceEnded += m => ended.Add(m);

            Assert.IsTrue(sim.Grid.Remove(a));
            Assert.IsFalse(sim.Connectivity.IsActive(home), "연결 판정 자체는 그대로 (핵심 규칙 5)");
            Assert.IsTrue(sim.IsRunning(home), "끊겨도 유예 동안 가동");
            Assert.IsTrue(sim.InDisconnectGrace(home));
            Assert.AreEqual(30f, sim.DisconnectGraceLeft(home), Eps);
            Assert.AreEqual(10, sim.Resources.HousingCapacity, "수용 그대로");
            Assert.Greater(sim.GetModuleEfficiency(home), 0f, "효율도 그대로");
            Assert.That(reports, Has.Some.Contains("비상 연결: 코어와 끊긴 모듈 1개"), "끊긴 순간 알림");

            Tick(sim, 29);
            Assert.IsTrue(sim.IsRunning(home), "29초 = 아직 가동");
            Assert.AreEqual(1f, sim.DisconnectGraceLeft(home), Eps);
            Assert.AreEqual(6, sim.Residents.GetOccupantCount(home), "주민도 그대로 그 집에");
            Assert.IsEmpty(ended);

            sim.Tick(1f);
            Assert.IsFalse(sim.IsRunning(home), "30초 = 멈춤");
            Assert.IsFalse(sim.InDisconnectGrace(home));
            Assert.AreEqual(4, sim.Resources.HousingCapacity, "그때 수용이 빠짐 (끊긴 순간과 같은 처리)");
            Assert.AreEqual(0, sim.Residents.GetOccupantCount(home), "그 집 주민은 집을 잃음 (지금 끊김과 같음)");
            CollectionAssert.AreEqual(new[] { home }, ended, "끝 알림 (뷰가 어둡게)");
            Assert.That(reports, Has.Some.Contains("비상 연결 끝"));
        }

        [Test]
        public void EmergencyLink_Reconnect_EndsGrace_RemovedOrNewModuleHasNone()
        {
            var sim = Sim();
            Grace(sim, 30f);
            var a = Place(sim, _block, 1);
            var home = Place(sim, _habitat, 2);
            sim.Tick(1f);
            Assert.IsTrue(sim.Grid.Remove(a));
            Assert.IsTrue(sim.InDisconnectGrace(home));
            Assert.IsFalse(sim.InDisconnectGrace(a), "철거된 모듈 자신은 유예 없음");
            Assert.IsFalse(sim.IsRunning(a));

            Tick(sim, 5);
            Place(sim, _block, 1); // 다시 이음
            Assert.IsTrue(sim.Connectivity.IsActive(home));
            Assert.IsFalse(sim.InDisconnectGrace(home), "다시 이어지면 유예 끝");
            Assert.AreEqual(0, sim.DisconnectGraceCount);
            Assert.IsTrue(sim.IsRunning(home));
            var reports = Reports(sim);
            Tick(sim, 40);
            Assert.IsTrue(sim.IsRunning(home), "이어진 채 계속 가동");
            Assert.That(reports, Has.None.Contains("비상 연결 끝"));

            var island = Place(sim, _habitat, 5); // 처음부터 끊긴 채 놓음 = 가동한 적 없음
            Assert.IsFalse(sim.IsRunning(island), "끊긴 자리에 지은 모듈은 유예 없음");
            Assert.IsFalse(sim.InDisconnectGrace(island));

            // 유예 중인 모듈을 철거하면 그대로 사라짐
            var mid = sim.Grid.Modules.First(m => m.Origin == new Vector3Int(1, 0, 0));
            Assert.IsTrue(sim.Grid.Remove(mid));
            Assert.IsTrue(sim.InDisconnectGrace(home));
            Assert.IsTrue(sim.Grid.Remove(home));
            Assert.AreEqual(0, sim.DisconnectGraceCount, "철거 = 유예 없음");
        }

        // 사용자 결정 2026-11-30: 비상 연결 표시 = 3D 모듈 밝기 깜빡임 + 1인칭 내부 글

        [Test]
        public void EmergencyLink_Look_BlinksDuringGrace_ThenInactive()
        {
            // 꺼짐 = 지금 그대로 On / Off 둘뿐
            var off = Sim();
            var offA = Place(off, _block, 1);
            var offHome = Place(off, _habitat, 2);
            off.Tick(1f);
            Assert.AreEqual(SpaceStation.Building.ModulePowerLook.On, SpaceStation.Building.ModuleView.PowerLookOf(off, offHome));
            Assert.IsTrue(off.Grid.Remove(offA));
            Assert.AreEqual(SpaceStation.Building.ModulePowerLook.Off, SpaceStation.Building.ModuleView.PowerLookOf(off, offHome), "비상 연결 없음 = 바로 비활성 모습");

            var sim = Sim();
            Grace(sim, 30f);
            var a = Place(sim, _block, 1);
            var home = Place(sim, _habitat, 2);
            sim.Tick(1f);
            Assert.AreEqual(SpaceStation.Building.ModulePowerLook.On, SpaceStation.Building.ModuleView.PowerLookOf(sim, home), "이어진 동안 = 평소");
            Assert.IsTrue(sim.Grid.Remove(a));
            Assert.AreEqual(SpaceStation.Building.ModulePowerLook.EmergencyBlink, SpaceStation.Building.ModuleView.PowerLookOf(sim, home), "유예 중 = 밝기 깜빡임");
            Tick(sim, 29);
            Assert.AreEqual(SpaceStation.Building.ModulePowerLook.EmergencyBlink, SpaceStation.Building.ModuleView.PowerLookOf(sim, home), "남은 1초도 깜빡임");
            sim.Tick(1f);
            Assert.AreEqual(SpaceStation.Building.ModulePowerLook.Off, SpaceStation.Building.ModuleView.PowerLookOf(sim, home), "유예 끝 = 지금처럼 비활성 모습");
            Place(sim, _block, 1); // 다시 이음
            Assert.AreEqual(SpaceStation.Building.ModulePowerLook.On, SpaceStation.Building.ModuleView.PowerLookOf(sim, home), "다시 이으면 평소");

            // 깜빡임 = 밝기 배율만 (색은 그대로 — 사용자 색약), 1초 주기 · 남은 시간이 적을수록 빨라짐
            Assert.AreEqual(1f, SpaceStation.Building.ModuleView.EmergencyPeriod(30f), Eps, "넉넉하면 1초");
            Assert.AreEqual(1f, SpaceStation.Building.ModuleView.EmergencyPeriod(10f), Eps);
            Assert.AreEqual(0.7f, SpaceStation.Building.ModuleView.EmergencyPeriod(5f), Eps, "남은 5초 = 0.7초");
            Assert.AreEqual(0.4f, SpaceStation.Building.ModuleView.EmergencyPeriod(0f), Eps, "끝 = 0.4초");
            Assert.AreEqual(1f, SpaceStation.Building.ModuleView.EmergencyBrightness(0f), Eps, "시작 = 평소 밝기");
            Assert.AreEqual(SpaceStation.Building.ModuleView.EmergencyDimBrightness, SpaceStation.Building.ModuleView.EmergencyBrightness(0.5f), Eps, "반 주기 = 가장 어두움");
            Assert.AreEqual(1f, SpaceStation.Building.ModuleView.EmergencyBrightness(1f), Eps, "한 주기 = 다시 평소");
            Assert.Greater(SpaceStation.Building.ModuleView.EmergencyDimBrightness, 0.25f, "가장 어두울 때도 멈춤 (밝기 0.25)보다 밝음 — 가동 중으로 보이게");
        }

        [Test]
        public void EmergencyLink_ModuleView_BlockOnlyWhileBlinking()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Assert.IsNotNull(shader, "URP Lit");
            var mat = new Material(shader);
            _created.Add(mat);
            mat.SetColor("_BaseColor", new Color(0.8f, 0.6f, 0.4f, 1f));
            var go = new GameObject("TestModuleView");
            _created.Add(go);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            var view = go.AddComponent<SpaceStation.Building.ModuleView>();
            view.Initialize(null);
            var block = new MaterialPropertyBlock();

            renderer.GetPropertyBlock(block, 0);
            Assert.IsTrue(block.isEmpty, "평소 = 블록 비움 (SRP Batcher, 지금 그대로)");
            view.SetEmergencyLink(25f);
            Assert.IsTrue(view.EmergencyBlinking, "유예 중 = 깜빡임");
            Assert.AreEqual(1f, view.EmergencyBrightnessNow, Eps, "시작 = 평소 밝기에서");
            renderer.GetPropertyBlock(block, 0);
            Assert.IsFalse(block.isEmpty, "깜빡이는 동안은 블록으로 밝기 조절 (재질 교체 X)");
            Assert.AreSame(mat, renderer.sharedMaterial, "재질 그대로");

            view.SetEmergencyLink(0f);
            Assert.IsFalse(view.EmergencyBlinking);
            Assert.AreEqual(1f, view.EmergencyBrightnessNow, Eps);
            renderer.GetPropertyBlock(block, 0);
            Assert.IsTrue(block.isEmpty, "다시 이어짐 = 평소 (블록 비움)");

            view.SetEmergencyLink(10f);
            view.SetOperational(false);
            Assert.IsFalse(view.EmergencyBlinking, "멈춤이면 깜빡이지 않음 (비활성 모습)");
            Assert.IsFalse(view.Operational);
        }

        [Test]
        public void EmergencyLink_InteriorText_CountdownThenInactive()
        {
            // 꺼짐 = 지금 그대로
            var off = Sim();
            var offA = Place(off, _block, 1);
            var offHome = Place(off, _habitat, 2);
            off.Tick(1f);
            Assert.AreEqual("", SpaceStation.Interior.InteriorMode.RoomStateTag(off, offHome), "정상 = 제목 옆 글 없음");
            Assert.AreEqual("정상 가동 중", SpaceStation.Interior.InteriorMode.EnterStateText(off, offHome));
            Assert.IsTrue(off.Grid.Remove(offA));
            StringAssert.Contains(">비활성<", SpaceStation.Interior.InteriorMode.RoomStateTag(off, offHome), "비상 연결 없음 = 비활성");
            Assert.AreEqual("비활성 · 비상 조명만 켜져 있어요", SpaceStation.Interior.InteriorMode.EnterStateText(off, offHome));

            var sim = Sim();
            Grace(sim, 30f);
            var a = Place(sim, _block, 1);
            var home = Place(sim, _habitat, 2);
            sim.Tick(1f);
            Assert.IsTrue(sim.Grid.Remove(a));
            string tag = SpaceStation.Interior.InteriorMode.RoomStateTag(sim, home);
            StringAssert.Contains("비상 연결: 0:30 뒤 멈춤", tag, "끊긴 순간");
            StringAssert.DoesNotContain("비활성", tag);
            Tick(sim, 5);
            StringAssert.Contains("비상 연결: 0:25 뒤 멈춤", SpaceStation.Interior.InteriorMode.RoomStateTag(sim, home), "남은 초가 줄어듦");
            StringAssert.StartsWith("비상 연결: 0:25 뒤 멈춤", SpaceStation.Interior.InteriorMode.EnterStateText(sim, home), "들어가기 화면");
            Tick(sim, 25);
            StringAssert.Contains(">비활성<", SpaceStation.Interior.InteriorMode.RoomStateTag(sim, home), "유예 끝 = 비활성");
            Assert.AreEqual("비활성 · 비상 조명만 켜져 있어요", SpaceStation.Interior.InteriorMode.EnterStateText(sim, home));
        }

        // ---------------- 자재 회수 (DemolishRefundExtra · RebuildCostExtra) ----------------

        [Test]
        public void MaterialRecovery_Off_SameAsBefore_On_AddsRefundUpToCap_RebuildDown()
        {
            var sim = Sim();
            var a = Place(sim, _block, 1);
            sim.Tick(1f);
            var e = sim.Effects;
            Assert.AreEqual(0.5f, e.DemolishRefundRate, Eps, "꺼짐 = 판 설정 그대로");
            Assert.AreEqual(1f, e.RebuildCostMultiplier, Eps);
            Assert.AreEqual(50f, Amount(sim.GetRefund(a), ResourceType.Metal), Eps);
            Assert.AreEqual(50f, Amount(sim.GetRebuildCost(a), ResourceType.Metal), Eps, "100 × (1 - 0.5) × 1");
            Assert.AreEqual("", SelectionActionsPanel.RefundBonusNote(e));
            Assert.AreEqual("", SelectionActionsPanel.RebuildBonusNote(e));

            e.SetLinked(new[] { M(ResearchStat.DemolishRefundExtra, 0.1f), M(ResearchStat.RebuildCostExtra, -0.1f) });
            Assert.AreEqual(0.6f, e.DemolishRefundRate, Eps, "환급 +10%p");
            Assert.AreEqual(0.5f, e.DemolishRefundBase, Eps);
            Assert.AreEqual(0.9f, e.RebuildCostMultiplier, Eps, "재건축 -10%p (더하기)");
            Assert.AreEqual(60f, Amount(sim.GetRefund(a), ResourceType.Metal), Eps);
            Assert.AreEqual(36f, Amount(sim.GetRebuildCost(a), ResourceType.Metal), Eps, "100 × (1 - 0.6) × 0.9");
            StringAssert.Contains("회수 +10%p", SelectionActionsPanel.RefundBonusNote(e));
            StringAssert.Contains("회수 -10%p", SelectionActionsPanel.RebuildBonusNote(e));

            // 상한 = 판 설정 (기본 90%) — 레벨 값이 더 높으면 내리지 않음
            Assert.AreEqual(0.9f, _config.DemolishRefundCap, Eps, "상한 기본 90%");
            SetRefund(0.85f);
            Assert.AreEqual(0.9f, e.DemolishRefundRate, Eps, "0.85 + 0.1 → 상한 0.9");
            StringAssert.Contains("+5%p", SelectionActionsPanel.RefundBonusNote(e), "실제로 늘어난 만큼");
            SetRefund(0.95f);
            Assert.AreEqual(0.95f, e.DemolishRefundRate, Eps, "상한보다 높은 값은 그대로 (내리지 않음)");
            Assert.AreEqual("", SelectionActionsPanel.RefundBonusNote(e));
        }

        // ---------------- 궤도 감시 (EarlyWarningExtra) ----------------

        [Test]
        public void OrbitWatch_OnlyWithForecast_AddsSecondsToWarningLead()
        {
            var defense = Category("RC_TestDefense", ResearchCategory.Defense, ResearchStat.EarlyWarningSeconds, 15f);
            var sim = Sim(categories: new List<ResearchCategoryData> { defense });
            sim.Tick(0.1f);
            Assert.AreEqual(0f, sim.Events.WarningLead, Eps, "방어 연구 전 = 예보 없음");

            sim.Effects.SetLinked(new[] { M(ResearchStat.EarlyWarningExtra, 20f) });
            sim.Tick(0.1f);
            Assert.AreEqual(0f, sim.Effects.EarlyWarningExtra, Eps, "예보가 없으면 효과 없음 (사용자 결정 2026-11-30)");
            Assert.AreEqual(0f, sim.Events.WarningLead, Eps);
            Assert.AreEqual("", EarlyWarningView.OrbitWatchNote(sim.Effects));

            sim.Research.SetLevel(defense, 1); // 예보 15초
            sim.Tick(0.1f);
            Assert.AreEqual(15f, sim.Effects.EarlyWarningSeconds, Eps, "레벨 값은 그대로");
            Assert.AreEqual(35f, sim.Events.WarningLead, Eps, "15 + 궤도 감시 20");
            Assert.AreEqual(" · 궤도 감시 +20초", EarlyWarningView.OrbitWatchNote(sim.Effects));

            sim.Effects.SetLinked(null); // 실드 매트릭스가 멈춤 = 효과 꺼짐
            sim.Tick(0.1f);
            Assert.AreEqual(15f, sim.Events.WarningLead, Eps, "꺼짐 = 레벨 값 그대로");
            Assert.AreEqual("", EarlyWarningView.OrbitWatchNote(sim.Effects));
        }

        // ---------------- 냉각 순환 (HeatOutputMultiplier) ----------------

        [Test]
        public void CoolingLoop_HeatOutputMultiplier_LowersHeat_OffSameAsBefore()
        {
            var b = new SerializedObject(_config);
            b.FindProperty("_heatMinGrade").intValue = 0;
            b.FindProperty("_heatLimit").floatValue = 6f;
            b.FindProperty("_heatFalloff1").floatValue = 0.5f;
            b.FindProperty("_heatFalloff2").floatValue = 0.25f;
            b.ApplyModifiedPropertiesWithoutUndo();
            var sim = Sim();
            var hot = Place(sim, _hot, 1);
            var near = Place(sim, _block, 2);
            sim.Tick(1f);
            Assert.AreEqual(1f, sim.Effects.HeatOutputMultiplier, Eps, "꺼짐 = 1");
            Assert.AreEqual(4f, sim.Heat.HeatOf(hot), 1e-4f, "꺼짐 = 지금 그대로");
            Assert.AreEqual(2f, sim.Heat.HeatOf(near), 1e-4f);

            sim.Effects.SetLinked(new[] { M(ResearchStat.HeatOutputMultiplier, 0.75f) });
            sim.Tick(1f);
            Assert.AreEqual(3f, sim.Heat.HeatOf(hot), 1e-4f, "발열 -25%");
            Assert.AreEqual(1.5f, sim.Heat.HeatOf(near), 1e-4f, "퍼진 열도 같은 비율");
        }

        // ---------------- 상담 창구 (ResidentComplaintCause) ----------------

        [Test]
        public void CounselDesk_ComplaintCause_FromMoodParts_ShownOnlyWhenOn()
        {
            // 사교적: 여가 시설 범위 밖 = -2 → 원인 = 사교적
            UseTraits(new TraitDefinition(ResidentTrait.Sociable, "사교적", "", true, 2f, 10f, 1f, -2f));
            var sim = Sim(residents: true);
            sim.Tick(0f);
            var roster = sim.Residents;
            Assert.IsFalse(roster.ShowComplaintCause, "꺼짐 = 명단에 원인 없음 (지금 그대로)");
            var housed = roster.Residents.First(r => r.Home != null);
            var cause = roster.ComplaintOf(housed);
            Assert.AreEqual(ResidentComplaint.Trait, cause.Kind);
            Assert.AreEqual(ResidentTrait.Sociable, cause.Trait);
            Assert.AreEqual(-2f, cause.Mood, Eps);
            StringAssert.Contains("여가 시설 범위 밖", ResidentText.ComplaintText(roster.Config, cause));
            Assert.AreEqual("need_fun", ResidentText.ComplaintIconName(cause));

            // 코어 4칸뿐 → 나머지 6명은 집 없음 = 맨 앞 원인
            var homeless = roster.Residents.First(r => r.Home == null);
            Assert.AreEqual(ResidentComplaint.Homeless, roster.ComplaintOf(homeless).Kind);
            StringAssert.Contains("집 없음", ResidentText.ComplaintText(roster.Config, roster.ComplaintOf(homeless)));

            sim.Effects.SetLinked(new[] { M(ResearchStat.ResidentComplaintCause, 1f) });
            Assert.IsTrue(roster.ShowComplaintCause, "상담 창구 켜짐");

            // 만족도가 낮지 않으면 원인 없음 (낙천가 +2)
            UseTraits(Def(ResidentTrait.Optimist, 2f, 10f));
            var happy = Sim(residents: true);
            happy.Tick(0f);
            var glad = happy.Residents.Residents.First(r => r.Home != null);
            Assert.IsFalse(happy.Residents.ComplaintOf(glad).Any, "보정이 0 이상 = 원인 없음");

            // 아이콘은 원인마다 모양이 다름 (색만으로 구분하지 않음) · 글이 늘 있음
            var causes = new[]
            {
                new ComplaintCause(ResidentComplaint.Homeless, default, 0f),
                new ComplaintCause(ResidentComplaint.HardHome, default, -1f),
                new ComplaintCause(ResidentComplaint.Trait, ResidentTrait.Complainer, -2f),
                new ComplaintCause(ResidentComplaint.Trait, ResidentTrait.Sociable, -2f),
                new ComplaintCause(ResidentComplaint.Trait, ResidentTrait.GravityLover, -1f),
                new ComplaintCause(ResidentComplaint.Trait, ResidentTrait.RadiationSensitive, -3f),
                new ComplaintCause(ResidentComplaint.Trait, ResidentTrait.NoiseSensitive, -2f),
            };
            var icons = new HashSet<string>();
            foreach (var c in causes)
            {
                string icon = ResidentText.ComplaintIconName(c);
                Assert.IsNotNull(icon, c.Kind + " " + c.Trait);
                Assert.IsTrue(icons.Add(icon), "아이콘 겹침: " + icon);
                Assert.IsNotEmpty(ResidentText.ComplaintText(roster.Config, c), "툴팁 글");
            }
            Assert.IsNull(ResidentText.ComplaintIconName(default), "원인 없음 = 아이콘 없음");
        }

        // ---------------- 설정: 해 봄 대기 (ExperienceWaitsForRow, 사용자 결정 2026-11-30) ----------------

        [Test]
        public void ExperienceWaitsForRow_TurnsOnWhenLevelReached_ConditionTextAndNotice()
        {
            var expansion = WaitingExpansion(out var maintenance, out var manual, out _);
            var sim = Sim(categories: new List<ResearchCategoryData> { maintenance }, expansion: expansion);
            var ex = sim.ResearchExpansion;
            Place(sim, _lab, -1);
            sim.Tick(0.1f);
            sim.Research.SetLevel(maintenance, 2);
            var reports = Reports(sim);

            sim.Experience.Mark(ExperienceKeys.FieldRepair);
            Assert.IsFalse(ex.IsDone(manual), "해 봤어도 Lv.3 전 = 기다림");
            Assert.AreEqual("체험 완료 · Lv.3에 닿으면 켜짐", ResearchActions.LinkedConditionText(sim, manual), "옛 창 조건 글");
            sim.Tick(1f);
            Assert.That(reports, Has.None.Contains("체험 완료: 현장 교범 켜짐"), "레벨 전에는 알림 없음");

            Assert.AreEqual(ResearchStartResult.Ok, sim.TryStartResearch(maintenance), "Lv.3 연구");
            int ticks = 0;
            while (sim.Research.GetLevel(maintenance) < 3 && ticks++ < 60)
            {
                Assert.IsFalse(ex.IsDone(manual), "레벨이 닿기 전");
                sim.Tick(1f);
            }
            Assert.AreEqual(3, sim.Research.GetLevel(maintenance));
            Assert.IsTrue(ex.IsDone(manual), "레벨이 닿은 그 틱에 켜짐 (무료)");
            Assert.AreEqual(1, reports.Count(m => m.Contains("체험 완료: 현장 교범 켜짐")), "켜지는 순간 알림 한 번");
            Assert.AreEqual("체험 1/1: 현장 긴급 수리 1회", ResearchActions.LinkedConditionText(sim, manual), "켜진 뒤 = 보통 조건 글");
        }

        /// <summary>사용자 결정 2026-11-30: 해 본 순간 한 번 "해 봄 완료: ○○ · (분야) Lv.N에 닿으면 켜짐" — 두 번 X · 불러온 뒤 X · 레벨에 닿아 켜질 때 알림은 그대로.</summary>
        [Test]
        public void ExperienceWaitsForRow_DoneMomentNotice_OnceNotAfterLoad_ThenOnAtLevel()
        {
            var expansion = WaitingExpansion(out var maintenance, out var manual, out var drill);
            var sim = Sim(categories: new List<ResearchCategoryData> { maintenance }, expansion: expansion);
            var ex = sim.ResearchExpansion;
            sim.Tick(0.1f);
            sim.Research.SetLevel(maintenance, 2);
            var reports = Reports(sim);

            sim.Experience.Mark(ExperienceKeys.FieldRepair);
            Assert.IsFalse(ex.IsDone(manual), "Lv.3 전 = 기다림");
            CollectionAssert.AreEqual(new[] { "체험 완료: 현장 교범 · RC_TestMaintenance Lv.3에 닿으면 켜짐" }, reports, "해 본 순간 알림 한 번 (분야 · 줄 레벨)");
            sim.Experience.Mark(ExperienceKeys.FieldRepair); // 또 해 봄
            Tick(sim, 3);                                     // 틱은 알리지 않음
            Assert.AreEqual(1, reports.Count(m => m.StartsWith("체험 완료: 현장 교범")), "같은 연구로 두 번 X");

            // 키 둘: 하나만 해 보면 X, 둘째로 차는 순간 한 번 (여러 번 한꺼번에 기록해도), 그 뒤 다시 해도 X
            sim.Experience.Mark("test-a");
            Assert.AreEqual(0, reports.Count(m => m.Contains("사고 훈련")), "아직 1/2");
            sim.Experience.Mark("test-b", 2);
            sim.Experience.Mark("test-a");
            Assert.AreEqual(1, reports.Count(m => m == "체험 완료: 사고 훈련 · RC_TestMaintenance Lv.3에 닿으면 켜짐"), "찬 순간 한 번");
            Assert.AreEqual(2, reports.Count, "알림은 연구마다 하나씩만");
            Assert.AreEqual(0, reports.Count(m => m.StartsWith("체험 완료: ") && !m.Contains("닿으면")), "레벨 전 = 켜짐 알림 없음");

            // 세이브 왕복: 불러온 뒤 틱 · 또 해 봄 = 다시 안 나옴
            var json = JsonUtility.ToJson(StationStateSerializer.Capture(sim));
            var copy = Sim(categories: new List<ResearchCategoryData> { maintenance }, expansion: expansion);
            var copyReports = Reports(copy);
            StationStateSerializer.Restore(copy, JsonUtility.FromJson<StationState>(json));
            Assert.AreEqual(2, copy.Research.GetLevel(maintenance), "레벨 그대로");
            Assert.AreEqual(2, copy.Experience.Count(ExperienceKeys.FieldRepair), "기록 그대로");
            Tick(copy, 2);
            copy.Experience.Mark(ExperienceKeys.FieldRepair);
            copy.Experience.Mark("test-b");
            Assert.AreEqual(0, copyReports.Count(m => m.StartsWith("체험 완료")), "불러온 뒤 다시 안 나옴");
            Assert.IsFalse(copy.ResearchExpansion.IsDone(manual), "아직 기다림");

            // 레벨에 닿으면 켜짐 + "해 봄: ○○ 켜짐" (그대로)
            copy.Research.SetLevel(maintenance, 3);
            copy.Tick(1f);
            Assert.IsTrue(copy.ResearchExpansion.IsDone(manual), "레벨에 닿으면 켜짐");
            Assert.IsTrue(copy.ResearchExpansion.IsDone(drill));
            Assert.AreEqual(1, copyReports.Count(m => m == "체험 완료: 현장 교범 켜짐"), "켜질 때 알림 그대로");
            Assert.AreEqual(1, copyReports.Count(m => m == "체험 완료: 사고 훈련 켜짐"));
            Assert.AreEqual(0, copyReports.Count(m => m.Contains("닿으면")));
        }

        /// <summary>해 봄 대기 판: 유지보수 분야 + 현장 교범 (현장 수리 1회) · 사고 훈련 (test-a · test-b 각 1회), 둘 다 구간 2 = Lv.3 줄, 설정 "해 봄 대기" 켬.</summary>
        private ResearchExpansionConfig WaitingExpansion(out ResearchCategoryData maintenance, out LinkedResearchData manual, out LinkedResearchData drill)
        {
            maintenance = Category("RC_TestMaintenance", ResearchCategory.Maintenance, ResearchStat.RepairCostRate, 0.3f);
            manual = Create<LinkedResearchData>();
            manual.name = "LR_TestManual";
            manual.EditorSet("현장 교범", ResearchCategory.Maintenance, null, new ResearchLevel
            {
                Description = "현장 교범",
                Modifiers = new List<ResearchModifier> { M(ResearchStat.RemoteFieldRepair, 1f) },
            });
            manual.EditorSetLinkKind(LinkedResearchKind.Experience, ExperienceKeys.FieldRepair, 1, "현장 긴급 수리 1회", 0, false, 2);
            drill = Create<LinkedResearchData>();
            drill.name = "LR_TestDrill";
            drill.EditorSet("사고 훈련", ResearchCategory.Maintenance, null, new ResearchLevel
            {
                Description = "사고 훈련",
                Modifiers = new List<ResearchModifier> { M(ResearchStat.RepairCostRate, -0.05f) },
            });
            drill.EditorSetLinkKind(LinkedResearchKind.Experience, "test-a, test-b", 1, "사고 둘 각 1회", 0, false, 2);
            var expansion = Create<ResearchExpansionConfig>();
            expansion.EditorSet(new List<RecipeResearchCost>
            {
                new RecipeResearchCost { StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 150) }, ResearchPoints = 1, PowerDemand = 0f, Duration = 30f },
            }, new List<LinkedResearchData> { manual, drill });
            expansion.EditorSetLinkedBrackets(new List<LinkedBracket>
            {
                new LinkedBracket { Grade = 2, Row = 3, PowerDemand = 0f, Duration = 30f, StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 120) } },
            }, true);
            return expansion;
        }

        // ---------------- 도우미 ----------------

        private StationSimulation Sim(bool residents = false, List<ResearchCategoryData> categories = null, ResearchExpansionConfig expansion = null)
            => new StationSimulation(new StationSimulationSettings
            {
                Balance = _config,
                Grades = _grades,
                CoreModule = _core,
                Events = new List<GameEventData>(),
                Random01 = () => 0.5f,
                HazardRandom01 = () => 0.5f,
                Residents = residents ? _residents : null,
                ResidentRandom01 = () => 0.5f,
                ResearchCategories = categories ?? new List<ResearchCategoryData>(),
                Recipes = expansion != null ? new List<RecipeData>() : null,
                ResearchExpansion = expansion,
            });

        private static void Grace(StationSimulation sim, float seconds)
            => sim.Effects.SetLinked(new[] { M(ResearchStat.DisconnectGrace, seconds) });

        private static List<string> Reports(StationSimulation sim)
        {
            var list = new List<string>();
            sim.EffectReported += (m, _) => list.Add(m);
            return list;
        }

        private static void Tick(StationSimulation sim, int seconds)
        {
            for (int i = 0; i < seconds; i++)
                sim.Tick(1f);
        }

        private static ModuleInstance Place(StationSimulation sim, ModuleData data, int x)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, new Vector3Int(x, 0, 0), 0, out var m), $"{data.name} @ {x}");
            return m;
        }

        private void SetRefund(float rate)
        {
            var b = new SerializedObject(_config);
            b.FindProperty("_demolishRefundRate").floatValue = rate;
            b.ApplyModifiedPropertiesWithoutUndo();
        }

        private TraitDefinition Def(ResidentTrait t, float per, float max) => new TraitDefinition(t, t.ToString(), "", per >= 0f, per, max);

        private void UseTraits(params TraitDefinition[] traits)
        {
            _residents.EditorSet(traits, 0f, new ModuleData[0], new ModuleData[0], new ModuleData[0],
                new[] { "엘레나", "라지브", "민서", "카이", "소피아", "유키", "두부", "모카", "보리", "콩이", "호두", "밤톨" }, new[] { "박", "첸", "김" });
        }

        /// <summary>레벨 1 ~ 8 (비용 작게 · 전력 0 · 10초), Lv.1에 stat = value.</summary>
        private ResearchCategoryData Category(string name, ResearchCategory category, ResearchStat stat, float value)
        {
            var c = Create<ResearchCategoryData>();
            c.name = name;
            var levels = new List<ResearchLevel>();
            for (int i = 1; i <= 8; i++)
            {
                var level = new ResearchLevel { StartCost = new List<ResourceAmount> { R(ResourceType.Metal, i) }, PowerDemand = 0f, Duration = 10f };
                if (i == 1)
                    level.Modifiers = new List<ResearchModifier> { M(stat, value) };
                levels.Add(level);
            }
            c.EditorSet(category, name, "research", levels);
            return c;
        }

        private ModuleData Module(string name, int housing = 0, bool removable = true, float metal = 0f, int researchSlots = 0, float heat = 0f)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            so.FindProperty("_housingCapacity").intValue = housing;
            so.FindProperty("_researchSlots").intValue = researchSlots;
            so.FindProperty("_heatOutput").floatValue = heat;
            if (metal > 0f)
                Fill(so.FindProperty("_buildCost"), R(ResourceType.Metal, metal));
            so.ApplyModifiedPropertiesWithoutUndo();
            return m;
        }

        private static ResearchModifier M(ResearchStat stat, float value) => new ResearchModifier { Stat = stat, Value = value };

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
