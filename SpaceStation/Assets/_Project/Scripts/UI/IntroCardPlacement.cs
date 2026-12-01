using UnityEngine;

namespace SpaceStation.UI
{
    /// <summary>
    /// 2026-12-01 새 시스템 안내 카드 자리 (순수 로직): 카드는 화면 가운데 위 (세로 64 %)가 기본인데, 11-29부터 모듈 정보 창이 고른 모듈 옆을 따라다녀
    /// 1인칭에서 나온 직후 (카메라가 그 모듈을 가운데로 잡음) '묶음 선택' 카드가 정보 창의 수리 · 재건축 · 옮기기 단추 위에 겹쳤음 (서사판 세션 알림).
    /// → 피할 창과 겹치면 기본 자리 → 창 위 → 창 아래 → 창 왼쪽 → 창 오른쪽 순서로 겹치지 않는 첫 자리 (모두 겹치면 가장 덜 겹치는 자리).
    /// 모든 자리는 화면 안 띠 (위 HUD · 아래 건설 바를 비운 세로 범위 · 좌우 여백) 안으로 당김. 좌표 = 화면 픽셀 (아래 왼쪽 0).
    /// </summary>
    public static class IntroCardPlacement
    {
        /// <summary>카드 아래 끝이 이보다 위 (화면 높이 비율) — 아래 건설 바 · 탭 · 조작 안내 줄을 비움.</summary>
        public const float BottomBand = 0.22f;
        /// <summary>카드 위 끝이 이보다 아래 (화면 높이 비율) — 위 등급 배너 · 시간 · 자원 창 줄을 비움.</summary>
        public const float TopBand = 0.84f;
        /// <summary>피할 창과 카드 사이 틈 (화면 높이 비율).</summary>
        public const float Gap = 0.015f;

        /// <summary>
        /// 카드 가운데 자리 (화면 픽셀). <paramref name="avoid"/>가 비었으면 (너비 0) 기본 자리 그대로.
        /// </summary>
        /// <param name="screen">화면 크기 (픽셀).</param>
        /// <param name="card">카드 크기 (픽셀).</param>
        /// <param name="preferred">기본 자리 (화면 비율, 가운데 기준 — 지금 = 0.5, 0.64).</param>
        /// <param name="avoid">피할 창 (화면 픽셀 사각형).</param>
        public static Vector2 Place(Vector2 screen, Vector2 card, Vector2 preferred, Rect avoid)
        {
            var start = Clamp(new Vector2(preferred.x * screen.x, preferred.y * screen.y), screen, card);
            if (avoid.width <= 0f || avoid.height <= 0f)
                return start;
            float gap = Gap * screen.y;
            var candidates = new[]
            {
                start,
                new Vector2(start.x, avoid.yMax + gap + card.y * 0.5f),   // 창 위
                new Vector2(start.x, avoid.yMin - gap - card.y * 0.5f),   // 창 아래
                new Vector2(avoid.xMin - gap - card.x * 0.5f, start.y),   // 창 왼쪽
                new Vector2(avoid.xMax + gap + card.x * 0.5f, start.y),   // 창 오른쪽
            };
            var best = start;
            float bestOverlap = float.MaxValue;
            foreach (var c in candidates)
            {
                var p = Clamp(c, screen, card);
                float overlap = OverlapArea(RectAt(p, card), avoid);
                if (overlap <= 0f)
                    return p;
                if (overlap < bestOverlap)
                {
                    bestOverlap = overlap;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>가운데 <paramref name="center"/> · 크기 <paramref name="size"/>인 사각형.</summary>
        public static Rect RectAt(Vector2 center, Vector2 size) => new Rect(center - size * 0.5f, size);

        public static bool Overlaps(Vector2 center, Vector2 card, Rect avoid)
            => avoid.width > 0f && avoid.height > 0f && OverlapArea(RectAt(center, card), avoid) > 0f;

        private static float OverlapArea(Rect a, Rect b)
        {
            float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0f && h > 0f ? w * h : 0f;
        }

        /// <summary>카드를 화면 안 띠 안으로 (좌우 = 화면 높이의 2 % 여백, 위아래 = <see cref="BottomBand"/> ~ <see cref="TopBand"/>).</summary>
        private static Vector2 Clamp(Vector2 c, Vector2 screen, Vector2 card)
        {
            float margin = 0.02f * screen.y;
            float minX = margin + card.x * 0.5f, maxX = screen.x - margin - card.x * 0.5f;
            float minY = BottomBand * screen.y + card.y * 0.5f, maxY = TopBand * screen.y - card.y * 0.5f;
            c.x = minX <= maxX ? Mathf.Clamp(c.x, minX, maxX) : screen.x * 0.5f;
            c.y = minY <= maxY ? Mathf.Clamp(c.y, minY, maxY) : screen.y * 0.5f;
            return c;
        }
    }
}
