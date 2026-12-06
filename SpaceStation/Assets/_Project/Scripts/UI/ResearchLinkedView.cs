using System;
using System.Collections.Generic;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ⑧ 한 층의 연계 가지 (줄기 왼쪽, docs/DESIGN_research_screen.md 1-1 · 1-4 · 1-5 ③ · ③ 모양 결정 "A 줄기와 가지" — 레시피 = 오른쪽 네모, 연계 = 왼쪽 방패).
    /// - 모양 = 방패 (위 평평 · 아래 뾰족, <see cref="ResearchNodeGraphic.Shape.Shield"/>, 2026-11-30): 레벨 육각 · 레시피 네모 · 다리 마름모 · 이웃 원과 윤곽만으로 구별 (흑백에서도).
    ///   설계 1-4의 "동그라미 고리"는 ③에서 이웃 분야 노드가 원이 되어 흑백에서 섞이므로 방패로 바꿈.
    ///   안 = 첫 효과 아이콘, 오른쪽 아래 = 상태 배지 (자물쇠 · 멈춤 · 경고 세모), 위 가운데 = 종류 배지 알약:
    ///   해 봄형 = 손 그림 + "n/m" ("직접 해 보면 무료"), 다 해 봤으면 밝게 채운 알약 + 손 + 체크 (밝기 · 모양이 바뀜 — 색만 X), 모듈 가동형 = 필요 모듈 그림 (가동 중 = 또렷 · 아니면 흐림)
    /// - 상태 = <see cref="NodeLooks.For(LinkedNodeState)"/> (③-가 표 그대로: 밝기 · 숨쉬기 · 진행 테 · 멈춤 깜빡임 · 켜짐 + 번짐, 색은 강조색 하나 × 밝기)
    /// - 선: 줄기 Lv 글 왼쪽 끝 (<see cref="ResearchTreeLayout.LinkedStemX"/>) → 첫 방패 → 다음 방패 (레시피 가지의 거울). 방패로 가는 선 = 그 방패 상태:
    ///   켜짐 = 밝은 실선 + 줄기에서 바깥 (왼쪽)으로 흐르는 빛, 시작 가능 = 숨쉬기, 연구 중 · 멈춤 = 실선, 지금은 못 함 · 해 봄 대기 · 효과 꺼짐 = 가는 실선,
    ///   조건 미달 (모듈 · 줄 레벨) = 흐린 점선, 준비 중 = 더 흐린 점선
    /// - 완료 (<see cref="PlayCompletion"/>): 빛 하나가 선 시작에서 그 방패까지 달려가 닿으면 불이 들어옴 (줄기 완료 연출과 같은 틀 — 닿기 전까지는 테 가득),
    ///   해 봄으로 켜졌으면 알약도 한 번 커졌다 돌아옴
    /// 모양 바꾸기 (<see cref="Show"/>)는 0.25초마다, 움직임 (<see cref="Tick"/>)은 프레임마다 (할당 없음, 바뀐 색 · 글만 씀).
    /// </summary>
    public sealed class ResearchLinkedView
    {
        private const int MaxDots = 10;
        private const float IconSize = 17f;
        /// <summary>알약 안 그림 · 숫자 (노드 안 좌표, 배율 전).</summary>
        private const float HandSize = 11f, CheckSize = 11f, ModuleSize = 13f, DigitFont = 11f, PillPad = 4f, PillGap = 2f;
        /// <summary>해 봄으로 켜질 때 알약이 커졌다 돌아오는 몫.</summary>
        private const float PillBump = 0.3f;
        private static readonly Color PillDark = new Color(0.02f, 0.06f, 0.1f, 0.92f);

        private enum PillKind
        {
            None,
            /// <summary>해 봄형 · 아직 다 해 보지 않음 (손 + n/m, 어두운 알약).</summary>
            Experience,
            /// <summary>해 봄형 · 다 해 봄 (밝게 채운 알약 + 손 + 체크).</summary>
            ExperienceDone,
            /// <summary>모듈 가동형 (필요 모듈 그림).</summary>
            Module,
        }

        private sealed class Slot
        {
            public ResearchNodeGraphic Node;
            public ResearchLink Link;
            public ResearchTreeLayer.LinkLook Look = (ResearchTreeLayer.LinkLook)(-1);
            public RectTransform Pill;
            public Image PillBack, Hand, Check, Module;
            public TMP_Text Digits, ModuleIcon;
            public float Flash, PillFlash, ShownPillScale = -1f;
            // 알약 (바뀔 때만 다시 씀)
            public PillKind Kind = (PillKind)(-1);
            public int ShownHave = -1, ShownNeed = -1;
            public Sprite ShownSprite;
            public int ShownModuleOn = -1;
        }

        private readonly List<Slot> _slots = new List<Slot>();
        private readonly ResearchTreeLayout.LinkedRowFit[] _fits = new ResearchTreeLayout.LinkedRowFit[ResearchTreeModel.Levels + 1];
        private readonly int[] _fitCounts = new int[ResearchTreeModel.Levels + 1];
        private readonly Image[] _dots = new Image[MaxDots];
        private Image _select, _runner;
        private HoloUi _ui;
        private RectTransform _nodes, _glows, _links;
        private Action<int> _enter, _exit, _click;
        private ResearchTreeLayout _layout;
        private bool _hasLayout;
        private ResearchLinkedBranch _branch;
        private int _count;
        private int _selected = -1;
        private int _runIndex = -1;
        private float _runT = -1f;
        private bool _runExperience;

        /// <summary>그린 방패 수.</summary>
        public int Count => _count;

        /// <summary>완료 빛이 달려가는 중인 방패 (없으면 -1, 확인용).</summary>
        public int Running => _runT >= 0f ? _runIndex : -1;

        /// <param name="nodes">노드 묶음 (선 · 빛 점보다 앞)</param>
        /// <param name="top">완료 빛 묶음 (노드보다 앞 — 줄기 완료 빛과 같은 자리)</param>
        public static ResearchLinkedView Create(HoloUi ui, RectTransform nodes, RectTransform glows, RectTransform links, RectTransform flow, RectTransform top,
            Action<int> enter, Action<int> exit, Action<int> click)
        {
            var view = new ResearchLinkedView
            {
                _ui = ui,
                _nodes = nodes,
                _glows = glows,
                _links = links,
                _enter = enter,
                _exit = exit,
                _click = click,
            };
            for (int i = 0; i < MaxDots; i++)
            {
                view._dots[i] = Img(flow, $"LinkedFlow{i}", ResearchNodeSprites.Dot, ResearchTreeLayer.FlowDotSize);
                view._dots[i].enabled = false;
            }
            view._select = Img(nodes, "SelectedLinked", ResearchNodeSprites.ShieldOutline(NodeOutline.Thin), ResearchNodeSprites.ImageSize(ResearchTreeLayout.LinkedSize + 14f));
            view._select.color = NodeLooks.Tint(1f, 0.9f);
            view._select.enabled = false;
            view._runner = Img(top, "LinkedRunner", ResearchNodeSprites.Dot, ResearchTreeLayer.RunnerSize);
            view._runner.enabled = false;
            return view;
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

        /// <summary>방패 · 선 · 알약을 필요한 만큼 (처음 필요할 때 한 번 — 지우지 않음).</summary>
        private void Ensure(int n)
        {
            while (_slots.Count < n)
            {
                int index = _slots.Count;
                var node = ResearchNodeGraphic.Create(_ui, _nodes, _glows, ResearchNodeGraphic.Shape.Shield, ResearchTreeLayout.LinkedSize, IconSize, $"Linked{index}");
                node.Listen(() => _enter?.Invoke(index), () => _exit?.Invoke(index), () => _click?.Invoke(index));
                node.SetVisible(false);
                var s = new Slot { Node = node, Link = ResearchLink.Create(_links, $"LinkedLink{index}") };

                // 종류 배지 알약 (노드 안 — 노드와 함께 줄어들고 커짐, 마우스는 받지 않음)
                var pill = HoloUi.Rect("Pill", node.Root);
                pill.anchorMin = pill.anchorMax = pill.pivot = new Vector2(0.5f, 0.5f);
                pill.anchoredPosition = new Vector2(0f, ResearchTreeLayout.LinkedPillY);
                pill.sizeDelta = new Vector2(20f, ResearchTreeLayout.LinkedPillHeight);
                var back = pill.gameObject.AddComponent<Image>();
                back.sprite = _ui.ButtonSprite;
                back.type = Image.Type.Sliced;
                back.color = PillDark;
                back.raycastTarget = false;
                s.Pill = pill;
                s.PillBack = back;
                s.Hand = Img(pill, "Hand", ResearchNodeSprites.Hand, HandSize);
                s.Check = Img(pill, "Check", ResearchNodeSprites.Check, CheckSize);
                s.Module = Img(pill, "Module", null, ModuleSize);
                s.Module.preserveAspect = true;
                s.Digits = _ui.Label(pill, "", DigitFont, TextAlignmentOptions.MidlineLeft);
                var drt = s.Digits.rectTransform;
                drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0.5f);
                drt.pivot = new Vector2(0f, 0.5f);
                drt.sizeDelta = new Vector2(30f, ResearchTreeLayout.LinkedPillHeight);
                s.ModuleIcon = _ui.Label(pill, HudTheme.Icon("module"), DigitFont, TextAlignmentOptions.Center); // 그림이 없는 모듈
                var mrt = s.ModuleIcon.rectTransform;
                mrt.anchorMin = mrt.anchorMax = mrt.pivot = new Vector2(0.5f, 0.5f);
                mrt.sizeDelta = new Vector2(ModuleSize + 2f, ResearchTreeLayout.LinkedPillHeight);
                pill.gameObject.SetActive(false);
                _slots.Add(s);
            }
        }

        // ---------------- 자리 ----------------

        /// <summary>화면 크기가 바뀌면 (처음 · 해상도 · UI 크기) 자리를 다시.</summary>
        public void Place(ResearchTreeLayout layout)
        {
            _layout = layout;
            _hasLayout = true;
            float scale = layout.Scale;
            foreach (var dot in _dots)
                dot.rectTransform.sizeDelta = Vector2.one * ResearchTreeLayer.FlowDotSize * scale;
            _runner.rectTransform.sizeDelta = Vector2.one * ResearchTreeLayer.RunnerSize * scale;
            PlaceAll();
        }

        /// <summary>줄마다 자리를 계산해 방패 · 선을 놓음 (화면 크기 · 가지 모양이 바뀔 때만).</summary>
        private void PlaceAll()
        {
            if (!_hasLayout || _branch == null)
                return;
            for (int row = 1; row <= ResearchTreeModel.Levels; row++)
                _fitCounts[row] = _branch.RowCount(row);
            _layout.FitLinkedRows(_fitCounts, _fits); // 모든 줄이 같은 틈 · 사이 (방패가 세로로 줄을 맞춤)
            int n = Mathf.Min(_branch.Count, _slots.Count);
            for (int i = 0; i < n; i++)
            {
                var node = _branch.Node(i);
                _slots[i].Node.Place(_fits[node.Row].Node(node.Slot), _layout.Scale);
                if ((int)_slots[i].Look >= 0)
                    PlaceLink(i, _slots[i].Look);
            }
            PlaceSelect();
        }

        /// <summary>방패로 가는 선 (줄기 Lv 글 왼쪽 끝 또는 앞 방패 왼쪽 끝 → 이 방패 오른쪽 끝).</summary>
        private void PlaceLink(int index, ResearchTreeLayer.LinkLook look)
        {
            var node = _branch != null ? _branch.Node(index) : null;
            if (node == null)
                return;
            var fit = _fits[node.Row];
            var to = fit.Node(node.Slot) + new Vector2(fit.HalfWidth, 0f);
            var from = node.Slot == 0 ? new Vector2(fit.StemX, fit.Y) : fit.Node(node.Slot - 1) - new Vector2(fit.HalfWidth, 0f);
            _slots[index].Link.Set(from, to, ResearchTreeLayer.Thickness(look) * _layout.Scale, ResearchTreeLayer.Dashed(look));
        }

        /// <summary>그 방패 가운데 (층 안 좌표, 없으면 0).</summary>
        public Vector2 Center(int index)
        {
            var node = _branch != null && index < _count ? _branch.Node(index) : null;
            return node != null ? _fits[node.Row].Node(node.Slot) : Vector2.zero;
        }

        /// <summary>그 방패가 있는 줄 상자 (배지 포함, 층 안 좌표) — 연계 카드가 그 줄 왼쪽 끝 바깥에 섬.</summary>
        public Rect RowRect(int index)
        {
            var node = _branch != null && index < _count ? _branch.Node(index) : null;
            return node != null ? _fits[node.Row].Rect : default;
        }

        /// <summary>지금 그린 연계 가지 줄 상자들 (층 안 좌표 + offset = 미끄러짐) — 카드가 덮지 않게. 할당 없음.</summary>
        public void AddRects(List<Rect> list, Vector2 offset)
        {
            if (!_hasLayout || _count <= 0)
                return;
            for (int row = 1; row <= ResearchTreeModel.Levels; row++)
            {
                if (_fitCounts[row] <= 0)
                    continue;
                var r = _fits[row].Rect;
                r.position += offset;
                list.Add(r);
            }
        }

        /// <summary>고른 방패 (-1 = 없음).</summary>
        public void SetSelected(int index)
        {
            _selected = index;
            PlaceSelect();
        }

        private void PlaceSelect()
        {
            bool on = _selected >= 0 && _selected < _count && _hasLayout && _branch != null;
            _select.enabled = on;
            if (!on)
                return;
            _select.rectTransform.anchoredPosition = Center(_selected);
            _select.rectTransform.localScale = new Vector3(_layout.Scale, _layout.Scale, 1f);
        }

        // ---------------- 내용 ----------------

        /// <summary>모델의 연계 가지를 방패 · 알약 · 선으로 (0.25초마다). 줄 모양 (줄마다 수)이 바뀌면 자리를 다시. fallbackIcon = 효과 아이콘이 없을 때 (분야 아이콘).</summary>
        public void Show(ResearchLinkedBranch branch, string fallbackIcon)
        {
            _branch = branch;
            int n = branch != null ? branch.Count : 0;
            Ensure(n);
            _count = n;
            bool shape = false;
            for (int row = 1; row <= ResearchTreeModel.Levels; row++)
                if (_fitCounts[row] != (branch != null ? branch.RowCount(row) : 0))
                    shape = true;
            if (shape)
                PlaceAll();
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (i >= n)
                {
                    s.Node.SetVisible(false);
                    s.Link.Set(Vector2.zero, Vector2.zero, 1f, false); // 길이 0 = 숨김
                    s.Look = (ResearchTreeLayer.LinkLook)(-1);          // 다시 쓰일 때 선을 꼭 다시 놓음
                    continue;
                }
                var node = branch.Node(i);
                s.Node.SetVisible(true);
                ApplyLook(i);
                s.Node.SetIcon(node.State == LinkedNodeState.ComingSoon ? null : ResearchStatIcons.FirstEffect(node.Linked.Level, fallbackIcon)); // 준비 중 = 빈자리 (그림 없음)
                s.Node.SetTag(ResearchQueueUi.Tag(node.Queued)); // ⑩-1 연구 대기열 차례
                ShowPill(s, node);
                var look = LinkLookOf(node.State);
                if (look != s.Look && _hasLayout)
                    PlaceLink(i, look);
                s.Look = look;
            }
            if (_selected >= n)
                PlaceSelect();
        }

        private void ApplyLook(int index)
        {
            var node = _branch != null ? _branch.Node(index) : null;
            if (node == null)
                return;
            bool holding = _runT >= 0f && _runIndex == index; // 완료 빛이 닿기 전까지는 진행 중 (테 가득) 모양
            _slots[index].Node.SetLook(holding ? NodeLooks.Researching : NodeLooks.For(node.State), holding ? 1f : node.Progress);
        }

        /// <summary>
        /// 방패로 가는 선 = 그 방패 상태 (켜짐 = 켜진 길, 시작 가능 = 숨쉬기, 연구 중 · 멈춤 = 실선, 지금은 못 함 · 해 봄 대기 · 효과 꺼짐 = 가는 실선,
        /// 모듈 · 줄 레벨 조건 미달 = 흐린 점선, 준비 중 = 더 흐린 점선).
        /// </summary>
        public static ResearchTreeLayer.LinkLook LinkLookOf(LinkedNodeState state)
        {
            switch (state)
            {
                case LinkedNodeState.Active: return ResearchTreeLayer.LinkLook.Lit;
                case LinkedNodeState.Startable: return ResearchTreeLayer.LinkLook.Breathe;
                case LinkedNodeState.Researching: return ResearchTreeLayer.LinkLook.Active;
                case LinkedNodeState.Paused: return ResearchTreeLayer.LinkLook.Paused;
                case LinkedNodeState.Blocked:
                case LinkedNodeState.ExperienceWaiting:
                case LinkedNodeState.Inactive: return ResearchTreeLayer.LinkLook.Waiting;
                case LinkedNodeState.ComingSoon: return ResearchTreeLayer.LinkLook.Empty;
                default: return ResearchTreeLayer.LinkLook.Future;
            }
        }

        /// <summary>
        /// 종류 배지 알약 (준비 중 = 없음): 해 봄형 = 손 + n/m (어두운 알약), 다 해 봄 = 밝게 채운 알약 + 어두운 손 + 체크, 연구로 켠 해 봄형 = 없음 (해 봄이 더는 뜻이 없음),
        /// 모듈 가동형 = 모듈 그림 (가동 중 = 또렷 · 아니면 35 %). 바뀔 때만 다시 씀.
        /// </summary>
        private static PillKind KindOf(ResearchLinkedNode node)
        {
            if (node.State == LinkedNodeState.ComingSoon)
                return PillKind.None;
            if (!node.IsExperience)
                return PillKind.Module;
            if (node.HasExperience)
                return PillKind.ExperienceDone;
            return node.State == LinkedNodeState.Active || node.State == LinkedNodeState.Inactive ? PillKind.None : PillKind.Experience;
        }

        private void ShowPill(Slot s, ResearchLinkedNode node)
        {
            var kind = KindOf(node);
            bool kindChanged = kind != s.Kind;
            if (kindChanged)
            {
                s.Kind = kind;
                bool on = kind != PillKind.None;
                if (s.Pill.gameObject.activeSelf != on)
                    s.Pill.gameObject.SetActive(on);
                s.Hand.enabled = kind == PillKind.Experience || kind == PillKind.ExperienceDone;
                s.Check.enabled = kind == PillKind.ExperienceDone;
                s.Digits.enabled = kind == PillKind.Experience;
                s.Module.enabled = false;
                s.ModuleIcon.enabled = false;
                bool done = kind == PillKind.ExperienceDone;
                s.PillBack.color = done ? NodeLooks.Tint(1f, 0.95f) : PillDark; // 다 해 봄 = 밝게 채움 (흑백에서도 알약 밝기가 뒤집힘)
                var glyph = done ? HudTheme.HoloDeep : NodeLooks.Tint(0.9f);
                s.Hand.color = glyph;
                s.Check.color = glyph;
                s.Digits.color = NodeLooks.Tint(0.95f);
                s.ShownHave = s.ShownNeed = -1;
                s.ShownSprite = null;
                s.ShownModuleOn = -1;
            }
            switch (kind)
            {
                case PillKind.Experience:
                    if (kindChanged || s.ShownHave != node.ExperienceHave || s.ShownNeed != node.ExperienceNeed)
                    {
                        s.ShownHave = node.ExperienceHave;
                        s.ShownNeed = node.ExperienceNeed;
                        string text = $"{node.ExperienceHave}/{node.ExperienceNeed}";
                        s.Digits.SetText(text);
                        float w = Mathf.Ceil(s.Digits.GetPreferredValues(text, 200f, 0f).x);
                        ArrangePill(s, PillPad + HandSize + PillGap + w + PillPad, w);
                    }
                    break;
                case PillKind.ExperienceDone:
                    if (kindChanged)
                        ArrangePill(s, PillPad + HandSize + PillGap + CheckSize + PillPad, 0f);
                    break;
                case PillKind.Module:
                    var module = node.Linked.RequiredModule;
                    var sprite = module != null ? module.Icon : null;
                    int moduleOn = node.ModuleActive ? 1 : 0;
                    int need = node.Linked.ModuleCount; // ⑪-1 가동 수가 정해졌으면 (항로 개설 = 3) 그림 옆에 "n/3" (색만으로 X)
                    int running = need > 1 ? Mathf.Min(node.ModuleRunning, need) : -1;
                    if (kindChanged || sprite != s.ShownSprite || moduleOn != s.ShownModuleOn || running != s.ShownHave)
                    {
                        s.ShownSprite = sprite;
                        s.ShownModuleOn = moduleOn;
                        s.ShownHave = running;
                        s.Module.sprite = sprite;
                        s.Module.enabled = sprite != null;
                        s.ModuleIcon.enabled = sprite == null;
                        float a = moduleOn == 1 ? 1f : 0.35f; // 가동 중 = 또렷, 아니면 흐림 (방패에는 자물쇠 배지)
                        s.Module.color = new Color(1f, 1f, 1f, a);
                        s.ModuleIcon.color = new Color(1f, 1f, 1f, a);
                        s.Digits.enabled = need > 1;
                        if (need > 1)
                        {
                            string text = $"{running}/{need}";
                            s.Digits.SetText(text);
                            float w = Mathf.Ceil(s.Digits.GetPreferredValues(text, 200f, 0f).x);
                            ArrangeModuleCount(s, w);
                        }
                        else
                            ArrangePill(s, PillPad + ModuleSize + PillPad, 0f);
                    }
                    break;
            }
        }

        /// <summary>알약 너비 · 안 자리 (왼쪽부터 손 → 숫자 또는 체크, 모듈 그림은 가운데).</summary>
        private static void ArrangePill(Slot s, float width, float digits)
        {
            width = Mathf.Min(width, ResearchTreeLayout.LinkedPillMaxWidth);
            s.Pill.sizeDelta = new Vector2(width, ResearchTreeLayout.LinkedPillHeight);
            float x = -width * 0.5f + PillPad;
            s.Hand.rectTransform.anchoredPosition = new Vector2(x + HandSize * 0.5f, 0f);
            float after = x + HandSize + PillGap;
            s.Digits.rectTransform.anchoredPosition = new Vector2(after, 0f);
            s.Digits.rectTransform.sizeDelta = new Vector2(Mathf.Max(8f, digits + 2f), ResearchTreeLayout.LinkedPillHeight);
            s.Check.rectTransform.anchoredPosition = new Vector2(after + CheckSize * 0.5f, 0f);
            s.Module.rectTransform.anchoredPosition = Vector2.zero;
            s.ModuleIcon.rectTransform.anchoredPosition = Vector2.zero;
        }

        /// <summary>⑪-1 가동 수가 정해진 모듈 가동형 알약: 왼쪽 모듈 그림 → 숫자 "n/3".</summary>
        private static void ArrangeModuleCount(Slot s, float digits)
        {
            ArrangePill(s, PillPad + ModuleSize + PillGap + digits + PillPad, digits);
            float width = s.Pill.sizeDelta.x;
            float x = -width * 0.5f + PillPad;
            s.Module.rectTransform.anchoredPosition = new Vector2(x + ModuleSize * 0.5f, 0f);
            s.ModuleIcon.rectTransform.anchoredPosition = s.Module.rectTransform.anchoredPosition;
            s.Digits.rectTransform.anchoredPosition = new Vector2(x + ModuleSize + PillGap, 0f);
        }

        // ---------------- 완료 연출 ----------------

        /// <summary>그 방패가 켜짐 (연구 완료 · 해 봄): 선 시작에서 빛이 달려가 닿으면 불이 들어옴. byExperience = 알약도 한 번 커졌다 돌아옴.</summary>
        public void PlayCompletion(int index, bool byExperience)
        {
            if (_branch == null || index < 0 || index >= _count || !_hasLayout)
                return;
            _runIndex = index;
            _runT = 0f;
            _runExperience = byExperience;
            _runner.enabled = true;
            ApplyLook(index);
        }

        /// <summary>해 봄으로 켜짐 (<see cref="ResearchExpansionSystem.LinkedByExperience"/> — 완료 알림 바로 뒤에 옴): 달려가는 중이면 닿을 때, 아니면 바로 알약이 번쩍.</summary>
        public void MarkExperience(int index)
        {
            if (_runT >= 0f && _runIndex == index)
                _runExperience = true;
            else if (index >= 0 && index < _count)
                _slots[index].PillFlash = 1f;
        }

        /// <summary>다른 분야로 바뀜 = 번쩍임 · 달리는 빛을 버림.</summary>
        public void ClearFlash()
        {
            foreach (var s in _slots)
            {
                s.Flash = 0f;
                s.PillFlash = 0f;
            }
            _runT = -1f;
            _runIndex = -1;
            _runner.enabled = false;
        }

        // ---------------- 움직임 ----------------

        /// <summary>프레임마다 (unscaled 시간): 선 밝기 · 방패 숨쉬기 · 깜빡임 · 번쩍 · 켜진 선 위 흐르는 빛 (줄기 → 바깥) · 완료 빛. hover = 마우스가 올라간 방패 (-1 = 없음).</summary>
        public void Tick(float time, float dt, int hover)
        {
            if (!_hasLayout || _branch == null)
                return;
            float scale = _layout.Scale;
            float gap = ResearchTreeLayer.FlowGap * scale, wave = time * ResearchTreeLayer.FlowSpeed * scale;
            int dots = 0;
            for (int i = 0; i < _count; i++)
            {
                var s = _slots[i];
                s.Link.SetColor(NodeLooks.Tint(ResearchTreeLayer.LinkBrightness(s.Look, time)));
                if (s.Flash > 0f)
                    s.Flash = Mathf.Max(0f, s.Flash - dt / ResearchTreeLayer.FlashSeconds);
                s.Node.Animate(time, 0f, s.Flash * s.Flash, hover == i ? 1f : 0f);
                if (s.PillFlash > 0f)
                    s.PillFlash = Mathf.Max(0f, s.PillFlash - dt / ResearchTreeLayer.FlashSeconds);
                float ps = 1f + PillBump * s.PillFlash * s.PillFlash;
                if (Mathf.Abs(ps - s.ShownPillScale) > 0.002f)
                {
                    s.ShownPillScale = ps;
                    s.Pill.localScale = new Vector3(ps, ps, 1f);
                }
                if (s.Look != ResearchTreeLayer.LinkLook.Lit || dots >= MaxDots)
                    continue;
                // 켜진 길 위 흐르는 빛: 줄기 쪽 (오른쪽) → 바깥 (왼쪽), 한 물결이 줄을 따라 이어짐 (듬성듬성)
                var node = _branch.Node(i);
                var fit = _fits[node.Row];
                float a = node.Slot == 0 ? fit.StemX : fit.Node(node.Slot - 1).x - fit.HalfWidth;
                float length = a - (fit.Node(node.Slot).x + fit.HalfWidth);
                if (length <= 1f)
                    continue;
                float fade = Mathf.Min(ResearchTreeLayer.FlowFade * scale, length * 0.35f);
                for (float d = Mathf.Repeat(wave - (fit.StemX - a), gap); d <= length && dots < MaxDots; d += gap)
                {
                    var dot = _dots[dots++];
                    dot.rectTransform.anchoredPosition = new Vector2(a - d, fit.Y);
                    dot.color = NodeLooks.Tint(1f, ResearchTreeLayer.FlowAlpha * Mathf.Clamp01(Mathf.Min(d, length - d) / Mathf.Max(1f, fade)));
                    if (!dot.enabled)
                        dot.enabled = true;
                }
            }
            for (int i = dots; i < MaxDots; i++)
                if (_dots[i].enabled)
                    _dots[i].enabled = false;

            // 완료: 선을 따라 달려가는 빛 (줄기 Lv 글 왼쪽 끝 → 방패 가운데)
            if (_runT < 0f)
                return;
            _runT += dt;
            var run = _runIndex >= 0 && _runIndex < _count ? _branch.Node(_runIndex) : null;
            if (run == null)
            {
                _runT = -1f;
                _runner.enabled = false;
                return;
            }
            var rf = _fits[run.Row];
            float t = Mathf.Clamp01(_runT / ResearchTreeLayer.RunSeconds);
            float e = t * t * (3f - 2f * t);
            _runner.rectTransform.anchoredPosition = Vector2.Lerp(new Vector2(rf.StemX, rf.Y), rf.Node(run.Slot), e);
            _runner.color = NodeLooks.Tint(1f, Mathf.Clamp01(t * 6f));
            if (t < 1f)
                return;
            int index = _runIndex;
            _runT = -1f;
            _runIndex = -1;
            _runner.enabled = false;
            _slots[index].Flash = 1f;
            if (_runExperience)
                _slots[index].PillFlash = 1f;
            ApplyLook(index);
        }
    }
}
