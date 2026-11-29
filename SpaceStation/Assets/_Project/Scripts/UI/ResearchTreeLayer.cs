using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ③ 한 층 (docs/DESIGN_research_screen.md ③ 모양 결정 "A 줄기와 가지"): 줄기 육각 노드 8 (Lv.1 아래 → Lv.8 위) + 이웃 분야 둥근 노드 4 +
    /// 노드 사이 선 + 마친 길 위 흐르는 빛 + 시작 가능 노드의 비용 칩 + 고른 노드 테두리 + 분야 이름 (줄기 왼쪽 Lv.1 ~ 2 옆). 화면 (<see cref="ResearchScreen"/>)은 이 층을 둘 두고 돌 때 미끄러뜨림 (1-3).
    /// - 선: 마친 길 = 밝은 실선 + 그 위를 아래 → 위로 천천히 흐르는 부드러운 빛 점 (선 굵기만 한 둥근 빛, 듬성듬성 — 가는 빛줄기 · 작은 점 빽빽 금지),
    ///   시작 가능한 다음 노드까지 = 실선 숨쉬기 (노드와 같은 박자 2초), 그 뒤 = 흐린 점선, 줄기 ↔ 이웃 = 흐린 점선 (가운데는 ⑥ 다리 마름모 자리로 비움)
    /// - 완료 순간 (<see cref="PlayCompletion"/>): 빛 하나가 아래 노드에서 그 노드까지 선을 따라 달려가 닿으면 불이 들어옴 (짧은 번짐 + 살짝 커짐)
    /// - 오른쪽 (④ 레시피 가지) · 왼쪽 (⑧ 연계 가지) 자리는 비움 — 그 줄 높이 = <see cref="ResearchTreeLayout.Level"/>
    /// 갱신 (<see cref="Show"/>)은 0.25초마다 · 돌 때만, 움직임 (<see cref="Tick"/>)은 프레임마다 (할당 없음, 바뀐 색만 씀).
    /// </summary>
    public sealed class ResearchTreeLayer
    {
        public sealed class Hooks
        {
            public Action<int> Enter, Exit, Click;
            public Action<ResearchScreenSide> NeighborEnter, NeighborExit, NeighborClick;
        }

        // 선 굵기 (캔버스 단위, 배율 전)
        public const float LitThickness = 5f, NextThickness = 3f, DashThickness = 2.5f;
        // 빛 흐름 (③ 모양 결정 3)
        /// <summary>흐르는 빛 점 지름 (부드러운 끝 — 진한 가운데는 마친 선 굵기쯤).</summary>
        public const float FlowDotSize = 14f;
        /// <summary>점 사이 (노드 두 칸쯤 = 듬성듬성).</summary>
        public const float FlowGap = 156f;
        /// <summary>흐르는 빠르기 (캔버스 단위 / 초, 아래 → 위).</summary>
        public const float FlowSpeed = 36f;
        /// <summary>길 끝에서 나타나고 사라지는 거리.</summary>
        public const float FlowFade = 18f;
        public const float FlowAlpha = 0.9f;
        /// <summary>점이 노드를 지날 때 그 노드 빛 번짐에 더하는 양.</summary>
        public const float FlowNodeGlow = 0.16f;
        // 완료 연출
        public const float RunSeconds = 0.5f, FlashSeconds = 0.7f, RunnerSize = 22f;
        private const int MaxDots = 6;
        private const float NeighborSize = ResearchTreeLayout.NeighborRadius * 2f;

        private enum LinkLook
        {
            Empty,
            Future,
            Waiting,
            Breathe,
            Active,
            Paused,
            Lit,
        }

        private readonly RectTransform _root;
        private readonly CanvasGroup _group;
        private readonly ResearchNodeGraphic[] _levels = new ResearchNodeGraphic[ResearchTreeModel.Levels];
        private readonly TMP_Text[] _lvLabels = new TMP_Text[ResearchTreeModel.Levels];
        private readonly ResearchNodeState[] _lvShown = new ResearchNodeState[ResearchTreeModel.Levels];
        private readonly ResearchLink[] _stem = new ResearchLink[ResearchTreeModel.Levels - 1];
        private readonly LinkLook[] _stemLook = new LinkLook[ResearchTreeModel.Levels - 1];
        private readonly ResearchNodeGraphic[] _neighbors = new ResearchNodeGraphic[4];
        private readonly TMP_Text[] _neighborLabels = new TMP_Text[4];
        private readonly ResearchLink[] _neighborA = new ResearchLink[4], _neighborB = new ResearchLink[4];
        private readonly ResearchNeighborNode[] _info = new ResearchNeighborNode[4];
        private readonly float[] _neighborFlash = new float[4];
        private readonly Image[] _dots = new Image[MaxDots];
        private readonly float[] _dotY = new float[MaxDots];
        private readonly float[] _flash = new float[ResearchTreeModel.Levels];
        private readonly Image _runner, _select;
        private readonly RectTransform _chip;
        private readonly TMP_Text _chipText;
        private TMP_Text _title;
        private readonly Dictionary<TMP_Text, string> _texts = new Dictionary<TMP_Text, string>();

        private ResearchTreeLayout _layout;
        private bool _hasLayout;
        private float _rightY;
        private ResearchScreenLayout _shown;
        private bool _hasShown;
        private int _chipLevel;
        private int _selected, _hover = 0;
        private int _hoverNeighbor = -1;
        private int _runLevel;
        private float _runT = -1f;
        private int _dotCount;

        public ResearchTreeModel Model { get; } = new ResearchTreeModel();
        public RectTransform Root => _root;
        public bool HasShown => _hasShown;
        /// <summary>지금 그린 배치 (가운데 · 이웃).</summary>
        public ResearchScreenLayout Shown => _shown;
        public ResearchTreeLayout Layout => _layout;
        public float RightY => _rightY;

        private ResearchTreeLayer(RectTransform root, CanvasGroup group, Image runner, Image select, RectTransform chip, TMP_Text chipText)
        {
            _root = root;
            _group = group;
            _runner = runner;
            _select = select;
            _chip = chip;
            _chipText = chipText;
        }

        public static ResearchTreeLayer Create(HoloUi ui, RectTransform parent, string name, Hooks hooks)
        {
            var root = HoloUi.Rect(name, parent);
            HoloUi.Stretch(root);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            var glows = Container("Glows", root);
            var links = Container("Links", root);
            var flow = Container("Flow", root);
            var nodes = Container("Nodes", root);
            var neighbors = Container("Neighbors", root);

            var select = Img(nodes, "Selected", ResearchNodeSprites.HexOutline(NodeOutline.Thin), ResearchNodeSprites.ImageSize(ResearchTreeLayout.BaseNode + 22f));
            select.color = NodeLooks.Tint(1f, 0.9f);
            select.enabled = false;

            var runner = Img(neighbors, "Runner", ResearchNodeSprites.Dot, RunnerSize); // 줄기 노드 위로 지나감 (완료 빛이 노드 뒤에 가려지지 않게)
            runner.enabled = false;

            // 비용 칩 (시작 가능 노드 오른쪽 — 어두운 바탕 + 아이콘 · 값 · 시간)
            var chip = HoloUi.Rect("CostChip", nodes);
            chip.anchorMin = chip.anchorMax = new Vector2(0.5f, 0.5f);
            chip.pivot = new Vector2(0f, 0.5f);
            chip.sizeDelta = new Vector2(120f, 26f);
            var chipBack = chip.gameObject.AddComponent<Image>();
            chipBack.sprite = ui.ButtonSprite;
            chipBack.type = Image.Type.Sliced;
            chipBack.color = new Color(0.02f, 0.06f, 0.1f, 0.85f);
            chipBack.raycastTarget = false;
            var chipText = ui.Label(chip, "", 14f, TextAlignmentOptions.Center);
            HoloUi.Stretch(chipText.rectTransform);
            chip.gameObject.SetActive(false);

            var layer = new ResearchTreeLayer(root, group, runner, select, chip, chipText);

            for (int i = 0; i < layer._stem.Length; i++)
                layer._stem[i] = ResearchLink.Create(links, $"Stem{i + 1}");
            for (int i = 0; i < 4; i++)
            {
                layer._neighborA[i] = ResearchLink.Create(links, $"Link{(ResearchScreenSide)i}A");
                layer._neighborB[i] = ResearchLink.Create(links, $"Link{(ResearchScreenSide)i}B");
            }
            for (int i = 0; i < MaxDots; i++)
            {
                layer._dots[i] = Img(flow, $"Flow{i}", ResearchNodeSprites.Dot, FlowDotSize);
                layer._dots[i].enabled = false;
            }
            for (int i = 0; i < layer._levels.Length; i++)
            {
                int level = i + 1;
                var node = ResearchNodeGraphic.Create(ui, nodes, glows, ResearchNodeGraphic.Shape.Hex, ResearchTreeLayout.BaseNode, 26f, $"Lv{level}");
                node.Listen(() => hooks?.Enter?.Invoke(level), () => hooks?.Exit?.Invoke(level), () => hooks?.Click?.Invoke(level));
                layer._levels[i] = node;
                var lv = ui.Label(node.Root, $"Lv.{level}", 14f, TextAlignmentOptions.MidlineRight);
                var lrt = lv.rectTransform;
                lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0.5f);
                lrt.pivot = new Vector2(1f, 0.5f);
                lrt.anchoredPosition = new Vector2(-(ResearchTreeLayout.BaseNode * 0.4330127f + 6f), 0f);
                lrt.sizeDelta = new Vector2(ResearchTreeLayout.LvLabelWidth, 22f);
                layer._lvLabels[i] = lv;
                layer._lvShown[i] = (ResearchNodeState)(-1);
            }
            chip.SetAsLastSibling();
            for (int i = 0; i < 4; i++)
            {
                var side = (ResearchScreenSide)i;
                var node = ResearchNodeGraphic.Create(ui, neighbors, glows, ResearchNodeGraphic.Shape.Circle, NeighborSize, 28f, $"Neighbor{side}");
                node.Listen(() => hooks?.NeighborEnter?.Invoke(side), () => hooks?.NeighborExit?.Invoke(side), () => hooks?.NeighborClick?.Invoke(side));
                layer._neighbors[i] = node;
                bool beside = ResearchTreeLayout.LabelBeside(side);
                var label = ui.Label(neighbors, "", 16f, beside ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Top);
                label.lineSpacing = -4f;
                var lrt = label.rectTransform;
                lrt.anchorMin = lrt.anchorMax = lrt.pivot = new Vector2(0.5f, 0.5f);
                lrt.sizeDelta = beside ? ResearchTreeLayout.SideLabel : ResearchTreeLayout.BelowLabel;
                HoloUi.Glow(label, 0.35f);
                layer._neighborLabels[i] = label;
            }

            // 가운데 분야 이름 (줄기 왼쪽 아래 — 지금 어느 분야인지)
            var title = ui.Label(neighbors, "", 24f, TextAlignmentOptions.MidlineRight);
            title.lineSpacing = -2f;
            var trt = title.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.pivot = new Vector2(1f, 0.5f);
            trt.sizeDelta = ResearchTreeLayout.TitleSize;
            HoloUi.Glow(title, 0.45f);
            layer._title = title;
            return layer;
        }

        private static RectTransform Container(string name, RectTransform parent)
        {
            var rt = HoloUi.Rect(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        private static Image Img(RectTransform parent, string name, Sprite sprite, float size)
        {
            var rt = HoloUi.Rect(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            img.color = Color.white;
            return img;
        }

        // ---------------- 자리 ----------------

        /// <summary>화면 크기가 바뀌면 (처음 · 해상도 · UI 크기) 자리를 다시.</summary>
        public void ApplyLayout(ResearchTreeLayout layout)
        {
            _layout = layout;
            _hasLayout = true;
            _rightY = layout.MidY;
            for (int i = 0; i < _levels.Length; i++)
                _levels[i].Place(layout.Level(i + 1), layout.Scale);
            float half = layout.NodeHeight * 0.5f;
            for (int i = 0; i < _stem.Length; i++)
                _stem[i].Set(layout.Level(i + 1) + new Vector2(0f, half), layout.Level(i + 2) - new Vector2(0f, half), Thickness(_stemLook[i]) * layout.Scale, Dashed(_stemLook[i]));
            foreach (var side in ResearchScreenLayout.Sides)
                PlaceNeighbor(side);
            _runner.rectTransform.sizeDelta = Vector2.one * RunnerSize * layout.Scale;
            foreach (var dot in _dots)
                dot.rectTransform.sizeDelta = Vector2.one * FlowDotSize * layout.Scale;
            PlaceSelect();
            PlaceChip();
            _title.rectTransform.anchoredPosition = layout.TitleAnchor;
        }

        /// <summary>오른쪽 이웃 높이 (자원 창을 피해 아래로, <see cref="ResearchTreeLayout.RightNeighborY"/>).</summary>
        public void SetRightY(float y)
        {
            if (!_hasLayout || Mathf.Abs(y - _rightY) < 0.5f)
                return;
            _rightY = y;
            PlaceNeighbor(ResearchScreenSide.Right);
        }

        private Vector2 NeighborCenter(ResearchScreenSide side)
            => side == ResearchScreenSide.Right ? new Vector2(_layout.SideX, _rightY) : _layout.Neighbor(side);

        private void PlaceNeighbor(ResearchScreenSide side)
        {
            int i = (int)side;
            var center = NeighborCenter(side);
            _neighbors[i].Place(center, 1f);
            _neighborLabels[i].rectTransform.anchoredPosition = center + ResearchTreeLayout.LabelOffset(side);
            _layout.NeighborLink(side, _rightY, out var a, out var b);
            var d = b - a;
            float length = d.magnitude;
            float gap = ResearchTreeLayout.BridgeGap;
            if (length > gap + 12f)
            {
                var dir = d / length;
                var mid = (a + b) * 0.5f;
                _neighborA[i].Set(a, mid - dir * gap * 0.5f, DashThickness, true);
                _neighborB[i].Set(mid + dir * gap * 0.5f, b, DashThickness, true);
            }
            else
            {
                _neighborA[i].Set(a, b, DashThickness, true);
                _neighborB[i].Set(b, b, DashThickness, true);
            }
        }

        /// <summary>그 레벨 노드 가운데 (연구 화면 가운데 기준, 지금 미끄러진 만큼 포함).</summary>
        public Vector2 NodePosition(int level) => _layout.Level(level) + _root.anchoredPosition;

        /// <summary>이웃 노드 가운데 (미끄러짐 포함).</summary>
        public Vector2 NeighborPosition(ResearchScreenSide side) => NeighborCenter(side) + _root.anchoredPosition;

        // ---------------- 미끄러짐 ----------------

        /// <summary>층 자리 · 밝기 · 마우스 (돌 때 앞 층 = 들어옴, 뒤 층 = 나감).</summary>
        public void SetSlide(Vector2 offset, float alpha, bool interactive)
        {
            if (_root.anchoredPosition != offset)
                _root.anchoredPosition = offset;
            if (!Mathf.Approximately(_group.alpha, alpha))
                _group.alpha = alpha;
            _group.blocksRaycasts = interactive;
            _group.interactable = interactive;
        }

        public void SetVisible(bool on)
        {
            if (_root.gameObject.activeSelf != on)
                _root.gameObject.SetActive(on);
        }

        public bool Visible => _root.gameObject.activeSelf;

        // ---------------- 내용 ----------------

        /// <summary>그 배치의 가운데 분야 노드 8 · 이웃 4를 지금 상태로 (0.25초마다 · 돌 때).</summary>
        /// <param name="usePoint">연구 포인트 할인을 켜 두었는지 (다음 레벨 판정 · 비용, 옛 창과 같이)</param>
        public void Show(StationSimulation sim, ResearchScreenLayout layout, bool usePoint, bool tutorialAllowed)
        {
            if (_hasShown && !_shown.Equals(layout))
            {
                _runT = -1f; // 다른 분야로 바뀌면 완료 연출은 버림
                _runner.enabled = false;
                for (int i = 0; i < _flash.Length; i++)
                    _flash[i] = 0f;
            }
            _shown = layout;
            _hasShown = true;
            Model.Refresh(sim, layout.Center, usePoint);
            string fieldIcon = ResearchStatIcons.Field(Model.Data, layout.Center);
            SetText(_title, $"<size=125%>{HudTheme.Icon(fieldIcon)}</size> <b>{ResearchStatIcons.FieldName(Model.Data, layout.Center)}</b>\n" +
                            $"<size=70%><color={HudText.Muted}>{(Model.Data != null ? $"Lv.{Model.Level} / {Model.MaxLevel}" : "준비 중")}</color></size>");
            for (int i = 0; i < _levels.Length; i++)
            {
                var node = Model.Node(i + 1);
                ApplyNode(i + 1);
                _levels[i].SetIcon(node.Data != null ? ResearchStatIcons.FirstEffect(node.Data, fieldIcon) : null);
                if (_lvShown[i] != node.State)
                {
                    _lvShown[i] = node.State;
                    _lvLabels[i].color = LvColor(node.State);
                }
            }
            for (int i = 0; i < _stem.Length; i++)
            {
                var look = StemLook(Model.Node(i + 1), Model.Node(i + 2));
                if (look != _stemLook[i] && _hasLayout)
                {
                    float half = _layout.NodeHeight * 0.5f;
                    _stem[i].Set(_layout.Level(i + 1) + new Vector2(0f, half), _layout.Level(i + 2) - new Vector2(0f, half), Thickness(look) * _layout.Scale, Dashed(look));
                }
                _stemLook[i] = look;
            }
            ShowChip();
            foreach (var side in ResearchScreenLayout.Sides)
            {
                int i = (int)side;
                var info = ResearchTreeModel.Neighbor(sim, layout.At(side), tutorialAllowed);
                _info[i] = info;
                var n = _neighbors[i];
                n.SetIcon(ResearchStatIcons.Field(info.Data, info.Category));
                n.SetLook(info.Data == null ? NodeLooks.NeighborMissing : info.HasStartable ? NodeLooks.NeighborStartable : NodeLooks.Neighbor, 0f);
                string name = ResearchStatIcons.FieldName(info.Data, info.Category);
                string lv = info.Data != null ? $"Lv.{info.Level} / {info.MaxLevel}" : "준비 중";
                SetText(_neighborLabels[i], $"<b>{name}</b>\n<size=82%><color={HudText.Muted}>{lv}</color></size>");
            }
        }

        private void ApplyNode(int level)
        {
            var node = Model.Node(level);
            bool holding = _runT >= 0f && level == _runLevel; // 완료 빛이 닿기 전까지는 진행 중 (테 가득) 모양
            _levels[level - 1].SetLook(holding ? NodeLooks.Researching : NodeLooks.For(node), holding ? 1f : node.Progress);
        }

        private static LinkLook StemLook(ResearchLevelNode below, ResearchLevelNode above)
        {
            if (above.State == ResearchNodeState.Lit)
                return LinkLook.Lit;
            if (above.State == ResearchNodeState.Empty)
                return LinkLook.Empty;
            if (below.State == ResearchNodeState.Lit)
            {
                switch (above.State)
                {
                    case ResearchNodeState.Startable: return above.CanStartNow ? LinkLook.Breathe : LinkLook.Waiting;
                    case ResearchNodeState.Researching: return LinkLook.Active;
                    case ResearchNodeState.Paused: return LinkLook.Paused;
                }
            }
            return LinkLook.Future;
        }

        private static float Thickness(LinkLook look)
            => look == LinkLook.Lit ? LitThickness : look == LinkLook.Empty || look == LinkLook.Future ? DashThickness : NextThickness;

        private static bool Dashed(LinkLook look) => look == LinkLook.Empty || look == LinkLook.Future;

        private static float LinkBrightness(LinkLook look, float time)
        {
            switch (look)
            {
                case LinkLook.Lit: return 0.95f;
                case LinkLook.Breathe: return Mathf.Lerp(0.42f, 0.8f, NodeLooks.Breath(time));
                case LinkLook.Active: return 0.62f;
                case LinkLook.Waiting:
                case LinkLook.Paused: return 0.45f;
                case LinkLook.Future: return 0.32f;
                default: return 0.18f;
            }
        }

        private static Color LvColor(ResearchNodeState state)
        {
            switch (state)
            {
                case ResearchNodeState.Lit: return HudTheme.HoloBright;
                case ResearchNodeState.Startable:
                case ResearchNodeState.Researching:
                case ResearchNodeState.Paused: return new Color(HoloUi.TextColor.r, HoloUi.TextColor.g, HoloUi.TextColor.b, 0.92f);
                case ResearchNodeState.Locked: return new Color(HoloUi.MutedColor.r, HoloUi.MutedColor.g, HoloUi.MutedColor.b, 0.7f);
                default: return new Color(HoloUi.MutedColor.r, HoloUi.MutedColor.g, HoloUi.MutedColor.b, 0.35f);
            }
        }

        /// <summary>시작 가능 노드에만 비용 칩 하나: 대표 비용 (가장 모자란 자원 · 없으면 가장 큰 비용) + 시간. 지금 못 하면 경고 아이콘 (색만 X).</summary>
        private void ShowChip()
        {
            int next = Model.NextLevel;
            var node = next > 0 ? Model.Node(next) : null;
            bool on = node != null && node.State == ResearchNodeState.Startable;
            if (_chip.gameObject.activeSelf != on)
                _chip.gameObject.SetActive(on);
            if (!on)
            {
                _chipLevel = 0;
                return;
            }
            string warn = node.CanStartNow ? "" : HudTheme.Icon("warning");
            string cost = node.HasKeyCost ? $"{HudTheme.Icon(node.KeyCost.Type)} {node.KeyCost.Amount:0.#}" : "무료";
            if (node.KeyCostShort)
                cost = $"<color={HudText.Orange}>{cost}</color>";
            string text = $"{warn}{cost}  <color={HudText.Muted}>{TimeText.Clock(node.Duration)}</color>";
            if (SetText(_chipText, text) || _chipLevel != next)
            {
                _chipLevel = next;
                float w = _chipText.GetPreferredValues(text, 400f, 0f).x;
                _chip.sizeDelta = new Vector2(Mathf.Ceil(w) + 18f, 26f);
                PlaceChip();
            }
        }

        private void PlaceChip()
        {
            if (!_hasLayout || _chipLevel <= 0)
                return;
            _chip.anchoredPosition = _layout.Level(_chipLevel) + new Vector2(_layout.NodeHalfWidth + 10f, 0f);
            _chip.localScale = new Vector3(_layout.Scale, _layout.Scale, 1f);
        }

        /// <summary>고른 노드 테두리 (0 = 없음).</summary>
        public void SetSelected(int level)
        {
            _selected = level;
            PlaceSelect();
        }

        private void PlaceSelect()
        {
            bool on = _selected >= 1 && _selected <= ResearchTreeModel.Levels && _hasLayout;
            _select.enabled = on;
            if (!on)
                return;
            _select.rectTransform.anchoredPosition = _layout.Level(_selected);
            _select.rectTransform.localScale = new Vector3(_layout.Scale, _layout.Scale, 1f);
        }

        public void SetHover(int level) => _hover = level;
        public void SetHoverNeighbor(ResearchScreenSide? side) => _hoverNeighbor = side.HasValue ? (int)side.Value : -1;

        /// <summary>완료 순간: 아래 노드에서 그 노드까지 빛이 달려가 닿으면 불이 들어옴.</summary>
        public void PlayCompletion(int level)
        {
            if (level < 1 || level > ResearchTreeModel.Levels || !_hasLayout)
                return;
            _runLevel = level;
            _runT = 0f;
            _runner.enabled = true;
            ApplyNode(level);
        }

        /// <summary>이웃 분야의 연구가 끝남: 그 이웃 노드가 한 번 번쩍.</summary>
        public void FlashNeighbor(ResearchScreenSide side) => _neighborFlash[(int)side] = 1f;

        // ---------------- 움직임 ----------------

        /// <summary>프레임마다 (unscaled 시간): 숨쉬기 · 깜빡임 · 흐르는 빛 · 완료 연출.</summary>
        public void Tick(float time, float dt)
        {
            if (!_hasLayout || !_hasShown)
                return;
            float scale = _layout.Scale;
            for (int i = 0; i < _stem.Length; i++)
                _stem[i].SetColor(NodeLooks.Tint(LinkBrightness(_stemLook[i], time)));
            for (int i = 0; i < 4; i++)
            {
                var c = NodeLooks.Tint(_info[i].Data != null ? 0.34f : 0.2f);
                _neighborA[i].SetColor(c);
                _neighborB[i].SetColor(c);
            }

            // 마친 길 위 흐르는 빛 (Lv.1 가운데 → 마친 가장 높은 레벨 가운데)
            int lit = Mathf.Min(Model.Level, ResearchTreeModel.Levels);
            _dotCount = 0;
            if (lit >= 2)
            {
                float y1 = _layout.Level(1).y, length = _layout.Level(lit).y - y1;
                float gap = FlowGap * scale;
                for (float d = Mathf.Repeat(time * FlowSpeed * scale, gap); d <= length && _dotCount < MaxDots; d += gap)
                {
                    var dot = _dots[_dotCount];
                    float a = FlowAlpha * Mathf.Clamp01(Mathf.Min(d, length - d) / (FlowFade * scale));
                    dot.rectTransform.anchoredPosition = new Vector2(0f, y1 + d);
                    dot.color = NodeLooks.Tint(1f, a);
                    if (!dot.enabled)
                        dot.enabled = true;
                    _dotY[_dotCount] = y1 + d;
                    _dotCount++;
                }
            }
            for (int i = _dotCount; i < MaxDots; i++)
                if (_dots[i].enabled)
                    _dots[i].enabled = false;

            // 완료: 선을 따라 달려가는 빛
            if (_runT >= 0f)
            {
                _runT += dt;
                float t = Mathf.Clamp01(_runT / RunSeconds);
                float e = t * t * (3f - 2f * t);
                var from = _runLevel > 1 ? _layout.Level(_runLevel - 1) : _layout.Level(1) - new Vector2(0f, _layout.Spacing);
                _runner.rectTransform.anchoredPosition = Vector2.Lerp(from, _layout.Level(_runLevel), e);
                _runner.color = NodeLooks.Tint(1f, Mathf.Clamp01(t * 6f));
                if (t >= 1f)
                {
                    _runT = -1f;
                    _runner.enabled = false;
                    _flash[_runLevel - 1] = 1f;
                    ApplyNode(_runLevel);
                }
            }

            float half = _layout.NodeHeight * 0.5f;
            for (int i = 0; i < _levels.Length; i++)
            {
                float extra = 0f;
                if (i < lit)
                {
                    float y = _layout.Level(i + 1).y;
                    for (int k = 0; k < _dotCount; k++)
                        extra = Mathf.Max(extra, FlowNodeGlow * Mathf.Clamp01(1f - Mathf.Abs(_dotY[k] - y) / half));
                }
                if (_flash[i] > 0f)
                    _flash[i] = Mathf.Max(0f, _flash[i] - dt / FlashSeconds);
                float f = _flash[i] * _flash[i];
                _levels[i].Animate(time, extra, f, _hover == i + 1 ? 1f : 0f);
            }
            for (int i = 0; i < 4; i++)
            {
                if (_neighborFlash[i] > 0f)
                    _neighborFlash[i] = Mathf.Max(0f, _neighborFlash[i] - dt / FlashSeconds);
                _neighbors[i].Animate(time, 0f, _neighborFlash[i] * _neighborFlash[i] * 0.6f, _hoverNeighbor == i ? 1f : 0f);
            }
        }

        private bool SetText(TMP_Text label, string text)
        {
            if (_texts.TryGetValue(label, out var shown) && shown == text)
                return false;
            _texts[label] = text;
            label.SetText(text);
            return true;
        }
    }
}
