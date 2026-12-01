using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Interior;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 2026-12-01 진화 모듈 홀로그램 (패드 · X-레이 지도): 굽는 메시를 격자로 묶어 줄이는 <see cref="HoloDecimate"/> — 한도 안은 그대로,
    /// 넘으면 한도 아래로 · 윤곽 (경계 상자) 유지 · 납작 · 겹친 삼각형 버림 · 모듈 크기별 한도.
    /// </summary>
    public class HoloDecimateTests
    {
        /// <summary>n × n 칸 평면 (삼각형 2n²개), 한 변 = size.</summary>
        private static void Plane(int n, float size, List<Vector3> verts, List<int> tris)
        {
            for (int z = 0; z <= n; z++)
                for (int x = 0; x <= n; x++)
                    verts.Add(new Vector3(x * size / n, 0f, z * size / n));
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    int a = z * (n + 1) + x, b = a + 1, c = a + n + 1, d = c + 1;
                    tris.AddRange(new[] { a, c, b, b, c, d });
                }
        }

        [Test]
        public void UnderBudget_CopiedAsIs()
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            Plane(4, 1f, v, t);
            var ov = new List<Vector3>();
            var ot = new List<int>();
            float cell = HoloDecimate.Simplify(v, t, 100, ov, ot);
            Assert.AreEqual(0f, cell);
            Assert.AreEqual(v, ov);
            Assert.AreEqual(t, ot);
        }

        [Test]
        public void OverBudget_ReducedBelowBudget_KeepsOutline()
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            Plane(200, 3f, v, t); // 삼각형 8만 개
            var ov = new List<Vector3>();
            var ot = new List<int>();
            float cell = HoloDecimate.Simplify(v, t, 6000, ov, ot);
            Assert.Greater(cell, 0f);
            Assert.LessOrEqual(ot.Count / 3, 6000);
            Assert.Greater(ot.Count / 3, 1000, "너무 많이 줄이지 않음 (칸을 조금씩 키움)");
            var min = ov[0];
            var max = ov[0];
            foreach (var p in ov)
            {
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            Assert.Less(min.x, cell);
            Assert.Less(min.z, cell);
            Assert.Greater(max.x, 3f - cell);
            Assert.Greater(max.z, 3f - cell);
            foreach (int i in ot)
                Assert.That(i, Is.InRange(0, ov.Count - 1));
        }

        [Test]
        public void Cluster_DropsCollapsedAndDuplicateTriangles()
        {
            // 두 삼각형이 같은 세 칸으로 묶임 (방향 반대) + 한 칸으로 무너지는 삼각형
            var v = new List<Vector3>
            {
                new Vector3(0.1f, 0f, 0.1f), new Vector3(1.1f, 0f, 0.1f), new Vector3(0.1f, 0f, 1.1f),
                new Vector3(0.2f, 0f, 0.2f), new Vector3(1.2f, 0f, 0.2f), new Vector3(0.2f, 0f, 1.2f),
                new Vector3(0.3f, 0f, 0.3f), new Vector3(0.31f, 0f, 0.3f), new Vector3(0.3f, 0f, 0.31f),
            };
            var t = new List<int> { 0, 1, 2, 3, 5, 4, 6, 7, 8 };
            var ov = new List<Vector3>();
            var ot = new List<int>();
            HoloDecimate.Cluster(v, t, Vector3.zero, 1f, ov, ot);
            Assert.AreEqual(3, ot.Count, "같은 세 칸 삼각형은 하나만 · 한 칸으로 무너진 것은 버림");
            Assert.AreEqual(3, ov.Count);
            Assert.That(ov[0].x, Is.EqualTo(1.21f / 5f).Within(1e-4f), "칸 안 점들 (0.1 · 0.2 · 0.3 · 0.31 · 0.3)의 평균 자리");
        }

        [Test]
        public void Budget_GrowsWithModuleSize()
        {
            Assert.AreEqual(6200, HoloDecimate.BudgetFor(1));
            Assert.Greater(HoloDecimate.BudgetFor(8), HoloDecimate.BudgetFor(1));
            Assert.AreEqual(10000, HoloDecimate.BudgetFor(40));
            Assert.AreEqual(6200, HoloDecimate.BudgetFor(0), "칸 정보 없음 = 칸 하나");
        }
    }
}
