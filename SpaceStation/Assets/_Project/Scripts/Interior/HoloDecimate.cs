using System.Collections.Generic;
using UnityEngine;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 2026-12-01 홀로그램 모형 줄이기 (순수 로직): 진화 모듈 모델은 삼각형이 1 ~ 15만 개라 패드 홀로그램 · X-레이 지도에 그대로 쓰면 무겁고
    /// 굽는 에셋도 GitHub 한도를 넘음 → 정점을 격자 칸으로 묶어 (같은 칸 = 평균 자리 한 점) 삼각형 수를 줄임.
    /// 작은 모형으로 보는 홀로그램이라 큰 윤곽만 남으면 됨. 칸 크기는 모형 크기의 1/96부터 키워 가며 삼각형 수가 한도 아래가 될 때까지.
    /// 묶인 뒤 납작해진 삼각형 · 겹친 삼각형 (같은 세 점, 방향 무관 — 홀로그램 재질은 양면)은 버림.
    /// </summary>
    public static class HoloDecimate
    {
        public const float StartDivisions = 96f;
        public const float Grow = 1.25f;
        private const int MaxTries = 40;

        /// <summary>
        /// 삼각형이 <paramref name="maxTriangles"/> 이하면 그대로 복사 (반환 0), 넘으면 격자로 묶어 줄이고 쓴 칸 크기를 돌려줌.
        /// </summary>
        public static float Simplify(IReadOnlyList<Vector3> vertices, IReadOnlyList<int> triangles, int maxTriangles,
            List<Vector3> outVertices, List<int> outTriangles)
        {
            outVertices.Clear();
            outTriangles.Clear();
            if (vertices.Count == 0 || triangles.Count < 3)
                return 0f;
            if (triangles.Count / 3 <= maxTriangles)
            {
                outVertices.AddRange(vertices);
                for (int i = 0; i + 2 < triangles.Count; i += 3)
                {
                    outTriangles.Add(triangles[i]);
                    outTriangles.Add(triangles[i + 1]);
                    outTriangles.Add(triangles[i + 2]);
                }
                return 0f;
            }

            var min = vertices[0];
            var max = vertices[0];
            for (int i = 1; i < vertices.Count; i++)
            {
                min = Vector3.Min(min, vertices[i]);
                max = Vector3.Max(max, vertices[i]);
            }
            var size = max - min;
            float extent = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            if (extent <= 1e-6f)
                return 0f;
            float cell = extent / StartDivisions;
            for (int attempt = 0; attempt < MaxTries; attempt++)
            {
                Cluster(vertices, triangles, min, cell, outVertices, outTriangles);
                if (outTriangles.Count / 3 <= maxTriangles)
                    return cell;
                cell *= Grow;
            }
            return cell / Grow;
        }

        /// <summary>정점을 한 변 <paramref name="cell"/>인 격자 칸으로 묶음 (칸마다 평균 자리 한 점).</summary>
        public static void Cluster(IReadOnlyList<Vector3> vertices, IReadOnlyList<int> triangles, Vector3 origin, float cell,
            List<Vector3> outVertices, List<int> outTriangles)
        {
            outVertices.Clear();
            outTriangles.Clear();
            var byCell = new Dictionary<Vector3Int, int>();
            var sums = new List<Vector3>();
            var counts = new List<int>();
            var map = new int[vertices.Count];
            float inv = 1f / cell;
            for (int i = 0; i < vertices.Count; i++)
            {
                var p = (vertices[i] - origin) * inv;
                var key = new Vector3Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z));
                if (!byCell.TryGetValue(key, out int id))
                {
                    id = sums.Count;
                    byCell.Add(key, id);
                    sums.Add(Vector3.zero);
                    counts.Add(0);
                }
                sums[id] += vertices[i];
                counts[id]++;
                map[i] = id;
            }

            // 삼각형에 쓰인 칸만 남김 (선 · 점만 남은 칸은 버림)
            var remap = new int[sums.Count];
            for (int i = 0; i < remap.Length; i++)
                remap[i] = -1;
            var seen = new HashSet<(int, int, int)>();
            for (int t = 0; t + 2 < triangles.Count; t += 3)
            {
                int a = map[triangles[t]], b = map[triangles[t + 1]], c = map[triangles[t + 2]];
                if (a == b || b == c || a == c)
                    continue;
                if (!seen.Add(Sorted(a, b, c)))
                    continue;
                outTriangles.Add(Use(a, remap, sums, counts, outVertices));
                outTriangles.Add(Use(b, remap, sums, counts, outVertices));
                outTriangles.Add(Use(c, remap, sums, counts, outVertices));
            }
        }

        private static int Use(int id, int[] remap, List<Vector3> sums, List<int> counts, List<Vector3> outVertices)
        {
            if (remap[id] < 0)
            {
                remap[id] = outVertices.Count;
                outVertices.Add(sums[id] / counts[id]);
            }
            return remap[id];
        }

        private static (int, int, int) Sorted(int a, int b, int c)
        {
            if (a > b)
                (a, b) = (b, a);
            if (b > c)
                (b, c) = (c, b);
            if (a > b)
                (a, b) = (b, a);
            return (a, b, c);
        }

        /// <summary>
        /// 한 모형의 삼각형 한도: 칸이 많은 큰 모듈일수록 넉넉히 (6000 + 칸마다 200, 최대 10000).
        /// 칸 하나 기본 모듈 (대개 1만 개 아래)은 거의 그대로.
        /// </summary>
        public static int BudgetFor(int cellCount) => Mathf.Clamp(6000 + 200 * Mathf.Max(1, cellCount), 6000, 10000);
    }
}
