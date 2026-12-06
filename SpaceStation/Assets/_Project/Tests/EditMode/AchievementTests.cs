using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 12-13 도전 과제 기록 (사용자 결정 2026-11-29): 한 번만 달성 · 알림 한 번 · 진행형 최고치 · 서로 다른 것만 셈 · 판을 넘어 (파일) 남음 ·
    /// 목록에 없는 Id 무시 · 목록 40개 (Resources) · 숨은 과제 8.
    /// </summary>
    public class AchievementTests
    {
        private AchievementConfig _config;
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<AchievementConfig>();
            _config.EditorSet(new List<AchievementDef>
            {
                new AchievementDef { Id = "A", Group = AchievementGroup.Growth, Name = "에이", Condition = "조건", Target = 0 },
                new AchievementDef { Id = "P", Group = AchievementGroup.Build, Name = "진행", Condition = "100개", Target = 100 },
                new AchievementDef { Id = "K", Group = AchievementGroup.Life, Name = "종류", Condition = "3가지", Target = 3 },
            });
            _path = Path.Combine(Path.GetTempPath(), "ss_achievements_test.json");
            if (File.Exists(_path))
                File.Delete(_path);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
            if (File.Exists(_path))
                File.Delete(_path);
        }

        [Test]
        public void Unlock_OnlyOnce_NotifiesOnce()
        {
            var book = new AchievementBook(_config, _path);
            int notified = 0;
            book.Unlocked += _ => notified++;
            Assert.That(book.Unlock("A"), Is.True);
            Assert.That(book.Unlock("A"), Is.False);
            Assert.That(book.Unlock("없음"), Is.False);
            Assert.That(notified, Is.EqualTo(1));
            Assert.That(book.IsUnlocked("A"), Is.True);
            Assert.That(book.UnlockedAt("A").HasValue, Is.True);
            Assert.That(book.UnlockedCount, Is.EqualTo(1));
        }

        [Test]
        public void Progress_KeepsBest_UnlocksAtTarget()
        {
            var book = new AchievementBook(_config, _path);
            book.Progress("P", 40);
            book.Progress("P", 10);
            Assert.That(book.Best("P"), Is.EqualTo(40));
            Assert.That(book.IsUnlocked("P"), Is.False);
            book.Progress("P", 100);
            Assert.That(book.IsUnlocked("P"), Is.True);
        }

        [Test]
        public void Keys_CountDistinctOnly()
        {
            var book = new AchievementBook(_config, _path);
            book.AddKey("K", "가");
            book.AddKey("K", "가");
            book.AddKey("K", "나");
            Assert.That(book.Best("K"), Is.EqualTo(2));
            book.AddKey("K", "다");
            Assert.That(book.IsUnlocked("K"), Is.True);
        }

        [Test]
        public void Persists_AcrossBooks()
        {
            var book = new AchievementBook(_config, _path);
            book.Unlock("A");
            book.Progress("P", 55);
            book.AddKey("K", "가");
            var again = new AchievementBook(_config, _path);
            Assert.That(again.IsUnlocked("A"), Is.True);
            Assert.That(again.Best("P"), Is.EqualTo(55));
            again.AddKey("K", "가");
            Assert.That(again.Best("K"), Is.EqualTo(1));
        }

        [Test]
        public void ShippedList_Has40_With8Hidden()
        {
            var shipped = Resources.Load<AchievementConfig>(AchievementConfig.ResourcePath);
            Assert.That(shipped, Is.Not.Null);
            Assert.That(shipped.Achievements.Count, Is.EqualTo(40));
            int hidden = 0;
            var ids = new HashSet<string>();
            foreach (var a in shipped.Achievements)
            {
                Assert.That(ids.Add(a.Id), Is.True, a.Id);
                if (a.Hidden)
                    hidden++;
            }
            Assert.That(hidden, Is.EqualTo(8));
        }
    }
}
