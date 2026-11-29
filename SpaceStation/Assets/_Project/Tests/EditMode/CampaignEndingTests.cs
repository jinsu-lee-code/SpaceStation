using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 14-6 엔딩 (사용자 결정 2026-11-30): 갈래 = 캠페인 전체 기록 (마지막 위기 '대함대' 잃음 = 홀로 남은 코어 · 깔끔이 기준 이상 = 번영 · 그 밖 = 상처) ·
    /// 코어 독백 = 갈래 한 줄 + 기운 축마다 한 줄 (균형인 축은 건너뜀, 모두 균형이면 그 한 줄) + 맺는 줄.
    /// </summary>
    public class CampaignEndingTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        [Test]
        public void Branch_LastArmadaLost_IsAlone()
        {
            var chapters = Chapters(cleanMin: 1, ChapterClimaxKind.None, ChapterClimaxKind.Armada);
            AddRecords(chapters, ChapterOutcome.Clean, ChapterOutcome.Lost);
            Assert.AreEqual(EndingBranch.Alone, CampaignEnding.Branch(chapters));
            Assert.AreEqual("홀로 남은 코어", CampaignEnding.Title(chapters, EndingBranch.Alone));
        }

        [Test]
        public void Branch_LostButNotArmada_IsNotAlone()
        {
            var chapters = Chapters(cleanMin: 1, ChapterClimaxKind.None, ChapterClimaxKind.None);
            AddRecords(chapters, ChapterOutcome.Clean, ChapterOutcome.Lost);
            Assert.AreEqual(EndingBranch.Prosperous, CampaignEnding.Branch(chapters), "'잃음'이어도 대함대가 아니면 깔끔 수로");
        }

        [Test]
        public void Branch_CleanCountDecides()
        {
            var good = Chapters(cleanMin: 2, ChapterClimaxKind.None, ChapterClimaxKind.None, ChapterClimaxKind.Armada);
            AddRecords(good, ChapterOutcome.Clean, ChapterOutcome.Hurt, ChapterOutcome.Clean);
            Assert.AreEqual(EndingBranch.Prosperous, CampaignEnding.Branch(good));
            Assert.AreEqual(2, CampaignEnding.CleanCount(good));

            var scarred = Chapters(cleanMin: 2, ChapterClimaxKind.None, ChapterClimaxKind.None, ChapterClimaxKind.Armada);
            AddRecords(scarred, ChapterOutcome.Clean, ChapterOutcome.Hurt, ChapterOutcome.Hurt);
            Assert.AreEqual(EndingBranch.Scarred, CampaignEnding.Branch(scarred));
        }

        [Test]
        public void CoreLines_BranchThenLeaningAxesThenClose()
        {
            var core = Core();
            SetValue(core, CoreAxis.Care, -50f); // 효율 쪽
            SetValue(core, CoreAxis.Memory, 30f); // 망각 쪽
            var lines = CampaignEnding.CoreLines(core, EndingBranch.Prosperous);
            CollectionAssert.AreEqual(new[] { "번영", "효율", "망각", "맺음" }, lines, "균형인 통제 · 보존 축은 건너뜀, 축 순서대로");
        }

        [Test]
        public void CoreLines_AllBalanced_OneLine_AloneClose()
        {
            var lines = CampaignEnding.CoreLines(Core(), EndingBranch.Alone);
            CollectionAssert.AreEqual(new[] { "홀로", "균형", "홀로 맺음" }, lines, "모두 균형이면 그 한 줄 · 홀로 남은 코어는 맺는 줄이 따로");
        }

        // ---------------- 도우미 ----------------

        private ChapterSystem Chapters(int cleanMin, params ChapterClimaxKind[] kinds)
        {
            var config = Create<ChapterConfig>();
            var so = new SerializedObject(config);
            var list = so.FindProperty("_chapters");
            list.arraySize = kinds.Length;
            for (int i = 0; i < kinds.Length; i++)
            {
                var c = Create<ChapterData>();
                var cso = new SerializedObject(c);
                cso.FindProperty("_climax").FindPropertyRelative("_kind").enumValueIndex = (int)kinds[i];
                cso.ApplyModifiedPropertiesWithoutUndo();
                list.GetArrayElementAtIndex(i).objectReferenceValue = c;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            config.EditorSetEnding(cleanMin, "번영한 새 지구", "상처 입은 새 지구", "홀로 남은 코어", "");
            return new ChapterSystem(config);
        }

        /// <summary>장 기록 넣기 (장 틀의 기록 목록은 private — 시험은 리플렉션).</summary>
        private static void AddRecords(ChapterSystem chapters, params ChapterOutcome[] outcomes)
        {
            var field = typeof(ChapterSystem).GetField("_records", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(field, "ChapterSystem._records");
            var records = (List<ChapterRecord>)field.GetValue(chapters);
            for (int i = 0; i < outcomes.Length; i++)
                records.Add(new ChapterRecord { Chapter = i, Outcome = outcomes[i], Summary = "" });
        }

        private CorePersonalitySystem Core()
        {
            var config = Create<CoreConfig>();
            var so = new SerializedObject(config);
            var lines = new List<(string key, CorePole pole, CoreAxis axis, string text)>
            {
                ("ending.Prosperous", CorePole.Neutral, CoreAxis.Care, "번영"),
                ("ending.Alone", CorePole.Neutral, CoreAxis.Care, "홀로"),
                ("ending.axis.Care", CorePole.First, CoreAxis.Care, "효율"),
                ("ending.axis.Care", CorePole.Second, CoreAxis.Care, "연민"),
                ("ending.axis.Control", CorePole.First, CoreAxis.Control, "통제"),
                ("ending.axis.Memory", CorePole.First, CoreAxis.Memory, "기억"),
                ("ending.axis.Memory", CorePole.Second, CoreAxis.Memory, "망각"),
                ("ending.axis.none", CorePole.Neutral, CoreAxis.Care, "균형"),
                ("ending.close", CorePole.Neutral, CoreAxis.Care, "맺음"),
                ("ending.close.Alone", CorePole.Neutral, CoreAxis.Care, "홀로 맺음"),
            };
            var list = so.FindProperty("_lines");
            list.arraySize = lines.Count;
            for (int i = 0; i < lines.Count; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Key").stringValue = lines[i].key;
                e.FindPropertyRelative("Pole").enumValueIndex = (int)lines[i].pole;
                e.FindPropertyRelative("Axis").enumValueIndex = (int)lines[i].axis;
                e.FindPropertyRelative("Text").stringValue = lines[i].text;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return new CorePersonalitySystem(config);
        }

        /// <summary>축 값 바로 넣기 (Apply는 시뮬레이션 시계가 필요 — 시험은 리플렉션).</summary>
        private static void SetValue(CorePersonalitySystem core, CoreAxis axis, float value)
        {
            var field = typeof(CorePersonalitySystem).GetField("_values", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(field, "CorePersonalitySystem._values");
            ((float[])field.GetValue(core))[(int)axis] = value;
        }

        private T Create<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _created.Add(o);
            return o;
        }
    }
}
