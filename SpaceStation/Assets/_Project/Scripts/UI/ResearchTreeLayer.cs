using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;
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
    /// - ④ 오른쪽 = 레시피 가지: 레시피가 공개되는 레벨 줄에서 줄기 → 첫 네모 → 다음 네모를 선으로 이음 (자리 = <see cref="ResearchTreeLayout.FitRecipeRow"/>).
    ///   네모로 가는 선 = 그 네모 상태: 해금 = 밝은 실선 + 왼쪽 → 오른쪽으로 흐르는 빛, 해금 연구 가능 = 숨쉬기, 연구 중 · 멈춤 · 그림자 = 가는 실선, 공개 전 = 점선.
    ///   노드 번호 = <see cref="RecipeKey"/> + 가지 번호 (레벨 노드 1 ~ 8과 따로). 줄기 비용 칩은 그 줄에 네모가 있으면 아래 줄 사이로 (<see cref="ResearchTreeLayout.CostChipAnchor"/>)
    /// - ⑧ 왼쪽 = 연계 가지 (<see cref="ResearchLinkedView"/>, 자리 = <see cref="ResearchTreeLayout.FitLinkedRow"/>): 그 연구의 줄 레벨 줄에서 줄기 Lv 글 왼쪽 → 첫 방패 → 다음 방패 (바깥으로).
    ///   노드 번호 = <see cref="LinkedKey"/> + 가지 번호, 완료 = 선을 따라 빛이 달려가 불이 들어옴 (<see cref="PlayLinkedCompletion"/>)
    /// - ⑥ 줄기 ↔ 이웃 선 가운데 = 다리 마름모 두 겹 (<see cref="ResearchBridgeView"/>, 노드 번호 = <see cref="BridgeKey"/> + 쪽): 빈 다리 자리 = 점선 마름모 + 지나는 레시피 그림
    /// - ⑤ 왼쪽 위 줄 (해금 줄) 칩에 마우스 = 그 규칙이 막는 네모 · 다리 윤곽이 빠르게 숨쉼 (<see cref="SetMarkedRule"/>)
    /// 갱신 (<see cref="Show"/>)은 0.25초마다 · 돌 때만, 움직임 (<see cref="Tick"/>)은 프레임마다 (할당 없음, 바뀐 색만 씀).
    /// </summary>
    public sealed class ResearchTreeLayer
    {
        public sealed class Hooks
        {
            public Action<int> Enter, Exit, Click;
            public Action<ResearchScreenSide> NeighborEnter, NeighborExit, NeighborClick;
            /// <summary>④ 레시피 네모 (가지 번호 0 ~): 올림 · 내림 · 클릭 · 더블클릭 (합성 탭).</summary>
            public Action<int> RecipeEnter, RecipeExit, RecipeClick, RecipeDoubleClick;
            /// <summary>⑥ 다리 마름모 (상하좌우): 올림 · 내림 · 클릭.</summary>
            public Action<ResearchScreenSide> BridgeEnter, BridgeExit, BridgeClick;
            /// <summary>⑧ 연계 방패 (가지 번호 0 ~): 올림 · 내림 · 클릭.</summary>
            public Action<int> LinkedEnter, LinkedExit, LinkedClick;
        }

        /// <summary>④ 레시피 노드 번호 = 이 값 + 가지 번호 (레벨 노드 = 1 ~ 8).</summary>
        public const int RecipeKey = 100;
        /// <summary>⑥ 다리 마름모 노드 번호 = 이 값 + 쪽 (상 0 · 하 1 · 좌 2 · 우 3). 레시피 번호 (100 ~)와 겹치지 않게 (한 분야 레시피는 100개보다 훨씬 적음).</summary>
        public const int BridgeKey = 200;

        public static bool IsRecipe(int key) => key >= RecipeKey && key < BridgeKey;
        public static int RecipeIndex(int key) => key - RecipeKey;
        public static bool IsBridge(int key) => key >= BridgeKey && key < BridgeKey + 4;
        public static ResearchScreenSide BridgeSide(int key) => (ResearchScreenSide)(key - BridgeKey);
        public static int BridgeKeyOf(ResearchScreenSide side) => BridgeKey + (int)side;

        /// <summary>⑧ 연계 방패 노드 번호 = 이 값 + 가지 번호 (레시피 100 ~ · 다리 200 ~ 203과 겹치지 않게).</summary>
        public const int LinkedKey = 300;
        public static bool IsLinked(int key) => key >= LinkedKey && key < LinkedKey + 100;
        public static int LinkedIndex(int key) => key - LinkedKey;
        private const int MaxRecipeDots = 16;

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

        /// <summary>선 모양 (⑥ 다리 선도 같은 표 — <see cref="ResearchBridgeView"/>).</summary>
        public enum LinkLook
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
        private ResearchBridgeView _bridges; // ⑥ 줄기 ↔ 이웃 선 + 가운데 다리 마름모
        private ResearchLinkedView _linked;  // ⑧ 줄기 왼쪽 연계 가지 (방패)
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

        // ④ 레시피 가지 (네모는 그 분야 레시피 수만큼 처음 필요할 때 만들고 지우지 않음)
        private HoloUi _ui;
        private Hooks _hooks;
        private RectTransform _nodesParent, _glowsParent, _linksParent;
        private readonly List<ResearchNodeGraphic> _recipes = new List<ResearchNodeGraphic>();
        private readonly List<ResearchLink> _recipeLinks = new List<ResearchLink>();
        private readonly List<LinkLook> _recipeLinkLook = new List<LinkLook>();
        private readonly List<float> _recipeFlash = new List<float>();
        private readonly List<StationRule> _recipeRule = new List<StationRule>(); // ⑤ 네모마다 합성 단계 규칙 (막는 칩 숨쉬기)
        private StationRule _marked;
        private readonly ResearchTreeLayout.RecipeRowFit[] _fits = new ResearchTreeLayout.RecipeRowFit[ResearchTreeModel.Levels + 1];
        private readonly int[] _fitCounts = new int[ResearchTreeModel.Levels + 1];
        private readonly Image[] _recipeDots = new Image[MaxRecipeDots];
        private Image _selectSquare;
        private Rect _resource;
        private bool _hasResource;
        private int _recipeCount;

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
            layer._ui = ui;
            layer._hooks = hooks;
            layer._nodesParent = nodes;
            layer._glowsParent = glows;
            layer._linksParent = links;
            layer._selectSquare = Img(nodes, "SelectedRecipe", ResearchNodeSprites.SquareOutline(NodeOutline.Thin), ResearchNodeSprites.ImageSize(ResearchTreeLayout.RecipeSize + 16f));
            layer._selectSquare.color = NodeLooks.Tint(1f, 0.9f);
            layer._selectSquare.enabled = false;
            for (int i = 0; i < MaxRecipeDots; i++)
            {
                layer._recipeDots[i] = Img(flow, $"RecipeFlow{i}", ResearchNodeSprites.Dot, FlowDotSize);
                layer._recipeDots[i].enabled = false;
            }

            for (int i = 0; i < layer._stem.Length; i++)
                layer._stem[i] = ResearchLink.Create(links, $"Stem{i + 1}");
            // ⑥ 줄기 ↔ 이웃 선 (가운데 틈 = 다리 마름모) — 레벨 노드보다 먼저 (같은 노드 묶음에서 뒤)
            layer._bridges = ResearchBridgeView.Create(ui, nodes, glows, links, flow,
                side => hooks?.BridgeEnter?.Invoke(side), side => hooks?.BridgeExit?.Invoke(side), side => hooks?.BridgeClick?.Invoke(side));
            // ⑧ 줄기 왼쪽 연계 가지 (방패 · 알약 · 선 · 흐르는 빛, 완료 빛은 노드 앞 묶음)
            layer._linked = ResearchLinkedView.Create(ui, nodes, glows, links, flow, neighbors,
                i => hooks?.LinkedEnter?.Invoke(i), i => hooks?.LinkedExit?.Invoke(i), i => hooks?.LinkedClick?.Invoke(i));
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
                lrt.anchoredPosition = new Vector2(-(ResearchTreeLayout.BaseNode * 0.4330127f + ResearchTreeLayout.LvLabelGap), 0f); // ⑧ 연계 선은 이 칸 왼쪽 끝에서 (ResearchTreeLayout.LinkedStemX)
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
            foreach (var dot in _recipeDots)
                dot.rectTransform.sizeDelta = Vector2.one * FlowDotSize * layout.Scale;
            if (!_hasResource)
                _resource = layout.ResourceNominal(); // 실제 자원 창 자리는 화면이 SetAvoid로
            _bridges.SetResource(_resource);
            PlaceRecipes();
            _linked.Place(layout); // ⑧ 연계 가지 (피할 칸이 모두 화면 크기에서 정해짐 — 자원 창 · 목록과 상관없음)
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
            PlaceRecipes(); // ④ 가지 줄이 오른쪽 이웃 · 다리 자리를 피함
        }

        /// <summary>④ 실제 자원 창 자리 (줄 수에 따라 길어짐) — 레시피 가지 줄이 그 아래 · 왼쪽에서 끝나게. 바뀔 때만 다시 놓음.</summary>
        public void SetAvoid(Rect resource)
        {
            if (_hasResource && Mathf.Abs(resource.xMin - _resource.xMin) < 0.5f && Mathf.Abs(resource.yMin - _resource.yMin) < 0.5f
                && Mathf.Abs(resource.width - _resource.width) < 0.5f && Mathf.Abs(resource.height - _resource.height) < 0.5f)
                return;
            _resource = resource;
            _hasResource = true;
            _bridges.SetResource(resource); // ⑥ 지나는 레시피 그림 수 (낮은 화면)
            if (_hasLayout)
                PlaceRecipes();
        }

        private Vector2 NeighborCenter(ResearchScreenSide side)
            => side == ResearchScreenSide.Right ? new Vector2(_layout.SideX, _rightY) : _layout.Neighbor(side);

        private void PlaceNeighbor(ResearchScreenSide side)
        {
            int i = (int)side;
            var center = NeighborCenter(side);
            _neighbors[i].Place(center, 1f);
            _neighborLabels[i].rectTransform.anchoredPosition = center + ResearchTreeLayout.LabelOffset(side);
            _bridges.Place(_layout, side, _rightY); // ⑥ 선 (가운데 틈 = 마름모) · 마름모 · 지나는 레시피 그림
        }

        /// <summary>그 노드 가운데 (레벨 1 ~ 8 · ④ 레시피 <see cref="RecipeKey"/> + 번호 · ⑥ 다리 <see cref="BridgeKey"/> + 쪽 · ⑧ 연계 <see cref="LinkedKey"/> + 번호, 연구 화면 가운데 기준, 지금 미끄러진 만큼 포함).</summary>
        public Vector2 NodePosition(int key)
            => (IsLinked(key) ? _linked.Center(LinkedIndex(key)) : IsBridge(key) ? _bridges.Center(BridgeSide(key)) : IsRecipe(key) ? RecipeCenter(RecipeIndex(key)) : _layout.Level(key))
               + _root.anchoredPosition;

        /// <summary>⑧ 그 연계 방패가 있는 줄 상자 (배지 포함, 미끄러짐 포함) — 연계 카드가 그 줄 왼쪽 끝 바깥에 섬.</summary>
        public Rect LinkedRowRect(int index)
        {
            var r = _linked.RowRect(index);
            if (r.width > 0f)
                r.position += _root.anchoredPosition;
            return r;
        }

        /// <summary>⑧ 지금 그린 연계 가지 줄 상자들 (카드가 피함, 미끄러짐 포함). 할당 없음.</summary>
        public void LinkedRects(List<Rect> list) => _linked.AddRects(list, _root.anchoredPosition);

        /// <summary>⑧ 연계 방패 수 (지금 분야).</summary>
        public int LinkedCount => _linked.Count;

        /// <summary>⑧ 그 연계 연구가 켜짐 (완료 · 해 봄): 선을 따라 빛이 달려가 닿으면 불이 들어옴 (지금 분야일 때).</summary>
        public void PlayLinkedCompletion(int index, bool byExperience) => _linked.PlayCompletion(index, byExperience);

        /// <summary>⑧ 해 봄으로 켜짐: 그 방패 알약이 한 번 커졌다 돌아옴 (달리는 빛이 있으면 닿을 때).</summary>
        public void MarkLinkedExperience(int index) => _linked.MarkExperience(index);

        /// <summary>⑧ 완료 빛이 달려가는 중인 연계 방패 (없으면 -1, 확인용).</summary>
        public int LinkedRunning => _linked.Running;

        /// <summary>⑥ 그 다리 마름모 + 지나는 레시피 그림 칸 (미끄러짐 포함) — 다리 카드가 그 옆에 섬.</summary>
        public Rect BridgeArea(ResearchScreenSide side)
        {
            var r = _bridges.Area(side);
            r.position += _root.anchoredPosition;
            return r;
        }

        /// <summary>⑥ 다리 마름모 넷 + 빈자리의 지나는 레시피 그림 칸 (미끄러짐 포함, 카드가 피함). 할당 없음.</summary>
        public void BridgeRects(List<Rect> list) => _bridges.AddRects(list, _root.anchoredPosition);

        /// <summary>⑥ 다리 한 단계가 끝남: 그 마름모가 한 번 번쩍.</summary>
        public void FlashBridge(ResearchScreenSide side) => _bridges.Flash(side);

        /// <summary>④ 레시피 네모 가운데 (층 안 좌표).</summary>
        private Vector2 RecipeCenter(int index)
        {
            var node = Model.Recipes.Node(index);
            return node != null ? _fits[node.Row].Node(node.Slot) : Vector2.zero;
        }

        /// <summary>④ 그 레시피 네모가 있는 줄 상자 (배지 포함, 미끄러짐 포함) — 레시피 카드가 그 줄 오른쪽 끝 다음에 섬.</summary>
        public Rect RecipeRowRect(int index)
        {
            var node = Model.Recipes.Node(index);
            if (node == null)
                return default;
            var r = _fits[node.Row].Rect;
            r.position += _root.anchoredPosition;
            return r;
        }

        /// <summary>④ 지금 그린 레시피 가지 줄 상자들 (카드가 피함, 미끄러짐 포함). 할당 없음.</summary>
        public void BranchRects(List<Rect> list)
        {
            for (int row = 1; row <= ResearchTreeModel.Levels; row++)
            {
                if (_fitCounts[row] <= 0)
                    continue;
                var r = _fits[row].Rect;
                r.position += _root.anchoredPosition;
                list.Add(r);
            }
        }

        /// <summary>④ 레시피 네모 수 (지금 분야).</summary>
        public int RecipeCount => _recipeCount;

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
                for (int i = 0; i < _recipeFlash.Count; i++)
                    _recipeFlash[i] = 0f;
                _bridges.ClearFlash();
                _linked.ClearFlash();
            }
            _shown = layout;
            _hasShown = true;
            Model.Refresh(sim, layout, usePoint); // 줄기 · 레시피 가지 + ⑥ 다리 넷
            string fieldIcon = ResearchStatIcons.Field(Model.Data, layout.Center);
            SetText(_title, $"<size=125%>{HudTheme.Icon(fieldIcon)}</size> <b>{ResearchStatIcons.FieldName(Model.Data, layout.Center)}</b>\n" +
                            $"<size=70%><color={HudText.Muted}>{(Model.Data != null ? $"Lv.{Model.Level} / {Model.MaxLevel}" : "준비 중")}</color></size>");
            for (int i = 0; i < _levels.Length; i++)
            {
                var node = Model.Node(i + 1);
                ApplyNode(i + 1);
                _levels[i].SetIcon(node.Data != null ? ResearchStatIcons.FirstEffect(node.Data, fieldIcon) : null);
                _levels[i].SetTag(ResearchQueueUi.Tag(node.Queued)); // ⑩-1 연구 대기열 차례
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
            ShowRecipes(); // ④ 칩 자리가 가지 줄을 보므로 먼저
            _linked.Show(Model.Linked, fieldIcon); // ⑧ 줄기 왼쪽 연계 가지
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
            _bridges.Show(Model.Bridges, _info); // ⑥ 다리 마름모 · 선 · 지나는 레시피 그림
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

        // ---------------- ④ 레시피 가지 ----------------

        /// <summary>모델의 레시피 가지를 네모 · 선으로 (0.25초마다). 줄 모양 (줄마다 수)이 바뀌면 자리를 다시.</summary>
        private void ShowRecipes()
        {
            var branch = Model.Recipes;
            int n = branch.Count;
            EnsureRecipes(n);
            _recipeCount = n;
            bool shape = false;
            for (int row = 1; row <= ResearchTreeModel.Levels; row++)
                if (_fitCounts[row] != branch.RowCount(row))
                    shape = true;
            if (shape)
                PlaceRecipes();
            for (int i = 0; i < _recipes.Count; i++)
            {
                var g = _recipes[i];
                if (i >= n)
                {
                    g.SetVisible(false);
                    _recipeLinks[i].Set(Vector2.zero, Vector2.zero, 1f, false); // 길이 0 = 숨김
                    _recipeLinkLook[i] = (LinkLook)(-1); // 다시 쓰일 때 선을 꼭 다시 놓음
                    continue;
                }
                var node = branch.Node(i);
                g.SetVisible(true);
                g.SetLook(NodeLooks.For(node.State), node.Progress);
                g.SetPicture(node.Recipe.Result != null ? node.Recipe.Result.Icon : null, node.State != RecipeNodeState.Hidden); // 공개 전 = 그림 없음
                g.SetCount(node.State == RecipeNodeState.Unlocked ? node.Count : 0);
                g.SetRuleBadge(node.RuleClosed);
                _recipeRule[i] = StationRules.ForSynthesisStage(node.Recipe.Stage);
                var look = RecipeLinkLook(node.State);
                if (look != _recipeLinkLook[i] && _hasLayout)
                    PlaceRecipeLink(i, look);
                _recipeLinkLook[i] = look;
            }
        }

        /// <summary>네모 · 선을 필요한 만큼 (처음 필요할 때 한 번).</summary>
        private void EnsureRecipes(int n)
        {
            while (_recipes.Count < n)
            {
                int index = _recipes.Count;
                var node = ResearchNodeGraphic.Create(_ui, _nodesParent, _glowsParent, ResearchNodeGraphic.Shape.Square, ResearchTreeLayout.RecipeSize, 22f, $"Recipe{index}");
                node.Listen(() => _hooks?.RecipeEnter?.Invoke(index), () => _hooks?.RecipeExit?.Invoke(index), () => _hooks?.RecipeClick?.Invoke(index),
                    () => _hooks?.RecipeDoubleClick?.Invoke(index));
                node.SetVisible(false);
                _recipes.Add(node);
                _recipeLinks.Add(ResearchLink.Create(_linksParent, $"RecipeLink{index}"));
                _recipeLinkLook.Add((LinkLook)(-1));
                _recipeFlash.Add(0f);
                _recipeRule.Add(StationRule.None);
            }
        }

        /// <summary>줄마다 자리를 계산해 네모 · 선을 놓음 (화면 크기 · 가지 모양 · 자원 창 · 오른쪽 이웃이 바뀔 때만).</summary>
        private void PlaceRecipes()
        {
            if (!_hasLayout)
                return;
            var branch = Model.Recipes;
            for (int row = 1; row <= ResearchTreeModel.Levels; row++)
                _fitCounts[row] = branch.RowCount(row);
            _layout.FitRecipeRows(_fitCounts, _resource, _rightY, _fits); // 모든 줄이 같은 틈 · 사이 (네모가 세로로 줄을 맞춤)
            int n = Mathf.Min(branch.Count, _recipes.Count);
            for (int i = 0; i < n; i++)
            {
                var node = branch.Node(i);
                _recipes[i].Place(_fits[node.Row].Node(node.Slot), _layout.Scale);
                if ((int)_recipeLinkLook[i] >= 0)
                    PlaceRecipeLink(i, _recipeLinkLook[i]);
            }
            PlaceSelect();
            PlaceChip();
        }

        /// <summary>네모로 가는 선 (줄기 노드 오른쪽 끝 또는 앞 네모 오른쪽 끝 → 이 네모 왼쪽 끝).</summary>
        private void PlaceRecipeLink(int index, LinkLook look)
        {
            var node = Model.Recipes.Node(index);
            if (node == null)
                return;
            var fit = _fits[node.Row];
            float half = fit.Size * 0.5f;
            var to = fit.Node(node.Slot) - new Vector2(half, 0f);
            var from = node.Slot == 0 ? new Vector2(_layout.NodeHalfWidth, fit.Y) : fit.Node(node.Slot - 1) + new Vector2(half, 0f);
            _recipeLinks[index].Set(from, to, Thickness(look) * _layout.Scale, Dashed(look));
        }

        /// <summary>네모로 가는 선 = 그 네모 상태 (해금 = 켜진 길, 시작 가능 = 숨쉬기, 연구 중 · 멈춤 · 그림자 = 다음 칸, 공개 전 = 점선).</summary>
        private static LinkLook RecipeLinkLook(RecipeNodeState state)
        {
            switch (state)
            {
                case RecipeNodeState.Unlocked: return LinkLook.Lit;
                case RecipeNodeState.Startable: return LinkLook.Breathe;
                case RecipeNodeState.Researching: return LinkLook.Active;
                case RecipeNodeState.Paused: return LinkLook.Paused;
                case RecipeNodeState.Shadow: return LinkLook.Waiting;
                default: return LinkLook.Future;
            }
        }

        /// <summary>④ 레시피가 해금됨: 그 네모가 한 번 번쩍 (지금 분야일 때).</summary>
        public void FlashRecipe(int index)
        {
            if (index >= 0 && index < _recipeFlash.Count)
                _recipeFlash[index] = 1f;
        }

        internal static float Thickness(LinkLook look)
            => look == LinkLook.Lit ? LitThickness : look == LinkLook.Empty || look == LinkLook.Future ? DashThickness : NextThickness;

        internal static bool Dashed(LinkLook look) => look == LinkLook.Empty || look == LinkLook.Future;

        internal static float LinkBrightness(LinkLook look, float time)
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
            // ④ 그 줄에 레시피 네모가 있으면 아래 줄 사이 틈으로 (네모 · 선을 가리지 않게)
            _chip.anchoredPosition = _layout.CostChipAnchor(_chipLevel, Model.Recipes.RowCount(_chipLevel) > 0);
            _chip.localScale = new Vector3(_layout.Scale, _layout.Scale, 1f);
        }

        /// <summary>고른 노드 테두리 (0 = 없음, 레벨 1 ~ 8 · ④ 레시피 <see cref="RecipeKey"/> + 번호 · ⑥ 다리 <see cref="BridgeKey"/> + 쪽 · ⑧ 연계 <see cref="LinkedKey"/> + 번호).</summary>
        public void SetSelected(int key)
        {
            _selected = key;
            PlaceSelect();
            _bridges.SetSelected(IsBridge(key) ? (int)BridgeSide(key) : -1);
            _linked.SetSelected(IsLinked(key) ? LinkedIndex(key) : -1);
        }

        private void PlaceSelect()
        {
            bool level = _selected >= 1 && _selected <= ResearchTreeModel.Levels && _hasLayout;
            _select.enabled = level;
            if (level)
            {
                _select.rectTransform.anchoredPosition = _layout.Level(_selected);
                _select.rectTransform.localScale = new Vector3(_layout.Scale, _layout.Scale, 1f);
            }
            bool recipe = IsRecipe(_selected) && _hasLayout && RecipeIndex(_selected) < _recipeCount;
            if (_selectSquare == null)
                return;
            _selectSquare.enabled = recipe;
            if (recipe)
            {
                _selectSquare.rectTransform.anchoredPosition = RecipeCenter(RecipeIndex(_selected));
                _selectSquare.rectTransform.localScale = new Vector3(_layout.Scale, _layout.Scale, 1f);
            }
        }

        public void SetHover(int level) => _hover = level;
        public void SetHoverNeighbor(ResearchScreenSide? side) => _hoverNeighbor = side.HasValue ? (int)side.Value : -1;

        /// <summary>
        /// ⑤ 왼쪽 위 줄 (해금 줄) 칩에 마우스 = 그 규칙이 막는 노드 윤곽이 숨쉼 (None = 없음): 레시피 네모 (합성 단계 규칙,
        /// <see cref="ResearchRecipeBranch.GatedBy"/>와 같은 판정) · ⑥ 다리 마름모 (효과 규칙 <see cref="BridgeResearchData.RequiredRule"/>). 프레임마다 불러도 됨.
        /// </summary>
        public void SetMarkedRule(StationRule rule) => _marked = rule;

        /// <summary>⑤ 그 네모가 지금 숨쉬는지 (확인용).</summary>
        public bool IsMarked(int recipeIndex)
            => _marked != StationRule.None && recipeIndex >= 0 && recipeIndex < _recipeCount && (_recipeRule[recipeIndex] & _marked) != 0;

        /// <summary>⑥ 그 다리 마름모가 지금 숨쉬는지 (확인용).</summary>
        public bool IsBridgeMarked(ResearchScreenSide side)
            => _marked != StationRule.None && (Model.Bridges.Node(side).Rule & _marked) != 0;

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
            // ⑥ 줄기 ↔ 이웃 선 · 다리 마름모 (해금 줄 칩이 막는 규칙 = 그 다리도 숨쉼)
            _bridges.Tick(time, dt, _marked, IsBridge(_hover) ? (int)BridgeSide(_hover) : -1);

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
            TickRecipes(time, dt, scale);
            _linked.Tick(time, dt, IsLinked(_hover) ? LinkedIndex(_hover) : -1); // ⑧ 연계 가지
        }

        /// <summary>④ 레시피 네모 밝기 · 선 숨쉬기 · 해금된 네모로 가는 선 위 흐르는 빛 (왼쪽 → 오른쪽, 한 물결이 줄을 따라 이어짐 — 듬성듬성).</summary>
        private void TickRecipes(float time, float dt, float scale)
        {
            int dots = 0;
            float gap = FlowGap * scale, wave = time * FlowSpeed * scale;
            float mark = _marked != StationRule.None ? NodeLooks.Mark(time) : 0f; // ⑤ 막는 칩 숨쉬기 (모두 같은 박자)
            for (int i = 0; i < _recipeCount; i++)
            {
                var look = _recipeLinkLook[i];
                _recipeLinks[i].SetColor(NodeLooks.Tint(LinkBrightness(look, time)));
                if (_recipeFlash[i] > 0f)
                    _recipeFlash[i] = Mathf.Max(0f, _recipeFlash[i] - dt / FlashSeconds);
                float f = _recipeFlash[i] * _recipeFlash[i];
                _recipes[i].Animate(time, 0f, f, _hover == RecipeKey + i ? 1f : 0f, (_recipeRule[i] & _marked) != 0 ? mark : 0f);
                if (look != LinkLook.Lit || dots >= MaxRecipeDots)
                    continue;
                var node = Model.Recipes.Node(i);
                var fit = _fits[node.Row];
                float half = fit.Size * 0.5f;
                float a = node.Slot == 0 ? _layout.NodeHalfWidth : fit.Node(node.Slot - 1).x + half;
                float length = fit.Node(node.Slot).x - half - a;
                if (length <= 1f)
                    continue;
                float fade = Mathf.Min(FlowFade * scale, length * 0.35f);
                for (float d = Mathf.Repeat(wave - a, gap); d <= length && dots < MaxRecipeDots; d += gap)
                {
                    var dot = _recipeDots[dots++];
                    dot.rectTransform.anchoredPosition = new Vector2(a + d, fit.Y);
                    dot.color = NodeLooks.Tint(1f, FlowAlpha * Mathf.Clamp01(Mathf.Min(d, length - d) / Mathf.Max(1f, fade)));
                    if (!dot.enabled)
                        dot.enabled = true;
                }
            }
            for (int i = dots; i < MaxRecipeDots; i++)
                if (_recipeDots[i].enabled)
                    _recipeDots[i].enabled = false;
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
