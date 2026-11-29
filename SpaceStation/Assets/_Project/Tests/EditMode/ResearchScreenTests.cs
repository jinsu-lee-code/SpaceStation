using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using SpaceStation.UI;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 연구 화면 ② (docs/DESIGN_research_screen.md 1-2 · 1-3 · 1-9 · 사용자 결정 Q3):
    /// 목표 회전 (모든 배치에서 정규직교 · 가운데 꼭짓점 반대를 봄) · 이웃 한 칸 = 앞이 누른 쪽으로 90° (극에서 옆 · 넘어가기만 굴림이 더해짐) ·
    /// 갔다가 되돌아오면 같은 회전 · 0.55초 smoothstep · 입력 하나만 쌓기 · 정팔면체 모형 카메라 (③) · 마지막 본 분야 글 ·
    /// 열린 동안 일시정지 규칙 (우리가 멈춘 경우에만 되돌림) · 모서리 꺾쇠 (X-레이 지도와 같은 값).
    /// ② 후속 (2026-11-29): 하늘 흔들림 (0에서 시작 · ±3° · ±2° 안 · 느림) · 돌 때 가까운 별 (듬성듬성 · 누른 쪽 반대로 · 0 → 최대 → 0 · 하늘보다 빠름) ·
    /// 열린 동안 조기 경보 배너 자리 (탭 머리 왼쪽 · 왼쪽 이웃 탭 위 · 4:3은 줄임).
    /// </summary>
    public class ResearchScreenTests
    {
        private const float AngleTolerance = 0.05f;
        private const float VectorTolerance = 1e-4f;

        private static ResearchOctahedron O => ResearchOctahedron.Default;

        private static readonly List<GameObject> Created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in Created)
                if (go != null)
                    Object.DestroyImmediate(go);
            Created.Clear();
        }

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

        private static void Near(Vector3 expected, Vector3 actual, string message)
        {
            Assert.Less((expected - actual).magnitude, VectorTolerance, $"{message}: 기대 {expected} · 실제 {actual}");
        }

        // ---------------- 목표 회전 ----------------

        [Test]
        public void TargetRotation_AllLayouts_OrthonormalAndConsistent()
        {
            var layouts = AllLayouts();
            Assert.AreEqual(12, layouts.Count);
            foreach (var layout in layouts)
            {
                var q = ResearchScreenRotation.For(layout);
                Vector3 f = q * Vector3.forward, u = q * Vector3.up, r = q * Vector3.right;
                Assert.AreEqual(1f, f.magnitude, VectorTolerance, layout.ToString());
                Assert.AreEqual(1f, u.magnitude, VectorTolerance, layout.ToString());
                Assert.AreEqual(0f, Vector3.Dot(f, u), VectorTolerance, $"{layout}: 앞 · 위 수직");
                Near(-Dir(layout.Center), f, $"{layout}: 앞 = 가운데 분야 방향의 반대");
                Near(-Dir(layout.Up), u, $"{layout}: 위 = 위 이웃 방향의 반대");
                Near(Dir(layout.Left), r, $"{layout}: 오른쪽 = 왼 이웃 방향 (오른쪽으로 돌면 오른 이웃이 앞)");
                Near(Vector3.Cross(u, f), r, $"{layout}: 오른손 · 왼손이 섞이지 않음 (거울 없음)");
                Assert.AreEqual(ResearchScreenRotation.For(O, layout), q, "기본 정팔면체 = For(layout)");
            }
        }

        [Test]
        public void Step_CameraTurnsTowardPressedSide_Forward90()
        {
            foreach (var layout in AllLayouts())
            {
                var q0 = ResearchScreenRotation.For(layout);
                foreach (var side in ResearchScreenLayout.Sides)
                {
                    var next = O.Step(layout, side);
                    var q1 = ResearchScreenRotation.For(next);
                    string where = $"{layout} → {side} → {next.Center}";
                    Assert.AreEqual(90f, Vector3.Angle(q0 * Vector3.forward, q1 * Vector3.forward), AngleTolerance, $"{where}: 앞은 늘 90°");
                    // 오른쪽 이웃 = 카메라가 오른쪽으로 돎 → 별은 누른 쪽 반대로 흘러감 (2D 층 미끄러짐과 같은 쪽)
                    Near(q0 * ResearchScreenRotation.SideVector(side), q1 * Vector3.forward, $"{where}: 새 앞 = 전 카메라의 누른 쪽");

                    float total = Quaternion.Angle(q0, q1);
                    if (!O.IsPole(layout.Center) || next.Center == layout.Via)
                        Assert.AreEqual(90f, total, AngleTolerance, $"{where}: 가운데 넷끼리 · 넷 → 극 · 극 → 들어온 분야 = 굴림 없이 90°");
                    else if (next.Center == O.Opposite(layout.Via))
                        Assert.AreEqual(180f, total, AngleTolerance, $"{where}: 극 → 넘어가기 = 90° 돌기 + 180° 굴림 (설계 2-1)");
                    else
                        Assert.AreEqual(120f, total, AngleTolerance, $"{where}: 극 → 옆 = 90° 돌기 + 90° 굴림 (설계 2-1)");
                }
            }
        }

        [Test]
        public void StepAndBack_ReturnsToSameRotation()
        {
            foreach (var layout in AllLayouts())
            {
                var q0 = ResearchScreenRotation.For(layout);
                foreach (var side in ResearchScreenLayout.Sides)
                {
                    var next = O.Step(layout, side);
                    Assert.IsTrue(next.TryFind(layout.Center, out var backSide), $"{layout} → {side}: 온 분야가 이웃에 있음");
                    var back = O.Step(next, backSide);
                    string where = $"{layout} → {side} → {backSide}";
                    Assert.AreEqual(layout.Center, back.Center, where);
                    Near(q0 * Vector3.forward, ResearchScreenRotation.For(back) * Vector3.forward, $"{where}: 같은 분야 = 같은 앞");
                    if (!O.IsPole(layout.Center) || next.Center == layout.Via)
                    {
                        Assert.AreEqual(layout, back, $"{where}: 제자리");
                        Assert.Less(Quaternion.Angle(q0, ResearchScreenRotation.For(back)), AngleTolerance, $"{where}: 같은 회전");
                        Assert.AreEqual(ResearchScreenRotation.Reverse(side), backSide, $"{where}: 되돌아오는 키 = 반대쪽 키");
                    }
                    else
                    {
                        // 극에서 옆 · 넘어가기로 나갔다 오면 들어온 분야가 바뀌어 화면만 굴러 있음 (설계 2-1 "어딘가에서는 돈다")
                        float roll = Quaternion.Angle(q0, ResearchScreenRotation.For(back));
                        Assert.IsTrue(Mathf.Abs(roll - 90f) < AngleTolerance || Mathf.Abs(roll - 180f) < AngleTolerance, $"{where}: 굴림 {roll}");
                    }
                }
            }
        }

        [Test]
        public void RingMoves_LeftRightUpDown_ReverseCleanly()
        {
            foreach (var c in O.Ring)
            {
                var start = O.Layout(c);
                foreach (var side in ResearchScreenLayout.Sides)
                {
                    var back = O.Step(O.Step(start, side), ResearchScreenRotation.Reverse(side));
                    Assert.AreEqual(start, back, $"{c}: {side} 뒤 반대쪽 = 제자리");
                    Assert.Less(Quaternion.Angle(ResearchScreenRotation.For(start), ResearchScreenRotation.For(back)), AngleTolerance);
                }
            }
        }

        // ---------------- 옮기기 (0.55초 · smoothstep · 쌓기) ----------------

        [Test]
        public void Turn_Smoothstep_ForwardFollowsGreatCircle()
        {
            var start = O.Layout(ResearchCategory.Production);
            var turn = new ResearchScreenTurn(O, start);
            var q0 = turn.Rotation;
            Assert.IsFalse(turn.Turning);
            Assert.IsTrue(turn.Press(ResearchScreenSide.Right));
            Assert.IsTrue(turn.Turning);
            Assert.AreEqual(start.Right, turn.Layout.Center, "도착할 배치 = 오른 이웃");
            Assert.AreEqual(start, turn.Previous);
            Assert.AreEqual(ResearchScreenSide.Right, turn.LastSide);

            turn.Tick(ResearchScreenTurn.Seconds * 0.25f);
            Assert.AreEqual(0.15625f, turn.Eased, 1e-4f, "smoothstep(0.25)");
            turn.Tick(ResearchScreenTurn.Seconds * 0.25f);
            var q1 = ResearchScreenRotation.For(turn.Layout);
            Assert.AreEqual(45f, Vector3.Angle(q0 * Vector3.forward, turn.Rotation * Vector3.forward), 0.1f, "반쯤 = 45°");
            Assert.AreEqual(45f, Vector3.Angle(q1 * Vector3.forward, turn.Rotation * Vector3.forward), 0.1f);
            turn.Tick(ResearchScreenTurn.Seconds * 0.5f + 1e-3f);
            Assert.IsFalse(turn.Turning);
            Assert.Less(Quaternion.Angle(q1, turn.Rotation), AngleTolerance, "끝 = 목표 회전");
        }

        [Test]
        public void Turn_FromPoleToSide_RollsWhileForwardStaysOnGreatCircle()
        {
            var start = O.Layout(ResearchCategory.Construction, ResearchCategory.Production);
            var turn = new ResearchScreenTurn(O, start);
            var q0 = turn.Rotation;
            turn.Press(ResearchScreenSide.Right);
            var q1 = ResearchScreenRotation.For(turn.Layout);
            Assert.AreEqual(120f, Quaternion.Angle(q0, q1), AngleTolerance, "극 → 옆 = 돌기 + 굴림");
            turn.Tick(ResearchScreenTurn.Seconds * 0.5f);
            Vector3 f = turn.Rotation * Vector3.forward;
            Assert.AreEqual(45f, Vector3.Angle(q0 * Vector3.forward, f), 0.1f, "앞은 휘지 않고 대원 위 반쯤");
            Assert.AreEqual(45f, Vector3.Angle(q1 * Vector3.forward, f), 0.1f);
            Assert.AreEqual(0f, Vector3.Dot(f, Vector3.Cross(q0 * Vector3.forward, q1 * Vector3.forward).normalized), 1e-3f, "앞이 두 앞이 이루는 면 안");
            turn.Tick(ResearchScreenTurn.Seconds);
            Assert.Less(Quaternion.Angle(q1, turn.Rotation), AngleTolerance, "끝 = 굴림까지 맞음");
        }

        [Test]
        public void Turn_QueuesOnlyOnePress()
        {
            var start = O.Layout(ResearchCategory.Production);
            var turn = new ResearchScreenTurn(O, start);
            Assert.IsTrue(turn.Press(ResearchScreenSide.Right));
            turn.Tick(ResearchScreenTurn.Seconds * 0.3f);
            Assert.IsTrue(turn.Press(ResearchScreenSide.Up), "돌고 있는 동안 하나는 쌓음");
            Assert.AreEqual(ResearchScreenSide.Up, turn.Queued);
            Assert.IsFalse(turn.Press(ResearchScreenSide.Left), "둘째는 버림");

            var started = new List<ResearchScreenSide>();
            turn.Started += (from, to, side) => started.Add(side);
            turn.Tick(ResearchScreenTurn.Seconds); // 첫 회전 끝 → 쌓인 것 시작
            Assert.IsTrue(turn.Turning);
            Assert.IsNull(turn.Queued);
            CollectionAssert.AreEqual(new[] { ResearchScreenSide.Up }, started);
            var expected = O.Step(O.Step(start, ResearchScreenSide.Right), ResearchScreenSide.Up);
            Assert.AreEqual(expected, turn.Layout);
            turn.Tick(ResearchScreenTurn.Seconds);
            Assert.IsFalse(turn.Turning);
            Assert.Less(Quaternion.Angle(ResearchScreenRotation.For(expected), turn.Rotation), AngleTolerance);
        }

        [Test]
        public void Turn_FinishAndReset_Snap()
        {
            var start = O.Layout(ResearchCategory.Energy);
            var turn = new ResearchScreenTurn(O, start);
            turn.Press(ResearchScreenSide.Down);
            turn.Press(ResearchScreenSide.Left);
            turn.Finish();
            Assert.IsFalse(turn.Turning);
            Assert.IsNull(turn.Queued, "닫을 때 쌓인 입력은 버림");
            Assert.Less(Quaternion.Angle(ResearchScreenRotation.For(turn.Layout), turn.Rotation), AngleTolerance);
            Assert.AreEqual(ResearchCategory.Maintenance, turn.Layout.Center);

            turn.Reset(start);
            Assert.AreEqual(start, turn.Layout);
            Assert.Less(Quaternion.Angle(ResearchScreenRotation.For(start), turn.Rotation), AngleTolerance);
            turn.Tick(10f);
            Assert.AreEqual(start, turn.Layout, "누르지 않으면 그대로");
        }

        // ---------------- ③ 정팔면체 모형 카메라 ----------------

        [Test]
        public void ModelView_SeesCenterVertex_UpNeighborUp_RightNeighborRight()
        {
            foreach (var layout in AllLayouts())
            {
                var m = ResearchScreenRotation.ModelView(ResearchScreenRotation.For(layout));
                Near(-Dir(layout.Center), m * Vector3.forward, $"{layout}: 카메라 = 가운데 꼭짓점 쪽에서 모형을 봄");
                Near(Dir(layout.Up), m * Vector3.up, $"{layout}: 위 이웃이 화면 위");
                Near(Dir(layout.Right), m * Vector3.right, $"{layout}: 오른 이웃이 화면 오른쪽");
            }
        }

        // ---------------- 마지막 본 분야 (PlayerPrefs research.view) ----------------

        [Test]
        public void ViewText_RoundTrip_AndFallbacks()
        {
            foreach (var layout in AllLayouts())
                Assert.AreEqual(layout, ResearchScreenRotation.ParseView(ResearchScreenRotation.ViewText(layout), O), ResearchScreenRotation.ViewText(layout));
            var production = O.Layout(ResearchCategory.Production);
            Assert.AreEqual(production, ResearchScreenRotation.ParseView(null, O), "처음 = 생산");
            Assert.AreEqual(production, ResearchScreenRotation.ParseView("", O));
            Assert.AreEqual(production, ResearchScreenRotation.ParseView("Automation", O), "자동화는 정팔면체 밖");
            Assert.AreEqual(production, ResearchScreenRotation.ParseView("??", O));
            Assert.AreEqual(production, ResearchScreenRotation.ParseView("99", O), "없는 번호");
            Assert.AreEqual(O.Layout(ResearchCategory.Construction, ResearchCategory.Production),
                ResearchScreenRotation.ParseView("Construction:Maintenance", O), "극에서 들어온 분야가 극이면 첫 분야로");
            Assert.AreEqual("Construction:Habitation", ResearchScreenRotation.ViewText(O.Layout(ResearchCategory.Construction, ResearchCategory.Habitation)));
            Assert.AreEqual("Defense", ResearchScreenRotation.ViewText(O.Layout(ResearchCategory.Defense)));
        }

        // ---------------- 열린 동안 일시정지 (설정 Q3) ----------------

        [Test]
        public void PauseWhileOpen_SettingOff_TimeKeepsFlowing()
        {
            var clock = new TickClock();
            var hold = new PauseWhileOpen();
            hold.Open(clock, pause: false);
            Assert.IsFalse(clock.IsPaused, "기본 = 그대로 흐름");
            Assert.IsFalse(hold.PausedByUs);
            hold.Close();
            Assert.IsFalse(clock.IsPaused);
        }

        [Test]
        public void PauseWhileOpen_PausesAndResumesOnlyWhatItPaused()
        {
            var clock = new TickClock();
            var hold = new PauseWhileOpen();
            hold.Open(clock, pause: true);
            Assert.IsTrue(clock.IsPaused, "열면 멈춤");
            Assert.IsTrue(hold.PausedByUs);
            hold.Open(clock, pause: true); // 두 번 열어도 하나
            hold.Close();
            Assert.IsFalse(clock.IsPaused, "닫으면 원래대로 흐름");
            hold.Close();
            Assert.IsFalse(clock.IsPaused);

            // 이미 멈춰 있었으면 손대지 않음
            clock.SetPaused(true);
            hold.Open(clock, pause: true);
            Assert.IsFalse(hold.PausedByUs);
            hold.Close();
            Assert.IsTrue(clock.IsPaused, "원래 멈춰 있던 것은 그대로");
        }

        [Test]
        public void PauseWhileOpen_UserChangeWhileOpen_IsKept()
        {
            // 사용자가 다시 흐르게 함 → 닫아도 그대로 흐름
            var clock = new TickClock();
            var hold = new PauseWhileOpen();
            hold.Open(clock, pause: true);
            clock.SetPaused(false);
            Assert.IsFalse(hold.PausedByUs);
            hold.Close();
            Assert.IsFalse(clock.IsPaused);

            // 사용자가 풀었다가 다시 멈춤 → 사용자의 멈춤이라 닫아도 그대로 멈춤
            hold.Open(clock, pause: true);
            clock.SetPaused(false);
            clock.SetPaused(true);
            hold.Close();
            Assert.IsTrue(clock.IsPaused);

            // 배속을 바꿈 (멈춘 채) → 되돌리지 않음
            clock.SetPaused(false);
            hold.Open(clock, pause: true);
            clock.SetSpeed(2f);
            hold.Close();
            Assert.IsTrue(clock.IsPaused, "열린 동안 배속을 바꿨으면 되돌리지 않음");
            Assert.AreEqual(2f, clock.Speed);
        }

        [Test]
        public void PauseWhileOpen_LockedClock_NotResumed()
        {
            var clock = new TickClock();
            var hold = new PauseWhileOpen();
            hold.Open(clock, pause: true);
            hold.Close(resume: false); // 결과 화면 등 시계 조작이 잠김
            Assert.IsTrue(clock.IsPaused);
            Assert.IsFalse(hold.PausedByUs);
            clock.SetPaused(false);
            hold.Open(clock, pause: true); // 닫은 뒤 다시 쓸 수 있음
            Assert.IsTrue(clock.IsPaused);
            hold.Close();
            Assert.IsFalse(clock.IsPaused);
            hold.Open(null, pause: true); // 시계 없음 = 아무 일 없음
            hold.Close();
        }

        // ---------------- 모서리 꺾쇠 (X-레이 지도 · 연구 화면 공용) ----------------

        [Test]
        public void CornerBrackets_SameShapeAsXRayMapBorder()
        {
            var go = new GameObject("BracketTest", typeof(RectTransform));
            Created.Add(go);
            var rt = (RectTransform)go.transform;

            HoloUi.CornerBrackets(rt, arm: 22f, thickness: 3f, edge: 1.5f); // X-레이 지도 테두리
            Assert.AreEqual(12, rt.childCount, "네 변 + 꺾쇠 8");
            for (int i = 0; i < 4; i++)
            {
                var edge = (RectTransform)rt.GetChild(i);
                Assert.AreEqual(1.5f, Mathf.Max(edge.sizeDelta.x, edge.sizeDelta.y), 1e-4f, "변 두께 1.5");
                Assert.AreEqual(0f, Mathf.Min(edge.sizeDelta.x, edge.sizeDelta.y), 1e-4f, "변은 늘어남 (앵커)");
            }
            for (int i = 4; i < 12; i++)
            {
                var arm = (RectTransform)rt.GetChild(i);
                Assert.AreEqual(22f, Mathf.Max(arm.sizeDelta.x, arm.sizeDelta.y), 1e-4f, "꺾쇠 팔 22");
                Assert.AreEqual(3f, Mathf.Min(arm.sizeDelta.x, arm.sizeDelta.y), 1e-4f, "꺾쇠 두께 3");
                Assert.AreEqual(arm.anchorMin, arm.anchorMax, "모서리에 붙음");
                Assert.AreEqual(arm.anchorMin, arm.pivot);
            }

            var go2 = new GameObject("BracketTest2", typeof(RectTransform));
            Created.Add(go2);
            HoloUi.CornerBrackets((RectTransform)go2.transform); // 연구 화면 = 꺾쇠만
            Assert.AreEqual(8, go2.transform.childCount);
        }

        // ---------------- ② 후속: 하늘 흔들림 (가만히 있어도 아주 느리게) ----------------

        [Test]
        public void SkyDrift_StartsAtZero_StaysInPlace_Slow()
        {
            Assert.Less(Quaternion.Angle(Quaternion.identity, ResearchSkyBackdrop.Drift(0f)), 1e-3f, "연 순간 = 흔들림 0 (처음 여는 화면의 은하 자리 그대로)");
            float maxYaw = 0f, maxPitch = 0f, maxStep = 0f;
            const float step = 0.25f;
            var previous = ResearchSkyBackdrop.Drift(0f);
            for (float t = step; t <= 1800f; t += step)
            {
                var a = ResearchSkyBackdrop.DriftAngles(t);
                maxPitch = Mathf.Max(maxPitch, Mathf.Abs(a.x));
                maxYaw = Mathf.Max(maxYaw, Mathf.Abs(a.y));
                var q = ResearchSkyBackdrop.Drift(t);
                maxStep = Mathf.Max(maxStep, Quaternion.Angle(previous, q));
                previous = q;
            }
            Assert.LessOrEqual(maxYaw, ResearchSkyBackdrop.DriftYaw + 1e-4f, "좌우 ±3° 안 (30분 동안 쌓여서 멀리 가지 않음)");
            Assert.LessOrEqual(maxPitch, ResearchSkyBackdrop.DriftPitch + 1e-4f, "위아래 ±2° 안");
            Assert.Greater(maxYaw, ResearchSkyBackdrop.DriftYaw * 0.5f, "좌우로 실제로 떠돎");
            Assert.Greater(maxPitch, ResearchSkyBackdrop.DriftPitch * 0.5f, "위아래로 실제로 떠돎");
            Assert.Less(maxStep / step, 0.5f, "아주 느리게 (초당 0.5° 미만)");
        }

        // ---------------- ② 후속: 돌 때 가까운 별 한 겹 ----------------

        [Test]
        public void TurnStars_SparseMixedStars_FlowOppositePressed_FadeInOut()
        {
            var stars = ResearchTurnStars.StarField(1129);
            Assert.AreEqual(ResearchTurnStars.StarsPerTile, stars.Count, "듬성듬성 (텍스처 한 장에 12개)");
            float minR = float.MaxValue, maxR = 0f, minB = float.MaxValue, maxB = 0f;
            for (int i = 0; i < stars.Count; i++)
            {
                for (int j = i + 1; j < stars.Count; j++)
                    Assert.GreaterOrEqual(ResearchTurnStars.WrappedDistance(stars[i], stars[j]), ResearchTurnStars.MinSpacing,
                        "별끼리 붙어 모이지 않음 (이어 붙는 경계 너머까지 — 작은 점이 빽빽한 무늬 금지)");
                minR = Mathf.Min(minR, stars[i].z);
                maxR = Mathf.Max(maxR, stars[i].z);
                minB = Mathf.Min(minB, stars[i].w);
                maxB = Mathf.Max(maxB, stars[i].w);
            }
            Assert.Greater(maxR - minR, 0.3f, "크기 섞음");
            Assert.Greater(maxB - minB, 0.25f, "밝기 섞음");
            CollectionAssert.AreEqual(stars, ResearchTurnStars.StarField(1129), "같은 seed = 같은 별");

            Assert.AreEqual(Vector2.left, ResearchTurnStars.ScreenFlow(ResearchScreenSide.Right), "오른쪽 이웃 = 별은 왼쪽으로 (누른 쪽 반대)");
            Assert.AreEqual(Vector2.right, ResearchTurnStars.ScreenFlow(ResearchScreenSide.Left));
            Assert.AreEqual(Vector2.down, ResearchTurnStars.ScreenFlow(ResearchScreenSide.Up), "위 이웃 = 아래로");
            Assert.AreEqual(Vector2.up, ResearchTurnStars.ScreenFlow(ResearchScreenSide.Down));

            Assert.AreEqual(0f, ResearchTurnStars.Envelope(0f), 1e-5f, "돌기 시작 = 안 보임");
            Assert.AreEqual(0f, ResearchTurnStars.Envelope(1f), 1e-5f, "다 돌면 = 안 보임");
            Assert.AreEqual(ResearchTurnStars.MaxAlpha, ResearchTurnStars.Envelope(0.5f), 1e-5f, "가운데 = 가장 밝음");

            // 하늘보다 빠르게: 하늘 가운데가 90° 도는 거리 (세로 시야 60°, 1080 기준 약 1470)보다 멀리
            float skyCenter = 540f / Mathf.Tan(30f * Mathf.Deg2Rad) * Mathf.PI * 0.5f;
            Assert.Greater(ResearchTurnStars.Travel(1080f, 60f), skyCenter * 1.2f);
        }

        // ---------------- ② 후속: 조기 경보 배너 자리 (연구 화면이 열린 동안) ----------------

        [Test]
        public void EarlyWarningBanners_WhileResearchOpen_LeftOfTabs_AboveLeftNeighbor()
        {
            foreach (var (w, h) in new[] { (1920f, 1080f), (1440f, 1080f), (2560f, 1080f) })
            {
                ResearchScreen.NoticeColumn(w, out float left, out float right, out float top);
                EarlyWarningView.ResearchFit(w, out float s, out var o);
                string at = $"{w}×{h}";
                Assert.LessOrEqual(right, ResearchScreen.TabHeadLeft - 1f, at + ": 칸은 탭 머리 왼쪽");
                Assert.GreaterOrEqual(left, -w * 0.5f + 36f, at + ": 모서리 꺾쇠 안");

                // 묶음 기준점 = 캔버스 위 가운데: 배너 자리 = o + 원래 자리 × s
                float warnTop = o.y + EarlyWarningView.BannerTop * s;
                float showerBottom = o.y + (EarlyWarningView.ShowerTop - EarlyWarningView.BannerHeight) * s;
                Assert.AreEqual(top, warnTop, 1e-3f, at + ": 경보 배너 위 끝 = 탭 머리 위 끝 (경고 카드 줄 아래)");
                Assert.Greater(showerBottom, ResearchScreen.LeftNeighborTop(h), at + ": 유성우 배너는 왼쪽 이웃 탭보다 위에서 끝남");
                foreach (float width in new[] { EarlyWarningView.BannerWidth, EarlyWarningView.ShowerWidth })
                {
                    Assert.GreaterOrEqual(o.x - width * 0.5f * s, left - 1e-3f, at + ": 배너 왼쪽 끝이 칸 안");
                    Assert.LessOrEqual(o.x + width * 0.5f * s, right + 1e-3f, at + ": 배너 오른쪽 끝이 탭 머리 · 위 이웃 탭에 닿지 않음");
                }
                if (w >= 1920f)
                    Assert.AreEqual(1f, s, 1e-5f, at + ": 16:9 이상은 줄이지 않음");
                else
                    Assert.Less(s, 1f, at + ": 4:3은 칸에 맞게 줄임");
            }
        }
    }
}
