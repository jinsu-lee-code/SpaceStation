using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 바닥 격자 위 "목표까지 걸어서 얼마나" 지도 (순수 로직, 2026-12-22 모퉁이 표시): 목표 칸들에서 한 번 퍼뜨려 두면
    /// 어느 칸에서든 값이 줄어드는 쪽으로 따라가면 가장 짧은 길. 값 = 옆 칸 5 · 대각선 7 (모서리를 뚫고 지나는 대각선은 없음).
    /// </summary>
    public sealed class InteriorWalkField
    {
        private const int Straight = 5, Diagonal = 7;
        private static readonly Vector3Int[] Around =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(1, 0, 1), new Vector3Int(0, 0, 1), new Vector3Int(-1, 0, 1),
            new Vector3Int(-1, 0, 0), new Vector3Int(-1, 0, -1), new Vector3Int(0, 0, -1), new Vector3Int(1, 0, -1),
        };

        private readonly Dictionary<Vector3Int, int> _cost = new Dictionary<Vector3Int, int>();
        private readonly Func<Vector3Int, Vector3Int, bool> _canStep;

        /// <param name="canStep">이웃 두 칸(옆으로 붙은) 사이를 걸어서 오갈 수 있는지.</param>
        public InteriorWalkField(IEnumerable<Vector3Int> goals, Func<Vector3Int, Vector3Int, bool> canStep)
        {
            _canStep = canStep;
            // 걸음 값이 5 · 7뿐이라 통 8개를 돌려 쓰면 가까운 칸부터 꺼낼 수 있음
            var buckets = new Queue<Vector3Int>[Diagonal + 1];
            for (int i = 0; i < buckets.Length; i++)
                buckets[i] = new Queue<Vector3Int>();
            foreach (var g in goals)
            {
                if (_cost.ContainsKey(g))
                    continue;
                _cost[g] = 0;
                buckets[0].Enqueue(g);
            }
            for (int cost = 0, empty = 0; empty < buckets.Length; cost++)
            {
                var bucket = buckets[cost % buckets.Length];
                empty = bucket.Count == 0 ? empty + 1 : 0;
                while (bucket.Count > 0)
                {
                    var c = bucket.Dequeue();
                    if (_cost[c] != cost)
                        continue;   // 더 가까운 길로 이미 지나감
                    for (int k = 0; k < Around.Length; k++)
                    {
                        if (!Open(c, k))
                            continue;
                        var nb = c + Around[k];
                        int next = cost + ((k & 1) == 0 ? Straight : Diagonal);
                        if (_cost.TryGetValue(nb, out int old) && old <= next)
                            continue;
                        _cost[nb] = next;
                        buckets[next % buckets.Length].Enqueue(nb);
                    }
                }
            }
        }

        private bool Open(Vector3Int c, int k)
        {
            if ((k & 1) == 0)
                return _canStep(c, c + Around[k]);
            Vector3Int a = c + Around[k - 1], b = c + Around[(k + 1) & 7], to = c + Around[k];
            return _canStep(c, a) && _canStep(c, b) && _canStep(a, to) && _canStep(b, to);
        }

        public bool Reaches(Vector3Int cell) => _cost.ContainsKey(cell);

        /// <summary>start에서 목표까지 지나는 칸 (둘 다 포함). 닿을 수 없으면 false.</summary>
        public bool TryPath(Vector3Int start, List<Vector3Int> path)
        {
            path.Clear();
            if (!_cost.TryGetValue(start, out int cost))
                return false;
            path.Add(start);
            var c = start;
            while (cost > 0)
            {
                int best = cost;
                var to = c;
                for (int k = 0; k < Around.Length; k++)
                {
                    var nb = c + Around[k];
                    if (_cost.TryGetValue(nb, out int v) && v + ((k & 1) == 0 ? Straight : Diagonal) == cost && v < best && Open(c, k))
                    {
                        best = v;
                        to = nb;
                    }
                }
                if (to == c)
                    return false;
                c = to;
                cost = best;
                path.Add(c);
            }
            return true;
        }
    }
}
