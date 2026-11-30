using System;
using System.Collections.Generic;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ⑥ 한 층의 다리 마름모 넷 (docs/DESIGN_research_screen.md 1-4 · 1-5 ④, 사용자 결정 Q8): 줄기 ↔ 이웃 노드 연결선 가운데 (<see cref="ResearchTreeLayout.BridgeSlot"/>).
    /// - 마름모 두 겹: 바깥 테 = 2차 · 안 마름모 = 1차 + 가운데 다리 아이콘. 겹마다 상태 모양 (<see cref="NodeLooks.ForBridge"/> — 밝기 · 윤곽 · 움직임 · 배지, 색은 강조색 하나):
    ///   빈자리 = 점선 20 % · 아직 = 자물쇠 없이 가는 실선 · 시작 가능 = 숨쉬기 · 진행 중 = 그 겹의 테가 차오름 · 멈춤 = 깜빡임 + 멈춤 배지 · 켜짐 = 굵은 실선 + 채움 + 번짐.
    ///   효과 규칙이 닫힘 = 왼쪽 아래 해금 선택 배지 (겹친 카드), 해금 줄 칩에 마우스 = 그 규칙을 쓰는 마름모도 숨쉼 (⑤ <see cref="ResearchTreeLayer.SetMarkedRule"/>)
    /// - 빈 다리 자리 (그 쌍에 다리 데이터가 없음) = 점선 마름모 + 그 두 분야를 지나는 레시피 그림 작게 (<see cref="ResearchTreeLayout.CrossNode"/>, 공개 전 = 그림 없음 · 그림자 = 실루엣)
    /// - 선 (줄기 ↔ 마름모 ↔ 이웃): 다리를 하나라도 마침 = 밝은 실선 + 흐르는 빛 (줄기 → 이웃, 듬성듬성), 진행 중 = 실선, 시작 가능 = 숨쉬기,
    ///   그 밖 = 조건 (Lv) 을 채운 쪽만 가는 실선 · 아닌 쪽은 흐린 점선, 빈자리 = 흐린 점선 (②의 선 그대로)
    /// - 완료 순간 = 두 겹이 번쩍 (<see cref="Flash"/>) · 정팔면체 모형 그 모서리는 다리 단계를 읽어 밝아짐 (<see cref="ResearchOctaModel"/>)
    /// 모양 바꾸기 (<see cref="Show"/>)는 0.25초마다, 움직임 (<see cref="Tick"/>)은 프레임마다 (할당 없음, 바뀐 색만 씀).
    /// </summary>
    public sealed class ResearchBridgeView
    {
        private const int MaxDots = 12;

        private sealed class Slot
        {
            public ResearchNodeGraphic Outer, Inner;
            public readonly ResearchNodeGraphic[] Cross = new ResearchNodeGraphic[ResearchTreeLayout.MaxCross];
            public ResearchLink A, B;
            public Vector2 Center, From, GapStart, GapEnd, To;
            public ResearchTreeLayer.LinkLook LookA = (ResearchTreeLayer.LinkLook)(-1), LookB = (ResearchTreeLayer.LinkLook)(-1);
            public int CrossCount;
            public float Flash;
            public StationRule Rule;
            public bool Lit;
        }

        private readonly Slot[] _slots = new Slot[4];
        private readonly Image[] _dots = new Image[MaxDots];
        private Image _select;
        private ResearchTreeLayout _layout;
        private bool _hasLayout;
        private float _rightY;
        private int _selected = -1;
        private Rect _resource; // 실제 자원 창 자리 (지나는 레시피 그림이 닿지 않게, 없으면 default)

        /// <summary>실제 자원 창 자리 (층이 받을 때 함께) — 낮은 화면에서 그림 수를 줄이는 데 씀 (<see cref="ResearchTreeLayout.CrossFit"/>).</summary>
        public void SetResource(Rect resource) => _resource = resource;

        /// <summary>마름모 가운데 (층 안 좌표).</summary>
        public Vector2 Center(ResearchScreenSide side) => _slots[(int)side].Center;

        /// <summary>그 자리의 지나는 레시피 그림 수 (다리가 있으면 0).</summary>
        public int CrossCount(ResearchScreenSide side) => _slots[(int)side].CrossCount;

        public static ResearchBridgeView Create(HoloUi ui, RectTransform nodes, RectTransform glows, RectTransform links, RectTransform flow,
            Action<ResearchScreenSide> enter, Action<ResearchScreenSide> exit, Action<ResearchScreenSide> click)
        {
            var view = new ResearchBridgeView();
            for (int i = 0; i < 4; i++)
            {
                var side = (ResearchScreenSide)i;
                var s = new Slot
                {
                    A = ResearchLink.Create(links, $"Link{side}A"),
                    B = ResearchLink.Create(links, $"Link{side}B"),
                };
                for (int k = 0; k < s.Cross.Length; k++)
                {
                    var c = ResearchNodeGraphic.Create(ui, nodes, glows, ResearchNodeGraphic.Shape.Square, ResearchTreeLayout.CrossSize, 11f, $"Bridge{side}Cross{k}", badges: false);
                    c.DisableHit();
                    c.SetVisible(false);
                    s.Cross[k] = c;
                }
                s.Outer = ResearchNodeGraphic.Create(ui, nodes, glows, ResearchNodeGraphic.Shape.Diamond, ResearchTreeLayout.BridgeSize, 12f, $"Bridge{side}");
                s.Outer.Listen(() => enter?.Invoke(side), () => exit?.Invoke(side), () => click?.Invoke(side));
                s.Inner = ResearchNodeGraphic.Create(ui, nodes, glows, ResearchNodeGraphic.Shape.Diamond, ResearchTreeLayout.BridgeInnerSize, 13f, $"Bridge{side}Inner", badges: false);
                s.Inner.DisableHit(); // 바깥 테 하나가 마우스를 받음 (올림 · 내림이 깜빡이지 않게)
                s.Outer.SetLook(NodeLooks.Empty, 0f);
                s.Inner.SetLook(NodeLooks.Empty, 0f);
                view._slots[i] = s;
            }
            for (int i = 0; i < MaxDots; i++)
            {
                var rt = HoloUi.Rect($"BridgeFlow{i}", flow);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = Vector2.one * ResearchTreeLayer.FlowDotSize;
                var dot = rt.gameObject.AddComponent<Image>();
                dot.sprite = ResearchNodeSprites.Dot;
                dot.raycastTarget = false;
                dot.enabled = false;
                view._dots[i] = dot;
            }
            var sel = HoloUi.Rect("SelectedBridge", nodes);
            sel.anchorMin = sel.anchorMax = sel.pivot = new Vector2(0.5f, 0.5f);
            sel.sizeDelta = Vector2.one * ResearchNodeSprites.ImageSize(ResearchTreeLayout.BridgeSize + 14f);
            view._select = sel.gameObject.AddComponent<Image>();
            view._select.sprite = ResearchNodeSprites.DiamondOutline(NodeOutline.Thin);
            view._select.raycastTarget = false;
            view._select.color = NodeLooks.Tint(1f, 0.9f);
            view._select.enabled = false;
            return view;
        }

        // ---------------- 자리 ----------------

        /// <summary>화면 크기 · 오른쪽 이웃 높이가 바뀌면 그 자리의 마름모 · 그림 · 선을 다시 놓음.</summary>
        public void Place(ResearchTreeLayout layout, ResearchScreenSide side, float rightY)
        {
            _layout = layout;
            _hasLayout = true;
            if (side == ResearchScreenSide.Right)
                _rightY = rightY;
            var s = _slots[(int)side];
            layout.NeighborLink(side, rightY, out var a, out var b);
            s.From = a;
            s.To = b;
            s.Center = (a + b) * 0.5f;
            var d = b - a;
            float length = d.magnitude, gap = ResearchTreeLayout.BridgeGap;
            if (length > gap + 12f)
            {
                var dir = d / length;
                s.GapStart = s.Center - dir * gap * 0.5f;
                s.GapEnd = s.Center + dir * gap * 0.5f;
            }
            else
                s.GapStart = s.GapEnd = b;
            float scale = layout.Scale;
            s.Outer.Place(s.Center, scale);
            s.Inner.Place(s.Center, scale);
            for (int k = 0; k < s.Cross.Length; k++)
                s.Cross[k].Place(layout.CrossNode(side, rightY, k), scale);
            PlaceLinks(s);
            foreach (var dot in _dots)
                dot.rectTransform.sizeDelta = Vector2.one * ResearchTreeLayer.FlowDotSize * scale;
            PlaceSelect();
        }

        private void PlaceLinks(Slot s)
        {
            var la = (int)s.LookA >= 0 ? s.LookA : ResearchTreeLayer.LinkLook.Future;
            var lb = (int)s.LookB >= 0 ? s.LookB : ResearchTreeLayer.LinkLook.Future;
            float scale = _hasLayout ? _layout.Scale : 1f;
            // 점선은 ②처럼 배율 없이 (가는 선이 더 가늘어지지 않게), 실선은 줄기 선과 같이 배율
            s.A.Set(s.From, s.GapStart, ResearchTreeLayer.Dashed(la) ? ResearchTreeLayer.DashThickness : ResearchTreeLayer.Thickness(la) * scale, ResearchTreeLayer.Dashed(la));
            s.B.Set(s.GapEnd, s.To, ResearchTreeLayer.Dashed(lb) ? ResearchTreeLayer.DashThickness : ResearchTreeLayer.Thickness(lb) * scale, ResearchTreeLayer.Dashed(lb));
        }

        /// <summary>
        /// 마름모 자리 + (빈자리면) 지나는 레시피 그림 칸 상자들 (층 안 좌표 + offset = 미끄러짐) — 카드가 덮지 않게. 할당 없음.
        /// </summary>
        public void AddRects(List<Rect> list, Vector2 offset)
        {
            if (!_hasLayout)
                return;
            foreach (ResearchScreenSide side in ResearchScreenLayout.Sides)
            {
                var r = _layout.BridgeRect(side, side == ResearchScreenSide.Right ? _rightY : _layout.MidY);
                r.position += offset;
                list.Add(r);
                int n = _slots[(int)side].CrossCount;
                if (n > 0)
                {
                    var c = _layout.CrossRect(side, side == ResearchScreenSide.Right ? _rightY : _layout.MidY, n);
                    c.position += offset;
                    list.Add(c);
                }
            }
        }

        /// <summary>그 마름모 + 지나는 레시피 그림 칸 (층 안 좌표) — 카드가 그 오른쪽 · 왼쪽에 섬.</summary>
        public Rect Area(ResearchScreenSide side)
        {
            if (!_hasLayout)
                return default;
            float y = side == ResearchScreenSide.Right ? _rightY : _layout.MidY;
            var r = _layout.BridgeRect(side, y);
            int n = _slots[(int)side].CrossCount;
            return n > 0 ? ResearchTreeLayout.Union(r, _layout.CrossRect(side, y, n)) : r;
        }

        /// <summary>고른 마름모 (-1 = 없음, 0 ~ 3 = 그 쪽).</summary>
        public void SetSelected(int side)
        {
            _selected = side;
            PlaceSelect();
        }

        private void PlaceSelect()
        {
            bool on = _selected >= 0 && _selected < 4 && _hasLayout;
            _select.enabled = on;
            if (!on)
                return;
            _select.rectTransform.anchoredPosition = _slots[_selected].Center;
            _select.rectTransform.localScale = new Vector3(_layout.Scale, _layout.Scale, 1f);
        }

        // ---------------- 내용 ----------------

        /// <summary>다리 모델 넷을 마름모 · 그림 · 선으로 (0.25초마다 · 돌 때). info = 상하좌우 이웃 (판에 없는 분야 = 흐린 선).</summary>
        public void Show(ResearchBridgeModel model, IReadOnlyList<ResearchNeighborNode> info)
        {
            foreach (ResearchScreenSide side in ResearchScreenLayout.Sides)
            {
                var s = _slots[(int)side];
                var node = model.Node(side);
                bool hasNeighbor = info != null && (int)side < info.Count && info[(int)side].Data != null;
                // 마름모 두 겹
                var inner = NodeLooks.ForBridge(node.Inner);
                var outer = NodeLooks.ForBridge(node.Outer);
                if (node.Inner.State == ResearchNodeState.Paused && outer.Badge == NodeBadge.None) // 배지는 바깥 테 하나가 맡음 (안 마름모가 작아서)
                    outer = new NodeLook(outer.Outline, outer.Ring, outer.Filled, outer.Brightness, outer.Peak, outer.Motion, NodeBadge.Pause, outer.Glow);
                s.Outer.SetLook(outer, node.Outer.Progress);
                s.Inner.SetLook(inner, node.Inner.Progress);
                s.Inner.SetIcon(node.Bridge != null && !string.IsNullOrEmpty(node.Bridge.Icon) ? node.Bridge.Icon : null);
                s.Outer.SetRuleBadge(node.RuleClosed);
                s.Outer.SetTag(ResearchQueueUi.Tag(node.Queued)); // ⑩-1 연구 대기열 차례 (담긴 단계는 카드 글)
                s.Rule = node.Rule;
                // 빈 다리 자리 = 지나는 레시피 그림 (낮은 화면에서 자리가 모자라면 줄임 — 카드 글에는 다 나옴)
                int n = node.IsEmpty ? node.Cross.Count : 0;
                if (n > 0 && _hasLayout)
                    n = _layout.CrossFit(side, side == ResearchScreenSide.Right ? _rightY : _layout.MidY, _resource, n);
                s.CrossCount = n;
                for (int k = 0; k < s.Cross.Length; k++)
                {
                    var g = s.Cross[k];
                    bool on = k < n;
                    g.SetVisible(on);
                    if (!on)
                        continue;
                    var recipe = node.Cross[k];
                    var state = k < node.CrossState.Count ? node.CrossState[k] : RecipeState.Hidden;
                    g.SetLook(NodeLooks.ForCross(state), 0f);
                    g.SetPicture(recipe != null && recipe.Result != null ? recipe.Result.Icon : null, state != RecipeState.Hidden); // 공개 전 = 그림 없음
                }
                // 선
                var la = LinkLook(node, centerSide: true, hasNeighbor);
                var lb = LinkLook(node, centerSide: false, hasNeighbor);
                s.Lit = la == ResearchTreeLayer.LinkLook.Lit && lb == ResearchTreeLayer.LinkLook.Lit;
                if ((la != s.LookA || lb != s.LookB) && _hasLayout)
                {
                    s.LookA = la;
                    s.LookB = lb;
                    PlaceLinks(s);
                }
                s.LookA = la;
                s.LookB = lb;
            }
        }

        /// <summary>
        /// 선 모양 (centerSide = 줄기 ↔ 마름모, 아니면 마름모 ↔ 이웃): 한 단계라도 마침 = 켜진 길 (밝은 실선 + 흐르는 빛), 진행 중 · 멈춤 = 실선,
        /// 지금 시작 가능 = 숨쉬기, 그 밖 = 그 쪽 분야가 다음 단계 조건 레벨을 채웠으면 가는 실선 · 아니면 흐린 점선. 빈자리 = 흐린 점선 (이웃이 판에 없으면 더 흐림).
        /// </summary>
        public static ResearchTreeLayer.LinkLook LinkLook(ResearchBridgeNode node, bool centerSide, bool hasNeighbor = true)
        {
            if (node == null || node.IsEmpty)
                return hasNeighbor ? ResearchTreeLayer.LinkLook.Future : ResearchTreeLayer.LinkLook.Empty;
            if (node.Stage >= 1)
                return ResearchTreeLayer.LinkLook.Lit;
            var run = node.Running;
            if (run != null)
                return run.State == ResearchNodeState.Paused ? ResearchTreeLayer.LinkLook.Paused : ResearchTreeLayer.LinkLook.Active;
            var next = node.Next;
            if (next == null)
                return ResearchTreeLayer.LinkLook.Future;
            if (next.CanStartNow)
                return ResearchTreeLayer.LinkLook.Breathe;
            return (centerSide ? next.CenterMet : next.NeighborMet) ? ResearchTreeLayer.LinkLook.Waiting : ResearchTreeLayer.LinkLook.Future;
        }

        /// <summary>그 다리 단계가 끝남: 두 겹이 한 번 번쩍.</summary>
        public void Flash(ResearchScreenSide side) => _slots[(int)side].Flash = 1f;

        /// <summary>다른 분야로 바뀜 = 번쩍임을 버림.</summary>
        public void ClearFlash()
        {
            foreach (var s in _slots)
                s.Flash = 0f;
        }

        // ---------------- 움직임 ----------------

        /// <summary>프레임마다 (unscaled 시간): 선 밝기 · 마름모 숨쉬기 · 깜빡임 · 번쩍 · 켜진 선 위 흐르는 빛. hoverSide = 마우스가 올라간 마름모 (-1 = 없음).</summary>
        public void Tick(float time, float dt, StationRule marked, int hoverSide)
        {
            if (!_hasLayout)
                return;
            float scale = _layout.Scale;
            float mark = marked != StationRule.None ? NodeLooks.Mark(time) : 0f;
            int dots = 0;
            float gap = ResearchTreeLayer.FlowGap * scale, wave = time * ResearchTreeLayer.FlowSpeed * scale;
            for (int i = 0; i < 4; i++)
            {
                var s = _slots[i];
                s.A.SetColor(NodeLooks.Tint(ResearchTreeLayer.LinkBrightness(s.LookA, time)));
                s.B.SetColor(NodeLooks.Tint(ResearchTreeLayer.LinkBrightness(s.LookB, time)));
                if (s.Flash > 0f)
                    s.Flash = Mathf.Max(0f, s.Flash - dt / ResearchTreeLayer.FlashSeconds);
                float f = s.Flash * s.Flash;
                float hover = hoverSide == i ? 1f : 0f;
                float m = (s.Rule & marked) != 0 ? mark : 0f;
                s.Outer.Animate(time, 0f, f, hover, m);
                s.Inner.Animate(time, 0f, f, hover, m);
                for (int k = 0; k < s.CrossCount; k++)
                    s.Cross[k].Animate(time);
                if (!s.Lit || dots >= MaxDots)
                    continue;
                // 켜진 길 위 흐르는 빛: 줄기 → 마름모 (A) → 이웃 (B), 마름모 밑 틈은 건너뜀
                float la = Vector2.Distance(s.From, s.GapStart), lb = Vector2.Distance(s.GapEnd, s.To);
                float total = la + lb;
                if (total <= 1f)
                    continue;
                float fade = ResearchTreeLayer.FlowFade * scale;
                for (float d = Mathf.Repeat(wave, gap); d <= total && dots < MaxDots; d += gap)
                {
                    Vector2 p;
                    float local;
                    if (d <= la)
                    {
                        p = Vector2.Lerp(s.From, s.GapStart, la > 1e-3f ? d / la : 0f);
                        local = Mathf.Min(d, la - d);
                    }
                    else
                    {
                        float e = d - la;
                        p = Vector2.Lerp(s.GapEnd, s.To, lb > 1e-3f ? e / lb : 0f);
                        local = Mathf.Min(e, lb - e);
                    }
                    var dot = _dots[dots++];
                    dot.rectTransform.anchoredPosition = p;
                    dot.color = NodeLooks.Tint(1f, ResearchTreeLayer.FlowAlpha * Mathf.Clamp01(local / Mathf.Max(1f, fade)));
                    if (!dot.enabled)
                        dot.enabled = true;
                }
            }
            for (int i = dots; i < MaxDots; i++)
                if (_dots[i].enabled)
                    _dots[i].enabled = false;
        }
    }
}
