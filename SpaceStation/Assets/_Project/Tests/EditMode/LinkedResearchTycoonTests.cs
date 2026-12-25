using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Data;
using SpaceStation.Editor;
using SpaceStation.Simulation;
using UnityEditor;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 연구 화면 ⑧ 타이쿤판 몫 (docs/DESIGN_research_screen.md 2-3, 사용자 결정 2026-11-29 Q10 "중형 열 모두"):
    /// 첫 묶음 8개가 연구 확장 설정 목록에 있고 값이 만드는 메뉴 (<see cref="LinkedResearchSetup"/>)와 같음 · 기존 셋은 그대로 (모듈 가동형 · 구간 없음 · 에셋 비용) ·
    /// 구간 표 = 메뉴 값 · 줄 = 레벨 상한 표의 그 등급 줄 · 모듈 가동형 셋은 모듈 레시피가 있어 줄이 정해짐 · 효과 값이 레벨 값에 가려지지 않음.
    /// 규칙 (무료 · 바로 · 바깥 비용 · 세이브)은 공통 <see cref="ResearchExperienceTests"/>, 광맥 기록은 <see cref="OreVeinTests"/>.
    /// </summary>
    public class LinkedResearchTycoonTests
    {
        private const string ResearchDir = "Assets/_Project/Data/Research";
        private static readonly string[] OldThree = { "LR_ClosedLoop", "LR_PublicWelfare", "LR_DeepListening" };

        private static ResearchExpansionConfig Config()
        {
            var config = AssetDatabase.LoadAssetAtPath<ResearchExpansionConfig>(ResearchDir + "/ResearchExpansionConfig.asset");
            Assert.IsNotNull(config, "ResearchExpansionConfig");
            return config;
        }

        private static LinkedResearchData Find(ResearchExpansionConfig config, string name)
        {
            foreach (var l in config.Linked)
                if (l != null && l.name == name)
                    return l;
            return null;
        }

        [Test]
        public void FirstBatch_EightInConfigList_ValuesSameAsMenu()
        {
            var config = Config();
            Assert.AreEqual(8, LinkedResearchSetup.Defs.Length, "중형 열 8개");
            Assert.AreEqual(OldThree.Length + 8 + LinkedResearchSetup.FeatureDefs.Length + LinkedResearchSetup.AutomationDefs.Length, config.Linked.Count,
                "기존 셋 + 첫 묶음 8 + ⑩ 새 기능 연계 + ⑨ 자동화 줄 셋");
            for (int i = 0; i < OldThree.Length; i++)
                Assert.AreEqual(OldThree[i], config.Linked[i].name, "기존 셋이 앞 (봇이 보는 순서 그대로)");

            int experience = 0;
            foreach (var def in LinkedResearchSetup.Defs)
            {
                var l = Find(config, def.File);
                Assert.IsNotNull(l, def.File + " 가 설정 목록에 없음");
                Assert.AreEqual(def.Name, l.DisplayName, def.File);
                Assert.AreEqual(def.Category, l.Category, def.File);
                Assert.AreEqual(def.Kind, l.Kind, def.File);
                Assert.AreEqual(def.Bracket, l.Bracket, def.File + " 구간");
                Assert.AreEqual(2, l.Bracket, def.File + " 구간 = 중형");
                Assert.AreEqual(0, l.Row, def.File + " 줄 = 자동");
                Assert.IsFalse(l.ComingSoon, def.File);
                Assert.AreEqual(def.Description, l.Level.Description, def.File + " 설명");
                Assert.AreEqual(0, l.Level.StartCost.Count, def.File + " 비용은 구간 표 (에셋의 Level 비용은 비움)");
                Assert.AreEqual(def.Modifiers.Length, l.Level.Modifiers.Count, def.File + " 효과 수");
                for (int m = 0; m < def.Modifiers.Length; m++)
                {
                    Assert.AreEqual(def.Modifiers[m].Stat, l.Level.Modifiers[m].Stat, def.File);
                    Assert.AreEqual(def.Modifiers[m].Value, l.Level.Modifiers[m].Value, 1e-5f, def.File);
                }
                if (def.Kind == LinkedResearchKind.Experience)
                {
                    experience++;
                    Assert.AreEqual(def.Key, l.ExperienceKey, def.File + " 기록 키");
                    Assert.AreEqual(def.Count, l.ExperienceCount, def.File);
                    Assert.AreEqual(def.Condition, l.ExperienceText, def.File + " 해 봄 조건 글");
                    Assert.IsFalse(string.IsNullOrEmpty(l.ExperienceText), def.File + " 조건 글이 있어야 함");
                    Assert.IsNull(l.RequiredModule, def.File);
                }
                else
                {
                    Assert.IsNotNull(l.RequiredModule, def.File + " 필요 모듈");
                    Assert.AreEqual(def.Module, l.RequiredModule.name, def.File);
                    Assert.AreEqual("", l.ExperienceKey, def.File);
                }
            }
            Assert.AreEqual(5, experience, "해 봄형 다섯 · 모듈 가동형 셋");
            var manual = Find(config, "LR_FieldManual");
            StringAssert.DoesNotContain("(준비 중)", manual.Level.Description, "⑩-6 (2026-11-30) 원격 현장 수리가 생겨 준비 중을 뗌");
            Assert.IsTrue(SpaceStation.UI.RemoteRepairUi.IsGiver(manual), "모듈 정보 창 단추 · 연계 카드가 알아봄 (효과 = 원격 현장 수리)");
            Assert.AreEqual(90f, config.RemoteRepairCooldown, 1e-5f, "다시 쓰기까지 90초 (설정 기본값 · 연구 설명 글과 같은 초)");
            StringAssert.Contains("다시 쓰기까지 90초", manual.Level.Description, "설명 글의 초 = 설정 값");
            StringAssert.DoesNotContain("(준비 중)", Find(config, "LR_IncidentDrill").Level.Description, "⑩-2 (2026-11-30) 다음 사고 예고가 생겨 준비 중을 뗌");
            StringAssert.Contains("다음 사고 종류", Find(config, "LR_IncidentDrill").Level.Description);
            Assert.IsFalse(Find(config, "LR_IncidentDrill").ComingSoon, "사고 대응 훈련 = 준비 중 아님 (연구 · 효과 있음)");
            Assert.AreEqual(LinkedResearchSetup.IncidentNoticeGrade, config.IncidentNoticeGrade, "⑩-2 무료 몫 등급 = 메뉴 값");
            Assert.AreEqual(LinkedResearchSetup.Mid, config.IncidentNoticeGrade, "사고 잦음 칩 = 중형부터 (설계 2-6 표)");
            Assert.AreEqual(2f, config.IncidentFrequentWeight, 1e-5f, "사고 잦음 기준 = 무게 2 (설정 기본값 — 환기 잦음 · 과열 화재 · 배전 범위 밖 차단기)");
            Assert.Greater(config.IncidentForecastBlinkSeconds, 0f, "예고 칩 깜빡임 (색만으로 구분하지 않음)");
        }

        /// <summary>
        /// ⑨ 자동화 줄 셋 (설계 2-5): 목록 맨 뒤 · 메뉴 순서 (② 정비 규칙 확장 → ③ 자동 수리 → ④ 학습 경로) · 분야 자동화 · 줄 1 (정비 자동화 뒤) · 구간 있음 (봇 기준선이 사지 않음) ·
        /// 필요 모듈 (자동화 센터 · 정비 공창 · AI 중추) · 효과 값 = 메뉴 · 레벨 표가 정하지 않는 새 값 · 연구 확장 설정의 닿는 거리 0 · 정거장 전체 = AI 중추.
        /// </summary>
        [Test]
        public void AutomationRow_ThreeAtEnd_ValuesSameAsMenu()
        {
            var config = Config();
            var defs = LinkedResearchSetup.AutomationDefs;
            Assert.AreEqual(3, defs.Length, "자동화 줄 연계 셋 (② ③ ④)");
            int start = config.Linked.Count - defs.Length;
            for (int i = 0; i < defs.Length; i++)
            {
                var def = defs[i];
                var l = config.Linked[start + i];
                Assert.IsNotNull(l, def.File);
                Assert.AreEqual(def.File, l.name, "목록 맨 뒤 · 메뉴 순서 = 줄 칸 순서");
                Assert.AreEqual(ResearchCategory.Automation, l.Category, def.File);
                Assert.AreEqual(def.Name, l.DisplayName, def.File);
                Assert.AreEqual(def.Kind, l.Kind, def.File);
                Assert.AreEqual(1, l.Row, def.File + " 줄 = 1 (정비 자동화를 마친 뒤)");
                Assert.AreEqual(def.Bracket, l.Bracket, def.File);
                Assert.Greater(l.Bracket, 0, def.File + " 구간 있음 = 봇 기준선 (UseBracketLinked 끔)이 사지 않음");
                Assert.IsFalse(l.ComingSoon, def.File);
                Assert.AreEqual(def.Description, l.Level.Description, def.File);
                Assert.AreEqual(0, l.Level.StartCost.Count, def.File + " 비용은 구간 표");
                Assert.IsNotNull(l.RequiredModule, def.File + " 필요 모듈");
                Assert.AreEqual(def.Module, l.RequiredModule.name, def.File);
                Assert.IsTrue(ResearchExpansionSystem.NeedsModule(l), def.File + " 모듈이 가동 중일 때만 효과");
                Assert.AreEqual(def.Modifiers.Length, l.Level.Modifiers.Count, def.File);
                for (int m = 0; m < def.Modifiers.Length; m++)
                {
                    Assert.AreEqual(def.Modifiers[m].Stat, l.Level.Modifiers[m].Stat, def.File);
                    Assert.AreEqual(def.Modifiers[m].Value, l.Level.Modifiers[m].Value, 1e-5f, def.File);
                }
                Assert.AreEqual(def.Kind == LinkedResearchKind.Experience ? def.Key : "", l.ExperienceKey, def.File);
            }
            Assert.AreEqual("MD_Evo_AutomationCenter", defs[0].Module, "② 정비 규칙 확장 = 자동화 센터");
            Assert.AreEqual(ResearchStat.AutomationRuleSlots, defs[0].Modifiers[0].Stat);
            Assert.AreEqual(2f, defs[0].Modifiers[0].Value, 1e-5f, "규칙 칸 1 → 3");
            Assert.AreEqual("MD_Evo_MaintenanceWorks", defs[1].Module, "③ 자동 수리 = 정비 공창");
            Assert.AreEqual(ResearchStat.AutoRepair, defs[1].Modifiers[0].Stat);
            Assert.AreEqual(LinkedResearchKind.Experience, defs[2].Kind, "④ 학습 경로 = 해 봄형");
            Assert.AreEqual(ExperienceKeys.Game("maze-run") + "," + ExperienceKeys.Game("synapse"), defs[2].Key,
                "뇌 미로 · 시냅스 둘 다 (InteriorMazeRun · InteriorSynapseMemory가 남기는 키, 사용자 결정 2026-11-30)");
            Assert.AreEqual(2, config.Linked[start + 2].ExperienceKeyList.Count, "쉼표 = 모두 해 봐야 켜짐");
            Assert.AreEqual("MD_Evo_AICore", defs[2].Module, "처리 모듈 = AI 중추");
            StringAssert.DoesNotContain("(준비 중)", defs[2].Description, "⑩-1 (2026-11-30) 연구 대기열이 생겨 준비 중을 뗌");
            StringAssert.Contains("연구 대기열 3칸", defs[2].Description);
            Assert.AreEqual(LinkedResearchSetup.IdleLabNoticeGrade, config.IdleLabNoticeGrade, "⑩-1 무료 몫 등급 = 메뉴 값");
            Assert.AreEqual(1, config.IdleLabNoticeGrade, "연구소가 쉬면 알림 칩 = 소형부터 (설계 2-6 표)");
            Assert.AreEqual(LinkedResearchSetup.AutomationReach, config.AutomationReach, "닿는 거리 = 메뉴 값");
            Assert.AreEqual(6, config.AutomationReach, "둘레 6칸 (사용자 결정 2026-11-30)");
            Assert.IsNotNull(config.AutomationHub);
            Assert.AreEqual(LinkedResearchSetup.AutomationHub, config.AutomationHub.name, "정거장 전체 = AI 중추");

            // 레벨 표가 정하는 값이면 연계 값이 가려짐 (ResearchEffects.Get) — 자동화 줄 값은 레벨이 정하지 않음
            foreach (var guid in AssetDatabase.FindAssets("t:ResearchCategoryData", new[] { ResearchDir }))
            {
                var c = AssetDatabase.LoadAssetAtPath<ResearchCategoryData>(AssetDatabase.GUIDToAssetPath(guid));
                if (c == null)
                    continue;
                foreach (var level in c.Levels)
                    foreach (var m in level.Modifiers)
                        foreach (var def in defs)
                            Assert.AreNotEqual(def.Modifiers[0].Stat, m.Stat, $"{c.name}이 {def.File}의 값을 정함");
            }
        }

        /// <summary>
        /// ⑩-3 수리 순서 (설계 2-3 표 "수리 순서 | 유지보수 (Lv.7) | 해 봄: 드론 순서 기억하기 1회 | 수리 자동 우선순위 규칙") · ⑩-5 정시 운행 ("정시 운행 | 건설 (Lv.7) |
        /// 해 봄: 궤도열차 멈추기 1회 | 이민선 도착 예보 (승객 수 · 특성까지)"): 목록 자리 = 첫 묶음 다음 · 자동화 줄 셋 앞 (메뉴 Setup Linked 순서),
        /// 값 = 메뉴 · 구간 대륙 (줄 = Lv.7, 봇 기준선이 사지 않음) · 해 봄 키 = 내부 미니게임이 남기는 키 · 효과 = 레벨 표가 정하지 않는 새 값 ·
        /// 무료 몫 등급 = 중형 (HUD 파손 목록) · 도시 (이민선 남은 시간) · 깜빡임 · 줄 수 · 알림 초 = 설정 기본값.
        /// ⑩-7 요격 교범 ("요격 교범 | 방어 (Lv.7) | 해 봄: 별똥별 막기 1회 | 방어 목표 우선순위 규칙") · 무료 몫 = 대륙 (지금 노리는 대상) — 메뉴를 다시 돌려야 목록 자리가 맞음.
        /// </summary>
        [Test]
        public void FeatureRow_RepairOrder_ValuesSameAsMenu()
        {
            var config = Config();
            var defs = LinkedResearchSetup.FeatureDefs;
            Assert.AreEqual(9, defs.Length, "⑩-3 수리 순서 · ⑩-5 정시 운행 · ⑩-7 요격 교범 · ⑩-8 명소 등록 · 정거장 행사 · ⑪-1 전문가 조합 · 항로 개설 · 방어 편대 · 근접 방어");
            int start = OldThree.Length + LinkedResearchSetup.Defs.Length;
            for (int i = 0; i < defs.Length; i++)
            {
                var def = defs[i];
                var l = config.Linked[start + i];
                Assert.IsNotNull(l, def.File);
                Assert.AreEqual(def.File, l.name, "첫 묶음 다음 · 자동화 줄 셋 앞");
                Assert.AreEqual(def.Name, l.DisplayName, def.File);
                Assert.AreEqual(def.Category, l.Category, def.File);
                Assert.AreEqual(def.Kind, l.Kind, def.File);
                Assert.AreEqual(def.Bracket, l.Bracket, def.File);
                Assert.AreEqual(def.Row, l.Row, def.File + " 줄 = 메뉴 값 (해 봄형 = 0 자동 구간 줄 · 정거장 행사 = 5 선행과 같은 줄 · ⑪-1 모듈 가동형 = 8)");
                int expectedRow = def.Kind == LinkedResearchKind.Experience ? 0 : def.File == "LR_StationEvents" ? 5 : 8;
                Assert.AreEqual(expectedRow, def.Row, def.File + " 줄 값");
                Assert.AreEqual(def.ComingSoon, l.ComingSoon, def.File + " 준비 중");
                Assert.AreEqual(System.Math.Max(1, def.ModuleCount), l.ModuleCount, def.File + " 가동 수 (⑪-1 항로 개설 = 3)");
                Assert.AreEqual(def.Description, l.Level.Description, def.File);
                Assert.AreEqual(0, l.Level.StartCost.Count, def.File + " 비용은 구간 표");
                bool experience = def.Kind == LinkedResearchKind.Experience;
                Assert.AreEqual(experience ? def.Key : "", l.ExperienceKey, def.File);
                Assert.AreEqual(def.Count, l.ExperienceCount, def.File);
                Assert.AreEqual(experience ? def.Condition : "", l.ExperienceText, def.File);
                if (experience)
                    Assert.IsNull(l.RequiredModule, def.File + " 해 봄형 · 처리 모듈 없음 (익히면 늘 켜짐)");
                else
                    Assert.AreEqual(def.Module, l.RequiredModule != null ? l.RequiredModule.name : null, def.File + " 모듈 가동형 = 필요 모듈");
                Assert.AreEqual(def.Line != null ? def.Line.Length : 0, l.LineModules.Count, def.File + " 계통 모듈 (⑩-8)");
                Assert.AreEqual(def.After, l.AfterLinked != null ? l.AfterLinked.name : null, def.File + " 선행 (⑩-8)");
                Assert.AreEqual(def.Modifiers.Length, l.Level.Modifiers.Count, def.File);
                for (int m = 0; m < def.Modifiers.Length; m++)
                {
                    Assert.AreEqual(def.Modifiers[m].Stat, l.Level.Modifiers[m].Stat, def.File);
                    Assert.AreEqual(def.Modifiers[m].Value, l.Level.Modifiers[m].Value, 1e-5f, def.File);
                }
                Assert.IsFalse(l.Level.Description.Contains("\u2014") || l.Level.Description.Contains("\u00A0"), def.File + " 글꼴에 없는 글자");
            }
            var order = defs[0];
            Assert.AreEqual("LR_RepairOrder", order.File);
            Assert.AreEqual(ResearchCategory.Maintenance, order.Category, "유지보수");
            Assert.AreEqual(LinkedResearchKind.Experience, order.Kind, "해 봄형");
            Assert.AreEqual(ExperienceKeys.Game("drone-memory"), order.Key, "수리 사령부 드론 순서 기억하기 (InteriorDroneMemory가 남기는 키)");
            Assert.AreEqual(LinkedResearchSetup.Continent, order.Bracket, "구간 대륙");
            Assert.AreEqual(7, config.BracketFor(order.Bracket).Row, "대륙 줄 = Lv.7 (설계 2-3 표)");
            Assert.AreEqual(ResearchStat.RepairPriorityRules, order.Modifiers[0].Stat);
            Assert.IsTrue(SpaceStation.UI.RepairPriorityUi.IsGiver(Find(config, order.File)), "카드 · HUD가 알아봄");

            var onTime = defs[1];
            Assert.AreEqual("LR_OnTimeService", onTime.File);
            Assert.AreEqual(ResearchCategory.Construction, onTime.Category, "건설");
            Assert.AreEqual(LinkedResearchKind.Experience, onTime.Kind, "해 봄형");
            Assert.AreEqual(ExperienceKeys.Game("orbit-train"), onTime.Key, "궤도 도시 궤도열차 멈추기 (InteriorOrbitTrain이 정지선 판정 때 남기는 키)");
            Assert.AreEqual(LinkedResearchSetup.Continent, onTime.Bracket, "구간 대륙");
            Assert.AreEqual(7, config.BracketFor(onTime.Bracket).Row, "대륙 줄 = Lv.7 (설계 2-3 표)");
            Assert.AreEqual(ResearchStat.ImmigrationForecast, onTime.Modifiers[0].Stat);
            Assert.IsTrue(SpaceStation.UI.ImmigrationForecastUi.IsGiver(Find(config, onTime.File)), "HUD 마우스 설명 · 개발 메뉴가 알아봄");
            Assert.AreEqual(LinkedResearchSetup.ImmigrationForecastGrade, config.ImmigrationForecastGrade, "⑩-5 무료 몫 등급 = 메뉴 값");
            Assert.AreEqual(LinkedResearchSetup.City, config.ImmigrationForecastGrade, "이민선 남은 시간 = 도시부터 (설계 2-6 표)");
            Assert.AreEqual(30f, config.ImmigrationNoticeSeconds, 1e-5f, "정시 운행 도착 30초 전 알림 (설정 기본값 · 연구 설명 글과 같은 초)");
            StringAssert.Contains("30초 전", onTime.Description, "설명 글의 초 = 설정 값");

            var intercept = defs[2];
            Assert.AreEqual("LR_InterceptManual", intercept.File);
            Assert.AreEqual("요격 교범", intercept.Name);
            Assert.AreEqual(ResearchCategory.Defense, intercept.Category, "방어");
            Assert.AreEqual(LinkedResearchKind.Experience, intercept.Kind, "해 봄형");
            Assert.AreEqual(ExperienceKeys.Game("starfall"), intercept.Key, "궤도 방어망 별똥별 막기 (InteriorStarfall이 한 판을 마칠 때 남기는 키)");
            Assert.AreEqual(LinkedResearchSetup.Continent, intercept.Bracket, "구간 대륙");
            Assert.AreEqual(7, config.BracketFor(intercept.Bracket).Row, "대륙 줄 = Lv.7 (설계 2-3 표)");
            Assert.AreEqual(ResearchStat.DefensePriorityRules, intercept.Modifiers[0].Stat);
            Assert.IsTrue(SpaceStation.UI.DefensePriorityUi.IsGiver(Find(config, intercept.File)), "연구 카드 · 개발 메뉴가 알아봄");
            foreach (var rule in new[] { "큰 것 먼저", "거주 쪽 먼저", "기함 파츠 먼저" })
                StringAssert.Contains(rule, intercept.Description, "설명 글 = 고를 수 있는 규칙 셋");
            Assert.AreEqual(LinkedResearchSetup.DefenseTargetGrade, config.DefenseTargetGrade, "⑩-7 무료 몫 등급 = 메뉴 값");
            Assert.AreEqual(LinkedResearchSetup.Continent, config.DefenseTargetGrade, "지금 노리는 대상 = 대륙부터 (설계 2-6 표)");

            Assert.AreEqual(LinkedResearchSetup.RepairListGrade, config.RepairListGrade, "⑩-3 무료 몫 등급 = 메뉴 값");
            Assert.AreEqual(LinkedResearchSetup.Mid, config.RepairListGrade, "파손 목록 = 중형부터 (설계 2-6 표)");
            Assert.AreEqual(30f, config.RepairListBlinkSeconds, 1e-5f, "급함 깜빡임 30초 (설정 기본값)");
            Assert.AreEqual(6, config.RepairListRows, "목록 6줄 (설정 기본값)");
            Assert.AreEqual(LinkedResearchSetup.PowerOrderGrade, config.PowerOrderGrade, "⑩-4 무료 몫 등급 = 메뉴 값");
            Assert.AreEqual(LinkedResearchSetup.Mid, config.PowerOrderGrade, "끄는 차례 카드 = 중형부터 (설계 2-6 표)");
            Assert.AreEqual(20f, config.PowerLookAheadSeconds, 1e-5f, "부하 분산 미리 보는 초 (설정 기본값)");
            Assert.AreEqual(30f, config.PowerRestoreHoldSeconds, 1e-5f, "다시 켜는 기준 (설정 기본값)");
            Assert.AreEqual(0.1f, config.PowerBatteryReserve, 1e-5f, "배터리 남김 (설정 기본값)");

            // 레벨 표가 정하면 연계 값이 가려짐 (ResearchEffects.Get) — 수리 순서 값은 레벨이 정하지 않음
            foreach (var guid in AssetDatabase.FindAssets("t:ResearchCategoryData", new[] { ResearchDir }))
            {
                var c = AssetDatabase.LoadAssetAtPath<ResearchCategoryData>(AssetDatabase.GUIDToAssetPath(guid));
                if (c == null)
                    continue;
                foreach (var level in c.Levels)
                    foreach (var m in level.Modifiers)
                    {
                        Assert.AreNotEqual(ResearchStat.RepairPriorityRules, m.Stat, $"{c.name}이 수리 순서 값을 정함");
                        Assert.AreNotEqual(ResearchStat.ImmigrationForecast, m.Stat, $"{c.name}이 이민선 예보 값을 정함");
                        Assert.AreNotEqual(ResearchStat.DefensePriorityRules, m.Stat, $"{c.name}이 방어 목표 규칙 값을 정함");
                        Assert.AreNotEqual(ResearchStat.StationEvents, m.Stat, $"{c.name}이 정거장 행사 값을 정함");
                        Assert.AreNotEqual(ResearchStat.SpecialistAdjacentShare, m.Stat, $"{c.name}이 전문가 조합 값을 정함");
                        Assert.AreNotEqual(ResearchStat.CargoIntervalMultiplier, m.Stat, $"{c.name}이 화물선 간격 값을 정함");
                    }
            }
        }

        /// <summary>
        /// ⑪-1 남은 연계 넷 (설계 2-3 표 그대로): 전문가 조합 (거주환경 · 체험: 직함 승진 3회 · 도시 = Lv.5 줄 · 맞닿은 모듈 직업 효과 50 %) ·
        /// 항로 개설 (건설 · 모듈 가동형: 통신 중계소 3개 · 줄 Lv.8 · 화물선 간격 × 0.8) · 방어 편대 (방어 · 모듈: 조선소 · 준비 중) · 근접 방어 (방어 · 체험: 침입 드론 직접 끔 · 준비 중).
        /// 에셋 값 = 메뉴 (메뉴 Setup Linked를 돌려야 에셋이 생기고 목록 자리가 맞음) · 필요 모듈 에셋이 있음 (통신 중계소 = 기본 모듈 폴더) · 실제 연계 목록에서 분야 줄마다 방패 3개 이하.
        /// </summary>
        [Test]
        public void RemainderFour_ValuesSameAsMenu_RowsFitAndComingSoon()
        {
            var config = Config();
            var defs = LinkedResearchSetup.FeatureDefs;
            var guild = System.Array.Find(defs, d => d.File == "LR_SpecialistGuild");
            var route = System.Array.Find(defs, d => d.File == "LR_TradeRoute");
            var squadron = System.Array.Find(defs, d => d.File == "LR_DefenseSquadron");
            var close = System.Array.Find(defs, d => d.File == "LR_CloseDefense");
            foreach (var def in new[] { guild, route, squadron, close })
                Assert.IsNotNull(def, "⑪-1 새 기능 연계 넷");

            Assert.AreEqual("전문가 조합", guild.Name);
            Assert.AreEqual(ResearchCategory.Habitation, guild.Category, "거주환경");
            Assert.AreEqual(LinkedResearchKind.Experience, guild.Kind, "체험형");
            Assert.AreEqual(ExperienceKeys.Promotion, guild.Key, "직함 승진 (명단이 오른 주민마다 남기는 키)");
            Assert.AreEqual(3, guild.Count, "직함 승진자 3명 (승진 3회)");
            Assert.AreEqual(LinkedResearchSetup.City, guild.Bracket, "구간 도시");
            Assert.AreEqual(5, config.BracketFor(guild.Bracket).Row, "도시 줄 = Lv.5 (설계 2-3 표)");
            Assert.AreEqual(ResearchStat.SpecialistAdjacentShare, guild.Modifiers[0].Stat);
            Assert.AreEqual(0.5f, guild.Modifiers[0].Value, 1e-5f, "50 %");
            Assert.IsTrue(SpaceStation.UI.SpecialistGuildUi.IsGiver(CreateOne(guild)), "카드 · 정보 창이 알아봄");
            StringAssert.Contains("가장 가까운 일터", guild.Description, "사용자 결정 2026-12-01 = 일터 둘레 (집 기준 아님)");
            // 일터 계통 (사용자 결정 2026-12-01: 원예가 = 식량 모듈 · 정비공 = 정비 베이 계통 · 기술자 = 손상 통제실 계통) — 실제 모듈 데이터로
            ModuleData LoadOne(string file)
            {
                var m = LinkedResearchSetup.LoadModule(file);
                Assert.IsNotNull(m, file);
                return m;
            }
            Assert.IsTrue(SpecialistGuild.FitsJob(LoadOne("MD_Farm"), ResidentTrait.Gardener), "수경 농장 = 원예가 일터");
            foreach (var file in new[] { "MD_MaintenanceBay", "MD_Evo_MaintenanceWorks", "MD_Evo_EmergencyCenter", "MD_Evo_RepairCommand", "MD_Evo_DroneDepot", "MD_Evo_MaterialReclaimer" })
                Assert.IsTrue(SpecialistGuild.FitsJob(LoadOne(file), ResidentTrait.Mechanic), file + " = 정비 베이 계통 (수리 슬롯)");
            foreach (var file in new[] { "MD_DamageControl", "MD_Evo_EmergencyCenter", "MD_Evo_RepairCommand" })
                Assert.IsTrue(SpecialistGuild.FitsJob(LoadOne(file), ResidentTrait.Technician), file + " = 손상 통제실 계통 (손상 통제 범위)");
            Assert.IsFalse(SpecialistGuild.FitsJob(LoadOne("MD_MaintenanceBay"), ResidentTrait.Technician), "정비 베이 = 기술자 일터 아님");
            Assert.IsFalse(SpecialistGuild.FitsJob(LoadOne("MD_DamageControl"), ResidentTrait.Mechanic), "손상 통제실 = 정비공 일터 아님");
            Assert.IsFalse(SpecialistGuild.FitsJob(LoadOne("MD_Farm"), ResidentTrait.Mechanic));

            Assert.AreEqual("항로 개설", route.Name);
            Assert.AreEqual(ResearchCategory.Construction, route.Category, "건설");
            Assert.AreEqual(LinkedResearchKind.Module, route.Kind, "모듈 가동형");
            Assert.AreEqual("MD_CommRelay", route.Module, "통신 중계소");
            Assert.AreEqual(3, route.ModuleCount, "3개 가동");
            Assert.AreEqual(8, route.Row, "줄 = Lv.8 (레시피 없는 기본 모듈이라 정해 둠 — 레벨 조건이 걸림)");
            Assert.AreEqual(LinkedResearchSetup.Planet, route.Bracket, "구간 지구 (바깥 비용)");
            Assert.AreEqual(8, config.BracketFor(route.Bracket).Row);
            Assert.AreEqual(ResearchStat.CargoIntervalMultiplier, route.Modifiers[0].Stat);
            Assert.AreEqual(0.8f, route.Modifiers[0].Value, 1e-5f, "간격 -20 %");
            var relay = LinkedResearchSetup.LoadModule(route.Module);
            Assert.IsNotNull(relay, "통신 중계소 에셋 (Data/Modules)");
            Assert.AreEqual("통신 중계소", relay.DisplayName);
            Assert.IsTrue(SpaceStation.UI.CargoRouteUi.IsGiver(CreateOne(route)));

            Assert.IsFalse(squadron.ComingSoon, "방어 편대 = 외부 위협 2차 ③ (2026-12-07)에서 준비 중을 뗌");
            Assert.IsFalse(close.ComingSoon, "근접 방어 = 반격형을 여는 또 다른 길 (사용자 결정 2026-12-22)");
            var fleet = AssetDatabase.LoadAssetAtPath<RaidFleetConfig>("Assets/_Project/Data/Tycoon/RaidFleetConfig.asset");
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<LinkedResearchData>(ResearchDir + "/LR_CloseDefense.asset"), fleet.CloseDefenseResearch, "함대 습격 설정이 근접 방어를 가리킴");
            foreach (var def in new[] { squadron, close })
            {
                Assert.AreEqual(ResearchCategory.Defense, def.Category, def.File + " 방어");
                Assert.AreEqual(0, def.Modifiers.Length, def.File + " 수치 효과 없음 (습격 시스템이 직접 봄)");
                Assert.AreEqual(LinkedResearchSetup.Planet, def.Bracket, def.File + " 지구 = Lv.8 줄");
            }
            Assert.AreEqual(LinkedResearchKind.Module, squadron.Kind);
            Assert.AreEqual("MD_Evo_Shipyard", squadron.Module, "조선소");
            Assert.AreEqual(8, squadron.Row);
            Assert.IsNotNull(LinkedResearchSetup.LoadModule(squadron.Module), "조선소 에셋");
            Assert.AreEqual(LinkedResearchKind.Experience, close.Kind);
            Assert.AreEqual(ExperienceKeys.DroneOff, close.Key, "침입 드론 직접 끔 (이미 남는 키)");
            Assert.IsFalse(guild.ComingSoon);
            Assert.IsFalse(route.ComingSoon);

            // 에셋 = 메뉴 (메뉴를 돌린 뒤)
            foreach (var def in new[] { guild, route, squadron, close })
            {
                var asset = AssetDatabase.LoadAssetAtPath<LinkedResearchData>(ResearchDir + "/" + def.File + ".asset");
                Assert.IsNotNull(asset, def.File + " 에셋 (메뉴 SpaceStation/Research/Setup Linked)");
                Assert.AreSame(asset, Find(config, def.File), def.File + " 연계 목록에 있음");
                Assert.AreEqual(def.Name, asset.DisplayName, def.File);
                Assert.AreEqual(def.Category, asset.Category, def.File);
                Assert.AreEqual(def.Kind, asset.Kind, def.File);
                Assert.AreEqual(def.Bracket, asset.Bracket, def.File);
                Assert.AreEqual(def.Row, asset.Row, def.File);
                Assert.AreEqual(def.ComingSoon, asset.ComingSoon, def.File);
                Assert.AreEqual(System.Math.Max(1, def.ModuleCount), asset.ModuleCount, def.File);
                Assert.AreEqual(def.Kind == LinkedResearchKind.Experience ? def.Key : "", asset.ExperienceKey, def.File);
                Assert.AreEqual(def.Count, asset.ExperienceCount, def.File);
                Assert.AreEqual(def.Description, asset.Level.Description, def.File);
                Assert.AreEqual(def.Modifiers.Length, asset.Level.Modifiers.Count, def.File);
                if (def.Kind == LinkedResearchKind.Module)
                    Assert.AreEqual(def.Module, asset.RequiredModule != null ? asset.RequiredModule.name : null, def.File);
                foreach (var text in new[] { def.Description, def.Condition ?? "" })
                    foreach (char c in new[] { '—', '−', '≈', ' ' })
                        Assert.IsFalse(text.Contains(c.ToString()), $"{def.File}: 글꼴에 없는 글자 U+{(int)c:X4}");
            }

            // 실제 연계 목록: 분야 줄마다 방패 3개 이하 (ResearchLinkedBranch.MaxPerRow — 거주환경 Lv.5 = 명소 등록 · 정거장 행사 · 전문가 조합, 방어 Lv.8 = 둘)
            var rows = new Dictionary<(ResearchCategory, int), List<string>>();
            foreach (var l in config.Linked)
            {
                if (l == null)
                    continue;
                var key = (l.Category, ResearchLinkedBranch.ClampRow(RowOf(config, l)));
                if (!rows.TryGetValue(key, out var list))
                    rows[key] = list = new List<string>();
                list.Add(l.name);
            }
            foreach (var pair in rows)
                Assert.LessOrEqual(pair.Value.Count, ResearchLinkedBranch.MaxPerRow, $"{pair.Key.Item1} Lv.{pair.Key.Item2} 줄: {string.Join(", ", pair.Value)}");
            Assert.AreEqual(3, rows[(ResearchCategory.Habitation, 5)].Count, "거주환경 Lv.5 = 명소 등록 · 정거장 행사 · 전문가 조합");
        }

        /// <summary>시험용 메모리 사본 하나 (판정 함수가 알아보는지만 봄).</summary>
        private static LinkedResearchData CreateOne(LinkedResearchSetup.Def def)
        {
            var l = LinkedResearchSetup.CreateInMemory(new[] { def })[0];
            _made.Add(l);
            return l;
        }

        private static readonly List<LinkedResearchData> _made = new List<LinkedResearchData>();

        [TearDown]
        public void TearDown()
        {
            foreach (var l in _made)
                if (l != null)
                    UnityEngine.Object.DestroyImmediate(l);
            _made.Clear();
        }

        /// <summary>줄 레벨 (ResearchExpansionSystem.RowOf와 같은 규칙 — 시뮬레이션 없이 에셋으로): 정해 둔 줄 → 모듈 가동형 = 그 모듈 레시피 공개 레벨 → 구간 줄 → 1.</summary>
        private static int RowOf(ResearchExpansionConfig config, LinkedResearchData l)
        {
            if (l.Row > 0)
                return l.Row;
            if (!l.IsExperience && l.RequiredModule != null)
                foreach (var guid in AssetDatabase.FindAssets("t:RecipeData", new[] { "Assets/_Project/Data/Recipes" }))
                {
                    var r = AssetDatabase.LoadAssetAtPath<RecipeData>(AssetDatabase.GUIDToAssetPath(guid));
                    if (r != null && r.Result == l.RequiredModule)
                        return config.ShadowLevelOffset + r.Stage;
                }
            var b = config.BracketFor(l.Bracket);
            return b != null ? System.Math.Max(1, b.Row) : 1;
        }

        /// <summary>
        /// ⑩-8 명소 등록 · 정거장 행사 (사용자 결정 2026-11-30 = 설계 2-3 표대로 둘: "명소 등록 | 거주환경 (Lv.5) | 해 봄: 2단계 탑승 체험 1회 | 타 본 체험 모듈마다 이민선 승객 +1 (최대 +4)" ·
        /// "정거장 행사 | 거주환경 (Lv.5) | 모듈: 문화 센터 계통 + 명소 등록 | R14"): 에셋 값 = 메뉴 (목록 자리는 위 시험 — 메뉴를 다시 돌려야 맞음) ·
        /// 정거장 행사 = 모듈 가동형 · 문화 센터 (계통 = 시민 회관 — 문화 센터를 재료로 만드는 2단계) · 선행 = 명소 등록 · 줄 = 문화 센터 레시피 공개 Lv.5 ·
        /// 명소 = 메뉴 값 (본래 일이 있는 모듈 — 쉬는 것이 대가) · 축제 정책 = 축제 문화 · 수치 = 설정 기본값 = 설명 글 ·
        /// R14 "대기 시간 &gt; 파업 경고 시간" (축제 정책 중에도 · 감시 강화로 경고가 길어져도 · 늘린 만큼 더해도).
        /// </summary>
        [Test]
        public void LandmarkRegistry_ValuesSameAsMenu_VenuesFestivalAndStrikeGap()
        {
            var config = Config();
            var reg = System.Array.Find(LinkedResearchSetup.FeatureDefs, d => d.File == "LR_LandmarkRegistry");
            var ev = System.Array.Find(LinkedResearchSetup.FeatureDefs, d => d.File == "LR_StationEvents");
            Assert.IsNotNull(reg, "⑩-8 명소 등록 = 새 기능 연계");
            Assert.IsNotNull(ev, "⑩-8 정거장 행사 = 새 기능 연계");
            Assert.Less(System.Array.IndexOf(LinkedResearchSetup.FeatureDefs, reg), System.Array.IndexOf(LinkedResearchSetup.FeatureDefs, ev), "선행이 먼저 (메뉴가 앞에 만든 에셋을 찾음)");

            // 명소 등록 = 해 봄형 · 탄 탈것 종류마다 이민선 승객 +1
            Assert.AreEqual("명소 등록", reg.Name);
            Assert.AreEqual(ResearchCategory.Habitation, reg.Category, "거주환경");
            Assert.AreEqual(LinkedResearchKind.Experience, reg.Kind, "해 봄형");
            Assert.AreEqual(ExperienceKeys.Ride2, reg.Key, "2단계 탑승 체험 (관람차 · 회전목마 · 후룸 · 은하철도가 앉는 순간 남기는 키)");
            Assert.AreEqual(LinkedResearchSetup.City, reg.Bracket, "구간 도시");
            Assert.AreEqual(5, config.BracketFor(reg.Bracket).Row, "도시 줄 = Lv.5 (설계 2-3 표)");
            Assert.AreEqual(ResearchStat.ImmigrantPerRide, reg.Modifiers[0].Stat);
            Assert.AreEqual(1f, reg.Modifiers[0].Value, 1e-5f, "탈것 종류마다 +1");
            Assert.AreEqual(4, config.RidePassengerMax, "최대 +4 (설정 기본값 · 탈것 넷)");
            StringAssert.Contains($"최대 +{config.RidePassengerMax}", reg.Description, "설명 글 = 설정 값");

            // 정거장 행사 = 모듈 가동형 (문화 센터 계통) · 명소 등록 뒤
            Assert.AreEqual("정거장 행사", ev.Name);
            Assert.AreEqual(ResearchCategory.Habitation, ev.Category, "거주환경");
            Assert.AreEqual(LinkedResearchKind.Module, ev.Kind, "모듈 가동형");
            Assert.AreEqual("MD_Evo_CultureCenter", ev.Module, "문화 센터");
            CollectionAssert.AreEqual(new[] { "MD_Evo_CivicHall" }, ev.Line, "계통 = 시민 회관");
            Assert.AreEqual("LR_LandmarkRegistry", ev.After, "명소 등록 뒤");
            Assert.AreEqual(LinkedResearchSetup.City, ev.Bracket, "구간 도시 (바깥 비용)");
            Assert.AreEqual(5, ev.Row, "줄 = Lv.5 (설계 2-3 표 \"거주환경 (Lv.5)\" · 선행 명소 등록과 같은 줄)");
            Assert.AreEqual(config.BracketFor(reg.Bracket).Row, ev.Row, "선행 명소 등록과 같은 줄 (선행보다 아래 줄에 놓이지 않음)");
            Assert.AreEqual(ResearchStat.StationEvents, ev.Modifiers[0].Stat);
            var culture = AssetDatabase.LoadAssetAtPath<ModuleData>("Assets/_Project/Data/Modules/Evolved/MD_Evo_CultureCenter.asset");
            var civic = AssetDatabase.LoadAssetAtPath<ModuleData>("Assets/_Project/Data/Modules/Evolved/MD_Evo_CivicHall.asset");
            Assert.IsNotNull(culture);
            Assert.IsNotNull(civic);
            RecipeData cultureRecipe = null, civicRecipe = null;
            foreach (var guid in AssetDatabase.FindAssets("t:RecipeData", new[] { "Assets/_Project/Data/Recipes" }))
            {
                var r = AssetDatabase.LoadAssetAtPath<RecipeData>(AssetDatabase.GUIDToAssetPath(guid));
                if (r != null && r.Result == culture)
                    cultureRecipe = r;
                if (r != null && r.Result == civic)
                    civicRecipe = r;
            }
            Assert.IsNotNull(cultureRecipe, "문화 센터 레시피 (줄이 정해짐)");
            Assert.LessOrEqual(config.ShadowLevelOffset + cultureRecipe.Stage, ev.Row, "문화 센터 레시피는 그 줄 전에 공개 (줄에 닿으면 계통 모듈을 지을 수 있음)");
            Assert.AreEqual(ResearchCategory.Habitation, cultureRecipe.ResearchCategory, "문화 센터 레시피 = 거주환경 분야");
            Assert.IsNotNull(civicRecipe, "시민 회관 레시피");
            bool fromCulture = false;
            foreach (var ing in civicRecipe.Ingredients)
                if (ing.Module == culture)
                    fromCulture = true;
            Assert.IsTrue(fromCulture, "시민 회관 = 문화 센터를 재료로 만드는 계통 (합성해도 효과가 이어짐)");

            foreach (var def in new[] { reg, ev })
            {
                var asset = AssetDatabase.LoadAssetAtPath<LinkedResearchData>(ResearchDir + "/" + def.File + ".asset");
                Assert.IsNotNull(asset, def.File + " 에셋");
                Assert.AreEqual(def.Name, asset.DisplayName, def.File);
                Assert.AreEqual(def.Category, asset.Category, def.File);
                Assert.AreEqual(def.Kind, asset.Kind, def.File);
                Assert.AreEqual(def.Bracket, asset.Bracket, def.File);
                Assert.AreEqual(def.Kind == LinkedResearchKind.Experience ? def.Key : "", asset.ExperienceKey, def.File);
                Assert.AreEqual(def.Count, asset.ExperienceCount, def.File);
                Assert.AreEqual(def.Kind == LinkedResearchKind.Experience ? def.Condition : "", asset.ExperienceText, def.File);
                Assert.AreEqual(def.Description, asset.Level.Description, def.File + " 에셋 설명 = 메뉴 글");
                Assert.AreEqual(1, asset.Level.Modifiers.Count, def.File);
                Assert.AreEqual(def.Modifiers[0].Stat, asset.Level.Modifiers[0].Stat, def.File + " 정수 (54 · 55)");
                Assert.IsFalse(def.Description.Contains("\u2014") || def.Description.Contains("\u00A0")
                               || (def.Condition != null && def.Condition.Contains("\u2014")), def.File + " 글꼴에 없는 글자");
            }
            var regAsset = AssetDatabase.LoadAssetAtPath<LinkedResearchData>(ResearchDir + "/LR_LandmarkRegistry.asset");
            var evAsset = AssetDatabase.LoadAssetAtPath<LinkedResearchData>(ResearchDir + "/LR_StationEvents.asset");
            Assert.IsNull(regAsset.RequiredModule, "명소 등록 = 해 봄형 · 처리 모듈 없음 (익히면 늘 켜짐)");
            Assert.AreSame(culture, evAsset.RequiredModule, "정거장 행사 필요 모듈 = 문화 센터");
            Assert.AreEqual(1, evAsset.LineModules.Count);
            Assert.AreSame(civic, evAsset.LineModules[0], "계통 = 시민 회관");
            Assert.AreSame(regAsset, evAsset.AfterLinked, "선행 = 명소 등록 에셋");
            Assert.IsTrue(SpaceStation.UI.LandmarkEventUi.IsRideGiver(regAsset), "명소 등록 카드 · 개발 메뉴가 알아봄");
            Assert.IsTrue(SpaceStation.UI.LandmarkEventUi.IsGiver(evAsset), "정보 창 · 연구 카드 · 개발 메뉴가 알아봄");
            Assert.IsFalse(SpaceStation.UI.LandmarkEventUi.IsGiver(regAsset), "명소 등록은 행사를 열지 않음 (결정 B)");
            Assert.AreEqual("문화 센터 계통", SpaceStation.UI.ResearchActions.ModuleName(evAsset), "필요 모듈 글 = 계통");

            Assert.AreEqual(LinkedResearchSetup.EventVenues.Length, config.EventVenues.Count, "명소 = 메뉴 값");
            for (int i = 0; i < LinkedResearchSetup.EventVenues.Length; i++)
            {
                var venue = config.EventVenues[i];
                Assert.IsNotNull(venue, LinkedResearchSetup.EventVenues[i]);
                Assert.AreEqual(LinkedResearchSetup.EventVenues[i], venue.name, "명소 차례 = 메뉴");
                Assert.IsTrue(venue.RepairSlots > 0 || venue.IsDefense, venue.name + ": 쉬는 일이 있음 (수리 슬롯 · 방어 — 쉬는 것이 대가, R14)");
                StringAssert.Contains(venue.DisplayName, ev.Description, "설명 글에 명소 이름");
            }
            Assert.IsNotNull(config.EventFestivalPolicy, "축제 정책");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<PolicyData>(LinkedResearchSetup.EventFestivalPolicy), config.EventFestivalPolicy, "축제 정책 = 메뉴 값 (축제 문화)");

            StringAssert.Contains($"만족도 +{config.EventSatisfaction:0}", ev.Description, "설명 글 = 설정 값");
            StringAssert.Contains($"{config.EventSeconds / 60f:0}분 동안 상한 +{config.EventCapBonus:0}", ev.Description, "설명 글 = 설정 값");
            StringAssert.Contains($"다시 열기까지 {config.EventCooldown / 60f:0}분", ev.Description, "설명 글 = 설정 값");
            Assert.AreEqual(2, config.EventCost.Count, "비용 = 금속 · 식량 (설정 기본값)");

            var policies = AssetDatabase.LoadAssetAtPath<PolicyConfig>("Assets/_Project/Data/Policies/PolicyConfig.asset");
            Assert.IsNotNull(policies, "PolicyConfig");
            float warn = 1f; // 감시 강화처럼 경고를 길게 하는 정책 중 가장 센 것
            foreach (var p in policies.Policies)
                if (p != null)
                    foreach (var m in p.Modifiers)
                        if (m.Stat == PolicyStat.CrisisWarning)
                            warn = System.Math.Max(warn, m.Value);
            float longestWarning = policies.StrikeWarningSeconds * warn + config.EventStrikeExtend;
            Assert.Greater(config.EventCooldown * config.EventFestivalCooldownScale, longestWarning,
                "R14 다시 열기까지 > 파업 경고 시간 (+ 늘린 초): 연달아 열어 파업을 끝없이 미루지 못함 (축제 정책 중에도)");
            Assert.Greater(config.EventCooldown, config.EventSeconds, "다시 열기까지 = 연 때부터라 행사 길이보다 김");

            // 레벨 표가 정하면 연계 값이 가려짐 (ResearchEffects.Get) — 탈것 승객 값은 레벨이 정하지 않음
            foreach (var guid in AssetDatabase.FindAssets("t:ResearchCategoryData", new[] { ResearchDir }))
            {
                var c = AssetDatabase.LoadAssetAtPath<ResearchCategoryData>(AssetDatabase.GUIDToAssetPath(guid));
                if (c != null)
                    foreach (var level in c.Levels)
                        foreach (var m in level.Modifiers)
                            Assert.AreNotEqual(ResearchStat.ImmigrantPerRide, m.Stat, $"{c.name}이 탈것 승객 값을 정함");
            }
        }

        [Test]
        public void OldThree_StayModuleKind_NoBracket_OwnCost()
        {
            var config = Config();
            foreach (var name in OldThree)
            {
                var l = Find(config, name);
                Assert.IsNotNull(l, name);
                Assert.AreEqual(LinkedResearchKind.Module, l.Kind, name + " = 모듈 가동형 (새 칸 없음)");
                Assert.AreEqual(0, l.Bracket, name + " 구간 없음 = 에셋 비용 그대로");
                Assert.AreEqual(0, l.Row, name);
                Assert.IsFalse(l.ComingSoon, name);
                Assert.IsNotNull(l.RequiredModule, name);
                Assert.Greater(l.Level.StartCost.Count, 0, name + " 에셋 비용");
            }
            var closed = Find(config, "LR_ClosedLoop");
            Assert.AreEqual(180f, closed.Level.Duration, 1e-4f);
            Assert.AreEqual(14f, closed.Level.PowerDemand, 1e-4f);
        }

        [Test]
        public void Brackets_SameAsMenu_RowIsFirstLevelOfThatGrade()
        {
            var config = Config();
            var caps = AssetDatabase.LoadAssetAtPath<ResearchLevelCapConfig>(ResearchDir + "/ResearchLevelCaps.asset");
            Assert.IsNotNull(caps);
            Assert.AreEqual(LinkedResearchSetup.Brackets.Length, config.LinkedBrackets.Count);
            Assert.AreEqual(LinkedResearchSetup.ExperienceWaitsForRow, config.ExperienceWaitsForRow, "해 봄 대기 = 메뉴 값");
            Assert.IsTrue(config.ExperienceWaitsForRow, "해 봄 대기 = 켬 (사용자 결정 2026-11-30: 해 봤어도 그 분야 레벨이 줄에 닿을 때 켜짐)");
            foreach (var b in LinkedResearchSetup.Brackets)
            {
                var row = config.BracketFor(b.Grade);
                Assert.IsNotNull(row, "구간 " + b.Grade);
                Assert.AreEqual(b.Row, row.Row, "줄 " + b.Grade);
                Assert.AreEqual(b.Power, row.PowerDemand, 1e-4f);
                Assert.AreEqual(b.Duration, row.Duration, 1e-4f);
                Assert.AreEqual(b.Oxygen, Amount(row.StartCost, ResourceType.Oxygen), 1e-4f);
                Assert.AreEqual(b.Water, Amount(row.StartCost, ResourceType.Water), 1e-4f);
                Assert.AreEqual(b.Metal, Amount(row.StartCost, ResourceType.Metal), 1e-4f);
                int first = 0;
                for (int level = 1; level <= caps.Levels.Count && first == 0; level++)
                    if (caps.Get(level).Grade == b.Grade)
                        first = level;
                Assert.AreEqual(first, row.Row, $"구간 {b.Grade} 줄 = 레벨 상한 표에서 그 등급이 처음 필요한 레벨 (등급이 위, 연구가 아래)");
            }
            var mid = config.BracketFor(LinkedResearchSetup.Mid);
            Assert.AreEqual(3, mid.Row, "중형 = Lv.3");
            Assert.AreEqual(120f, Amount(mid.StartCost, ResourceType.Metal), 1e-4f, "중형 60 · 60 · 120 · +10 · 150초");
            Assert.IsNull(config.BracketFor(0), "구간 0 = 없음");
        }

        [Test]
        public void ModuleKind_HasRecipe_RowIsRecipeRevealLevel()
        {
            var config = Config();
            var recipes = new List<RecipeData>();
            foreach (var guid in AssetDatabase.FindAssets("t:RecipeData", new[] { "Assets/_Project/Data/Recipes" }))
            {
                var r = AssetDatabase.LoadAssetAtPath<RecipeData>(AssetDatabase.GUIDToAssetPath(guid));
                if (r != null)
                    recipes.Add(r);
            }
            foreach (var def in LinkedResearchSetup.Defs)
            {
                if (def.Kind != LinkedResearchKind.Module)
                    continue;
                var l = Find(config, def.File);
                RecipeData recipe = null;
                foreach (var r in recipes)
                    if (r.Result == l.RequiredModule)
                        recipe = r;
                Assert.IsNotNull(recipe, def.File + ": 필요 모듈을 만드는 레시피가 있어야 줄 (공개 레벨)이 정해짐");
                int row = config.ShadowLevelOffset + recipe.Stage;
                Assert.That(row, Is.InRange(1, 8), def.File + " 줄");
            }
        }

        [Test]
        public void FirstBatch_StatsNotMaskedByLevels_KeysAreKnown()
        {
            var levelStats = new HashSet<ResearchStat>();
            foreach (var guid in AssetDatabase.FindAssets("t:ResearchCategoryData", new[] { ResearchDir }))
            {
                var c = AssetDatabase.LoadAssetAtPath<ResearchCategoryData>(AssetDatabase.GUIDToAssetPath(guid));
                if (c == null)
                    continue;
                foreach (var level in c.Levels)
                    foreach (var m in level.Modifiers)
                        levelStats.Add(m.Stat);
            }
            var seen = new HashSet<ResearchStat>();
            foreach (var def in LinkedResearchSetup.Defs)
            {
                foreach (var m in def.Modifiers)
                {
                    Assert.IsFalse(levelStats.Contains(m.Stat), $"{def.File}: {m.Stat}는 레벨 표도 정함 → 연계 값이 가려짐 (더하기 전용 새 값을 써야 함)");
                    Assert.IsTrue(seen.Add(m.Stat), $"{def.File}: {m.Stat}가 다른 연계 연구와 겹침");
                }
                if (def.Kind != LinkedResearchKind.Experience)
                    continue;
                foreach (var part in def.Key.Split(','))
                {
                    string key = part.Trim();
                    bool known = key == ExperienceKeys.FieldRepair || key == ExperienceKeys.Request || key == ExperienceKeys.VeinExhausted
                        || key == ExperienceKeys.BranchCut || key == ExperienceKeys.Ride2 || key == ExperienceKeys.Promotion || key == ExperienceKeys.DroneOff
                        || key.StartsWith(ExperienceKeys.IncidentPrefix) || key.StartsWith(ExperienceKeys.GamePrefix);
                    Assert.IsTrue(known, $"{def.File}: 모르는 기록 키 {key}");
                }
            }
            // 사고 대응 훈련 = 기본 사고 네 종류 (지금 처리하면 기록되는 키)
            var drill = System.Array.Find(LinkedResearchSetup.Defs, d => d.File == "LR_IncidentDrill");
            var expected = new List<string>();
            foreach (var kind in IncidentCatalog.KindsForStage(0))
                expected.Add(ExperienceKeys.Incident(kind));
            CollectionAssert.AreEquivalent(expected, drill.Key.Split(','), "기본 사고 넷");
        }

        private static float Amount(IReadOnlyList<ResourceAmount> cost, ResourceType type)
        {
            float sum = 0f;
            foreach (var a in cost)
                if (a.Type == type)
                    sum += a.Amount;
            return sum;
        }
    }
}
