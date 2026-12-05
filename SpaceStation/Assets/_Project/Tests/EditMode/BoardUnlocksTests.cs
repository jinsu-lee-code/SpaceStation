using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Data;
using SpaceStation.Interior;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 판이 연구 · 등급 없이 여는 편의 (SPLIT 3-1 U1, 2026-12-05 서사판 D-21 '코어가 배운다' — <see cref="ResearchEffects.SetBoardUnlocks"/>):
    /// 아무도 열지 않으면 지금 그대로 (무료 몫 등급 -1 = 꺼짐 · 연구 효과 0) · 연 무료 몫 여섯 = 등급 없이 켜짐 · 연 효과 = 레벨 · 연계 값이 없을 때 읽힘 (다리 효과 포함) ·
    /// 다시 부르면 통째로 바뀜 · 연구 확장 설정이 없는 판 = 무료 몫 그대로 꺼짐.
    /// </summary>
    public class BoardUnlocksTests
    {
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ModuleData _core;

        private static readonly ConvenienceFeature[] AllFree =
        {
            ConvenienceFeature.IdleLabNotice, ConvenienceFeature.IncidentNotice, ConvenienceFeature.RepairList,
            ConvenienceFeature.PowerOrder, ConvenienceFeature.ImmigrationForecast, ConvenienceFeature.DefenseTargets,
        };

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 0;
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Create<ModuleData>();
            _core.name = "MD_TestCore";
            var so = new SerializedObject(_core);
            so.FindProperty("_removable").boolValue = false;
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            so.ApplyModifiedPropertiesWithoutUndo();

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minPopulation").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minModules").intValue = 0;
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

        [Test]
        public void NoBoard_SameAsBefore()
        {
            var sim = Sim(Create<ResearchExpansionConfig>()); // 무료 몫 등급 = 모두 -1 (main · 서사판 기본)
            Assert.AreEqual(0, FreeOpenCount(sim), "판이 열지 않으면 무료 몫 여섯 모두 꺼짐");
            Assert.IsFalse(sim.Effects.RepairPriorityRules);
            Assert.IsFalse(sim.Effects.PowerPriorityAuto);
            Assert.AreEqual(0, sim.Effects.AutomationRuleSlots);
            Assert.AreEqual(1, sim.AutomationRules.RuleSlots, "정비 규칙 칸 1 그대로");
        }

        [Test]
        public void BoardOpensFree_WithoutGrade_AndReplacesWhole()
        {
            var sim = Sim(Create<ResearchExpansionConfig>());
            sim.Effects.SetBoardUnlocks(AllFree, null);
            Assert.AreEqual(AllFree.Length, FreeOpenCount(sim), "등급 -1이어도 판이 열면 켜짐");
            Assert.IsTrue(sim.Effects.BoardOpened(ConvenienceFeature.RepairList));

            sim.Effects.SetBoardUnlocks(new[] { ConvenienceFeature.PowerOrder }, null);
            Assert.AreEqual(1, FreeOpenCount(sim), "다시 부르면 통째로 바뀜 (누적은 부르는 쪽이)");
            Assert.IsTrue(sim.PowerPriority.FreeUnlocked);

            var none = Sim(null);
            none.Effects.SetBoardUnlocks(AllFree, null);
            Assert.AreEqual(0, FreeOpenCount(none), "연구 확장 설정이 없는 판 = 무료 몫 시스템이 없어 그대로 꺼짐");
        }

        [Test]
        public void BoardEffects_ReadWhenNoLevelOrLinked_IncludingBridge()
        {
            var sim = Sim(Create<ResearchExpansionConfig>());
            sim.Effects.SetBoardUnlocks(null, new[]
            {
                new ResearchModifier { Stat = ResearchStat.RepairPriorityRules, Value = 1f },
                new ResearchModifier { Stat = ResearchStat.AutomationRuleSlots, Value = 1f },
                new ResearchModifier { Stat = ResearchStat.AutomationRuleSlots, Value = 2f },
                new ResearchModifier { Stat = ResearchStat.PowerPriorityAuto, Value = 1f },
                new ResearchModifier { Stat = ResearchStat.DefensePriorityRules, Value = 1f },
            });
            Assert.IsTrue(sim.Effects.RepairPriorityRules, "연구 효과 = 판이 연 값");
            Assert.IsTrue(sim.AutomationRules.RepairRulesOn);
            Assert.AreEqual(2, sim.Effects.AutomationRuleSlots, "같은 효과가 여럿이면 큰 값");
            Assert.AreEqual(3, sim.AutomationRules.RuleSlots, "정비 규칙 칸 1 + 2");
            Assert.IsTrue(sim.Effects.PowerPriorityAuto, "다리 효과도 다리 값이 없으면 판이 연 값");
            Assert.IsTrue(sim.PowerPriority.Researched && sim.PowerPriority.Unlocked, "부하 분산 = 카드도 열림");
            Assert.IsTrue(sim.DefensePriority.CanChoose, "방어 목표 규칙을 고를 수 있음");
            Assert.IsFalse(sim.Effects.RemoteFieldRepair, "주지 않은 효과는 그대로");
            Assert.AreEqual(2f, sim.Effects.BoardValue(ResearchStat.AutomationRuleSlots, 0f));

            sim.Effects.SetBoardUnlocks(null, null);
            Assert.IsFalse(sim.Effects.RepairPriorityRules, "비우면 원래대로");
            Assert.IsFalse(sim.Effects.PowerPriorityAuto);
        }

        private static int FreeOpenCount(StationSimulation sim)
        {
            int n = 0;
            if (ResearchStartable.IdleNoticeUnlocked(sim)) n++;
            if (InteriorIncidentRules.NoticeUnlocked(sim)) n++;
            if (RepairPriority.ListUnlocked(sim)) n++;
            if (sim.PowerPriority != null && sim.PowerPriority.FreeUnlocked) n++;
            if (ImmigrationForecast.FreeUnlocked(sim)) n++;
            if (DefensePriority.FreeUnlocked(sim)) n++;
            return n;
        }

        private StationSimulation Sim(ResearchExpansionConfig expansion) => new StationSimulation(new StationSimulationSettings
        {
            Balance = _config,
            Grades = _grades,
            CoreModule = _core,
            Events = new List<GameEventData>(),
            Random01 = () => 0.5f,
            HazardRandom01 = () => 0.5f,
            ResearchExpansion = expansion,
            CrateSeed = 1,
        });

        private T Create<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _created.Add(o);
            return o;
        }
    }
}
