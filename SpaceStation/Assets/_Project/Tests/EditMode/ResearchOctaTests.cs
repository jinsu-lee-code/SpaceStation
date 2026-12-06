using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Data;
using SpaceStation.Editor;
using SpaceStation.Simulation;
using SpaceStation.UI;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 연구 화면 ③-나 (docs/DESIGN_research_screen.md 1-3 · 1-5 ⑧ · ② 구현 메모 ModelView):
    /// 정팔면체 모형 카메라 (위 이웃 = 화면 위 · 오른 이웃 = 오른쪽 · 지금 분야 = 앞 · 정반대 = 뒤 · 위 20° · 오른쪽 25° 비켜 봄) ·
    /// 꼭짓점 아이콘이 모형 그림 안 · 서로 안 겹침 · 역할마다 크기 · 밝기 · 윤곽이 다름 ·
    /// 정반대로 가는 길 = 두 칸 (위 이웃을 거쳐, 0.45초 × 2) · 끝 배치 = Layout(정반대) · 굴림 없는 길 (바꿀 때) ·
    /// 모서리 12 = HoloEdges로 뽑은 이웃 쌍 · 다리 단계 밝기 (빈자리 < 아직 < 1차 < 2차, 15 % 넘게).
    /// </summary>
    public class ResearchOctaTests
    {
        private const float AngleTolerance = 0.05f;
        private const float Eps = 1e-4f;

        private static ResearchOctahedron O => ResearchOctahedron.Default;

        /// <summary>분야 6 × 들어온 길 (가운데 넷 = 하나씩, 극 = 가운데 넷 각각에서) = 12 배치.</summary>
        private static List<ResearchScreenLayout> AllLayouts()
        {
            var list = new List<ResearchScreenLayout>();
            foreach (var c in O.Fields)
            {
                if (O.IsPole(c))
                    foreach (var via in O.Ring)
                        list.Add(O.Layout(c, via));
                else
                    list.Add(O.Layout(c));
            }
            return list;
        }

        private static Vector3 Dir(ResearchCategory c) => O.Direction(c);

        private static Vector3 Projected(ResearchScreenLayout layout, ResearchCategory c)
            => ResearchOctaView.Project(ResearchOctaView.CameraRotation(ResearchScreenRotation.For(layout)), ResearchOctaView.Vertex(O, c));

        // ---------------- 모형 카메라 ----------------

        [Test]
        public void ModelCamera_UpNeighborUp_RightNeighborRight_CenterFront_OppositeBack()
        {
            foreach (var layout in AllLayouts())
            {
                var opposite = O.Opposite(layout.Center);
                var p = new Dictionary<ResearchCategory, Vector3>();
                foreach (var c in O.Fields)
                    p[c] = Projected(layout, c);
                foreach (var c in O.Fields)
                {
                    Assert.Greater(p[c].z, 0f, $"{layout}: {c} 꼭짓점이 카메라 앞");
                    if (c != layout.Up)
                        Assert.Greater(p[layout.Up].y, p[c].y, $"{layout}: 위 이웃 ({layout.Up})이 가장 위 ({c}보다)");
                    if (c != layout.Down)
                        Assert.Less(p[layout.Down].y, p[c].y, $"{layout}: 아래 이웃이 가장 아래");
                    if (c != layout.Right)
                        Assert.Greater(p[layout.Right].x, p[c].x, $"{layout}: 오른 이웃 ({layout.Right})이 가장 오른쪽 ({c}보다)");
                    if (c != layout.Left)
                        Assert.Less(p[layout.Left].x, p[c].x, $"{layout}: 왼 이웃이 가장 왼쪽");
                    if (c != layout.Center)
                        Assert.Less(p[layout.Center].z, p[c].z, $"{layout}: 지금 분야가 가장 앞 ({c}보다)");
                    if (c != opposite)
                        Assert.Greater(p[opposite].z, p[c].z, $"{layout}: 정반대 ({opposite})가 가장 뒤 ({c}보다)");
                }
                // 비켜 보기 (1-5 ⑧): 앞 꼭짓점과 뒤 꼭짓점이 화면에서 겹치지 않음
                float gap = Vector2.Distance(p[layout.Center], p[opposite]) * ResearchTreeLayout.OctaSize;
                Assert.Greater(gap, (ResearchOctaView.CurrentLook.Size + ResearchOctaView.OppositeLook.Size) * 0.5f, $"{layout}: 앞 · 뒤 꼭짓점 아이콘이 겹치지 않음 ({gap:0.0})");
            }
        }

        [Test]
        public void ModelCamera_SeenFromUp20Right25_LooksAtCenter_FollowsQ()
        {
            float upSin = Mathf.Sin(ResearchOctaView.Pitch * Mathf.Deg2Rad);
            foreach (var layout in AllLayouts())
            {
                var q = ResearchScreenRotation.For(layout);
                var cam = ResearchOctaView.CameraRotation(q);
                var offset = ResearchOctaView.CameraOffset(cam);
                Assert.AreEqual(ResearchOctaView.Distance, offset.magnitude, 1e-3f);
                Assert.Less((offset + cam * Vector3.forward * ResearchOctaView.Distance).magnitude, 1e-3f, $"{layout}: 카메라가 모형 가운데를 봄");
                var d = offset.normalized;
                Assert.AreEqual(upSin, Vector3.Dot(d, Dir(layout.Up)), 1e-3f, $"{layout}: 정면에서 위 이웃 쪽으로 20°");
                float yaw = Mathf.Atan2(Vector3.Dot(d, Dir(layout.Right)), Vector3.Dot(d, Dir(layout.Center))) * Mathf.Rad2Deg;
                Assert.AreEqual(ResearchOctaView.Yaw, yaw, 0.01f, $"{layout}: 오른 이웃 쪽으로 25°");
                // 화면 위 · 오른쪽이 ModelView와 같은 쪽 (거울 아님 — ② 구현 메모)
                var m = ResearchScreenRotation.ModelView(q);
                Assert.Greater(Vector3.Dot(cam * Vector3.up, m * Vector3.up), 0.9f);
                Assert.Greater(Vector3.Dot(cam * Vector3.right, m * Vector3.right), 0.9f);
            }
            // 돌 때 = 같은 진행 (Q가 반쯤이면 모형 카메라도 반쯤)
            var start = O.Layout(ResearchCategory.Production);
            var turn = new ResearchScreenTurn(O, start);
            var c0 = ResearchOctaView.CameraRotation(turn.Rotation);
            turn.Press(ResearchScreenSide.Right);
            var c1 = ResearchOctaView.CameraRotation(ResearchScreenRotation.For(turn.Layout));
            turn.Tick(ResearchScreenTurn.Seconds * 0.5f);
            var half = ResearchOctaView.CameraRotation(turn.Rotation);
            Assert.AreEqual(45f, Quaternion.Angle(c0, half), 0.1f, "반쯤 = 45°");
            Assert.AreEqual(45f, Quaternion.Angle(half, c1), 0.1f);
        }

        [Test]
        public void VertexIcons_InsideModelImage_NoOverlap_RoleLooksDiffer()
        {
            float size = ResearchTreeLayout.OctaSize;
            float margin = 2f;
            foreach (var layout in AllLayouts())
            {
                var centers = new List<(ResearchCategory C, Vector2 P, float R)>();
                foreach (var c in O.Fields)
                {
                    var look = ResearchOctaView.Look(ResearchOctaView.Role(layout, c));
                    var p = Projected(layout, c);
                    var at = new Vector2(p.x, p.y) * size;
                    // 마우스 올림 (1.08배) + 지금 분야 겹 테 (5)까지
                    float r = look.Size * 0.5f * ResearchOctaModel.HoverScale + (look.Halo > 0f ? 5f + 3f : 0f);
                    Assert.LessOrEqual(Mathf.Abs(at.x) + r, size * 0.5f - margin, $"{layout}: {c} 아이콘이 모형 그림 안 (가로)");
                    Assert.LessOrEqual(Mathf.Abs(at.y) + r, size * 0.5f - margin, $"{layout}: {c} 아이콘이 모형 그림 안 (세로)");
                    centers.Add((c, at, look.Size * 0.5f));
                }
                for (int i = 0; i < centers.Count; i++)
                    for (int j = i + 1; j < centers.Count; j++)
                        Assert.Greater(Vector2.Distance(centers[i].P, centers[j].P), centers[i].R + centers[j].R + 4f,
                            $"{layout}: {centers[i].C} · {centers[j].C} 아이콘이 겹치지 않음");
            }

            // 역할 (지금 · 이웃 · 정반대): 크기 · 밝기로 (색 아님), 밝기 차이 15 % 넘게, 윤곽 · 겹 테도 다름
            var cur = ResearchOctaView.CurrentLook;
            var nb = ResearchOctaView.NeighborLook;
            var op = ResearchOctaView.OppositeLook;
            Assert.Greater(cur.Size, nb.Size);
            Assert.Greater(nb.Size, op.Size);
            Assert.Greater(cur.Brightness - nb.Brightness, 0.15f);
            Assert.Greater(nb.Brightness - op.Brightness, 0.15f);
            Assert.Greater(cur.Halo, 0f, "지금 분야 = 바깥 겹 테");
            Assert.AreEqual(0f, nb.Halo);
            Assert.AreEqual(NodeOutline.Dashed, op.Outline, "정반대 = 점선");
            Assert.AreNotEqual(op.Outline, nb.Outline);
            var layoutP = O.Layout(ResearchCategory.Production);
            Assert.AreEqual(OctaVertexRole.Current, ResearchOctaView.Role(layoutP, ResearchCategory.Production));
            Assert.AreEqual(OctaVertexRole.Opposite, ResearchOctaView.Role(layoutP, ResearchCategory.Defense));
            foreach (var side in ResearchScreenLayout.Sides)
                Assert.AreEqual(OctaVertexRole.Neighbor, ResearchOctaView.Role(layoutP, layoutP.At(side)));
            // 돌 때 섞임: 반쯤 = 가운데 값, 윤곽은 반을 넘으면 바뀜
            var mid = ResearchOctaView.Blend(nb, cur, 0.5f);
            Assert.AreEqual((nb.Size + cur.Size) * 0.5f, mid.Size, Eps);
            Assert.AreEqual((nb.Brightness + cur.Brightness) * 0.5f, mid.Brightness, Eps);
            Assert.AreEqual(nb.Outline, ResearchOctaView.Blend(nb, op, 0.49f).Outline);
            Assert.AreEqual(op.Outline, ResearchOctaView.Blend(nb, op, 0.5f).Outline);
        }

        // ---------------- 정반대로 가는 길 (90° 두 번) ----------------

        [Test]
        public void OppositeRoute_ViaUp_TwoSteps_EndsAtOpposite()
        {
            foreach (var layout in AllLayouts())
            {
                var opposite = O.Opposite(layout.Center);
                ResearchScreenRotation.OppositeRoute(O, layout, ResearchOppositeRoute.ViaUp, out var first, out var second);
                Assert.AreEqual(ResearchScreenSide.Up, first, $"{layout}: 첫 칸 = 위 이웃 (설계 1-3)");
                var mid = O.Step(layout, first);
                var end = O.Step(mid, second);
                string at = $"{layout} → {first} → {second}";
                Assert.AreEqual(layout.Up, mid.Center, $"{at}: 위 이웃을 거쳐");
                Assert.AreEqual(opposite, end.Center, $"{at}: 끝 = 정반대");
                if (!O.IsPole(layout.Center))
                {
                    Assert.AreEqual(O.Layout(opposite), end, $"{at}: 끝 배치 = Layout(정반대)");
                    Assert.AreEqual(ResearchScreenSide.Up, second, $"{at}: 가운데 넷 = 위 · 위");
                }
                else
                    Assert.AreEqual(O.Layout(opposite, mid.Center), end, $"{at}: 극 = 정반대 극 (들어온 분야 = 거쳐 간 분야)");
                // 앞은 90° · 90° = 정반대 (대원을 따라 이어서)
                Vector3 f0 = ResearchScreenRotation.For(layout) * Vector3.forward, f1 = ResearchScreenRotation.For(mid) * Vector3.forward, f2 = ResearchScreenRotation.For(end) * Vector3.forward;
                Assert.AreEqual(90f, Vector3.Angle(f0, f1), AngleTolerance, at);
                Assert.AreEqual(90f, Vector3.Angle(f1, f2), AngleTolerance, at);
                Assert.AreEqual(180f, Vector3.Angle(f0, f2), AngleTolerance, $"{at}: 앞이 반대쪽까지 (되돌아가지 않음)");
                // 굴림 (보고용 사실): 가운데 넷 = 둘째 칸에 180° 굴림, 위 극 = 첫 칸에 180°, 아래 극 = 굴림 없음
                float a1 = Quaternion.Angle(ResearchScreenRotation.For(layout), ResearchScreenRotation.For(mid));
                float a2 = Quaternion.Angle(ResearchScreenRotation.For(mid), ResearchScreenRotation.For(end));
                float e1 = layout.Center == O.Top ? 180f : 90f;
                float e2 = O.IsPole(layout.Center) ? 90f : 180f;
                Assert.AreEqual(e1, a1, AngleTolerance, $"{at}: 첫 칸 회전");
                Assert.AreEqual(e2, a2, AngleTolerance, $"{at}: 둘째 칸 회전");
            }
        }

        [Test]
        public void OppositeRoute_NoRoll_EveryStepIs90()
        {
            foreach (var layout in AllLayouts())
            {
                var opposite = O.Opposite(layout.Center);
                ResearchScreenRotation.OppositeRoute(O, layout, ResearchOppositeRoute.NoRoll, out var first, out var second);
                var mid = O.Step(layout, first);
                var end = O.Step(mid, second);
                string at = $"{layout} → {first} → {second}";
                Assert.AreEqual(opposite, end.Center, at);
                if (!O.IsPole(layout.Center))
                    Assert.AreEqual(O.Layout(opposite), end, $"{at}: 끝 배치 = Layout(정반대)");
                Assert.AreEqual(90f, Quaternion.Angle(ResearchScreenRotation.For(layout), ResearchScreenRotation.For(mid)), AngleTolerance, $"{at}: 첫 칸 굴림 없음");
                Assert.AreEqual(90f, Quaternion.Angle(ResearchScreenRotation.For(mid), ResearchScreenRotation.For(end)), AngleTolerance, $"{at}: 둘째 칸 굴림 없음");
            }
        }

        [Test]
        public void Turn_PressOpposite_TwoStepsOf045_EndLayoutIsOppositeLayout()
        {
            // 기본 길 = 굴림 없는 길 (2026-11-30 결정) — 가운데 넷은 왼 · 왼, 끝 배치 = Layout(정반대)
            Assert.AreEqual(ResearchOppositeRoute.NoRoll, ResearchScreenTurn.OppositeRoute, "기본 = 굴림 없는 길 (2026-11-30)");
            {
                var plain = new ResearchScreenTurn(O, O.Layout(ResearchCategory.Production));
                var sides = new List<ResearchScreenSide>();
                plain.Started += (from, to, side) => sides.Add(side);
                Assert.IsTrue(plain.PressOpposite());
                plain.Tick(ResearchScreenTurn.OppositeStepSeconds + 1e-3f);
                plain.Tick(ResearchScreenTurn.OppositeStepSeconds + 1e-3f);
                CollectionAssert.AreEqual(new[] { ResearchScreenSide.Left, ResearchScreenSide.Left }, sides, "기본 = 왼 · 왼");
                Assert.AreEqual(O.Layout(O.Opposite(ResearchCategory.Production)), plain.Layout, "기본 길 끝 배치 = Layout(정반대)");
            }
            // 아래는 설계 1-3 길 (위 이웃을 거쳐)을 직접 골라 칸마다 시간 · 쌓기를 봄
            var start = O.Layout(ResearchCategory.Production);
            var target = O.Opposite(ResearchCategory.Production);
            var turn = new ResearchScreenTurn(O, start);
            var started = new List<ResearchScreenSide>();
            turn.Started += (from, to, side) => started.Add(side);

            Assert.IsTrue(turn.PressOpposite(ResearchOppositeRoute.ViaUp));
            Assert.IsTrue(turn.Turning);
            Assert.AreEqual(ResearchScreenTurn.OppositeStepSeconds, turn.StepSeconds, Eps, "한 칸 0.45초");
            Assert.AreEqual(ResearchScreenSide.Up, turn.LastSide);
            Assert.AreEqual(ResearchScreenSide.Up, turn.Queued, "둘째 칸은 쌓아 둠");
            Assert.AreEqual(start.Up, turn.Layout.Center, "첫 칸 = 위 이웃");
            Assert.IsFalse(turn.Press(ResearchScreenSide.Left), "쌓을 자리는 둘째 칸이 씀");
            Assert.IsFalse(turn.PressOpposite(ResearchOppositeRoute.ViaUp), "돌고 있으면 정반대는 받지 않음");

            turn.Tick(ResearchScreenTurn.OppositeStepSeconds * 0.5f);
            Assert.AreEqual(0.5f, turn.Eased, 1e-3f, "0.225초 = 첫 칸 반");
            turn.Tick(ResearchScreenTurn.OppositeStepSeconds * 0.5f + 1e-4f);
            Assert.IsTrue(turn.Turning, "첫 칸이 끝나면 바로 둘째 칸");
            Assert.IsNull(turn.Queued);
            Assert.AreEqual(ResearchScreenTurn.OppositeStepSeconds, turn.StepSeconds, Eps, "둘째 칸도 0.45초");
            CollectionAssert.AreEqual(new[] { ResearchScreenSide.Up, ResearchScreenSide.Up }, started);
            Assert.AreEqual(O.Layout(target), turn.Layout, "끝 배치 = Layout(정반대)");

            turn.Tick(ResearchScreenTurn.OppositeStepSeconds * 0.5f);
            Assert.IsTrue(turn.Turning, "0.45초 × 2 = 이웃 한 칸 (0.55초)보다 김");
            turn.Tick(ResearchScreenTurn.OppositeStepSeconds * 0.5f + 1e-3f);
            Assert.IsFalse(turn.Turning);
            Assert.AreEqual(target, turn.Layout.Center);
            Assert.Less(Quaternion.Angle(ResearchScreenRotation.For(O.Layout(target)), turn.Rotation), AngleTolerance, "끝 회전 = 정반대 배치의 회전");

            // 다음 이웃 한 칸은 다시 0.55초
            Assert.IsTrue(turn.Press(ResearchScreenSide.Right));
            Assert.AreEqual(ResearchScreenTurn.Seconds, turn.StepSeconds, Eps);
        }

        [Test]
        public void Turn_PressToward_NeighborOneStep_OppositeTwo_CurrentNothing()
        {
            var start = O.Layout(ResearchCategory.Production);
            var turn = new ResearchScreenTurn(O, start);
            Assert.IsFalse(turn.PressToward(ResearchCategory.Production), "지금 분야 = 그대로");
            Assert.IsFalse(turn.PressToward(ResearchCategory.Automation), "정팔면체 밖 분야");
            Assert.IsFalse(turn.Turning);

            Assert.IsTrue(turn.PressToward(start.Left), "이웃 = 한 칸");
            Assert.AreEqual(ResearchScreenSide.Left, turn.LastSide);
            Assert.AreEqual(ResearchScreenTurn.Seconds, turn.StepSeconds, Eps);
            Assert.IsNull(turn.Queued);
            var arriving = turn.Layout;
            Assert.IsFalse(turn.PressToward(O.Opposite(arriving.Center)), "돌고 있을 때 정반대 = 받지 않음 (도착할 배치 기준)");
            Assert.IsTrue(turn.PressToward(arriving.Up), "돌고 있을 때 도착할 배치의 이웃 = 하나 쌓음");
            Assert.AreEqual(ResearchScreenSide.Up, turn.Queued);
            turn.Finish(); // 쌓인 것 버림

            var here = turn.Layout;
            Assert.IsTrue(turn.PressToward(O.Opposite(here.Center)), "정반대 = 두 칸");
            Assert.AreEqual(ResearchScreenTurn.OppositeStepSeconds, turn.StepSeconds, Eps);
            Assert.IsTrue(turn.Queued.HasValue);
            turn.Tick(10f);
            turn.Tick(10f);
            Assert.IsFalse(turn.Turning);
            Assert.AreEqual(O.Opposite(here.Center), turn.Layout.Center);
        }

        // ---------------- 모서리 = 다리 ----------------

        [Test]
        public void Edges_HoloEdges_TwelveNeighborPairs()
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            ResearchOctaView.FillMesh(O, points, triangles);
            Assert.AreEqual(6, points.Count, "꼭짓점 6");
            Assert.AreEqual(8 * 3, triangles.Count, "면 8");
            for (int i = 0; i < O.Fields.Count; i++)
                Assert.AreEqual((Vector3)O.Direction(O.Fields[i]) * ResearchOctaView.Radius, points[i], O.Fields[i].ToString());

            var edges = ResearchOctaView.Edges(O);
            Assert.AreEqual(12, edges.Count, "HoloEdges로 뽑은 모서리 12");
            var seen = new HashSet<(ResearchCategory, ResearchCategory)>();
            foreach (var (a, b, from, to) in edges)
            {
                Assert.IsTrue(O.AreNeighbors(a, b), $"{a} · {b} = 이웃 쌍 (정반대 쌍은 모서리가 아님)");
                Assert.IsTrue(seen.Add(a < b ? (a, b) : (b, a)), $"{a} · {b} 한 번만");
                Assert.AreEqual(ResearchOctaView.Vertex(O, a), from);
                Assert.AreEqual(ResearchOctaView.Vertex(O, b), to);
            }
            Assert.AreEqual(O.NeighborPairs.Count, seen.Count, "다리 자리 12와 같음");
        }

        [Test]
        public void EdgeStage_FromBridges_EmptyNoneFirstSecond_BrightnessSteps()
        {
            var bridges = BridgeResearchSetup.CreateInMemory(); // 메뉴가 굽는 것과 같은 7개 (저장하지 않음)
            try
            {
                BridgeResearchData Find(string file)
                {
                    foreach (var b in bridges)
                        if (b.name == file)
                            return b;
                    Assert.Fail(file);
                    return null;
                }
                var mining = Find("BR_RemoteMining"); // 건설 × 생산
                var heat = Find("BR_HeatRecovery");   // 생산 × 에너지
                var stages = new Dictionary<BridgeResearchData, int> { { mining, 1 }, { heat, 2 } };
                int StageOf(BridgeResearchData b) => stages.TryGetValue(b, out int s) ? s : 0;

                var count = new Dictionary<OctaEdgeStage, int>();
                foreach (var (a, b, _, _) in ResearchOctaView.Edges(O))
                {
                    var stage = ResearchOctaView.EdgeStage(bridges, StageOf, a, b);
                    count[stage] = (count.TryGetValue(stage, out int n) ? n : 0) + 1;
                    Assert.AreEqual(stage, ResearchOctaView.EdgeStage(bridges, StageOf, b, a), "쌍 순서와 상관없음");
                }
                Assert.AreEqual(5, count[OctaEdgeStage.Empty], "빈자리 5 (다리 없는 쌍)");
                Assert.AreEqual(5, count[OctaEdgeStage.None], "다리 7 가운데 아직 5");
                Assert.AreEqual(1, count[OctaEdgeStage.First]);
                Assert.AreEqual(1, count[OctaEdgeStage.Second]);
                Assert.AreEqual(OctaEdgeStage.First, ResearchOctaView.EdgeStage(bridges, StageOf, ResearchCategory.Construction, ResearchCategory.Production), "원거리 채굴 1차 = 중간");
                Assert.AreEqual(OctaEdgeStage.Second, ResearchOctaView.EdgeStage(bridges, StageOf, ResearchCategory.Energy, ResearchCategory.Production), "열 회수 2차 = 밝음");
                Assert.AreEqual(OctaEdgeStage.Empty, ResearchOctaView.EdgeStage((StationSimulation)null, ResearchCategory.Construction, ResearchCategory.Production), "확장 연구가 없는 판 = 빈자리");
                Assert.AreEqual(OctaEdgeStage.Empty, ResearchOctaView.EdgeStage(null, StageOf, ResearchCategory.Construction, ResearchCategory.Production));
            }
            finally
            {
                foreach (var b in bridges)
                    if (b != null)
                        Object.DestroyImmediate(b);
            }

            // 밝기 · 굵기: 빈자리 < 아직 < 1차 (중간) < 2차 (밝음), 이웃 단계끼리 15 % 넘게 (색약 — 흑백으로도)
            var order = new[] { OctaEdgeStage.Empty, OctaEdgeStage.None, OctaEdgeStage.First, OctaEdgeStage.Second };
            for (int i = 0; i + 1 < order.Length; i++)
            {
                Assert.Greater(ResearchOctaView.EdgeBrightness(order[i + 1]) - ResearchOctaView.EdgeBrightness(order[i]), 0.15f, $"{order[i]} → {order[i + 1]} 밝기");
                Assert.Greater(ResearchOctaView.EdgeWidth(order[i + 1]), ResearchOctaView.EdgeWidth(order[i]), $"{order[i]} → {order[i + 1]} 굵기");
            }
            Assert.AreEqual(1f, ResearchOctaView.EdgeBrightness(OctaEdgeStage.Second), Eps, "2차 = 가장 밝음");
            Assert.Less(ResearchOctaView.EdgeBrightness(OctaEdgeStage.None), 0.4f, "아직 = 흐림");
            // 띠 굵기: 거리 × 픽셀 비례 (카메라에서 멀어도 RenderTexture 픽셀 굵기는 같음)
            float w1 = ResearchOctaView.RibbonHalfWidth(4f, ResearchOctaView.Distance);
            Assert.AreEqual(w1 * 2f, ResearchOctaView.RibbonHalfWidth(4f, ResearchOctaView.Distance * 2f), 1e-5f);
            Assert.AreEqual(w1 * 2f, ResearchOctaView.RibbonHalfWidth(8f, ResearchOctaView.Distance), 1e-5f);
        }
    }
}
