using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Interior;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 타이쿤판 항성 프리즘 체험 · 미니게임 (사용자 결정 2026-12-05): 판 규칙 둘 (Unity 없이 — <see cref="PrismPathPuzzle"/> 빛길 퍼즐 · <see cref="LotusRaceGame"/> 연꽃 배 경주) +
    /// 프리팹 연결 (빛 모아 해 밝히기 렌즈 · 빛줄기 · 팔, 연꽃 배 피벗 · 타는 상자, 퍼즐 시작 상자) · 자리 (보고 F가 닿음 · 빛줄기가 하늘 면 안 · 배 길이 비어 있음).
    /// </summary>
    public class StellarPrismExperienceTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Interior/PF_Interior_EvoStellarPrism.prefab";
        private const string N = "INT_EvoStellarPrism_";

        // ---------------- 빛길 퍼즐 판 ----------------

        /// <summary>한쪽 거울 수정: 빗면이 보는 두 면으로 들어온 빛만 90° 꺾고 등으로 들어온 빛은 막음 (방향 0 = 빗면 오른쪽 위).</summary>
        [Test]
        public void PrismPath_Reflect()
        {
            Assert.AreEqual(new Vector2Int(1, 0), PrismPathPuzzle.Reflect(new Vector2Int(0, -1), 0), "위에서 내려온 빛 → 오른쪽");
            Assert.AreEqual(new Vector2Int(0, 1), PrismPathPuzzle.Reflect(new Vector2Int(-1, 0), 0), "오른쪽에서 온 빛 → 위");
            Assert.IsNull(PrismPathPuzzle.Reflect(new Vector2Int(0, 1), 0), "아래에서 온 빛 = 등에 막힘");
            Assert.IsNull(PrismPathPuzzle.Reflect(new Vector2Int(1, 0), 0), "왼쪽에서 온 빛 = 등에 막힘");
            Assert.AreEqual(new Vector2Int(1, 0), PrismPathPuzzle.Reflect(new Vector2Int(0, 1), 1), "방향 1 (오른쪽 아래): 아래에서 온 빛 → 오른쪽");
            Assert.AreEqual(new Vector2Int(0, -1), PrismPathPuzzle.Reflect(new Vector2Int(1, 0), 2), "방향 2 (왼쪽 아래): 왼쪽에서 온 빛 → 아래");
        }

        /// <summary>단계 셋: 처음엔 받침이 다 꺼져 있고, 모든 방향을 다 따진 최소 돌림 수 = <see cref="PrismPathPuzzle.Par"/> (6 · 12 · 14).</summary>
        [Test]
        public void PrismPath_StagesAndPar()
        {
            var g = new PrismPathPuzzle();
            g.Begin();
            for (int stage = 0; stage < PrismPathPuzzle.Stages; stage++)
            {
                Assert.AreEqual(PrismPathPuzzle.Par[stage], PrismPathPuzzle.SolveMinTurns(stage), $"단계 {stage + 1} 최소 돌림 수");
                Assert.GreaterOrEqual(PrismPathPuzzle.Par[stage], 4 + 4 * stage, $"단계 {stage + 1}이 너무 쉬움");
            }
            Assert.AreEqual(0, g.Stage);
            Assert.IsFalse(g.Solved);
            Assert.IsFalse(g.Advance(), "안 풀린 채 끝남");
            Assert.AreEqual(0, g.Stage, "안 풀린 채 다음 단계로 넘어감");
        }

        /// <summary>
        /// 실제로 풀기: 단계마다 알려진 답 (수정 자리 → 방향)까지 한 번씩 돌림 → 넷 다 켜짐 · 돌린 수 = 최소 수, 다음 단계 · 세 단계 뒤 끝 (합계 32),
        /// 풀린 단계에서는 더 못 돌림, 수정이 아닌 칸은 못 돌림.
        /// </summary>
        [Test]
        public void PrismPath_PlayThrough()
        {
            var answers = new[]
            {
                new[] { (3, 6, 1), (2, 3, 1), (5, 3, 3), (3, 1, 3) },
                new[] { (3, 5, 1), (4, 5, 3), (5, 4, 1), (1, 3, 1), (5, 3, 3), (1, 2, 3), (3, 2, 0), (5, 2, 2) },
                new[] { (3, 6, 1), (0, 5, 0), (4, 5, 2), (2, 3, 1), (4, 3, 3), (2, 2, 3), (3, 1, 0), (4, 1, 2) },
            };
            var g = new PrismPathPuzzle();
            Assert.IsFalse(g.Rotate(3, 5), "판 밖에선 못 돌림");
            g.Begin();
            Assert.IsFalse(g.Rotate(0, 0), "빈칸은 못 돌림");
            Assert.IsFalse(g.Rotate(3, 3), "프리즘은 못 돌림");
            for (int stage = 0; stage < PrismPathPuzzle.Stages; stage++)
            {
                Assert.AreEqual(stage, g.Stage);
                Assert.AreEqual(0, g.LitCount, $"단계 {stage + 1}: 처음부터 받침이 켜져 있음");
                foreach (var (x, y, q) in answers[stage])
                {
                    for (int guard = 0; guard < 4 && g.Turn(x, y) != q; guard++)
                        Assert.IsTrue(g.Rotate(x, y), $"단계 {stage + 1} ({x}, {y}) 못 돌림");
                }
                Assert.IsTrue(g.Solved, $"단계 {stage + 1}: 답대로 돌렸는데 받침 {g.LitCount} / 4");
                Assert.AreEqual(PrismPathPuzzle.Par[stage], g.Turns, $"단계 {stage + 1} 돌린 수");
                var turns = new HashSet<string>();
                foreach (var beam in g.Beams)
                {
                    Assert.IsTrue(beam.Exit.HasValue && !beam.Blocked, "풀린 판에서 막힌 빛줄기");
                    turns.Add(TurnSigns(beam));
                }
                Assert.Greater(turns.Count, 1, $"단계 {stage + 1}: 풀린 빛길 네 갈래가 모두 같은 쪽으로 꺾임 (바람개비 꼴)");
                Assert.IsFalse(g.Rotate(answers[stage][0].Item1, answers[stage][0].Item2), "풀린 단계에서 더 돌림");
                bool done = g.Advance();
                Assert.AreEqual(stage == PrismPathPuzzle.Stages - 1, done);
            }
            Assert.IsTrue(g.Finished);
            Assert.AreEqual(6 + 12 + 14, g.TotalTurns);
            g.Begin();
            Assert.AreEqual(0, g.Stage, "다시 = 1단계부터");
            Assert.AreEqual(0, g.TotalTurns);
        }

        /// <summary>빛줄기가 꺾이는 쪽 차례 (+ = 왼쪽 · − = 오른쪽).</summary>
        private static string TurnSigns(PrismPathPuzzle.Beam beam)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 2; i < beam.Points.Count; i++)
            {
                var a = beam.Points[i - 1] - beam.Points[i - 2];
                var b = beam.Points[i] - beam.Points[i - 1];
                float cross = a.x * b.y - a.y * b.x;
                if (Mathf.Abs(cross) > 1e-4f)
                    sb.Append(cross > 0f ? '+' : '-');
            }
            return sb.ToString();
        }

        // ---------------- 연꽃 배 경주 판 ----------------

        private static LotusRaceGame NewRace() => new LotusRaceGame(StellarPrism.CourseLoop, s =>
        {
            StellarPrism.RaceLimits(s, out float inner, out float outer);
            return (inner, outer);
        });

        /// <summary>
        /// 3 · 2 · 1 동안 배는 그대로 → 출발, 연잎을 피하는 조종 (가장 가까운 앞 연잎 반대쪽)이면 부딪힘이 적고 기록이 결승선 ÷ 빠르기 언저리,
        /// 결승 뒤 선착장 (s = 한 바퀴)에 서고 옆 자리 0. 가만히 가면 한 번은 부딪히고 더 느림. 옆 자리는 늘 한계 안.
        /// </summary>
        [Test]
        public void LotusRace_FinishesAndScores()
        {
            float Run(bool avoid, int seed, out int bumps)
            {
                var g = NewRace();
                g.Begin(seed);
                g.Step(1f, 0f);
                Assert.AreEqual(LotusRaceGame.Phase.Countdown, g.Current);
                Assert.AreEqual(0f, g.S);
                for (int i = 0; i < 20000 && g.Current != LotusRaceGame.Phase.Done; i++)
                {
                    float steer = 0f;
                    if (avoid)
                    {
                        float best = float.MaxValue;
                        foreach (var p in g.Pads)
                        {
                            if (p.Hit || p.S < g.S - 0.5f || p.S - g.S > 4f)
                                continue;
                            if (p.S - g.S < best)
                            {
                                best = p.S - g.S;
                                steer = p.X > g.X ? -1f : 1f;
                                var (inner, outer) = g.Limits(g.S);
                                if (steer < 0f && g.X - inner < 0.2f || steer > 0f && outer - g.X < 0.2f)
                                    steer = -steer;   // 끝에 몰리면 반대로
                            }
                        }
                    }
                    g.Step(0.02f, steer);
                    var (lo, hi) = g.Limits(g.S);
                    if (g.Current == LotusRaceGame.Phase.Race)
                        Assert.IsTrue(g.X >= lo - 1e-3f && g.X <= hi + 1e-3f, $"s {g.S:F1}: 옆 자리 {g.X:F2}가 한계 {lo:F2} ~ {hi:F2} 밖");
                }
                Assert.AreEqual(LotusRaceGame.Phase.Done, g.Current, "선착장에 서지 않음");
                Assert.AreEqual(StellarPrism.CourseLoop, g.S, 1e-3f);
                Assert.AreEqual(0f, g.X, 1e-3f);
                bumps = g.Bumps;
                return g.Time;
            }
            float ideal = (StellarPrism.CourseLoop - LotusRaceGame.FinishGap) / LotusRaceGame.Cruise;
            int avoidBumps = 0, straightBumps = 0;
            float avoidTime = 0f, straightTime = 0f;
            for (int seed = 1; seed <= 5; seed++)
            {
                avoidTime += Run(true, seed, out int a);
                straightTime += Run(false, seed, out int b);
                avoidBumps += a;
                straightBumps += b;
            }
            Assert.Greater(avoidTime / 5f, ideal, "결승선 ÷ 빠르기보다 빠름");
            Assert.Less(avoidTime / 5f, ideal + 6f, $"피해 가도 기록이 너무 느림 (평균 부딪힘 {avoidBumps / 5f:F1})");
            Assert.Less(avoidBumps, straightBumps, "피해 가는데도 가만히 가는 것보다 많이 부딪힘");
            Assert.GreaterOrEqual(straightBumps, 5, "가만히 가도 다섯 판에 다섯 번도 안 부딪힘 (연잎이 길을 비킴)");
            Assert.Greater(straightTime, avoidTime);
        }

        /// <summary>비켜 선 배 (배 길 안쪽 −2.7) 옆을 지날 때 안쪽 한계가 배 테 밖으로 밀림 — 두 배 테 (1.12 + 0.85)가 겹치지 않음.</summary>
        [Test]
        public void LotusRace_AsideBoatPushesInner()
        {
            var g = NewRace();
            g.Begin(3);
            g.SetAside(40f, StellarPrism.AsideOffset);
            var (inner, _) = g.Limits(40f);
            Assert.AreEqual(StellarPrism.AsideOffset + LotusRaceGame.AsideRadius + LotusRaceGame.BoatRadius, inner, 1e-3f);
            var (far, _) = g.Limits(45f);
            Assert.AreEqual(-1.4f, far, 1e-3f, "멀리선 그대로");
            g.SetAside(0.3f, StellarPrism.AsideOffset);
            var (wrap, _) = g.Limits(StellarPrism.CourseLoop - 0.5f);
            Assert.Greater(wrap, -1.4f, "한 바퀴 이음매 너머의 배도 셈");
        }

        // ---------------- 프리팹 ----------------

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

        /// <summary>
        /// 빛 모아 해 밝히기: 렌즈 넷 (구 충돌체) · 렌즈마다 빛줄기 (처음엔 꺼짐, 렌즈 → 그 쪽 팔 속, 재질 있음) · 관을 오르는 빛 · 팔 = 렌즈 쪽 조각 · 수정 · 해 · 빛 꽃잎.
        /// 렌즈 앞 서는 자리 눈 (1.6 m)에서 렌즈를 보면 시선이 2.6 m 안에서 그 렌즈에 먼저 닿음. 빛줄기는 지나는 내내 그 자리 하늘 천장 밑 (반지름만큼 띄움) · 단단한 벽을 뚫지 않음.
        /// </summary>
        [Test]
        public void Sunrise_Wired()
        {
            var root = Spawn(out bool ok);
            if (!ok)
                Assert.Ignore("프리팹 없음 (BuildEvolvedRoom(\"StellarPrism\") 먼저)");
            try
            {
                var sunrise = root.GetComponent<InteriorPrismSunrise>();
                Assert.IsNotNull(sunrise, "빛 모아 해 밝히기 없음");
                var so = new SerializedObject(sunrise);
                var lenses = so.FindProperty("_lenses");
                var beams = so.FindProperty("_beams");
                var arms = so.FindProperty("_arms");
                Assert.AreEqual(4, lenses.arraySize);
                Assert.AreEqual(4, beams.arraySize);
                Assert.AreEqual(4, arms.arraySize);
                Assert.IsNotNull(so.FindProperty("_rise").objectReferenceValue, "관을 오르는 빛 없음");
                Assert.IsNotNull(so.FindProperty("_crystal").objectReferenceValue);
                Assert.IsNotNull(so.FindProperty("_sun").objectReferenceValue);
                Assert.IsNotNull(so.FindProperty("_petals").objectReferenceValue);
                for (int k = 0; k < 4; k++)
                {
                    var lens = (Transform)lenses.GetArrayElementAtIndex(k).objectReferenceValue;
                    Assert.AreEqual(N + "Lens" + k, lens.name);
                    var sphere = lens.GetComponent<SphereCollider>();
                    Assert.IsNotNull(sphere, $"렌즈 {k} 충돌체");
                    var beam = (SpaceStation.Building.LightBeamFx)beams.GetArrayElementAtIndex(k).objectReferenceValue;
                    Assert.IsNotNull(beam, $"렌즈 {k} 빛줄기");
                    Assert.IsFalse(beam.gameObject.activeSelf, $"렌즈 {k} 빛줄기가 처음부터 켜져 있음");
                    Assert.IsNotNull(new SerializedObject(beam).FindProperty("_material").objectReferenceValue, $"렌즈 {k} 빛줄기 재질");
                    var arm = (Renderer)arms.GetArrayElementAtIndex(k).objectReferenceValue;
                    Assert.AreEqual(N + "Arm" + StellarPrism.ArmOfLens(k), arm.name);
                    Assert.Less(Vector3.Distance(arm.bounds.ClosestPoint(StellarPrism.BeamEnd(k)), StellarPrism.BeamEnd(k)), 0.05f, $"렌즈 {k} 빛줄기 끝이 팔 {arm.name} 몸 밖");
                    Assert.Less(Vector3.Distance(StellarPrism.ArmPoint(k, StellarPrism.ArmLength), StellarPrism.ArmTips[k]), 0.02f, "팔 축 · 끝 값이 어긋남");
                    // 보고 F: 렌즈 앞 서는 자리 눈
                    sphere.enabled = true;
                    Physics.SyncTransforms();
                    var eye = StellarPrism.LensStands[k] + Vector3.up * 1.6f;
                    var dir = (StellarPrism.Lenses[k] - eye).normalized;
                    Assert.IsTrue(InteriorMode.LookHit(eye, dir, 2.6f, out var look), $"렌즈 {k}: 시선이 아무것도 못 맞힘");
                    Assert.AreEqual(lens, look.collider.transform, $"렌즈 {k}: 시선이 {look.collider.name}에 먼저 닿음");
                    sphere.enabled = false;
                    Physics.SyncTransforms();
                    // 빛줄기: 하늘 천장 밑 · 벽을 안 뚫음 (렌즈 바로 앞부터 팔 끝 앞까지)
                    var from = StellarPrism.Lenses[k];
                    var to = StellarPrism.BeamEnd(k);
                    for (float t = 0f; t <= 1.0001f; t += 0.02f)
                    {
                        var p = Vector3.Lerp(from, to, t);
                        float radius = Mathf.Lerp(StellarPrism.LensBeamDiameter, StellarPrism.ArmBeamDiameter, t) * 0.5f;
                        Assert.Less(p.y + radius, StellarPrism.CeilingAt(p.x, p.z) - 0.3f, $"렌즈 {k} 빛줄기 {t:F2} ({p})가 하늘 천장에 닿음");
                    }
                    var a = from + (to - from).normalized * 0.5f;
                    Assert.IsFalse(Physics.Linecast(a, to, out var block, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"렌즈 {k} 빛줄기가 {block.collider?.name}에 막힘 ({block.point})");
                }
                // 관을 오르는 빛: 탑 기둥 천장 밑 · 수정 관 안 반지름 안
                Assert.Less(StellarPrism.Sun.y + StellarPrism.SunRadius * (1f + StellarPrism.SunBlazeGrow), 51.95f, "타오르는 해가 하늘 천장에 닿음");
                Assert.Less(StellarPrism.RiseBeamDiameter * 0.5f, 1.05f, "오르는 빛이 수정 관보다 굵음");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// 연꽃 배: 피벗 둘 (+z = 배 길 앞에서 5° 앞 점 — 모델 앞) 아래 배 메시 · 타는 상자, 떠다니는 연잎 재질.
        /// 선착장 끝 서는 자리 눈에서 정차한 배 (0) 상자를 보면 시선이 2.6 m 안에서 그 상자에 닿음 (물 막이 벽은 지나감).
        /// 배 길 한 바퀴 내내 (경주 옆 한계 안 · 비켜 선 자리) 배 몸 (테 반지름 1.1 · 수면 + 0.1 ~ 0.45)이 단단한 것에 닿지 않고, 앉은 머리 위 0.35 m가 빔 (다리 밑).
        /// 내리는 자리 = 선착장 마루 위.
        /// </summary>
        [Test]
        public void LotusBoats_Wired()
        {
            var root = Spawn(out bool ok);
            if (!ok)
                Assert.Ignore("프리팹 없음 (BuildEvolvedRoom(\"StellarPrism\") 먼저)");
            try
            {
                var boats = root.GetComponent<InteriorLotusBoats>();
                Assert.IsNotNull(boats, "연꽃 배 없음");
                var so = new SerializedObject(boats);
                var pivots = so.FindProperty("_boats");
                var seats = so.FindProperty("_seats");
                Assert.AreEqual(2, pivots.arraySize);
                Assert.AreEqual(2, seats.arraySize);
                Assert.IsNotNull(so.FindProperty("_padMaterial").objectReferenceValue, "연잎 재질 없음");
                Assert.IsNotNull(so.FindProperty("_flowerMaterial").objectReferenceValue, "연잎 꽃잎 재질 없음");
                Assert.IsNotNull(so.FindProperty("_glowMaterial").objectReferenceValue, "연잎 꽃술 재질 없음");
                for (int b = 0; b < 2; b++)
                {
                    var pivot = (Transform)pivots.GetArrayElementAtIndex(b).objectReferenceValue;
                    Assert.AreEqual($"Boat{b}_Pivot", pivot.name);
                    Assert.IsNotNull(pivot.Find(N + "Boat" + b), $"배 {b} 메시가 피벗 밑에 없음");
                    Assert.Less(Vector3.Distance(pivot.localPosition, StellarPrism.Boats[b]), 0.01f, $"배 {b} 피벗 자리");
                    Assert.Less(Vector3.Distance(pivot.Find(N + "Boat" + b).position, StellarPrism.Boats[b]), 0.01f, $"배 {b} 메시 원점이 옮겨짐");
                    var seat = (Collider)seats.GetArrayElementAtIndex(b).objectReferenceValue;
                    Assert.AreEqual(pivot, seat.transform.parent, $"배 {b} 타는 상자");
                }
                var seat0 = (Collider)seats.GetArrayElementAtIndex(0).objectReferenceValue;
                seat0.enabled = true;
                Physics.SyncTransforms();
                var eye = StellarPrism.DockStand + Vector3.up * 1.6f;
                foreach (var aim in new[] { seat0.bounds.center, seat0.bounds.center + Vector3.up * 0.3f })
                {
                    Assert.IsTrue(InteriorMode.LookHit(eye, (aim - eye).normalized, 2.6f, out var look), "선착장 끝 → 정차한 배: 시선이 아무것도 못 맞힘");
                    Assert.AreEqual(seat0, look.collider, $"선착장 끝 → 정차한 배: 시선이 {look.collider.name}에 먼저 닿음");
                }
                seat0.enabled = false;
                foreach (var col in root.GetComponentsInChildren<Collider>())
                    if (col.name.EndsWith("_LakeHit"))
                        col.enabled = false;
                Physics.SyncTransforms();
                float loop = StellarPrism.CourseLoop;
                var fails = new List<string>();
                for (float s = 0f; s < loop && fails.Count < 8; s += 0.35f)
                {
                    StellarPrism.RaceLimits(s, out float inner, out float outer);
                    foreach (float off in new[] { 0f, inner, outer, StellarPrism.AsideOffset })
                    {
                        StellarPrism.CoursePose(s, off, out var at, out var fwd);
                        var rot = Quaternion.LookRotation(fwd);
                        var c = at + Vector3.up * 0.275f;
                        var half = new Vector3(0.78f, 0.175f, 0.78f);
                        var hits = new List<Collider>(Physics.OverlapBox(c, half, rot, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
                        hits.AddRange(Physics.OverlapBox(c, half, rot * Quaternion.Euler(0f, 45f, 0f), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
                        foreach (var hit in hits)
                            fails.Add($"s {s:F1} 옆 {off:F2}: 배 몸이 {hit.name}에 닿음");
                        if (off == StellarPrism.AsideOffset)
                            continue;
                        var head = at + rot * StellarPrism.BoatFeet + Vector3.up * (StellarPrism.BoatSeatedEye + 0.05f);
                        if (Physics.CheckSphere(head, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                            fails.Add($"s {s:F1} 옆 {off:F2}: 앉은 머리 위가 막힘");
                    }
                }
                Assert.IsEmpty(fails, string.Join("\n", fails));
                Assert.IsTrue(Physics.Raycast(StellarPrism.BoatExit + Vector3.up * 0.5f, Vector3.down, out var deck, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "내리는 자리 발밑 없음");
                Assert.AreEqual(StellarPrism.BoatExit.y, deck.point.y, 0.03f, "내리는 자리 = 선착장 마루 윗면");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>빛길 퍼즐: 시작 상자 = 판 윗면 (판을 덮음), 퍼즐 앞 서는 자리 눈에서 판 가운데를 보면 시선이 2.6 m 안에서 시작 상자에 먼저 닿음, 해 밝히기와 이어짐.</summary>
        [Test]
        public void PrismPuzzle_Wired()
        {
            var root = Spawn(out bool ok);
            if (!ok)
                Assert.Ignore("프리팹 없음 (BuildEvolvedRoom(\"StellarPrism\") 먼저)");
            try
            {
                var puzzle = root.GetComponent<InteriorPrismPuzzle>();
                Assert.IsNotNull(puzzle, "빛길 퍼즐 없음");
                var so = new SerializedObject(puzzle);
                var start = (BoxCollider)so.FindProperty("_start").objectReferenceValue;
                Assert.IsNotNull(start);
                Assert.IsNotNull(so.FindProperty("_lineMaterial").objectReferenceValue);
                Assert.AreEqual(root.GetComponent<InteriorPrismSunrise>(), so.FindProperty("_sunrise").objectReferenceValue);
                Assert.Less(Vector3.Distance(start.transform.localPosition, StellarPrism.PuzzleSurface), 0.01f);
                Assert.Greater(9f * InteriorPrismPuzzle.Cell, 0.6f);
                Assert.Less(9f * InteriorPrismPuzzle.Cell, StellarPrism.PuzzleHeight, "판 (받침 줄 포함 9칸)이 짙은 판보다 큼");
                start.enabled = true;
                Physics.SyncTransforms();
                var eye = StellarPrism.PuzzleStand + Vector3.up * 1.6f;
                var dir = (StellarPrism.PuzzleSurface - eye).normalized;
                float pitch = Mathf.Asin(-dir.y) * Mathf.Rad2Deg;
                Assert.AreEqual(StellarPrism.PuzzlePitch, pitch, 3f, "서서 내려다보는 각이 판 가운데를 안 봄");
                Assert.IsTrue(InteriorMode.LookHit(eye, dir, 2.6f, out var look), "퍼즐 앞: 시선이 아무것도 못 맞힘");
                Assert.AreEqual(start, look.collider, $"퍼즐 앞: 시선이 {look.collider.name}에 먼저 닿음");
                // 판 네 모서리 (받침 줄 끝)도 막힘 없이 보임
                foreach (var corner in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) })
                {
                    var p = StellarPrism.PuzzleSurface + StellarPrism.PuzzleRight * (corner.x * 4.5f * InteriorPrismPuzzle.Cell) + StellarPrism.PuzzleUp * (corner.y * 4.5f * InteriorPrismPuzzle.Cell);
                    Assert.IsTrue(InteriorMode.LookHit(eye, (p - eye).normalized, 2.6f, out var c), "판 모서리 안 보임");
                    Assert.AreEqual(start, c.collider, $"판 모서리 {corner}: 시선이 {c.collider.name}에 먼저 닿음");
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
