using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Interior;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>모퉁이 표시의 걷는 길 지도 (2026-12-22): 막힌 곳을 돌아가는 가장 짧은 길.</summary>
    public class InteriorWalkFieldTests
    {
        private static InteriorWalkField Field(string[] map, out Vector3Int start, params char[] goals)
        {
            var open = new HashSet<Vector3Int>();
            var ends = new List<Vector3Int>();
            start = default;
            for (int z = 0; z < map.Length; z++)
            {
                for (int x = 0; x < map[z].Length; x++)
                {
                    char ch = map[z][x];
                    var c = new Vector3Int(x, 0, z);
                    if (ch != '#')
                        open.Add(c);
                    if (ch == 'S')
                        start = c;
                    if (System.Array.IndexOf(goals, ch) >= 0)
                        ends.Add(c);
                }
            }
            return new InteriorWalkField(ends, (a, b) => open.Contains(a) && open.Contains(b));
        }

        [Test]
        public void Path_GoesAroundWall_WithoutCuttingCorners()
        {
            var field = Field(new[] { "..G..", ".....", ".###.", ".....", "..S.." }, out var start, 'G');
            var path = new List<Vector3Int>();
            Assert.IsTrue(field.TryPath(start, path));
            Assert.AreEqual(start, path[0]);
            Assert.AreEqual(new Vector3Int(2, 0, 0), path[path.Count - 1]);
            CollectionAssert.IsSubsetOf(new[] { path.Find(c => c.z == 2) }, new[] { new Vector3Int(0, 0, 2), new Vector3Int(4, 0, 2) });
            for (int i = 1; i < path.Count; i++)
            {
                var d = path[i] - path[i - 1];
                Assert.LessOrEqual(Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z)), 1, "이어진 칸");
                if (path[i].z == 2 || path[i - 1].z == 2)
                    Assert.AreEqual(0, d.x, "벽 모서리를 비스듬히 뚫지 않음");
            }
        }

        [Test]
        public void TwoGoals_TakesNearestOnFoot_NotStraightLine()
        {
            // A는 벽 바로 너머 (직선으로는 가까움), B는 같은 쪽
            var field = Field(new[] { "....A....", "########.", "....S...B" }, out var start, 'A', 'B');
            var path = new List<Vector3Int>();
            Assert.IsTrue(field.TryPath(start, path));
            Assert.AreEqual(new Vector3Int(8, 0, 2), path[path.Count - 1]);
        }

        [Test]
        public void Unreachable_ReturnsFalse()
        {
            var field = Field(new[] { "G", "#", "S" }, out var start, 'G');
            Assert.IsFalse(field.TryPath(start, new List<Vector3Int>()));
            Assert.IsFalse(field.Reaches(start));
        }
    }
}
