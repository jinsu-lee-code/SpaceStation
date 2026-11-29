using System.Collections.Generic;
using SpaceStation.Simulation;
using UnityEngine;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ③ 자리 계산 (docs/DESIGN_research_screen.md 1-1 · ③ 모양 결정 "A 줄기와 가지"). 순수 계산 (시험: ResearchTreeTests).
    /// 좌표 = 연구 화면 (캔버스) 가운데 기준, 위 = +y, 캔버스 단위.
    /// - 줄기: 가운데 세로 Lv.1 (아래) → Lv.8 (위), 육각 노드 높이 <see cref="BaseNode"/>, 간격 = 화면 높이에 맞춰 최대 <see cref="MaxSpacing"/>
    ///   (1920 × 1080에서 약 77.7). 더 좁아 <see cref="MinSpacing"/>도 안 되면 (UI 크기 130 % 등) 줄기 전체를 줄임 (<see cref="Scale"/>)
    /// - 이웃 노드 넷: 위 = 탭 머리 아래, 아래 = 화면 아래 끝, 왼 · 오른 = 화면 끝에서 <see cref="SideInset"/> · 줄기 가운데 높이.
    ///   위 · 아래 이웃의 이름은 노드 오른쪽 (세로 자리가 모자라서), 왼 · 오른 이웃의 이름은 노드 아래
    /// - 줄기 끝 ↔ 이웃 노드 = 점선 (가운데 <see cref="BridgeGap"/>는 ⑥ 다리 마름모 자리로 비움, <see cref="BridgeSlot"/>)
    /// - 줄기 오른쪽 (④ 레시피 가지) · 왼쪽 (⑧ 연계 가지)은 비워 둠 — 나중 단계는 <see cref="Level"/>로 그 줄 높이를 읽음
    /// - 카드 (<see cref="PlaceCard"/>): 노드 옆 (오른쪽 먼저), 화면 끝 · 피할 칸 (탭 머리 · 경보 배너 칸 · 이웃 노드 · 자원 창 · Esc · 안내 줄)과 안 겹치게 위아래로 비킴
    /// </summary>
    public readonly struct ResearchTreeLayout
    {
        public const int Levels = ResearchTreeModel.Levels;
        /// <summary>육각 노드 높이 (꼭짓점 사이, 줄이기 전).</summary>
        public const float BaseNode = 56f;
        public const float MaxSpacing = 78f;
        public const float MinSpacing = 64f;
        /// <summary>줄기 끝 ↔ 위 · 아래 이웃 노드 사이 (다리 마름모 자리 포함, 최소 · 최대).</summary>
        public const float MinGap = 52f, MaxGap = 90f;
        public const float NeighborRadius = 30f;
        /// <summary>위 이웃 노드 위 끝 = 캔버스 위 끝에서 (탭 머리 · 고른 탭 밑줄 아래).</summary>
        public const float UpNodeTop = 236f;
        /// <summary>아래 이웃 노드 아래 끝 = 캔버스 아래 끝에서.</summary>
        public const float DownNodeBottom = 20f;
        /// <summary>왼 · 오른 이웃 노드 가운데 = 화면 끝에서 (이름 칸이 화면 안에 들어가게).</summary>
        public const float SideInset = 120f;
        /// <summary>이웃 이름 칸 (위 · 아래 = 노드 오른쪽, 왼 · 오른 = 노드 아래).</summary>
        public static readonly Vector2 SideLabel = new Vector2(170f, 44f), BelowLabel = new Vector2(180f, 44f);
        public const float LabelGap = 8f;
        /// <summary>연결 점선 가운데 빈자리 길이 (⑥ 다리 마름모).</summary>
        public const float BridgeGap = 36f;
        /// <summary>카드 ↔ 노드 사이 (오른쪽 = 비용 칩 위로 덮어도 됨, 왼쪽 = Lv 글을 가리지 않게).</summary>
        public const float CardGapRight = 20f, CardGapLeft = 60f;
        public const float Margin = 16f;

        // 화면 위 다른 칸 (ResearchScreen과 같은 값)
        public const float TabsTop = 176f, TabHeight = 44f, TabMark = 8f;
        public static readonly Vector2 EscSize = new Vector2(170f, 48f), EscInset = new Vector2(48f, 40f);
        public static readonly Vector2 HintSize = new Vector2(620f, 30f), HintInset = new Vector2(44f, 30f);
        /// <summary>자원 창 (HUD, 오른쪽 위): 자리 (-16, -76) · 너비 440, 높이는 줄 수에 따라 — 시험 · 미리 계산용 어림값.</summary>
        public static readonly Vector2 ResourceInset = new Vector2(16f, 76f);
        public const float ResourceWidth = 440f, ResourceNominalHeight = 420f;

        public Vector2 Canvas { get; }
        /// <summary>줄기 배율 (1 = 노드 56 · 간격 78 한계 안).</summary>
        public float Scale { get; }
        /// <summary>줄기 노드 간격 (가운데 사이).</summary>
        public float Spacing { get; }
        /// <summary>줄기 끝 ↔ 위 · 아래 이웃 노드 (끝과 끝 사이).</summary>
        public float Gap { get; }
        public float Lv1Y { get; }
        public float UpY { get; }
        public float DownY { get; }
        public float SideX { get; }

        public float NodeHeight => BaseNode * Scale;
        /// <summary>육각 노드 가로 반 (꼭짓점이 위아래인 육각형 = 높이 × √3 / 4).</summary>
        public float NodeHalfWidth => NodeHeight * 0.4330127f;
        /// <summary>줄기 가운데 높이 (Lv.4와 Lv.5 사이) = 왼 · 오른 이웃 노드 높이.</summary>
        public float MidY => Lv1Y + (Levels - 1) * Spacing * 0.5f;
        public float Top => Canvas.y * 0.5f;
        public float Bottom => -Canvas.y * 0.5f;

        private ResearchTreeLayout(Vector2 canvas, float scale, float spacing, float gap, float lv1Y, float upY, float downY, float sideX)
        {
            Canvas = canvas;
            Scale = scale;
            Spacing = spacing;
            Gap = gap;
            Lv1Y = lv1Y;
            UpY = upY;
            DownY = downY;
            SideX = sideX;
        }

        /// <summary>캔버스 크기 (연구 화면 rect)에 맞춘 자리.</summary>
        public static ResearchTreeLayout Compute(Vector2 canvas)
        {
            float top = canvas.y * 0.5f, bottom = -canvas.y * 0.5f, r = NeighborRadius;
            float regionTop = top - UpNodeTop - 2f * r;        // 위 이웃 노드 아래 끝
            float regionBottom = bottom + DownNodeBottom + 2f * r; // 아래 이웃 노드 위 끝
            float room = Mathf.Max(1f, regionTop - regionBottom);
            float scale = 1f;
            float spacing = (room - BaseNode - 2f * MinGap) / (Levels - 1);
            if (spacing >= MinSpacing)
                spacing = Mathf.Min(spacing, MaxSpacing);
            else
            {
                scale = Mathf.Clamp(room / ((Levels - 1) * MinSpacing + BaseNode + 2f * MinGap), 0.4f, 1f);
                spacing = MinSpacing * scale;
            }
            float stem = (Levels - 1) * spacing + BaseNode * scale;
            float gap = Mathf.Min(MaxGap * scale, Mathf.Max(MinGap * scale, (room - stem) * 0.5f));
            float spare = Mathf.Max(0f, room - stem - 2f * gap) * 0.5f; // 간격 한계에 닿으면 무리 전체를 가운데로
            float upY = regionTop + r - spare;
            float lv8 = upY - r - gap - BaseNode * scale * 0.5f;
            float lv1 = lv8 - (Levels - 1) * spacing;
            float downY = lv1 - BaseNode * scale * 0.5f - gap - r;
            float sideX = canvas.x * 0.5f - SideInset;
            return new ResearchTreeLayout(canvas, scale, spacing, gap, lv1, upY, downY, sideX);
        }

        /// <summary>줄기 노드 가운데 (1 ~ 8).</summary>
        public Vector2 Level(int level) => new Vector2(0f, Lv1Y + (Mathf.Clamp(level, 1, Levels) - 1) * Spacing);

        /// <summary>이웃 노드 가운데 (오른쪽은 자원 창을 피하기 전 자리 — <see cref="RightNeighborY"/>).</summary>
        public Vector2 Neighbor(ResearchScreenSide side)
        {
            switch (side)
            {
                case ResearchScreenSide.Up: return new Vector2(0f, UpY);
                case ResearchScreenSide.Down: return new Vector2(0f, DownY);
                case ResearchScreenSide.Left: return new Vector2(-SideX, MidY);
                default: return new Vector2(SideX, MidY);
            }
        }

        /// <summary>이름 칸이 노드 오른쪽 (위 · 아래) 인지, 아래 (왼 · 오른) 인지.</summary>
        public static bool LabelBeside(ResearchScreenSide side) => side == ResearchScreenSide.Up || side == ResearchScreenSide.Down;

        /// <summary>이웃 이름 칸 가운데 (노드 가운데 기준 오프셋).</summary>
        public static Vector2 LabelOffset(ResearchScreenSide side)
            => LabelBeside(side)
                ? new Vector2(NeighborRadius + LabelGap + SideLabel.x * 0.5f, 0f)
                : new Vector2(0f, -(NeighborRadius + 2f + BelowLabel.y * 0.5f));

        /// <summary>이웃 노드 + 이름 칸을 덮는 상자 (노드 가운데 = center).</summary>
        public static Rect NeighborRect(ResearchScreenSide side, Vector2 center)
        {
            float r = NeighborRadius;
            var node = new Rect(center.x - r, center.y - r, 2f * r, 2f * r);
            var size = LabelBeside(side) ? SideLabel : BelowLabel;
            var lc = center + LabelOffset(side);
            return Union(node, new Rect(lc.x - size.x * 0.5f, lc.y - size.y * 0.5f, size.x, size.y));
        }

        public Rect NeighborRect(ResearchScreenSide side) => NeighborRect(side, Neighbor(side));

        /// <summary>줄기 끝 (또는 줄기 가운데) → 이웃 노드 가장자리 연결선 (오른쪽은 rightY 자리로).</summary>
        public void NeighborLink(ResearchScreenSide side, float rightY, out Vector2 from, out Vector2 to)
        {
            float half = NodeHeight * 0.5f, r = NeighborRadius;
            switch (side)
            {
                case ResearchScreenSide.Up:
                    from = Level(Levels) + new Vector2(0f, half);
                    to = new Vector2(0f, UpY - r);
                    return;
                case ResearchScreenSide.Down:
                    from = Level(1) - new Vector2(0f, half);
                    to = new Vector2(0f, DownY + r);
                    return;
                case ResearchScreenSide.Left:
                    from = new Vector2(0f, MidY);
                    to = new Vector2(-SideX + r, MidY);
                    return;
                default:
                    from = new Vector2(0f, MidY);
                    var end = new Vector2(SideX, rightY);
                    to = end - (end - from).normalized * r;
                    return;
            }
        }

        /// <summary>⑥ 다리 마름모가 놓일 자리 = 연결선 가운데.</summary>
        public Vector2 BridgeSlot(ResearchScreenSide side, float rightY)
        {
            NeighborLink(side, rightY, out var a, out var b);
            return (a + b) * 0.5f;
        }

        public Vector2 BridgeSlot(ResearchScreenSide side) => BridgeSlot(side, MidY);

        /// <summary>오른쪽 이웃 높이: 자원 창 아래 끝 (캔버스 가운데 기준 y)보다 14 아래로 비킴, 아래 이웃 · Esc 단추보다는 위.</summary>
        public float RightNeighborY(float resourceBottom)
        {
            float r = NeighborRadius;
            float y = Mathf.Min(MidY, resourceBottom - 14f - r);
            return Mathf.Max(y, Bottom + 200f + r);
        }

        /// <summary>줄기 Lv 글 칸 너비 (노드 왼쪽).</summary>
        public const float LvLabelWidth = 44f;

        /// <summary>가운데 분야 이름 글 (아이콘 · 이름 · Lv): 줄기 왼쪽 Lv.1 ~ 2 사이 (⑧ 연계 가지는 Lv.3 줄부터라 비는 자리), 오른쪽 맞춤.</summary>
        public static readonly Vector2 TitleSize = new Vector2(260f, 70f);
        public const float TitleGap = 24f;

        /// <summary>분야 이름 글의 오른쪽 끝 가운데.</summary>
        public Vector2 TitleAnchor => new Vector2(-(NodeHalfWidth + LvLabelWidth + TitleGap), (Level(1).y + Level(2).y) * 0.5f);

        public Rect TitleRect => new Rect(TitleAnchor.x - TitleSize.x, TitleAnchor.y - TitleSize.y * 0.5f, TitleSize.x, TitleSize.y);

        /// <summary>줄기 전체 (노드 + 왼쪽 Lv 글) 상자 — 오른쪽 비용 칩은 카드가 덮어도 됨.</summary>
        public Rect StemRect
        {
            get
            {
                float half = NodeHeight * 0.5f;
                float left = NodeHalfWidth + LvLabelWidth, right = NodeHalfWidth + 4f;
                return new Rect(-left, Lv1Y - half, left + right, (Levels - 1) * Spacing + 2f * half);
            }
        }

        // ---------------- 다른 칸 ----------------

        /// <summary>탭 머리 [연구 | 합성] + 고른 탭 밑줄.</summary>
        public Rect TabHead
        {
            get
            {
                float half = -ResearchScreen.TabHeadLeft;
                return new Rect(-half, Top - TabsTop - TabHeight - TabMark, 2f * half, TabHeight + TabMark);
            }
        }

        /// <summary>열린 동안 조기 경보 배너가 서는 칸 (<see cref="ResearchScreen.NoticeColumn"/>, 아래 끝 = 유성우 배너 아래 끝).</summary>
        public Rect NoticeColumn
        {
            get
            {
                ResearchScreen.NoticeColumn(Canvas.x, out float left, out float right, out float top);
                EarlyWarningView.ResearchFit(Canvas.x, out float s, out var o);
                float bottom = o.y + (EarlyWarningView.ShowerTop - EarlyWarningView.BannerHeight) * s; // 캔버스 위 끝 기준
                return new Rect(left, Top + bottom, right - left, top - bottom);
            }
        }

        public Rect Esc => new Rect(Canvas.x * 0.5f - EscInset.x - EscSize.x, Bottom + EscInset.y, EscSize.x, EscSize.y);

        public Rect Hint => new Rect(-Canvas.x * 0.5f + HintInset.x, Bottom + HintInset.y, HintSize.x, HintSize.y);

        /// <summary>자원 창 어림 자리 (실제 화면은 그 창의 rect를 읽음).</summary>
        public Rect ResourceNominal(float height = ResourceNominalHeight)
            => new Rect(Canvas.x * 0.5f - ResourceInset.x - ResourceWidth, Top - ResourceInset.y - height, ResourceWidth, height);

        /// <summary>카드가 피할 칸 (자원 창 · 고정 카드 등 실행 중에만 아는 것은 extra로). 프레임마다 불러도 할당 없음.</summary>
        public void AvoidRects(List<Rect> list, float rightY, List<Rect> extra = null)
        {
            list.Clear();
            list.Add(TabHead);
            list.Add(NoticeColumn);
            list.Add(Esc);
            list.Add(Hint);
            list.Add(StemRect);
            foreach (var side in ResearchScreenLayout.Sides)
                list.Add(side == ResearchScreenSide.Right ? NeighborRect(side, new Vector2(SideX, rightY)) : NeighborRect(side));
            if (extra != null)
                for (int i = 0; i < extra.Count; i++)
                    list.Add(extra[i]);
        }

        // ---------------- 카드 ----------------

        /// <summary>
        /// 카드 가운데 자리: 노드 옆 (오른쪽 먼저, 왼쪽은 Lv 글을 비켜 조금 더 멀리), 높이는 노드에 맞추고 피할 칸과 겹치면 그 위 · 아래로 비킴 (노드에 가까운 쪽),
        /// 화면 끝 안 (<see cref="Margin"/>). 두 쪽 다 겹치면 덜 겹치는 쪽.
        /// </summary>
        public static Vector2 PlaceCard(Vector2 node, float nodeHalfWidth, Vector2 card, Vector2 canvas, IReadOnlyList<Rect> avoid)
        {
            var best = Vector2.zero;
            float bestScore = float.MaxValue;
            for (int s = 0; s < 2; s++)
            {
                float sign = s == 0 ? 1f : -1f;
                float x = node.x + sign * (nodeHalfWidth + (s == 0 ? CardGapRight : CardGapLeft) + card.x * 0.5f);
                float halfW = canvas.x * 0.5f - Margin - card.x * 0.5f;
                x = Mathf.Clamp(x, -halfW, halfW);
                float y = FitY(x, node.y, card, canvas, avoid, out float overlap);
                float score = Mathf.Abs(y - node.y) + (s == 1 ? 60f : 0f) + overlap * 10f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = new Vector2(x, y);
                }
            }
            return best;
        }

        private static float FitY(float x, float y0, Vector2 card, Vector2 canvas, IReadOnlyList<Rect> avoid, out float overlap)
        {
            float lo = -canvas.y * 0.5f + Margin + card.y * 0.5f, hi = canvas.y * 0.5f - Margin - card.y * 0.5f;
            float y = Mathf.Clamp(y0, lo, Mathf.Max(lo, hi));
            for (int pass = 0; pass < 8; pass++)
            {
                var rect = CardRect(new Vector2(x, y), card);
                int hit = -1;
                for (int i = 0; i < avoid.Count; i++)
                    if (avoid[i].Overlaps(rect))
                    {
                        hit = i;
                        break;
                    }
                if (hit < 0)
                {
                    overlap = 0f;
                    return y;
                }
                var a = avoid[hit];
                float below = a.yMin - 8f - card.y * 0.5f, above = a.yMax + 8f + card.y * 0.5f;
                bool belowOk = below >= lo, aboveOk = above <= hi;
                if (belowOk && (!aboveOk || Mathf.Abs(below - y0) <= Mathf.Abs(above - y0)))
                    y = below;
                else if (aboveOk)
                    y = above;
                else
                    break;
            }
            overlap = 0f;
            var final = CardRect(new Vector2(x, y), card);
            foreach (var a in avoid)
                overlap += Area(Intersect(a, final));
            return y;
        }

        public static Rect CardRect(Vector2 center, Vector2 size) => new Rect(center.x - size.x * 0.5f, center.y - size.y * 0.5f, size.x, size.y);

        public static Rect Union(Rect a, Rect b)
            => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        private static Rect Intersect(Rect a, Rect b)
        {
            float x0 = Mathf.Max(a.xMin, b.xMin), y0 = Mathf.Max(a.yMin, b.yMin), x1 = Mathf.Min(a.xMax, b.xMax), y1 = Mathf.Min(a.yMax, b.yMax);
            return x1 > x0 && y1 > y0 ? Rect.MinMaxRect(x0, y0, x1, y1) : Rect.zero;
        }

        private static float Area(Rect r) => r.width * r.height;
    }
}
