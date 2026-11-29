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
    /// 13-1 타이쿤판 해금 선택: 자동 규칙 · 후보 띄우기 · 고르기 · 남은 새 후보 = 다음 후보 · 넘어온 후보 미선택 = 다음 등급 자동 ·
    /// 마지막 등급은 남은 것 모두 · 여러 등급을 한 번에 넘으면 차례로 · 등급이 내려가도 유지 · 세이브 · 규칙이 시스템 · 모듈을 엶.
    /// </summary>
    public class UnlockChoiceTests
    {
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private UnlockChoiceConfig _choices;
        private ModuleData _core, _radiator;
        private UnlockOption _a, _b, _c, _d, _e;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_heatMinGrade").intValue = 0; // 규칙을 정하는 쪽이 있으면 등급 조건은 무시됨
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Create<ModuleData>();
            _core.name = "MD_TestCore";
            _radiator = Create<ModuleData>();
            _radiator.name = "MD_TestRadiator";
            var r = new SerializedObject(_radiator);
            r.FindProperty("_requiredRule").intValue = (int)StationRule.Heat;
            r.ApplyModifiedPropertiesWithoutUndo();

            // 등급 0~4 (인구 0 · 10 · 20 · 30 · 40), 방열판은 등급 1에서 해금 목록
            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 5;
            for (int i = 0; i < 5; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("_minPopulation").intValue = i * 10;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("_minModules").intValue = 0;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("_unlocks").arraySize = 0;
            }
            var unlocks = list.GetArrayElementAtIndex(1).FindPropertyRelative("_unlocks");
            unlocks.arraySize = 1;
            unlocks.GetArrayElementAtIndex(0).objectReferenceValue = _radiator;
            g.ApplyModifiedPropertiesWithoutUndo();

            _a = new UnlockOption("a", "A", "", StationRule.Synthesis);
            _b = new UnlockOption("b", "B", "", StationRule.MeteorShower);
            _c = new UnlockOption("c", "C", "", StationRule.Heat);
            _d = new UnlockOption("d", "D", "", StationRule.SocialCrisis);
            _e = new UnlockOption("e", "E", "", StationRule.Contact);
            _choices = Create<UnlockChoiceConfig>();
            _choices.SetGrades(new List<UnlockGradeEntry>
            {
                new UnlockGradeEntry(1, StationRule.Policies),
                new UnlockGradeEntry(2, StationRule.None, _a, _b),
                new UnlockGradeEntry(3, StationRule.None, _c),
                new UnlockGradeEntry(4, StationRule.None, _d, _e),
            });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        [Test]
        public void FullPath_CarryThenAuto_LastGradeOpensRest()
        {
            var (sim, u) = Sim();
            Reach(sim, u, 1);
            Assert.IsTrue(u.Allows(StationRule.Policies), "소형 자동 규칙");
            Assert.IsFalse(u.Pending);

            Reach(sim, u, 2);
            Assert.IsTrue(u.Pending);
            Assert.AreEqual(2, u.OfferGrade);
            CollectionAssert.AreEqual(new[] { "a", "b" }, Keys(u));
            Assert.IsFalse(u.Offer[0].Carried);
            Assert.IsTrue(u.Choose(0));
            Assert.IsTrue(u.Allows(StationRule.Synthesis));
            Assert.IsFalse(u.Allows(StationRule.MeteorShower), "남은 새 후보는 아직 닫힘");
            CollectionAssert.AreEqual(new[] { _b }, u.Carry);

            Reach(sim, u, 3);
            CollectionAssert.AreEqual(new[] { "b", "c" }, Keys(u), "넘어온 후보 + 새 후보");
            Assert.IsTrue(u.Offer[0].Carried);
            Assert.IsTrue(u.Choose(1)); // C
            Assert.IsTrue(u.Allows(StationRule.Heat));
            CollectionAssert.AreEqual(new[] { _b }, u.AutoNext, "넘어온 후보를 또 안 고르면 다음 등급 자동");

            Reach(sim, u, 4);
            Assert.IsTrue(u.Allows(StationRule.MeteorShower), "다음 등급 도달 때 자동으로 열림");
            CollectionAssert.AreEqual(new[] { "d", "e" }, Keys(u));
            Assert.IsTrue(u.Choose(1)); // E
            Assert.IsTrue(u.Allows(StationRule.Contact));
            Assert.IsTrue(u.Allows(StationRule.SocialCrisis), "마지막 등급은 남은 것도 모두 엶");
            Assert.IsFalse(u.Pending);
            Assert.AreEqual(4, u.ProcessedGrade);
        }

        [Test]
        public void MultiGradeJump_OffersInOrder()
        {
            var (sim, u) = Sim();
            Reach(sim, u, 3);
            Assert.AreEqual(2, u.OfferGrade, "낮은 등급부터");
            u.Choose(1); // B
            Assert.AreEqual(3, u.OfferGrade, "고르면 바로 다음 등급 후보");
            CollectionAssert.AreEqual(new[] { "a", "c" }, Keys(u));
        }

        [Test]
        public void SingleCandidate_OpensWithoutChoice()
        {
            _choices.SetGrades(new List<UnlockGradeEntry> { new UnlockGradeEntry(1, StationRule.None, _c) });
            var (sim, u) = Sim();
            Reach(sim, u, 1);
            Assert.IsFalse(u.Pending);
            Assert.IsTrue(u.Allows(StationRule.Heat));
        }

        [Test]
        public void Rules_GateSystemsAndModules_KeptWhenGradeDrops()
        {
            var (sim, u) = Sim();
            Reach(sim, u, 1);
            Assert.IsFalse(sim.Heat.Active, "등급 조건(0)이 있어도 열 규칙 전에는 꺼짐");
            Assert.IsFalse(sim.Progression.IsUnlocked(_radiator), "방열판은 열 규칙 전 잠김");
            Reach(sim, u, 2);
            u.Choose(0);
            Reach(sim, u, 3);
            u.Choose(1); // C = 열
            Assert.IsTrue(sim.Heat.Active);
            Assert.IsTrue(sim.Progression.IsUnlocked(_radiator));

            sim.Progression.Evaluate(0, 0);
            u.Advance();
            Assert.IsTrue(sim.Heat.Active, "등급이 내려가도 열린 규칙은 그대로");
        }

        [Test]
        public void SaveRestore_KeepsOfferCarryAndOpen()
        {
            var (sim, u) = Sim();
            Reach(sim, u, 2);
            u.Choose(0);
            Reach(sim, u, 3);
            string state = u.Capture(_ => -1);

            var (copySim, copy) = Sim();
            copySim.Progression.Evaluate(30, 0);
            copy.Restore(state, _ => null);
            Assert.AreEqual(u.Open, copy.Open);
            Assert.AreEqual(3, copy.OfferGrade);
            CollectionAssert.AreEqual(new[] { "b", "c" }, Keys(copy));
            Assert.IsTrue(copy.Offer[0].Carried);
            copy.Advance();
            Assert.AreEqual(3, copy.OfferGrade, "복원 뒤 같은 후보 그대로 대기");
            copy.Choose(0);
            Assert.IsTrue(copy.Allows(StationRule.MeteorShower));
        }

        [Test]
        public void OpenedRecord_ChosenOrAuto_WithGrade()
        {
            // ⑤ 해금 줄: 저절로 = OptionOpened의 고름 = false (넘어온 후보를 또 안 고름 · 하나뿐 · 마지막 등급 나머지)
            var events = new List<(string, bool)>();
            var (sim, u) = Sim();
            u.OptionOpened += (o, chosen) => events.Add((o.Key, chosen));
            Reach(sim, u, 2);
            u.Choose(0); // A 고름 (중형 = 2)
            Reach(sim, u, 3);
            u.Choose(1); // C 고름 · B는 다음 등급 자동
            Reach(sim, u, 4); // B 저절로 (4) · D · E 후보
            u.Choose(1); // E 고름 · 마지막 등급 = D도 저절로
            Assert.IsTrue(u.OpenedByChoice(_a));
            Assert.AreEqual(2, u.OpenedGrade(_a));
            Assert.IsTrue(u.OpenedByChoice(_c));
            Assert.AreEqual(3, u.OpenedGrade(_c));
            Assert.IsFalse(u.OpenedByChoice(_b), "넘어온 후보를 또 안 고름 = 저절로");
            Assert.AreEqual(4, u.OpenedGrade(_b), "다음 등급에 도달할 때 열림");
            Assert.IsTrue(u.OpenedByChoice(_e));
            Assert.IsFalse(u.OpenedByChoice(_d), "마지막 등급의 나머지 = 저절로");
            Assert.AreEqual(4, u.OpenedGrade(_d));
            foreach (var (key, chosen) in events)
                Assert.AreEqual(chosen, u.OpenedByChoice(_choices.Find(key)), $"{key}: 기록 = 알림의 고름 값");

            // 고를 것이 하나뿐 = 저절로
            _choices.SetGrades(new List<UnlockGradeEntry> { new UnlockGradeEntry(1, StationRule.None, _c) });
            var (one, single) = Sim();
            Reach(one, single, 1);
            Assert.IsFalse(single.OpenedByChoice(_c), "하나뿐 = 저절로");
            Assert.AreEqual(1, single.OpenedGrade(_c));
            Assert.AreEqual(-1, single.OpenedGrade(_a), "안 열림 = -1");
        }

        [Test]
        public void OpenedRecord_SaveRoundTrip_OldSaveReadsAsChosen()
        {
            var (sim, u) = Sim();
            Reach(sim, u, 2);
            u.Choose(0);
            Reach(sim, u, 3);
            u.Choose(1);
            Reach(sim, u, 4); // B 저절로 (4)
            string state = u.Capture(_ => -1);
            StringAssert.Contains("OpenedChosen", state);
            StringAssert.Contains("OpenedGrade", state);

            var (copySim, copy) = Sim();
            copySim.Progression.Evaluate(40, 0);
            copy.Restore(state, _ => null);
            foreach (var o in new[] { _a, _b, _c })
            {
                Assert.AreEqual(u.OpenedByChoice(o), copy.OpenedByChoice(o), o.Key);
                Assert.AreEqual(u.OpenedGrade(o), copy.OpenedGrade(o), o.Key);
            }
            Assert.IsFalse(copy.OpenedByChoice(_b), "저절로 기록이 남음");

            // 옛 세이브 (기록 칸 없음) = 모두 고름 · 등급 모름
            string old = System.Text.RegularExpressions.Regex.Replace(state, ",\"Opened(Chosen|Grade)\":\\[[^\\]]*\\]", "");
            StringAssert.DoesNotContain("OpenedChosen", old);
            StringAssert.DoesNotContain("OpenedGrade", old);
            var (oldSim, restored) = Sim();
            oldSim.Progression.Evaluate(40, 0);
            restored.Restore(old, _ => null);
            CollectionAssert.AreEqual(u.OpenedKeys, restored.OpenedKeys, "열린 목록은 그대로");
            foreach (var o in new[] { _a, _b, _c })
            {
                Assert.IsTrue(restored.OpenedByChoice(o), $"{o.Key}: 기록 없음 = 고름");
                Assert.AreEqual(-1, restored.OpenedGrade(o), $"{o.Key}: 등급 모름");
            }
            Assert.AreEqual(u.Open, restored.Open);
            // 옛 세이브에서 다시 열면 기록이 이어짐
            restored.Choose(0);
            Assert.AreEqual(4, restored.OpenedGrade(restored.Config.Find(restored.OpenedKeys[restored.OpenedKeys.Count - 1])));
        }

        // ---------------- 도우미 ----------------

        private (StationSimulation, UnlockChoiceSystem) Sim()
        {
            var sim = new StationSimulation(new StationSimulationSettings
            {
                Balance = _config,
                Grades = _grades,
                CoreModule = _core,
                Events = new List<GameEventData>(),
                Random01 = () => 0.5f,
                HazardRandom01 = () => 0.99f,
            });
            return (sim, UnlockChoiceSystem.AttachTo(sim, _choices));
        }

        private static void Reach(StationSimulation sim, UnlockChoiceSystem u, int grade)
        {
            sim.Progression.Evaluate(grade * 10, 0);
            Assert.AreEqual(grade, sim.Progression.GradeIndex);
            u.Advance();
        }

        private static string[] Keys(UnlockChoiceSystem u)
        {
            var keys = new string[u.Offer.Count];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = u.Offer[i].Option.Key;
            return keys;
        }

        private T Create<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _created.Add(o);
            return o;
        }
    }
}
