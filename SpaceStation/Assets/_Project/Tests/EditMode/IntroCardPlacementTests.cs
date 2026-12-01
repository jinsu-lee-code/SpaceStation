using NUnit.Framework;
using SpaceStation.UI;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 2026-12-01 새 시스템 안내 카드가 모듈 정보 창을 피함 (<see cref="IntroCardPlacement"/>): 1인칭에서 나온 직후 '묶음 선택' 카드가
    /// 정보 창의 수리 · 재건축 · 옮기기 단추 위에 겹쳤던 것 (서사판 세션 알림, 타이쿤판 3번 슬롯에서 재현한 실제 자리로 시험).
    /// </summary>
    public class IntroCardPlacementTests
    {
        private static readonly Vector2 Screen1080 = new Vector2(1920f, 1080f);
        private static readonly Vector2 Card = new Vector2(680f, 155f);
        private static readonly Vector2 Preferred = new Vector2(0.5f, 0.64f);

        private static void AssertInBand(Vector2 c, Vector2 screen, Vector2 card)
        {
            var r = IntroCardPlacement.RectAt(c, card);
            Assert.GreaterOrEqual(r.yMin, IntroCardPlacement.BottomBand * screen.y - 0.01f, "아래 건설 바 · 안내 줄을 비움");
            Assert.LessOrEqual(r.yMax, IntroCardPlacement.TopBand * screen.y + 0.01f, "위 배너 · 자원 창 줄을 비움");
            Assert.GreaterOrEqual(r.xMin, 0f);
            Assert.LessOrEqual(r.xMax, screen.x);
        }

        [Test]
        public void NoPanel_StaysAtPreferredSpot()
        {
            var c = IntroCardPlacement.Place(Screen1080, Card, Preferred, default);
            Assert.AreEqual(960f, c.x, 0.01f);
            Assert.AreEqual(0.64f * 1080f, c.y, 0.01f);
        }

        [Test]
        public void PanelBesideModuleAfterInterior_CardMovesClear()
        {
            // 3번 슬롯 거주 모듈에서 나온 직후 실제 자리: 정보 창 x 1079 ~ 1439 · y 417 ~ 862, 카드 기본 x 620 ~ 1300 · y 614 ~ 769 (겹침)
            var panel = Rect.MinMaxRect(1079f, 417f, 1439f, 862f);
            Assert.IsTrue(IntroCardPlacement.Overlaps(new Vector2(960f, 0.64f * 1080f), Card, panel), "고치기 전 자리는 겹침");
            var c = IntroCardPlacement.Place(Screen1080, Card, Preferred, panel);
            Assert.IsFalse(IntroCardPlacement.Overlaps(c, Card, panel));
            AssertInBand(c, Screen1080, Card);
        }

        [Test]
        public void PanelFillsMiddleColumn_CardGoesSideways()
        {
            // 창이 띠 위아래를 다 차지 = 위 · 아래로는 못 비킴 → 옆으로
            var panel = Rect.MinMaxRect(820f, 200f, 1180f, 950f);
            var c = IntroCardPlacement.Place(Screen1080, Card, Preferred, panel);
            Assert.IsFalse(IntroCardPlacement.Overlaps(c, Card, panel));
            AssertInBand(c, Screen1080, Card);
        }

        [Test]
        public void NowhereClear_TakesLeastOverlapInsideBand()
        {
            var panel = Rect.MinMaxRect(100f, 100f, 1820f, 1000f);
            var c = IntroCardPlacement.Place(Screen1080, Card, Preferred, panel);
            AssertInBand(c, Screen1080, Card);
        }

        [Test]
        public void FourByThree_StillClear()
        {
            var screen = new Vector2(1440f, 1080f);
            var panel = Rect.MinMaxRect(760f, 417f, 1120f, 862f);
            var c = IntroCardPlacement.Place(screen, Card, Preferred, panel);
            Assert.IsFalse(IntroCardPlacement.Overlaps(c, Card, panel));
            AssertInBand(c, screen, Card);
        }
    }
}
