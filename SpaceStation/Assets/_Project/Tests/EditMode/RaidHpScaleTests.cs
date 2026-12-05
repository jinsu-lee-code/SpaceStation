using NUnit.Framework;
using SpaceStation.Data;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 2026-12-02 X1 ⑥ (사용자 결정 "체력은 배율의 절반만"): 배 체력 배율 = 1 + (규모 배율 − 1) × 몫 (<see cref="RaidFleetConfig.HpScale"/>).
    /// 기본 몫 1 = 전과 같음 (서사판), 몫 0.5 = 늘어난 배율의 절반만.
    /// </summary>
    public class RaidHpScaleTests
    {
        private static RaidFleetConfig Make(float share)
        {
            var c = ScriptableObject.CreateInstance<RaidFleetConfig>();
            var so = new SerializedObject(c);
            so.FindProperty("_hpScaleShare").floatValue = share;
            so.ApplyModifiedPropertiesWithoutUndo();
            return c;
        }

        [Test]
        public void DefaultShare_SameAsBefore()
        {
            var c = ScriptableObject.CreateInstance<RaidFleetConfig>();
            Assert.AreEqual(6f, c.HpScale(6f), 1e-4f);
            Assert.AreEqual(1f, c.HpScale(1f), 1e-4f);
        }

        [Test]
        public void HalfShare_HalvesTheIncreaseOnly()
        {
            var c = Make(0.5f);
            Assert.AreEqual(3.5f, c.HpScale(6f), 1e-4f);
            Assert.AreEqual(1f, c.HpScale(1f), 1e-4f);
            Assert.AreEqual(0.8f, c.HpScale(0.8f), 1e-4f, "1 아래 (경계로 줄어든 규모)는 그대로");
        }
    }
}
