using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.UI;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>알림 카드 자리 (2026-11-30): 자원 창 아래, 같은 세로 줄의 "위에 올 칸" (서사판 장 카드) 밑으로 이어 붙음 · 쌓이는 장 수.</summary>
    public class HudNoticesTests
    {
        private static readonly Rect Resource = Rect.MinMaxRect(500f, 140f, 940f, 460f); // 가운데 기준, 위가 +y

        [Test]
        public void StackTop_NoAbove_IsResourceBottom()
        {
            Assert.AreEqual(Resource.yMin, HudNotices.StackTop(Resource, new List<Rect>()), 1e-3f);
        }

        [Test]
        public void StackTop_ChapterCardBelowPanel_StacksUnderIt()
        {
            var chapter = Rect.MinMaxRect(510f, -120f, 940f, 132f); // 패널 아래 8 띄고 붙은 장 카드
            Assert.AreEqual(-120f, HudNotices.StackTop(Resource, new List<Rect> { chapter }), 1e-3f, "장 카드 아래 끝부터");
            var otherColumn = Rect.MinMaxRect(-900f, -300f, -500f, 100f); // 왼쪽 다른 줄
            var abovePanel = Rect.MinMaxRect(510f, 470f, 940f, 520f);     // 패널보다 위 (배속 단추 등)
            Assert.AreEqual(Resource.yMin, HudNotices.StackTop(Resource, new List<Rect> { otherColumn, abovePanel }), 1e-3f, "다른 줄 · 패널 위 칸은 셈하지 않음");
        }

        [Test]
        public void Stack_LowTop_ShowsFewerButAlwaysOne()
        {
            var heights = new List<float> { 52f, 52f, 52f };
            Assert.AreEqual(3, NoticeCards.Stack(132f, -300f, heights));
            Assert.AreEqual(1, NoticeCards.Stack(-120f, -200f, heights), "장 카드가 길어 자리가 모자라면 줄어듦");
            Assert.AreEqual(1, NoticeCards.Stack(-180f, -200f, heights), "자리가 없어도 가장 새 것 하나는 늘");
        }
    }
}
