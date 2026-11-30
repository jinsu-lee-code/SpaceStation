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
    /// - ⑥ 다리 마름모 = 연결선 가운데 <see cref="BridgeSize"/> × 배율 (예약 칸 <see cref="BridgeRect"/> = <see cref="BridgeReserve"/>), 빈 다리 자리의 지나는 레시피 그림 =
    ///   <see cref="CrossNode"/> (위 · 아래 = 마름모 오른쪽, 왼 · 오른 = 선을 따라 이웃 쪽) · 늘 셋 자리를 비켜 둠 (<see cref="CrossRect"/>, 실제 수 = <see cref="CrossFit"/>),
    ///   다리 카드 = <see cref="PlaceBridgeCard"/>
    /// - 줄기 오른쪽 = ④ 레시피 가지, 왼쪽 = ⑧ 연계 가지 (<see cref="FitLinkedRow"/>) — 그 줄 높이 = <see cref="Level"/>
    /// - 카드 (<see cref="PlaceCard"/>): 노드 옆 (오른쪽 먼저), 화면 끝 · 피할 칸 (탭 머리 · 경보 배너 칸 · 이웃 노드 · 자원 창 · Esc · 안내 줄 · 정팔면체 모형 · 연구 칩 줄)과 안 겹치게 위아래로 비킴
    /// - ③-나 정팔면체 모형 (<see cref="OctaRect"/>, 설계 1-1 · 1-5 ⑧): 오른쪽 아래 약 260. 후보 둘 = Esc 왼쪽 (아래 끝 = 화면 아래 + <see cref="OctaBottom"/>) ·
    ///   Esc 위 (오른쪽 끝 = Esc 오른쪽 끝) 가운데 더 크게 들어가는 쪽 (같으면 Esc 왼쪽). 피하는 것 = 탭 머리 · 경보 배너 칸 · Esc · 안내 줄 · 줄기 · 분야 이름 · 칩 줄 ·
    ///   자원 창 (어림) · 이웃 넷 · ⑥ 다리 자리 넷 · 아래 알림 줄 띠 + 줄기 오른쪽 카드 칸 (안 되면 카드 칸만 놓아 줌 — 낮은 화면).
    ///   크기 = 260 × 줄기 배율에서 2씩 줄여 들어가는 가장 큰 것 (최소 150 × 배율), 위에 <see cref="OctaCaption"/> 이름 줄 (마우스 올린 꼭짓점)
    /// - ③-나 연구 칩 줄 (<see cref="ChipRow"/>, 설계 1-1 "연구소 1/2 · 레시피 0/1 · 포인트 3"): 분야 이름 바로 아래, 오른쪽 끝 = 분야 이름 오른쪽 끝
    /// - ④ 레시피 가지 (<see cref="FitRecipeRow"/>, 설계 1-1 · 1-5 ②): 그 레시피가 공개되는 레벨 줄의 줄기 오른쪽, 네모 <see cref="RecipeSize"/> · 한 줄 최대 5.
    ///   넉넉하면 줄기 ↔ 첫 네모 <see cref="RecipeLead"/> · 네모 사이 <see cref="RecipePitch"/>, 모형 · 오른쪽 이웃 · 다리 자리 · 자원 창 · Esc · 알림 줄 띠에 닿으면 사이를 줄임
    ///   (네모 틈 <see cref="RecipeMinGap"/> · 줄기 틈 <see cref="RecipeMinLead"/>까지). 줄기 비용 칩은 그 줄에 네모가 있으면 아래 줄 사이 틈으로 (<see cref="CostChipAnchor"/>).
    ///   카드는 가지 칸을 피함 (화면이 가지 줄 상자를 extra로 넘김), 레시피 카드는 그 줄 오른쪽 끝 다음 또는 줄기 왼쪽 (<see cref="PlaceRecipeCard"/>)
    /// - ④ [합성] 탭 합성 창 (<see cref="SynthesisDock"/>): 탭 머리 · 경보 배너 칸 아래, 알림 줄 띠 위, 자원 창 왼쪽 — 모자라면 줄임
    /// - ⑤ 왼쪽 위 줄 끼움 자리 (<see cref="StackTopRow"/>, 판 전용 줄 — 타이쿤 = 해금 줄): 화면 왼쪽 위 (열린 동안 숨는 [관리] 메뉴 자리), 사건 배너 · 탭 머리 왼쪽에서 끝남.
    ///   펼친 목록이 내려오면 경보 배너 칸이 그 아래로 내려가고 왼쪽 이웃 위에 들어가게 줄어듦 (<see cref="NoticeColumnAt"/>), 카드는 줄 · 목록 · 옮긴 배너 칸을 피함
    /// - ⑧ 연계 가지 (<see cref="FitLinkedRow"/>, 설계 1-1 · 1-5 ③): 그 연구의 줄 레벨 줄의 줄기 왼쪽 (선 시작 = 줄기 Lv 글 왼쪽 끝 <see cref="LinkedStemX"/>), 방패 <see cref="LinkedSize"/> · 한 줄 최대 3,
    ///   줄기 옆부터 바깥 (왼쪽)으로. 넉넉하면 <see cref="LinkedLead"/> · <see cref="LinkedPitch"/>, 피할 칸 (경보 배너가 설 수 있는 곳 전부 <see cref="NoticeReach"/> — ⑤ 펼친 목록 · 내려간 배너 칸 포함 ·
    ///   분야 이름 · 칩 줄 · 이웃 · 다리 자리 · 지나는 레시피 그림 · 안내 줄 · 알림 줄 띠)에 닿으면 사이 → 줄기 틈 순서로 줄이고, 모든 줄이 같은 틈 · 사이 (세로로 줄 맞춤, <see cref="FitLinkedRows"/>).
    ///   피할 칸이 모두 화면 크기에서 정해짐 → 목록을 펼치거나 자원 창이 길어져도 가지는 움직이지 않음. 연계 카드 = <see cref="PlaceLinkedCard"/> (가지 줄 왼쪽 먼저 · 줄기 오른쪽 카드 칸)
    /// - ⑨ 자동화 줄 (<see cref="AutomationRow"/>, 설계 2-5 · 사용자 결정 9 "왼쪽 아래, 늘 보임"): 화살표 칸 넷 + 칸 아래 모듈 그림 + 위 제목 줄. 왼쪽 끝 = 키 안내 왼쪽 끝,
    ///   아래 끝 = 키 안내 위 + <see cref="AutoRowGap"/> (칩 줄 · 분야 이름과 가로로 겹치면 그 위), 위 끝 = 왼쪽 이웃 이름 아래 — 모자라면 줄임 (<see cref="AutomationScale"/>).
    ///   다른 카드 · 연계 가지는 이 줄을 피함, 자동화 칸 카드 = <see cref="PlaceAutomationCard"/> (줄 위 · 줄 오른쪽 분야 이름 위 · 줄기 오른쪽 아래 — 꼭 피할 칸을 안 덮는 첫 곳)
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

        // ③-나 정팔면체 모형 · 연구 칩 줄
        /// <summary>모형 그림 (RawImage) 한 변 (줄기 배율 1일 때 최대) · 가장 작게 · 위 이름 줄 높이 (배율 1 기준).</summary>
        public const float OctaSize = 260f, OctaMinSize = 150f, OctaCaption = 26f;
        /// <summary>Esc 왼쪽에 둘 때: Esc와의 틈 · 아래 끝 (화면 아래에서 — 아래 알림 줄 띠 위). Esc 위에 둘 때: Esc 위 끝과의 틈.</summary>
        public const float OctaGap = 12f, OctaBottom = 64f, OctaAboveEsc = 10f;
        /// <summary>⑥ 다리 마름모 자리 (연결선 가운데) 한 변 — 모형 · 레시피 가지 · 카드가 비켜 둠 (마름모 꼭짓점 사이 <see cref="BridgeSize"/> × 배율 + 틈).</summary>
        public const float BridgeReserve = 44f;
        /// <summary>⑥ 다리 마름모 꼭짓점 사이 (배율 1): 바깥 테 (2차) · 안 마름모 (1차). 1080에서 줄기 끝 ↔ 위 · 아래 이웃 사이 52 안에 들어감.</summary>
        public const float BridgeSize = 40f, BridgeInnerSize = 22f;
        /// <summary>⑥ 빈 다리 자리의 지나는 레시피 그림 (작은 네모 한 변 · 사이 · 마름모 자리와의 틈, 배율 1) · 가장 많이 (설계 Q8 "그림 작게").</summary>
        public const float CrossSize = 20f, CrossGap = 4f;
        public const int MaxCross = ResearchBridgeNode.MaxCross;
        /// <summary>열린 동안 아래 가운데 알림 줄 (상태 표시줄 Message) 띠: 너비 1400 (씬) · 높이 어림 34 · 아래 끝 = <see cref="ResearchScreen.NoticeBottomY"/>.</summary>
        public const float StatusWidth = 1400f, StatusHeight = 34f;
        /// <summary>오른쪽 이웃이 모형 위에 설 때 모형 위 끝과의 틈.</summary>
        public const float OctaNeighborGap = 8f;
        /// <summary>연구 칩 높이 · 칩 사이 · 분야 이름 아래 틈 · 칩 줄 가장 넓게 (경고 아이콘 셋까지 — 자리 계산 · 시험용 어림, 실제는 글 너비).</summary>
        public const float ChipHeight = 28f, ChipGap = 8f, ChipRowGap = 8f, ChipRowMaxWidth = 420f;

        /// <summary>모형을 어디에 두었는지.</summary>
        public enum OctaPlacement
        {
            BesideEsc,
            AboveEsc,
        }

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
        /// <summary>정팔면체 모형 칸 (그림 + 위 이름 줄, 연구 화면 가운데 기준).</summary>
        public Rect OctaRect { get; }
        public OctaPlacement OctaWhere { get; }

        /// <summary>모형 그림 한 변 (= 칸 너비).</summary>
        public float OctaImageSize => OctaRect.width;
        /// <summary>모형 배율 (그림 한 변 / 260) — 꼭짓점 아이콘 · 이름 줄도 함께 줄어듦.</summary>
        public float OctaScale => OctaRect.width / OctaSize;
        /// <summary>모형 그림 가운데.</summary>
        public Vector2 OctaCenter => new Vector2(OctaRect.center.x, OctaRect.yMin + OctaRect.width * 0.5f);
        /// <summary>모형 그림 칸 (이름 줄 뺌).</summary>
        public Rect OctaImage => new Rect(OctaRect.xMin, OctaRect.yMin, OctaRect.width, OctaRect.width);

        public float NodeHeight => BaseNode * Scale;
        /// <summary>육각 노드 가로 반 (꼭짓점이 위아래인 육각형 = 높이 × √3 / 4).</summary>
        public float NodeHalfWidth => NodeHeight * 0.4330127f;
        /// <summary>줄기 가운데 높이 (Lv.4와 Lv.5 사이) = 왼 · 오른 이웃 노드 높이.</summary>
        public float MidY => Lv1Y + (Levels - 1) * Spacing * 0.5f;
        public float Top => Canvas.y * 0.5f;
        public float Bottom => -Canvas.y * 0.5f;

        private ResearchTreeLayout(Vector2 canvas, float scale, float spacing, float gap, float lv1Y, float upY, float downY, float sideX,
            Rect octa = default, OctaPlacement where = OctaPlacement.BesideEsc)
        {
            Canvas = canvas;
            Scale = scale;
            Spacing = spacing;
            Gap = gap;
            Lv1Y = lv1Y;
            UpY = upY;
            DownY = downY;
            SideX = sideX;
            OctaRect = octa;
            OctaWhere = where;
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
            var basic = new ResearchTreeLayout(canvas, scale, spacing, gap, lv1, upY, downY, sideX);
            var octa = basic.FitOcta(out var where);
            return new ResearchTreeLayout(canvas, scale, spacing, gap, lv1, upY, downY, sideX, octa, where);
        }

        /// <summary>
        /// 정팔면체 모형 칸 고르기 (③-나): Esc 왼쪽 · Esc 위 두 후보를 260 × 배율에서 2씩 줄여 가며 처음 들어가는 것 (같은 크기면 Esc 왼쪽).
        /// 1차 = 줄기 오른쪽 카드 칸까지 피함, 둘 다 최소 크기도 안 되면 2차 = 카드 칸은 놓아 줌 (카드가 모형을 피함). 그래도 없으면 Esc 왼쪽 최소 크기.
        /// </summary>
        private Rect FitOcta(out OctaPlacement where)
        {
            var obstacles = OctaObstacles; // 자리 계산은 화면 크기가 바뀔 때만 (메인 스레드) — 목록은 다시 씀
            obstacles.Clear();
            obstacles.Add(TabHead);
            obstacles.Add(NoticeColumn);
            obstacles.Add(Esc);
            obstacles.Add(Hint);
            obstacles.Add(StemRect);
            obstacles.Add(TitleRect);
            obstacles.Add(ChipRowRect);
            obstacles.Add(ResourceNominal());
            obstacles.Add(StatusBand);
            float rightY = RightNeighborYFree(ResourceNominal().yMin);
            foreach (var side in ResearchScreenLayout.Sides)
            {
                var center = side == ResearchScreenSide.Right ? new Vector2(SideX, rightY) : Neighbor(side);
                obstacles.Add(NeighborRect(side, center));
                obstacles.Add(BridgeRect(side, rightY));
                obstacles.Add(CrossRect(side, rightY)); // ⑥ 빈 다리 자리의 지나는 레시피 그림 (늘 셋 자리)
            }
            var screen = new Rect(-Canvas.x * 0.5f + Margin, Bottom + Margin, Canvas.x - 2f * Margin, Canvas.y - 2f * Margin);
            var esc = Esc;
            float max = OctaSize * Scale, min = OctaMinSize * Scale;
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 0)
                    obstacles.Add(CardColumn);
                else
                    obstacles.RemoveAt(obstacles.Count - 1);
                for (float s = max; s >= min - 1e-3f; s -= 2f)
                {
                    float h = s + OctaCaption * s / OctaSize;
                    var beside = new Rect(esc.xMin - OctaGap - s, Bottom + OctaBottom, s, h);
                    if (Free(beside, screen, obstacles))
                    {
                        where = OctaPlacement.BesideEsc;
                        return beside;
                    }
                    var above = new Rect(esc.xMax - s, esc.yMax + OctaAboveEsc, s, h);
                    if (Free(above, screen, obstacles))
                    {
                        where = OctaPlacement.AboveEsc;
                        return above;
                    }
                }
            }
            where = OctaPlacement.BesideEsc;
            return new Rect(esc.xMin - OctaGap - min, Bottom + OctaBottom, min, min + OctaCaption * min / OctaSize);
        }

        private static readonly List<Rect> OctaObstacles = new List<Rect>(20);

        private static bool Free(Rect r, Rect screen, List<Rect> obstacles)
        {
            if (r.xMin < screen.xMin || r.xMax > screen.xMax || r.yMin < screen.yMin || r.yMax > screen.yMax)
                return false;
            for (int i = 0; i < obstacles.Count; i++)
                if (obstacles[i].Overlaps(r))
                    return false;
            return true;
        }

        /// <summary>줄기 오른쪽 카드 칸 (노드 오른쪽에 서는 카드가 지나는 세로 띠, 틈 4 포함) — 모형이 되도록 비켜 줌.</summary>
        public Rect CardColumn
        {
            get
            {
                float left = NodeHalfWidth + CardGapRight;
                return new Rect(left, Bottom - 1f, ResearchNodeCard.Width + 4f, Canvas.y + 2f);
            }
        }

        /// <summary>열린 동안 아래 가운데 알림 줄 띠 (어림, <see cref="StatusWidth"/> × <see cref="StatusHeight"/>).</summary>
        public Rect StatusBand => new Rect(-StatusWidth * 0.5f, Bottom + ResearchScreen.NoticeBottomY, StatusWidth, StatusHeight);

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

        /// <summary>⑥ 다리 마름모 자리 상자 (<see cref="BridgeReserve"/> 한 변, 연결선 가운데).</summary>
        public Rect BridgeRect(ResearchScreenSide side, float rightY)
        {
            var slot = BridgeSlot(side, rightY);
            float r = BridgeReserve * 0.5f;
            return new Rect(slot.x - r, slot.y - r, 2f * r, 2f * r);
        }

        /// <summary>
        /// ⑥ 빈 다리 자리의 지나는 레시피 그림 i번째 가운데 (0 ~ <see cref="MaxCross"/> - 1): 마름모 자리 바로 옆에서 바깥으로 한 줄.
        /// 위 · 아래 자리 = 오른쪽으로 (줄기 끝 ↔ 이웃 사이가 좁아 세로 자리가 없음 — 이웃 이름 칸 · 줄기 Lv.8 · Lv.1 가지 줄과 높이가 다름),
        /// 왼 · 오른 자리 = 연결선을 따라 이웃 쪽으로 ("그 쌍을 지나는" 그림이 선 위에 — 레시피 가지 · 정팔면체 모형 · 자원 창과 높이 · 자리가 다름).
        /// </summary>
        public Vector2 CrossNode(ResearchScreenSide side, float rightY, int index)
        {
            var slot = BridgeSlot(side, rightY);
            float s = Scale, size = CrossSize * s, step = size + CrossGap * s;
            float start = BridgeReserve * 0.5f + CrossGap * s + size * 0.5f;
            Vector2 dir;
            if (side == ResearchScreenSide.Up || side == ResearchScreenSide.Down)
                dir = Vector2.right;
            else
            {
                NeighborLink(side, rightY, out var a, out var b);
                var d = b - a;
                dir = d.sqrMagnitude > 1e-4f ? d.normalized : (side == ResearchScreenSide.Left ? Vector2.left : Vector2.right);
            }
            return slot + dir * (start + index * step);
        }

        /// <summary>
        /// ⑥ 그 자리에 실제로 그릴 지나는 레시피 그림 수 (want 이하): 정팔면체 모형 · 자원 창 (실제 자리, 없으면 default) · Esc · 화면 끝에 닿지 않는 만큼.
        /// 모형 · 레시피 가지는 늘 셋 자리를 비켜 두지만, 낮은 화면 (UI 130 %)에서 자원 창이 길어져 오른쪽 이웃이 내려오면 모자랄 수 있음 — 그때는 그림을 줄임 (카드 글에는 다 나옴).
        /// </summary>
        public int CrossFit(ResearchScreenSide side, float rightY, Rect resource, int want = MaxCross)
        {
            var screen = new Rect(-Canvas.x * 0.5f + Margin, Bottom + Margin, Canvas.x - 2f * Margin, Canvas.y - 2f * Margin);
            for (int n = Mathf.Min(want, MaxCross); n > 0; n--)
            {
                var r = CrossRect(side, rightY, n);
                if (r.xMin < screen.xMin || r.xMax > screen.xMax || r.yMin < screen.yMin || r.yMax > screen.yMax)
                    continue;
                if ((OctaRect.width > 0f && r.Overlaps(OctaRect)) || (resource.width > 0f && r.Overlaps(resource)) || r.Overlaps(Esc))
                    continue;
                return n;
            }
            return 0;
        }

        /// <summary>⑥ 지나는 레시피 그림 count개가 차지하는 칸 (0개 = 너비 0) — 레시피 가지 · 모형 · 카드가 피함 (자리 계산은 늘 <see cref="MaxCross"/>개로 잡음).</summary>
        public Rect CrossRect(ResearchScreenSide side, float rightY, int count = MaxCross)
        {
            if (count <= 0)
                return default;
            float half = CrossSize * Scale * 0.5f;
            var a = CrossNode(side, rightY, 0);
            var b = CrossNode(side, rightY, Mathf.Min(count, MaxCross) - 1);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x) - half, Mathf.Min(a.y, b.y) - half, Mathf.Max(a.x, b.x) + half, Mathf.Max(a.y, b.y) + half);
        }

        /// <summary>
        /// 오른쪽 이웃 높이: 자원 창 아래 끝 (캔버스 가운데 기준 y)보다 14 아래로 비킴, 아래 이웃 · Esc 단추보다는 위,
        /// 정팔면체 모형이 같은 세로 줄에 있으면 (Esc 위에 둔 화면) 모형 위 끝 + <see cref="OctaNeighborGap"/>보다 위 (③-나).
        /// </summary>
        public float RightNeighborY(float resourceBottom)
        {
            float y = RightNeighborYFree(resourceBottom);
            float half = BelowLabel.x * 0.5f;
            if (OctaRect.width > 0f && OctaRect.xMax > SideX - half && OctaRect.xMin < SideX + half)
                y = Mathf.Max(y, OctaRect.yMax + OctaNeighborGap + NeighborRadius + 2f + BelowLabel.y);
            return y;
        }

        /// <summary>모형을 생각하지 않은 오른쪽 이웃 높이 (모형 자리를 고를 때).</summary>
        private float RightNeighborYFree(float resourceBottom)
        {
            float r = NeighborRadius;
            float y = Mathf.Min(MidY, resourceBottom - 14f - r);
            return Mathf.Max(y, Bottom + 200f + r);
        }

        /// <summary>줄기 Lv 글 칸 너비 (노드 왼쪽) · 육각 노드 왼쪽 끝 ↔ Lv 글 칸 오른쪽 끝 (배율 1 — 글은 노드와 함께 줄어듦).</summary>
        public const float LvLabelWidth = 44f, LvLabelGap = 6f;

        /// <summary>
        /// 가운데 분야 이름 글 (아이콘 · 이름 · Lv): 줄기 왼쪽, 오른쪽 맞춤. 위 끝 = ⑧ Lv.2 연계 가지 줄 아래 끝 (<see cref="LinkedDown"/>) - <see cref="TitleTopGap"/> (Lv.1 높이쯤).
        /// ③-가 (2026-11-29) = Lv.1 ~ 2 사이 · 높이 70 → ⑧ (2026-11-30) 타이쿤판은 모듈 가동형 연계 다섯이 Lv.2 줄 (그림자 공개 = Lv.(1 + 단계))이라 그 줄을 비켜 내리고 높이 62
        /// (UI 130 %에서 아래 칩 줄이 키 안내 위에 들게). 연계 가지는 Lv.1 줄에 그리지 않음 (<see cref="ResearchLinkedBranch.MinRow"/>).
        /// </summary>
        public static readonly Vector2 TitleSize = new Vector2(260f, 62f);
        public const float TitleGap = 24f, TitleTopGap = 4f;

        /// <summary>분야 이름 글의 오른쪽 끝 가운데.</summary>
        public Vector2 TitleAnchor => new Vector2(-(NodeHalfWidth + LvLabelWidth + TitleGap),
            Level(ResearchLinkedBranch.MinRow).y - LinkedDown * Scale - TitleTopGap - TitleSize.y * 0.5f);

        public Rect TitleRect => new Rect(TitleAnchor.x - TitleSize.x, TitleAnchor.y - TitleSize.y * 0.5f, TitleSize.x, TitleSize.y);

        /// <summary>연구 칩 줄 (③-나): 분야 이름 바로 아래 (틈 <see cref="ChipRowGap"/>), 오른쪽 끝 = 분야 이름 오른쪽 끝, 너비 = 칩 글 너비 합.</summary>
        public Rect ChipRow(float width)
        {
            var t = TitleRect;
            return new Rect(TitleAnchor.x - width, t.yMin - ChipRowGap - ChipHeight, width, ChipHeight);
        }

        /// <summary>칩 줄이 차지할 수 있는 가장 넓은 칸 (자리 계산 · 시험).</summary>
        public Rect ChipRowRect => ChipRow(ChipRowMaxWidth);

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

        // ---------------- ④ 레시피 가지 ----------------

        /// <summary>레시피 네모 한 변 (배율 1).</summary>
        public const float RecipeSize = 38f;
        /// <summary>네모 가운데 사이 (넉넉할 때) · 네모 틈 (가장 좁게).</summary>
        public const float RecipePitch = 60f, RecipeMinGap = 6f;
        /// <summary>줄기 노드 오른쪽 끝 ↔ 첫 네모 왼쪽 끝 (넉넉할 때 · 가장 좁게).</summary>
        public const float RecipeLead = 40f, RecipeMinLead = 14f;
        /// <summary>피할 칸과의 틈 · 배지 (개수 · 해금 선택 · 멈춤)가 네모 밖으로 나오는 만큼.</summary>
        public const float RecipeAvoidGap = 8f, RecipeBadgeOut = 7f;
        /// <summary>줄기 비용 칩 ↔ 노드 (오른쪽).</summary>
        public const float CostChipGap = 10f;

        /// <summary>레시피 가지 한 줄 자리 (<see cref="FitRecipeRow"/>).</summary>
        public readonly struct RecipeRowFit
        {
            public readonly int Level;
            public readonly int Count;
            /// <summary>첫 네모 가운데 x · 네모 가운데 사이 · 네모 한 변 · 줄 y · 배지까지 반 폭.</summary>
            public readonly float X0, Pitch, Size, Y, Extent;

            public RecipeRowFit(int level, int count, float x0, float pitch, float size, float y, float extent)
            {
                Level = level;
                Count = count;
                X0 = x0;
                Pitch = pitch;
                Size = size;
                Y = y;
                Extent = extent;
            }

            /// <summary>그 줄 i번째 네모 가운데.</summary>
            public Vector2 Node(int i) => new Vector2(X0 + i * Pitch, Y);

            /// <summary>그 줄 i번째 네모 (배지 뺌).</summary>
            public Rect NodeRect(int i) => new Rect(X0 + i * Pitch - Size * 0.5f, Y - Size * 0.5f, Size, Size);

            /// <summary>그 줄 전체 (배지 포함) — 카드 · 다른 칸이 피할 상자.</summary>
            public Rect Rect => Count <= 0 ? default : new Rect(X0 - Extent, Y - Extent, (Count - 1) * Pitch + 2f * Extent, 2f * Extent);
        }

        private static readonly List<Rect> RecipeObstacleList = new List<Rect>(20);

        /// <summary>레시피 가지가 피할 칸 (모형 · 이웃 넷 · 다리 자리 넷 + ⑥ 지나는 레시피 그림 칸 · 자원 창 · 탭 머리 · 경보 배너 칸 · Esc · 안내 줄 · 알림 줄 띠).</summary>
        public void RecipeObstacles(List<Rect> list, Rect resource, float rightY)
        {
            list.Clear();
            list.Add(OctaRect);
            foreach (var side in ResearchScreenLayout.Sides)
            {
                var center = side == ResearchScreenSide.Right ? new Vector2(SideX, rightY) : Neighbor(side);
                list.Add(NeighborRect(side, center));
                list.Add(BridgeRect(side, rightY));
                list.Add(CrossRect(side, rightY));
            }
            if (resource.width > 0f)
                list.Add(resource);
            list.Add(TabHead);
            list.Add(NoticeColumn);
            list.Add(Esc);
            list.Add(Hint);
            list.Add(StatusBand);
        }

        /// <summary>
        /// 그 레벨 줄 (1 ~ 8)에 네모 count개를 놓을 자리: 줄기 오른쪽에서 시작, 넉넉하면 <see cref="RecipeLead"/> · <see cref="RecipePitch"/>,
        /// 그 줄 높이에서 오른쪽에 피할 칸이 있으면 그 앞에서 끝나게 네모 사이 → 줄기 틈 순서로 줄임. resource = 자원 창 자리 (없으면 default), rightY = 오른쪽 이웃 높이.
        /// </summary>
        public RecipeRowFit FitRecipeRow(int level, int count, Rect resource, float rightY)
        {
            float s = Scale, size = RecipeSize * s, half = size * 0.5f, ext = half + RecipeBadgeOut * s;
            float y = Level(level).y;
            float left = NodeHalfWidth;
            float right = Canvas.x * 0.5f - Margin;
            var list = RecipeObstacleList; // 자리 계산은 화면 크기 · 가지 모양이 바뀔 때만 (메인 스레드) — 목록은 다시 씀
            RecipeObstacles(list, resource, rightY);
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o.width <= 0f || o.yMax <= y - ext || o.yMin >= y + ext || o.xMax <= left)
                    continue;
                right = Mathf.Min(right, o.xMin - RecipeAvoidGap * s);
            }
            int n = Mathf.Max(1, count);
            float lead = RecipeLead * s, pitch = RecipePitch * s;
            float room = right - left - size - RecipeBadgeOut * s; // lead + (n - 1) × pitch가 들어갈 자리
            if (n > 1 && lead + (n - 1) * pitch > room)
                pitch = Mathf.Max(size + RecipeMinGap * s, (room - lead) / (n - 1));
            if (lead + (n - 1) * pitch > room)
                lead = Mathf.Max(RecipeMinLead * s, room - (n - 1) * pitch);
            return new RecipeRowFit(level, count, left + lead + half, pitch, size, y, ext);
        }

        /// <summary>
        /// 가지 전체 자리: 줄마다 <see cref="FitRecipeRow"/>로 재 본 뒤 가장 좁은 줄기 틈 · 네모 사이를 모든 줄에 같이 써서 네모가 세로로 줄을 맞춤
        /// (어느 줄도 더 넓어지지 않으므로 줄마다 피할 칸은 그대로 피함). counts[레벨] = 그 줄 네모 수 (1 ~ 8), fits[레벨]에 씀 (0개 줄 = default).
        /// </summary>
        public void FitRecipeRows(IReadOnlyList<int> counts, Rect resource, float rightY, RecipeRowFit[] fits)
        {
            float s = Scale, half = RecipeSize * s * 0.5f;
            float lead = RecipeLead * s, pitch = RecipePitch * s;
            for (int level = 1; level <= Levels; level++)
            {
                int count = level < counts.Count ? counts[level] : 0;
                fits[level] = count > 0 ? FitRecipeRow(level, count, resource, rightY) : default;
                if (count <= 0)
                    continue;
                lead = Mathf.Min(lead, fits[level].X0 - half - NodeHalfWidth);
                if (count > 1)
                    pitch = Mathf.Min(pitch, fits[level].Pitch);
            }
            for (int level = 1; level <= Levels; level++)
            {
                var f = fits[level];
                if (f.Count > 0)
                    fits[level] = new RecipeRowFit(level, f.Count, NodeHalfWidth + lead + half, pitch, f.Size, f.Y, f.Extent);
            }
        }

        /// <summary>자원 창 어림 자리 · 오른쪽 이웃 기본 높이로 (시험 · 처음 그림).</summary>
        public RecipeRowFit FitRecipeRow(int level, int count)
        {
            var resource = ResourceNominal();
            return FitRecipeRow(level, count, resource, RightNeighborY(resource.yMin));
        }

        /// <summary>
        /// 줄기 비용 칩 자리 (칩 왼쪽 끝 가운데): 노드 오른쪽, 그 줄에 레시피 네모가 있으면 (rowBusy) 아래 줄과의 사이 틈으로 내림 (네모 · 이어진 선을 가리지 않게).
        /// </summary>
        public Vector2 CostChipAnchor(int level, bool rowBusy)
            => Level(level) + new Vector2(NodeHalfWidth + CostChipGap * Scale, rowBusy ? -Spacing * 0.5f : 0f);

        // ---------------- ④ [합성] 탭 ----------------

        /// <summary>합성 창 ↔ 탭 머리 · 다른 칸 틈, 화면 좌우 끝 (모서리 꺾쇠 안).</summary>
        public const float DockTopGap = 12f, DockGap = 10f, DockSide = 44f;

        /// <summary>
        /// [합성] 탭에 붙인 합성 창 (크기 window, 배율 1) 자리 · 배율: 위 = 탭 머리 · 경보 배너 칸 아래, 아래 = 알림 줄 띠 · 안내 줄 위 (Esc와 가로로 겹치면 그 위),
        /// 오른쪽 = 자원 창 (세로로 겹치면) 왼쪽, 가운데에 가깝게. 모자라면 줄임 (작게는 그대로 — 1477 × 831에서 약 0.7).
        /// </summary>
        public void SynthesisDock(Vector2 window, Rect resource, out Vector2 center, out float scale)
        {
            float top = TabHead.yMin - DockTopGap;
            var notice = NoticeColumn;
            if (notice.width > 0f)
                top = Mathf.Min(top, notice.yMin - DockGap); // 경보 배너는 연구 화면 위에 그려짐 → 그 아래에서 시작
            float bottom = Mathf.Max(StatusBand.yMax, Hint.yMax) + DockGap;
            float left = -Canvas.x * 0.5f + DockSide, right = Canvas.x * 0.5f - DockSide;
            if (resource.width > 0f && resource.yMin < top)
                right = Mathf.Min(right, resource.xMin - DockGap); // 자원 창도 위에 그려짐
            float s = 1f, w = 0f, h = 0f, cx = 0f;
            for (int pass = 0; pass < 2; pass++)
            {
                s = Mathf.Clamp(Mathf.Min((right - left) / Mathf.Max(1f, window.x), (top - bottom) / Mathf.Max(1f, window.y)), 0.1f, 1f);
                w = window.x * s;
                h = window.y * s;
                cx = Mathf.Clamp(0f, left + w * 0.5f, Mathf.Max(left + w * 0.5f, right - w * 0.5f));
                var esc = Esc;
                if (cx + w * 0.5f <= esc.xMin - DockGap || bottom >= esc.yMax + DockGap)
                    break;
                bottom = esc.yMax + DockGap; // Esc 단추와 가로로 겹침 → 그 위로
            }
            center = new Vector2(cx, top - h * 0.5f);
            scale = s;
        }

        /// <summary>합성 창이 차지하는 칸 (자리 · 배율 → 상자).</summary>
        public static Rect DockRect(Vector2 window, Vector2 center, float scale)
            => new Rect(center.x - window.x * scale * 0.5f, center.y - window.y * scale * 0.5f, window.x * scale, window.y * scale);

        // ---------------- ⑧ 연계 가지 (줄기 왼쪽) ----------------

        /// <summary>방패 모양 크기 (이미지 칸 한 변, 배율 1) — 그림 = 폭 0.82 · 높이 0.88 × 크기 (<see cref="ResearchNodeSprites.ShieldHalfWidth"/>).</summary>
        public const float LinkedSize = 40f;
        /// <summary>방패 폭 반 (배율 1).</summary>
        public const float LinkedHalfWidth = LinkedSize * 0.41f;
        /// <summary>
        /// 방패 가운데 → 위 끝 (종류 배지 알약 위 끝 = <see cref="LinkedPillY"/> + 알약 반) · 아래 끝 (오른쪽 아래 상태 배지 바닥) · 옆 끝 (상태 배지 · 알약) (배율 1).
        /// </summary>
        public const float LinkedUp = 29f, LinkedDown = 25f, LinkedSide = 23f;
        /// <summary>종류 배지 알약 (해 봄 = 손 + n/m · 모듈 가동형 = 모듈 그림): 가운데 높이 · 높이 · 가장 넓게 (노드 안 좌표, 배율 전 — 옆 끝 <see cref="LinkedSide"/> 안).</summary>
        public const float LinkedPillY = 21f, LinkedPillHeight = 16f, LinkedPillMaxWidth = 46f;
        /// <summary>방패 가운데 사이 (넉넉할 때) · 방패 틈 (가장 좁게).</summary>
        public const float LinkedPitch = 60f, LinkedMinGap = 6f;
        /// <summary>선 시작 (Lv 글 왼쪽 끝) ↔ 첫 방패 오른쪽 끝 (넉넉할 때 · 가장 좁게 — 상태 배지가 Lv 글에 닿지 않게).</summary>
        public const float LinkedLead = 30f, LinkedMinLead = 12f;
        /// <summary>피할 칸과의 틈.</summary>
        public const float LinkedAvoidGap = 6f;

        /// <summary>연계 가지 선 시작 x = 줄기 Lv 글 칸 왼쪽 끝 (노드 왼쪽 끝 - (6 + 44) × 배율 — 선이 "Lv.N" 글을 가로지르지 않게).</summary>
        public float LinkedStemX => -(NodeHalfWidth + (LvLabelGap + LvLabelWidth) * Scale);

        /// <summary>
        /// 열린 동안 조기 경보 배너가 설 수 있는 곳 전부 (가운데 기준): 제자리 (<see cref="NoticeColumn"/>) + ⑤ 왼쪽 위 펼친 목록 아래로 내려간 자리
        /// (<see cref="NoticeColumnAt"/> — 아래 끝 = 왼쪽 이웃 위 + <see cref="NoticeNeighborGap"/>) + 그 위의 왼쪽 위 줄 · 목록. 오른쪽 끝 = 탭 머리 왼쪽 - 24 (모든 화면 같음).
        /// ⑧ 연계 가지가 늘 비킴 (⑤ 메모 "1920 y −70 · x −218까지" — 목록을 펼쳐도 가지가 움직이지 않게).
        /// </summary>
        public Rect NoticeReach
        {
            get
            {
                var n = NoticeColumn;
                float bottom = Mathf.Min(n.yMin, MidY + NeighborRadius + NoticeNeighborGap);
                return Rect.MinMaxRect(-Canvas.x * 0.5f, bottom, n.xMax, Top);
            }
        }

        /// <summary>연계 가지 한 줄 자리 (<see cref="FitLinkedRow"/>) — 첫 방패가 줄기 옆, 다음 방패는 왼쪽으로.</summary>
        public readonly struct LinkedRowFit
        {
            public readonly int Level;
            public readonly int Count;
            /// <summary>선 시작 x (줄기 Lv 글 왼쪽 끝) · 첫 방패 가운데 x · 방패 가운데 사이 (왼쪽으로) · 방패 폭 반 · 줄 y · 위 · 아래 · 옆 끝 (배율 반영).</summary>
            public readonly float StemX, X0, Pitch, HalfWidth, Y, Up, Down, Side;

            public LinkedRowFit(int level, int count, float stemX, float x0, float pitch, float halfWidth, float y, float up, float down, float side)
            {
                Level = level;
                Count = count;
                StemX = stemX;
                X0 = x0;
                Pitch = pitch;
                HalfWidth = halfWidth;
                Y = y;
                Up = up;
                Down = down;
                Side = side;
            }

            /// <summary>그 줄 i번째 방패 가운데 (0 = 줄기 옆).</summary>
            public Vector2 Node(int i) => new Vector2(X0 - i * Pitch, Y);

            /// <summary>i번째 방패가 차지하는 칸 (종류 배지 알약 · 상태 배지 포함).</summary>
            public Rect NodeRect(int i)
            {
                float x = X0 - i * Pitch;
                return Rect.MinMaxRect(x - Side, Y - Down, x + Side, Y + Up);
            }

            /// <summary>방패 그림 칸 (배지 뺌 — 이웃 방패끼리 틈 확인용).</summary>
            public Rect ShapeRect(int i)
            {
                float x = X0 - i * Pitch;
                return Rect.MinMaxRect(x - HalfWidth, Y - Down, x + HalfWidth, Y + Up);
            }

            /// <summary>그 줄 전체 (배지 포함) — 카드 · 다른 칸이 피할 상자.</summary>
            public Rect Rect => Count <= 0 ? default : Rect.MinMaxRect(X0 - (Count - 1) * Pitch - Side, Y - Down, X0 + Side, Y + Up);
        }

        private static readonly List<Rect> LinkedObstacleList = new List<Rect>(24);

        /// <summary>
        /// 연계 가지가 피할 칸 (모두 화면 크기에서 정해짐): 경보 배너가 설 수 있는 곳 전부 (<see cref="NoticeReach"/>) · 분야 이름 · 칩 줄 · 안내 줄 · 알림 줄 띠 · 탭 머리 · Esc · 모형 · ⑨ 자동화 줄 ·
        /// 이웃 넷 · 다리 자리 넷 · 지나는 레시피 그림 칸 넷 (오른쪽 것들은 줄기 오른쪽이라 걸리지 않음).
        /// </summary>
        public void LinkedObstacles(List<Rect> list)
        {
            list.Clear();
            list.Add(NoticeReach);
            list.Add(TitleRect);
            list.Add(ChipRowRect);
            list.Add(Hint);
            list.Add(StatusBand);
            list.Add(TabHead);
            list.Add(Esc);
            list.Add(OctaRect);
            list.Add(AutomationRow); // ⑨ 자동화 줄 (왼쪽 아래 — 지금 화면 셋에서는 가지에 닿지 않음)
            foreach (var side in ResearchScreenLayout.Sides)
            {
                list.Add(NeighborRect(side));
                list.Add(BridgeRect(side, MidY));
                list.Add(CrossRect(side, MidY));
            }
        }

        /// <summary>
        /// 그 레벨 줄 (2 ~ 8)에 방패 count개를 놓을 자리: 줄기 Lv 글 왼쪽 (<see cref="LinkedStemX"/>)에서 왼쪽으로, 넉넉하면 <see cref="LinkedLead"/> · <see cref="LinkedPitch"/>,
        /// 그 줄 높이 (위 · 아래 끝 = 배지 포함)에서 왼쪽에 피할 칸이 있으면 그 앞에서 끝나게 방패 사이 → 줄기 틈 순서로 줄임 (<see cref="FitRecipeRow"/>의 거울).
        /// </summary>
        public LinkedRowFit FitLinkedRow(int level, int count)
        {
            float s = Scale, half = LinkedHalfWidth * s, up = LinkedUp * s, down = LinkedDown * s, side = LinkedSide * s;
            float y = Level(level).y;
            float right = LinkedStemX;
            float left = -Canvas.x * 0.5f + Margin;
            var list = LinkedObstacleList; // 자리 계산은 화면 크기 · 가지 모양이 바뀔 때만 (메인 스레드) — 목록은 다시 씀
            LinkedObstacles(list);
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o.width <= 0f || o.yMax <= y - down || o.yMin >= y + up || o.xMin >= right)
                    continue;
                left = Mathf.Max(left, Mathf.Min(o.xMax, right) + LinkedAvoidGap * s);
            }
            int n = Mathf.Max(1, count);
            float lead = LinkedLead * s, pitch = LinkedPitch * s;
            float room = right - left - half - side; // lead + (n - 1) × pitch가 들어갈 자리
            if (n > 1 && lead + (n - 1) * pitch > room)
                pitch = Mathf.Max(2f * half + LinkedMinGap * s, (room - lead) / (n - 1));
            if (lead + (n - 1) * pitch > room)
                lead = Mathf.Max(LinkedMinLead * s, room - (n - 1) * pitch);
            return new LinkedRowFit(level, count, right, right - lead - half, pitch, half, y, up, down, side);
        }

        /// <summary>
        /// 가지 전체 자리: 줄마다 <see cref="FitLinkedRow"/>로 재 본 뒤 가장 좁은 줄기 틈 · 방패 사이를 모든 줄에 같이 써서 방패가 세로로 줄을 맞춤
        /// (어느 줄도 더 넓어지지 않으므로 줄마다 피할 칸은 그대로 피함). counts[레벨] = 그 줄 방패 수 (1 ~ 8), fits[레벨]에 씀 (0개 줄 = default).
        /// </summary>
        public void FitLinkedRows(IReadOnlyList<int> counts, LinkedRowFit[] fits)
        {
            float s = Scale, half = LinkedHalfWidth * s;
            float lead = LinkedLead * s, pitch = LinkedPitch * s;
            float right = LinkedStemX;
            for (int level = 1; level <= Levels; level++)
            {
                int count = level < counts.Count ? counts[level] : 0;
                fits[level] = count > 0 ? FitLinkedRow(level, count) : default;
                if (count <= 0)
                    continue;
                lead = Mathf.Min(lead, right - half - fits[level].X0);
                if (count > 1)
                    pitch = Mathf.Min(pitch, fits[level].Pitch);
            }
            for (int level = 1; level <= Levels; level++)
            {
                var f = fits[level];
                if (f.Count > 0)
                    fits[level] = new LinkedRowFit(level, f.Count, right, right - lead - half, pitch, half, f.Y, f.Up, f.Down, f.Side);
            }
        }

        /// <summary>
        /// ⑧ 연계 카드 가운데 자리: 그 줄 (row = 가지 줄 상자) 왼쪽 끝 바깥 먼저, 안 되면 줄기 오른쪽 카드 칸 (+60 — <see cref="PlaceRecipeCard"/>의 거울).
        /// 높이 · 비키기 · 점수는 <see cref="PlaceCard"/>와 같음 (같은 줄의 다른 방패 · 줄기는 avoid에).
        /// </summary>
        public static Vector2 PlaceLinkedCard(Vector2 node, Rect row, float stemHalfWidth, Vector2 card, Vector2 canvas, IReadOnlyList<Rect> avoid)
            => PlaceBeside(row.xMin - CardGapRight - card.x * 0.5f, stemHalfWidth + CardGapRight + card.x * 0.5f, node.y, card, canvas, avoid);

        // ---------------- ⑤ 왼쪽 위 줄 (끼움 자리) ----------------

        /// <summary>왼쪽 위 줄 왼쪽 끝 · 위 끝 (화면 끝에서 — 모서리 꺾쇠 안, 열린 동안 숨는 [관리] 메뉴 자리) · 줄과 아래 칸 사이 (배율 1).</summary>
        public const float TopRowLeft = 44f, TopRowTop = 26f, TopRowGap = 6f;
        /// <summary>HUD 위 가운데 사건 배너 (씬 너비 640 · 위에서 16, 잠깐 뜸 — 연구 화면 위에 그려짐)를 비키는 반 폭 · 틈.</summary>
        public const float EventBannerHalf = 320f, EventBannerGap = 12f;
        /// <summary>펼친 목록이 경고 카드 줄을 비켜 좁아질 때 가장 좁게 (배율 1) — 더 좁아야 하면 줄 쪽이 위에 그려짐.</summary>
        public const float TopRowListMinWidth = 300f;
        /// <summary>경보 배너 칸 아래 끝 ↔ 왼쪽 이웃 노드 위 끝 (줄이 펼쳐져 배너가 내려왔을 때).</summary>
        public const float NoticeNeighborGap = 8f;

        /// <summary>왼쪽 위 줄 · 아래 칸 왼쪽 끝 · 위 끝 (가운데 기준).</summary>
        public float TopRowX => -Canvas.x * 0.5f + TopRowLeft;
        public float TopRowY => Top - TopRowTop;

        /// <summary>줄 · 아래 칸 오른쪽 끝 = 사건 배너 왼쪽 · 경보 배너 칸 오른쪽 끝 (탭 머리 왼쪽) 가운데 안쪽.</summary>
        public float TopRowRight => Mathf.Min(-EventBannerHalf - EventBannerGap, ResearchScreen.TabHeadLeft - ResearchScreen.NoticeGap);

        /// <summary>줄 배율 = 줄기 배율 (낮은 화면 · UI 크기), 자연 폭이 자리보다 넓으면 더 줄임 (4:3 1440 = 약 0.83).</summary>
        public float TopRowScale(float naturalWidth) => Mathf.Min(Scale, Mathf.Max(1f, TopRowRight - TopRowX) / Mathf.Max(1f, naturalWidth));

        /// <summary>왼쪽 위 줄 + 그 아래 칸 자리 (<see cref="StackTopRow"/>), 연구 화면 가운데 기준. 없는 칸 = 너비 0.</summary>
        public readonly struct TopRowStack
        {
            public readonly float Scale;
            /// <summary>줄 (칩) · 둘째 줄 (판이 정함 — 해금 줄 = [고르기] · 안내 한 줄) · 펼친 목록.</summary>
            public readonly Rect Row, Line, List;

            public TopRowStack(float scale, Rect row, Rect line, Rect list)
            {
                Scale = scale;
                Row = row;
                Line = line;
                List = list;
            }

            /// <summary>가장 아래 끝 (가운데 기준 y — 경보 배너 칸이 그 아래로, <see cref="NoticeColumnAt"/>).</summary>
            public float Bottom
            {
                get
                {
                    float y = Row.yMin;
                    if (Line.width > 0f)
                        y = Mathf.Min(y, Line.yMin);
                    if (List.width > 0f)
                        y = Mathf.Min(y, List.yMin);
                    return y;
                }
            }

            /// <summary>있는 칸 상자들 (카드가 피함). withList = false면 펼친 목록은 뺌 (화면이 따로 다룸 — 자리가 없으면 카드가 목록만 덮음). 할당 없음.</summary>
            public void AddRects(List<Rect> list, bool withList = true)
            {
                if (Row.width > 0f)
                    list.Add(Row);
                if (Line.width > 0f)
                    list.Add(Line);
                if (withList && List.width > 0f)
                    list.Add(List);
            }
        }

        /// <summary>
        /// ⑤ 왼쪽 위 줄 쌓기 (자연 크기 = 배율 1, y 0 = 그 칸 없음): 줄 = 화면 왼쪽 위 (<see cref="TopRowLeft"/> · <see cref="TopRowTop"/>) · 배율 <see cref="TopRowScale"/>,
        /// 둘째 줄 · 펼친 목록 = 그 아래로 <see cref="TopRowGap"/>씩, 오른쪽 끝은 <see cref="TopRowRight"/> 안 (사건 배너 · 탭 머리 · 경보 배너 칸을 비킴).
        /// 펼친 목록이 경고 카드 줄 (warningBar, 실제 자리 · 없으면 default)과 세로로 겹치면 그 왼쪽에서 끝나게 좁힘 (가장 좁게 <see cref="TopRowListMinWidth"/>).
        /// 경보 배너 칸은 이 아래 끝 아래로 내려감 (<see cref="NoticeColumnAt"/>).
        /// </summary>
        public TopRowStack StackTopRow(Vector2 row, Vector2 line, Vector2 list, Rect warningBar = default)
        {
            float s = TopRowScale(row.x);
            float x = TopRowX, right = TopRowRight;
            var rowRect = new Rect(x, TopRowY - row.y * s, Mathf.Min(row.x * s, right - x), row.y * s);
            float y = rowRect.yMin;
            Rect lineRect = default, listRect = default;
            if (line.y > 0f)
            {
                y -= TopRowGap * s;
                lineRect = new Rect(x, y - line.y * s, Mathf.Min(line.x * s, right - x), line.y * s);
                y = lineRect.yMin;
            }
            if (list.y > 0f)
            {
                y -= TopRowGap * s;
                float h = list.y * s, listRight = right;
                if (warningBar.width > 0f && warningBar.yMin < y && warningBar.yMax > y - h && warningBar.xMin < listRight)
                    listRight = Mathf.Max(x + TopRowListMinWidth * s, warningBar.xMin - TopRowGap);
                listRect = new Rect(x, y - h, Mathf.Min(list.x * s, listRight - x), h);
            }
            return new TopRowStack(s, rowRect, lineRect, listRect);
        }

        /// <summary>
        /// ⑤ 경보 배너가 실제로 서는 칸: 왼쪽 위 줄 아래 끝 (rowBottom, 가운데 기준 y — 줄 없음 = <see cref="Top"/> 이상)이 탭 머리 높이보다 내려오면 그 아래로,
        /// 왼쪽 이웃 노드 위에서 끝나게 줄임 (<see cref="EarlyWarningView.ResearchFit(float, float, float, out float, out Vector2)"/>). 접힌 줄은 탭 머리보다 위라 <see cref="NoticeColumn"/>과 같음.
        /// </summary>
        public Rect NoticeColumnAt(float rowBottom)
        {
            float row = Mathf.Min(0f, rowBottom - Top); // 캔버스 위 끝 기준
            ResearchScreen.NoticeColumn(Canvas.x, row, out float left, out float right, out float top);
            EarlyWarningView.ResearchFit(Canvas.x, row, LeftNeighborTopFromTop, out float s, out var o);
            float bottom = o.y + (EarlyWarningView.ShowerTop - EarlyWarningView.BannerHeight) * s;
            return new Rect(left, Top + bottom, right - left, top - bottom);
        }

        /// <summary>왼쪽 이웃 노드 위 끝 (캔버스 위 끝 기준 y, 음수 — <see cref="ResearchScreen.LeftNeighborTop"/>와 같음).</summary>
        public float LeftNeighborTopFromTop => MidY + NeighborRadius - Top;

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
            list.Add(OctaRect);    // ③-나 정팔면체 모형 (꼭짓점 아이콘을 누를 수 있게)
            list.Add(ChipRowRect); // ③-나 연구 칩 줄
            list.Add(AutomationRow); // ⑨ 자동화 줄 (늘 보임)
            if (extra != null)
                for (int i = 0; i < extra.Count; i++)
                    list.Add(extra[i]);
        }

        // ---------------- 카드 ----------------

        /// <summary>
        /// 카드 가운데 자리: 노드 옆 (오른쪽 먼저, 왼쪽은 Lv 글을 비켜 조금 더 멀리), 높이는 노드에 맞추고 피할 칸과 겹치면 그 위 · 아래로 비킴 (노드에 가까운 쪽),
        /// 화면 끝 안 (<see cref="Margin"/>). 두 쪽 다 겹치면 덜 겹치는 쪽.
        /// ⑧ linkedLeft = 지금 연계 가지 왼쪽 끝 (없으면 NaN): 줄기 왼쪽 자리가 연계 방패에 막히면 가지 바깥 (왼쪽) 자리도 봄 (<see cref="LinkedCandidate"/>, 왼쪽과 같이 +60).
        /// </summary>
        public static Vector2 PlaceCard(Vector2 node, float nodeHalfWidth, Vector2 card, Vector2 canvas, IReadOnlyList<Rect> avoid, float linkedLeft = float.NaN)
            => PlaceBeside(node.x + nodeHalfWidth + CardGapRight + card.x * 0.5f, node.x - nodeHalfWidth - CardGapLeft - card.x * 0.5f, node.y, card, canvas, avoid,
                x3: LinkedCandidate(linkedLeft, card));

        /// <summary>⑧ 연계 가지 바깥 (왼쪽) 카드 자리 x (가지가 없으면 NaN).</summary>
        public static float LinkedCandidate(float linkedLeft, Vector2 card) => float.IsNaN(linkedLeft) ? float.NaN : linkedLeft - CardGapRight - card.x * 0.5f;

        /// <summary>
        /// ④ 레시피 카드 가운데 자리: 후보 셋 가운데 노드 높이에 가깝고 안 겹치는 것 — 그 줄 (row = 가지 줄 상자) 오른쪽 끝 다음 · 줄기 바로 오른쪽 카드 칸
        /// (가지 줄 위 · 아래로 비킴) · 줄기 왼쪽 (+60). 같은 줄의 다른 네모 · 줄기를 덮지 않게 (가지 줄 상자는 avoid에). stemHalfWidth = 줄기 노드 가로 반.
        /// 높이 · 비키기 · 점수는 <see cref="PlaceCard"/>와 같음.
        /// </summary>
        public static Vector2 PlaceRecipeCard(Vector2 node, Rect row, float stemHalfWidth, Vector2 card, Vector2 canvas, IReadOnlyList<Rect> avoid, float linkedLeft = float.NaN)
            => PlaceBeside(row.xMax + CardGapRight + card.x * 0.5f, -stemHalfWidth - CardGapLeft - card.x * 0.5f, node.y, card, canvas, avoid,
                stemHalfWidth + CardGapRight + card.x * 0.5f, LinkedCandidate(linkedLeft, card));

        /// <summary>
        /// ⑥ 다리 카드 가운데 자리: 마름모 자리 (+ 빈자리면 지나는 레시피 그림 칸, area) 오른쪽 · 왼쪽 가운데 마름모 높이에 가깝고 안 겹치는 것
        /// (높이 · 비키기 · 점수는 <see cref="PlaceCard"/>와 같음). 위 · 아래 다리는 줄기와 같은 세로 줄이라 줄기 (Lv 글 포함) 양옆에서,
        /// 왼 · 오른 다리는 셋째 후보 = 줄기 건너편 (오른쪽 다리 → 줄기 왼쪽, 1920 타이쿤처럼 오른쪽이 가지 · 모형 · 자원 창으로 차 있을 때).
        /// </summary>
        public Vector2 PlaceBridgeCard(ResearchScreenSide side, Vector2 node, Rect area, Vector2 card, IReadOnlyList<Rect> avoid, float linkedLeft = float.NaN)
        {
            float left = area.xMin, right = area.xMax;
            var stem = StemRect;
            float third = float.NaN;
            if (side == ResearchScreenSide.Up || side == ResearchScreenSide.Down)
            {
                left = Mathf.Min(left, stem.xMin);
                right = Mathf.Max(right, stem.xMax);
            }
            else
                third = side == ResearchScreenSide.Right ? stem.xMin - CardGapLeft - card.x * 0.5f : stem.xMax + CardGapRight + card.x * 0.5f;
            float linked = side == ResearchScreenSide.Left ? float.NaN : LinkedCandidate(linkedLeft, card); // ⑧ 왼쪽 다리 카드는 이미 가지 바깥
            return PlaceBeside(right + CardGapRight + card.x * 0.5f, left - CardGapRight - card.x * 0.5f, node.y, card, Canvas, avoid, third, linked);
        }

        /// <summary>
        /// 후보 (오른쪽 x · 왼쪽 x · 있으면 셋째 x · 넷째 x) 가운데 노드 높이에 가깝고 덜 겹치는 쪽 (왼쪽은 +60 — 오른쪽 먼저, 넷째 = ⑧ 연계 가지 바깥도 +60).
        /// 셋째 · 넷째는 NaN이면 건너뜀.
        /// </summary>
        private static Vector2 PlaceBeside(float rightX, float leftX, float nodeY, Vector2 card, Vector2 canvas, IReadOnlyList<Rect> avoid, float thirdX = float.NaN, float x3 = float.NaN)
        {
            var best = Vector2.zero;
            float bestScore = float.MaxValue;
            for (int s = 0; s < 4; s++)
            {
                float x = s == 0 ? rightX : s == 1 ? leftX : s == 2 ? thirdX : x3;
                if (float.IsNaN(x))
                    continue;
                float halfW = canvas.x * 0.5f - Margin - card.x * 0.5f;
                x = Mathf.Clamp(x, -halfW, halfW);
                float y = FitY(x, nodeY, card, canvas, avoid, out float overlap);
                float score = Mathf.Abs(y - nodeY) + (s == 1 || s == 3 ? 60f : 0f) + overlap * 10f;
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
            if (overlap > 0f && NearestFreeY(x, y0, card, lo, hi, avoid, out float free))
            {
                overlap = 0f; // ④ 피할 칸이 많아 (가지 줄 · 고정 카드) 밀어내기로 못 찾으면 피할 칸 위 · 아래 끝을 모두 보고 가장 가까운 빈 높이
                return free;
            }
            return y;
        }

        /// <summary>그 x에서 카드가 아무것도 덮지 않는 높이 가운데 y0에 가장 가까운 것 (후보 = 노드 높이 · 피할 칸마다 위 · 아래로 비킨 자리). 없으면 false.</summary>
        private static bool NearestFreeY(float x, float y0, Vector2 card, float lo, float hi, IReadOnlyList<Rect> avoid, out float best)
        {
            best = y0;
            float bestDistance = float.MaxValue;
            for (int i = -1; i < avoid.Count * 2; i++)
            {
                float y = i < 0 ? y0 : (i & 1) == 0 ? avoid[i >> 1].yMin - 8f - card.y * 0.5f : avoid[i >> 1].yMax + 8f + card.y * 0.5f;
                if (y < lo - 1e-3f || y > hi + 1e-3f)
                    continue;
                float d = Mathf.Abs(y - y0);
                if (d >= bestDistance)
                    continue;
                var rect = CardRect(new Vector2(x, y), card);
                bool clear = true;
                for (int k = 0; k < avoid.Count && clear; k++)
                    clear = !avoid[k].Overlaps(rect);
                if (!clear)
                    continue;
                best = y;
                bestDistance = d;
            }
            return bestDistance < float.MaxValue;
        }

        public static Rect CardRect(Vector2 center, Vector2 size) => new Rect(center.x - size.x * 0.5f, center.y - size.y * 0.5f, size.x, size.y);

        // ---------------- ⑨ 자동화 줄 ----------------

        /// <summary>화살표 칸 모양 크기 · 칸 사이 틈 (끝 ↔ 다음 칸 홈) · 위 제목 줄 높이 · 제목 ↔ 칸 틈 · 칸 아래 모듈 그림 크기 · 그림 ↔ 칸 틈 (배율 1).</summary>
        public const float AutoCellSize = 68f, AutoCellGap = 6f, AutoCaption = 18f, AutoCaptionGap = 4f, AutoPicture = 22f, AutoPictureGap = 4f;
        /// <summary>자동화 줄 ↔ 키 안내 · 칩 줄 · 분야 이름 · 왼쪽 이웃 이름 틈 · 카드 틈.</summary>
        public const float AutoRowGap = 12f, AutoCardGap = 10f;
        /// <summary>자동화 줄을 줄여도 이보다 작게는 안 함 (글 · 그림이 읽히게).</summary>
        public const float AutoMinScale = 0.5f;

        /// <summary>화살표 칸 하나 크기 (배율 1).</summary>
        public static Vector2 AutoCellExtent => ResearchNodeGraphic.ArrowExtent(AutoCellSize);

        /// <summary>칸 가운데 사이 (앞 칸 끝이 다음 칸 홈에 들어감, 배율 1).</summary>
        public static float AutoPitch => AutoCellExtent.x - ResearchNodeGraphic.ArrowTipDepth(AutoCellSize) + AutoCellGap;

        /// <summary>줄 전체 폭 · 높이 (배율 1).</summary>
        public static float AutoRowWidth => (ResearchAutomationRow.Cells - 1) * AutoPitch + AutoCellExtent.x;
        public static float AutoRowHeight => AutoCaption + AutoCaptionGap + AutoCellExtent.y + AutoPictureGap + AutoPicture;

        /// <summary>자동화 줄 칸 (제목 줄 · 칸 · 그림 전부, 가운데 기준).</summary>
        public Rect AutomationRow => AutomationFit(out _);

        /// <summary>자동화 줄 배율 (줄기 배율, 위 · 아래가 모자라면 더 줄임 — 최소 <see cref="AutoMinScale"/>).</summary>
        public float AutomationScale
        {
            get
            {
                AutomationFit(out float s);
                return s;
            }
        }

        /// <summary>그 칸 (0 ~ 3) 화살표 가운데.</summary>
        public Vector2 AutomationCell(int index)
        {
            var r = AutomationFit(out float s);
            var e = AutoCellExtent;
            return new Vector2(r.xMin + (e.x * 0.5f + index * AutoPitch) * s, r.yMin + (AutoPicture + AutoPictureGap + e.y * 0.5f) * s);
        }

        /// <summary>그 칸 아래 모듈 그림 가운데.</summary>
        public Vector2 AutomationPicture(int index)
        {
            var r = AutomationFit(out float s);
            return new Vector2(AutomationCell(index).x, r.yMin + AutoPicture * 0.5f * s);
        }

        /// <summary>제목 줄 (왼쪽 위, 줄 폭).</summary>
        public Rect AutomationCaption
        {
            get
            {
                var r = AutomationFit(out float s);
                return new Rect(r.xMin, r.yMax - AutoCaption * s, r.width, AutoCaption * s);
            }
        }

        private Rect AutomationFit(out float scale)
        {
            scale = Scale;
            float left = -Canvas.x * 0.5f + HintInset.x;
            float floor = Hint.yMax + AutoRowGap;
            float top = MidY - NeighborRadius - LabelGap - BelowLabel.y - AutoRowGap; // 왼쪽 이웃 이름 아래 끝
            var chips = ChipRowRect;
            var title = TitleRect;
            for (int pass = 0; pass < 2; pass++)
            {
                float w = AutoRowWidth * scale, h = AutoRowHeight * scale;
                float bottom = floor;
                if (left + w > chips.xMin - AutoRowGap)
                    bottom = Mathf.Max(bottom, chips.yMax + AutoRowGap); // 칩 줄과 가로로 겹치면 그 위 (4:3)
                if (left + w > title.xMin - AutoRowGap)
                    bottom = Mathf.Max(bottom, title.yMax + AutoRowGap);
                if (pass == 1 || bottom + h <= top)
                    return new Rect(left, bottom, w, h);
                scale = Mathf.Max(AutoMinScale, Mathf.Min(scale, (top - bottom) / AutoRowHeight));
            }
            return default;
        }

        /// <summary>자동화 칸 카드 자리 후보 수 (<see cref="AutomationCardCandidate"/>).</summary>
        public const int AutoCardCandidates = 3;

        /// <summary>
        /// ⑨ 자동화 칸 카드 자리 후보 (가운데): 0 = 줄 위 (왼쪽 맞춤 — 높은 화면) · 1 = 줄 오른쪽 · 분야 이름 위 (왼쪽 이웃과 줄기 사이 — 1920 · UI 130 %) ·
        /// 2 = 줄기 오른쪽 · 아래 이웃 위 (4:3 — 왼쪽은 이웃 · 줄기가 막음). 화면 안으로 당김.
        /// </summary>
        public Vector2 AutomationCardCandidate(int index, Vector2 cell, Vector2 card)
        {
            var row = AutomationRow;
            Vector2 c;
            switch (index)
            {
                case 0:
                    c = new Vector2(row.xMin + card.x * 0.5f, row.yMax + AutoCardGap + card.y * 0.5f);
                    break;
                case 1:
                    c = new Vector2(row.xMax + AutoCardGap + card.x * 0.5f, Mathf.Max(row.yMin, TitleRect.yMax + AutoCardGap) + card.y * 0.5f);
                    break;
                default:
                    c = new Vector2(NodeHalfWidth + CardGapRight + card.x * 0.5f, NeighborRect(ResearchScreenSide.Down).yMax + AutoCardGap + card.y * 0.5f);
                    break;
            }
            var screen = new Rect(-Canvas.x * 0.5f + Margin, Bottom + Margin, Canvas.x - 2f * Margin, Canvas.y - 2f * Margin);
            c.x = Mathf.Clamp(c.x, screen.xMin + card.x * 0.5f, Mathf.Max(screen.xMin + card.x * 0.5f, screen.xMax - card.x * 0.5f));
            c.y = Mathf.Clamp(c.y, screen.yMin + card.y * 0.5f, Mathf.Max(screen.yMin + card.y * 0.5f, screen.yMax - card.y * 0.5f));
            return c;
        }

        /// <summary>⑨ 자동화 칸 카드가 꼭 피할 칸 = 카드가 피할 칸 (<see cref="AvoidRects"/> — HUD · 줄기 · 이웃 · 모형 · 칩 줄 · 자동화 줄 …) + 분야 이름 + 아래 알림 줄 띠.</summary>
        public void AutomationCardAvoid(List<Rect> list, float rightY, List<Rect> extra = null)
        {
            AvoidRects(list, rightY, extra);
            list.Add(TitleRect);
            list.Add(StatusBand);
        }

        /// <summary>
        /// ⑨ 자동화 칸 카드 가운데: 후보 (<see cref="AutomationCardCandidate"/>) 차례로 꼭 피할 칸 (hard)을 안 덮는 첫 곳 (줄에 가까운 순서 — 덮어도 되는 칸
        /// (soft — 다리 마름모 · 연계 방패 · 레시피 가지, 고른 동안만 덮음)은 그때 덮어도 됨). 모두 덮으면 hard 넓이가 가장 작은 곳, 같으면 soft가 작은 곳.
        /// </summary>
        public Vector2 PlaceAutomationCard(Vector2 cell, Vector2 card, IReadOnlyList<Rect> hard, IReadOnlyList<Rect> soft = null)
        {
            Vector2 best = default;
            float bestHard = float.MaxValue, bestSoft = float.MaxValue;
            for (int i = 0; i < AutoCardCandidates; i++)
            {
                var c = AutomationCardCandidate(i, cell, card);
                var rect = CardRect(c, card);
                float h = OverlapArea(rect, hard), s = OverlapArea(rect, soft);
                if (h <= 1e-3f)
                    return c; // 줄에 가까운 첫 자리
                if (h < bestHard - 1e-3f || (Mathf.Abs(h - bestHard) <= 1e-3f && s < bestSoft - 1e-3f))
                {
                    best = c;
                    bestHard = h;
                    bestSoft = s;
                }
            }
            return best;
        }

        /// <summary>카드가 칸들과 겹치는 넓이 합.</summary>
        public static float OverlapArea(Rect card, IReadOnlyList<Rect> rects)
        {
            if (rects == null)
                return 0f;
            float area = 0f;
            for (int k = 0; k < rects.Count; k++)
                area += Area(Intersect(rects[k], card));
            return area;
        }

        /// <summary>카드가 피할 칸을 하나도 덮지 않는지 (④ 안내 카드가 고정 카드를 피할 자리가 없으면 고정 카드만 덮게 다시 놓을 때).</summary>
        public static bool IsClear(Rect card, IReadOnlyList<Rect> avoid)
        {
            for (int i = 0; i < avoid.Count; i++)
                if (avoid[i].Overlaps(card))
                    return false;
            return true;
        }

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
