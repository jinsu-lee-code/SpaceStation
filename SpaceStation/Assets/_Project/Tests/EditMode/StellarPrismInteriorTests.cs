using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Interior;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 타이쿤판 상징 모듈 항성 프리즘 내부 "빛 꽃잎 연꽃" (Blender sp4_builder와 같은 값, 2026-12-05):
    /// 연결점 (1층 둘레 스무 면 = 외형 연결점) · 걸어서 닿음 (문 · 다리 · 홀 · 씨방 속 둥근 방 · 승강기 칸 · 정원 넷 끝 빛 장치 마루 · 선착장 끝 · 주민 자리,
    /// 해 전망대는 승강기 위 정류장에서 따로) · 주민 자리 발밑 · 움직이는 조각 원점 · 동물 발 · 자기 내부 하늘 복제 (계단꼴 천장) · 위아래 장치 손 자리.
    /// </summary>
    public class StellarPrismInteriorTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Interior/PF_Interior_EvoStellarPrism.prefab";
        private const string TemplatePath = "Assets/_Project/Data/Interior/IT_EvoStellarPrism.asset";
        private const string N = "INT_EvoStellarPrism_";
        private const float F = StellarPrism.Floor;

        [Test]
        public void Sockets_MatchExterior()
        {
            var module = AssetDatabase.LoadAssetAtPath<SpaceStation.Data.ModuleData>("Assets/_Project/Data/Modules/Evolved/MD_Evo_StellarPrism.asset");
            Assert.IsNotNull(module);
            var cells = new HashSet<Vector3Int>(module.CellOffsets);
            var expected = new HashSet<(Vector3Int, Vector3Int)>();
            foreach (var c in module.CellOffsets)
                foreach (var d in new[] { Vector3Int.right, Vector3Int.left, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) })
                    if (!cells.Contains(c + d) && module.TryGetFaceDepth(c, d, out _) && !module.IsClosedFace(c, d))
                        expected.Add((c, d));
            var actual = new HashSet<(Vector3Int, Vector3Int)>();
            foreach (var (cell, dir) in StellarPrism.Doors)
                Assert.IsTrue(actual.Add((cell, dir)), $"문 겹침 {cell} {dir}");
            Assert.AreEqual(20, actual.Count, "1층 둘레 스무 면");
            Assert.IsTrue(expected.SetEquals(actual), $"외형 옆 연결점 {expected.Count}곳 ↔ 내부 문 {actual.Count}곳 (2층 이상 옆면은 모델에 바닥이 없어 문 없음 — 체크리스트 258)");
            var template = AssetDatabase.LoadAssetAtPath<SpaceStation.Data.InteriorTemplate>(TemplatePath);
            Assert.IsNotNull(template, "템플릿 없음");
            Assert.AreEqual(20, template.Sockets.Count, "템플릿 연결점 수");
        }

        [Test]
        public void Template_TransitAndOwnSky()
        {
            var template = AssetDatabase.LoadAssetAtPath<SpaceStation.Data.InteriorTemplate>(TemplatePath);
            Assert.IsNotNull(template);
            Assert.IsTrue(template.HasTransitSpot && template.TransitManual, "위아래 이동 장치 = 손으로 고른 자리");
            Assert.Less(Vector3.Distance(template.TransitSpot, StellarPrism.TransitSpot), 0.01f);
            Assert.IsTrue(template.ShowOwnInterior, "계단꼴 하늘 천장 (19.95 · 27.95 · 51.95) = 자기 내부 하늘 복제 (체크리스트 267)");
        }

        private static GameObject Spawn(out bool ok)
        {
            ok = false;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
                return null;
            var root = Object.Instantiate(prefab);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
                col.enabled = col is MeshCollider && (col.name.EndsWith("_Shell") || col.name.EndsWith("_Glass") || col.name.EndsWith("_Soft") || col.name.EndsWith("_LakeHit") || col.name.Contains("LiftCar"));
            Physics.SyncTransforms();
            ok = true;
            return root;
        }

        /// <summary>걷기 격자 (0.25 m, 몸 반지름 0.28 · 키 1.6, 한 걸음 0.36 m): 스폰 → 문 스물 · 렌즈 앞 넷 · 퍼즐 판 앞 · 선착장 끝 · 승강기 칸 (아래) · 주민 자리, 전망대 = 위 정류장에서.</summary>
        [Test]
        public void Walk_ReachesEverything()
        {
            var root = Spawn(out bool ok);
            if (!ok)
                Assert.Ignore("프리팹 없음 (BuildEvolvedRoom(\"StellarPrism\") 먼저)");
            try
            {
                const float step = 0.25f, x0 = -3.9f, z0 = -3.9f;
                int nx = Mathf.RoundToInt(39.8f / step) + 1, nz = nx;
                var nodes = new List<Vector3>();
                var cols = new List<int>[nx, nz];
                for (int i = 0; i < nx; i++)
                {
                    for (int j = 0; j < nz; j++)
                    {
                        float x = x0 + i * step, z = z0 + j * step;
                        var origin = new Vector3(x, StellarPrism.CeilingAt(x, z) - 0.05f, z);
                        for (int guard = 0; guard < 40 && Physics.Raycast(origin, Vector3.down, out var hit, origin.y - F + 3f, Physics.AllLayers, QueryTriggerInteraction.Ignore); guard++)
                        {
                            origin = hit.point + Vector3.down * 0.01f;
                            if (hit.normal.y < 0.7f)
                                continue;
                            var p = hit.point;
                            if (Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.6f, 0.28f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                                continue;
                            if (cols[i, j] == null)
                                cols[i, j] = new List<int>();
                            cols[i, j].Add(nodes.Count);
                            nodes.Add(p);
                        }
                    }
                }
                int Node(Vector3 p)
                {
                    int i = Mathf.RoundToInt((p.x - x0) / step), j = Mathf.RoundToInt((p.z - z0) / step);
                    int best = -1;
                    float bd = 0.6f;
                    for (int di = -2; di <= 2; di++)
                        for (int dj = -2; dj <= 2; dj++)
                        {
                            int a = i + di, b = j + dj;
                            if (a < 0 || b < 0 || a >= nx || b >= nz || cols[a, b] == null)
                                continue;
                            foreach (int k in cols[a, b])
                            {
                                float d = Mathf.Abs(nodes[k].y - p.y) + new Vector2(nodes[k].x - p.x, nodes[k].z - p.z).magnitude * 0.1f;
                                if (d < bd)
                                {
                                    bd = d;
                                    best = k;
                                }
                            }
                        }
                    return best;
                }
                bool[] Flood(Vector3 from)
                {
                    var seen = new bool[nodes.Count];
                    int s = Node(from);
                    if (s < 0)
                        return seen;
                    var q = new Queue<int>();
                    q.Enqueue(s);
                    seen[s] = true;
                    while (q.Count > 0)
                    {
                        int k = q.Dequeue();
                        var p = nodes[k];
                        int i = Mathf.RoundToInt((p.x - x0) / step), j = Mathf.RoundToInt((p.z - z0) / step);
                        foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        {
                            int a = i + di, b = j + dj;
                            if (a < 0 || b < 0 || a >= nx || b >= nz || cols[a, b] == null)
                                continue;
                            foreach (int m in cols[a, b])
                            {
                                if (seen[m] || Mathf.Abs(nodes[m].y - p.y) > 0.36f)
                                    continue;
                                seen[m] = true;
                                q.Enqueue(m);
                            }
                        }
                    }
                    return seen;
                }
                Assert.GreaterOrEqual(Node(StellarPrism.Spawn), 0, "스폰 자리 없음");
                var ground = Flood(StellarPrism.Spawn);
                var deckStop = new Vector3(16f, StellarPrism.DeckY, 16f - StellarPrism.ShaftRadius - 0.9f);
                var deck = Flood(deckStop);
                var fails = new List<string>();
                void Reach(bool[] seen, Vector3 p, string what)
                {
                    int k = Node(p);
                    if (k < 0)
                        fails.Add($"{what}: 설 곳 없음 {p}");
                    else if (!seen[k])
                        fails.Add($"{what}: 걸어서 못 감 {p}");
                }
                foreach (var (cell, dir) in StellarPrism.Doors)
                    Reach(ground, new Vector3(cell.x * 8f, F, cell.z * 8f) + (Vector3)dir * (StellarPrism.DoorDepth - 0.5f), $"문 {cell} {dir}");
                for (int k = 0; k < 4; k++)
                    Reach(ground, StellarPrism.LensStands[k], $"빛 장치 {k} 앞");
                Reach(ground, StellarPrism.PuzzleStand, "빛길 퍼즐 판 앞 (씨방 속)");
                Reach(ground, StellarPrism.DockStand, "선착장 끝");
                Reach(ground, new Vector3(16f, StellarPrism.HallY + 0.08f, 16f), "승강기 칸 (아래 정류장)");
                Reach(ground, StellarPrism.TransitSpot + new Vector3(-1.2f, 0f, -1.2f), "위아래 장치 앞");
                Reach(deck, deckStop, "해 전망대 (위 정류장 문 앞)");
                var template = AssetDatabase.LoadAssetAtPath<SpaceStation.Data.InteriorTemplate>(TemplatePath);
                Assert.IsNotNull(template);
                foreach (var spot in template.ResidentSpots)
                {
                    bool okSpot = false;
                    var seen = spot.Position.y > StellarPrism.DeckY - 1f ? deck : ground;
                    foreach (var d in new[] { Vector3.zero, Vector3.forward * 0.5f, Vector3.back * 0.5f, Vector3.left * 0.5f, Vector3.right * 0.5f })
                    {
                        int k = Node(spot.Position + d);
                        if (k >= 0 && seen[k] && Mathf.Abs(nodes[k].y - spot.Position.y) < 0.6f)
                        {
                            okSpot = true;
                            break;
                        }
                    }
                    if (!okSpot)
                        fails.Add($"주민 자리 {spot.Position}: 걸어서 못 감");
                }
                Assert.IsEmpty(fails, string.Join(" / ", fails));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ResidentSpots_StandOnFloor()
        {
            var template = AssetDatabase.LoadAssetAtPath<SpaceStation.Data.InteriorTemplate>(TemplatePath);
            var root = Spawn(out bool ok);
            if (!ok || template == null)
            {
                if (root != null)
                    Object.DestroyImmediate(root);
                Assert.Ignore("템플릿 없음");
            }
            try
            {
                Assert.GreaterOrEqual(template.ResidentSpots.Count, 20);
                foreach (var spot in template.ResidentSpots)
                {
                    var p = spot.Position;
                    Assert.IsTrue(Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, out var hit, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"발밑 바닥 없음 {p}");
                    Assert.Less(Mathf.Abs(hit.point.y - p.y), 0.12f, $"발밑 높이 {p} → {hit.point.y:F2}");
                    Assert.IsFalse(Physics.CheckCapsule(p + Vector3.up * 0.3f, p + Vector3.up * 1.1f, 0.24f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"주민 자리가 묻힘 {p}");
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>움직이는 조각 (체험이 쓰는 자리)이 따로 있고 원점이 값과 같음: 수정 렌즈 넷 · 연꽃 배 둘 · 수정 팔 넷 · 승강기 칸.</summary>
        [Test]
        public void Movers_AtTheirSpots()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
                Assert.Ignore("프리팹 없음");
            var fails = new List<string>();
            void At(string name, Vector3 want)
            {
                var t = prefab.transform.Find(N + name);
                if (t == null && name.StartsWith("Boat"))
                    t = prefab.transform.Find(name + "_Pivot/" + N + name);   // 연꽃 배 = 배 길을 도는 피벗 아래 (InteriorLotusBoats)
                if (t == null)
                    fails.Add(name + " 없음");
                else if (Vector3.Distance(prefab.transform.InverseTransformPoint(t.position), want) > 0.02f)
                    fails.Add($"{name} 원점 {prefab.transform.InverseTransformPoint(t.position)} ≠ {want}");
            }
            for (int k = 0; k < 4; k++)
            {
                At("Lens" + k, StellarPrism.Lenses[k]);
                if (prefab.transform.Find(N + "Arm" + k) == null)
                    fails.Add("Arm" + k + " 없음");
            }
            for (int k = 0; k < 2; k++)
                At("Boat" + k, StellarPrism.Boats[k]);
            Assert.IsNotNull(prefab.GetComponentInChildren<InteriorLift>(true), "승강기 없음");
            Assert.IsEmpty(fails, string.Join(" / ", fails));
        }

        /// <summary>동물 발 (모델 메시 가장 낮은 1.5 cm 띠의 점)이 땅에서 −1.5 ~ +1.2 cm (체크리스트 232 — 꽃잎 비탈은 빈터로 고름), 백조 = 수면.</summary>
        [Test]
        public void Critters_OnTheirSpots()
        {
            var root = Spawn(out bool ok);
            if (!ok)
                Assert.Ignore("프리팹 없음");
            try
            {
                var fails = new List<string>();
                int checkedCritters = 0;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.name.StartsWith("Critter_") || mf.sharedMesh == null)
                        continue;
                    checkedCritters++;
                    var verts = mf.sharedMesh.vertices;
                    var w = new Vector3[verts.Length];
                    float lo = float.MaxValue;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        w[i] = mf.transform.TransformPoint(verts[i]);
                        lo = Mathf.Min(lo, w[i].y);
                    }
                    if (mf.name == "Critter_Swan")
                    {
                        if (Mathf.Abs(mf.transform.position.y - StellarPrism.WaterY) > 0.02f)
                            fails.Add($"백조 {mf.transform.position} 수면 아님");
                        continue;
                    }
                    int n = 0;
                    for (int i = 0; i < w.Length; i += 3)
                    {
                        if (w[i].y > lo + 0.015f)
                            continue;
                        n++;
                        if (!Physics.Raycast(w[i] + Vector3.up * 0.4f, Vector3.down, out var hit, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        {
                            fails.Add($"{mf.name} {mf.transform.position}: 발밑 땅 없음");
                            break;
                        }
                        float gap = w[i].y - hit.point.y;
                        if (gap > 0.012f || gap < -0.015f)
                        {
                            fails.Add($"{mf.name} {mf.transform.position}: 발 {w[i]} 땅에서 {gap * 100f:F1} cm");
                            break;
                        }
                    }
                    if (n == 0)
                        fails.Add($"{mf.name}: 발 점 없음");
                }
                Assert.GreaterOrEqual(checkedCritters, 6, "동물 여섯 (백조 둘 · 토끼 둘 · 사슴 가족)");
                Assert.IsEmpty(fails, string.Join(" / ", fails));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
