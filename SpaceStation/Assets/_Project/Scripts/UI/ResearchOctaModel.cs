using System;
using System.Collections.Generic;
using SpaceStation.Audio;
using SpaceStation.Data;
using SpaceStation.Interior;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>정팔면체 모형 꼭짓점의 역할 (지금 화면 배치 기준).</summary>
    public enum OctaVertexRole
    {
        /// <summary>지금 분야 (가운데) — 크고 밝게.</summary>
        Current,
        /// <summary>이웃 넷 — 보통.</summary>
        Neighbor,
        /// <summary>정반대 (모형 뒤) — 작고 흐리게.</summary>
        Opposite,
    }

    /// <summary>정팔면체 모서리 (분야 쌍 = 다리 자리) 단계.</summary>
    public enum OctaEdgeStage
    {
        /// <summary>그 쌍에 다리 (통합 연구)가 없음 (빈자리 5).</summary>
        Empty,
        /// <summary>다리는 있고 아직.</summary>
        None,
        /// <summary>1차를 마침.</summary>
        First,
        /// <summary>2차까지 마침.</summary>
        Second,
    }

    /// <summary>꼭짓점 아이콘 모양 (색이 아니라 크기 · 밝기 · 윤곽 · 겹 테로 — 색약).</summary>
    public readonly struct OctaVertexLook
    {
        /// <summary>아이콘 원 지름 (모형 배율 1 기준).</summary>
        public readonly float Size;
        /// <summary>윤곽 · 아이콘 밝기 (0 ~ 1).</summary>
        public readonly float Brightness;
        /// <summary>뒤 빛 번짐 알파.</summary>
        public readonly float Glow;
        /// <summary>윤곽 (실선 · 점선 — 원 윤곽 그림은 이 둘).</summary>
        public readonly NodeOutline Outline;
        /// <summary>바깥 겹 테 알파 (지금 분야만 — 모양으로도 구분).</summary>
        public readonly float Halo;

        public OctaVertexLook(float size, float brightness, float glow, NodeOutline outline, float halo)
        {
            Size = size;
            Brightness = brightness;
            Glow = glow;
            Outline = outline;
            Halo = halo;
        }
    }

    /// <summary>
    /// 연구 화면 ③-나 정팔면체 모형의 순수 계산 (docs/DESIGN_research_screen.md 1-3 · 1-5 ⑧ · ② 구현 메모, 시험: ResearchOctaTests).
    /// - 카메라 = <see cref="ResearchScreenRotation.ModelView"/>(Q) × 비켜 보기 (<see cref="Offset"/> = 위 20° · 오른쪽 25° — 카메라가 오른쪽 위에서 내려다봄)
    ///   → 지금 분야 꼭짓점이 앞 (카메라 쪽), 위 이웃이 화면 위, 오른 이웃이 화면 오른쪽, 정반대가 뒤 (모형 안쪽), 뒤 꼭짓점이 앞 꼭짓점과 겹치지 않음
    /// - 꼭짓점 = 모형 가운데에서 <see cref="ResearchOctahedron.Direction"/> × <see cref="Radius"/>, 투영 = 원근 (세로 시야 <see cref="FieldOfView"/>° · 가로세로 1:1)
    /// - 꼭짓점 아이콘: 지금 분야 = 크고 밝게 (굵은 윤곽 · 빛 번짐), 이웃 = 보통 (실선), 정반대 = 작고 흐리게 (점선)
    /// - 모서리 = 다리 단계 밝기 · 굵기: 빈자리 (다리 없음) < 아직 < 1차 < 2차 (이웃 단계끼리 밝기 15 % 넘게)
    /// </summary>
    public static class ResearchOctaView
    {
        /// <summary>정면에서 비켜 보는 각 (°): 위 · 오른쪽 (설계 1-5 ⑧).</summary>
        public const float Pitch = 20f, Yaw = 25f;
        public const float FieldOfView = 30f;
        /// <summary>모형 가운데 ↔ 카메라 거리 (꼭짓점 반지름 1 기준) — 꼭짓점 아이콘이 모형 칸 안에 들어가게 (시험).</summary>
        public const float Distance = 5.6f;
        public const float Radius = 1f;
        /// <summary>RenderTexture 한 변 (설계 1-5 ⑧ "RT 320 px").</summary>
        public const int TextureSize = 320;

        /// <summary>비켜 보기 회전 (카메라 기준): 아래로 20° 숙이고 왼쪽으로 25° 돌림 = 카메라 자리는 정면에서 위 · 오른쪽.</summary>
        public static Quaternion Offset => Quaternion.Euler(Pitch, -Yaw, 0f);

        /// <summary>모형 카메라 회전 = ModelView(Q) × 비켜 보기 (Q = 연구 화면 회전, 돌 때도 같은 진행).</summary>
        public static Quaternion CameraRotation(Quaternion q) => ResearchScreenRotation.ModelView(q) * Offset;

        /// <summary>카메라 자리 (모형 가운데 기준): 카메라 앞의 반대로 <see cref="Distance"/>.</summary>
        public static Vector3 CameraOffset(Quaternion cameraRotation) => -(cameraRotation * Vector3.forward) * Distance;

        /// <summary>그 분야 꼭짓점 (모형 가운데 기준).</summary>
        public static Vector3 Vertex(ResearchOctahedron octahedron, ResearchCategory category)
            => (Vector3)(octahedron ?? ResearchOctahedron.Default).Direction(category) * Radius;

        /// <summary>
        /// 모형 공간 점 → 그림 위 자리: x · y = 그림 가운데 기준 (-0.5 ~ 0.5 = 그림 끝), z = 카메라에서의 깊이 (클수록 멀다).
        /// Camera.WorldToViewportPoint (세로 시야 <see cref="FieldOfView"/> · 가로세로 1)와 같은 식.
        /// </summary>
        public static Vector3 Project(Quaternion cameraRotation, Vector3 point)
        {
            var p = Quaternion.Inverse(cameraRotation) * (point - CameraOffset(cameraRotation));
            float k = 0.5f / (Mathf.Max(1e-4f, p.z) * Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad));
            return new Vector3(p.x * k, p.y * k, p.z);
        }

        /// <summary>그 배치에서 분야의 역할.</summary>
        public static OctaVertexRole Role(ResearchScreenLayout layout, ResearchCategory category)
        {
            if (category == layout.Center)
                return OctaVertexRole.Current;
            return layout.TryFind(category, out _) ? OctaVertexRole.Neighbor : OctaVertexRole.Opposite;
        }

        /// <summary>지금 분야 = 지름 46 · 밝기 100 % · 번짐 · 실선 + 바깥 겹 테.</summary>
        public static readonly OctaVertexLook CurrentLook = new OctaVertexLook(46f, 1f, 0.42f, NodeOutline.Solid, 0.9f);
        /// <summary>이웃 = 지름 34 · 밝기 66 % · 실선.</summary>
        public static readonly OctaVertexLook NeighborLook = new OctaVertexLook(34f, 0.66f, 0.08f, NodeOutline.Solid, 0f);
        /// <summary>정반대 = 지름 26 · 밝기 34 % · 점선.</summary>
        public static readonly OctaVertexLook OppositeLook = new OctaVertexLook(26f, 0.34f, 0f, NodeOutline.Dashed, 0f);

        public static OctaVertexLook Look(OctaVertexRole role)
            => role == OctaVertexRole.Current ? CurrentLook : role == OctaVertexRole.Neighbor ? NeighborLook : OppositeLook;

        /// <summary>돌 때: 전 역할 → 새 역할 (크기 · 밝기 · 번짐 · 겹 테는 진행 t로 섞고, 윤곽은 반을 넘으면 바뀜).</summary>
        public static OctaVertexLook Blend(OctaVertexLook from, OctaVertexLook to, float t)
        {
            t = Mathf.Clamp01(t);
            return new OctaVertexLook(Mathf.Lerp(from.Size, to.Size, t), Mathf.Lerp(from.Brightness, to.Brightness, t), Mathf.Lerp(from.Glow, to.Glow, t),
                t < 0.5f ? from.Outline : to.Outline, Mathf.Lerp(from.Halo, to.Halo, t));
        }

        // ---------------- 모서리 (다리) ----------------

        /// <summary>모서리 밝기 (강조색 × 밝기): 빈자리 · 아직 · 1차 (중간) · 2차 (밝음).</summary>
        public static float EdgeBrightness(OctaEdgeStage stage)
        {
            switch (stage)
            {
                case OctaEdgeStage.Second: return 1f;
                case OctaEdgeStage.First: return 0.66f;
                case OctaEdgeStage.None: return 0.34f;
                default: return 0.16f;
            }
        }

        /// <summary>모서리 굵기 (RenderTexture 픽셀) — 밝기와 함께 굵기로도 단계가 보임 (색약).</summary>
        public static float EdgeWidth(OctaEdgeStage stage)
        {
            switch (stage)
            {
                case OctaEdgeStage.Second: return 5f;
                case OctaEdgeStage.First: return 3.6f;
                case OctaEdgeStage.None: return 2.4f;
                default: return 1.6f;
            }
        }

        /// <summary>그 쌍의 다리 단계 (다리 목록 · 단계 읽기를 받음 — 판 데이터와 상관없이 시험할 수 있게).</summary>
        public static OctaEdgeStage EdgeStage(IReadOnlyList<BridgeResearchData> bridges, Func<BridgeResearchData, int> stageOf, ResearchCategory a, ResearchCategory b)
        {
            var bridge = FindBridge(bridges, a, b);
            return bridge == null ? OctaEdgeStage.Empty : FromStage(stageOf != null ? stageOf(bridge) : 0);
        }

        /// <summary>시뮬레이션의 다리 단계 (<see cref="ResearchExpansionSystem.StageOf"/>, 확장 연구가 없는 판 = 빈자리).</summary>
        public static OctaEdgeStage EdgeStage(StationSimulation sim, ResearchCategory a, ResearchCategory b)
        {
            var ex = sim?.ResearchExpansion;
            var bridge = ex != null ? FindBridge(ex.Bridges, a, b) : null;
            return bridge == null ? OctaEdgeStage.Empty : FromStage(ex.StageOf(bridge));
        }

        private static BridgeResearchData FindBridge(IReadOnlyList<BridgeResearchData> bridges, ResearchCategory a, ResearchCategory b)
        {
            if (bridges == null)
                return null;
            for (int i = 0; i < bridges.Count; i++)
                if (bridges[i] != null && bridges[i].Connects(a, b))
                    return bridges[i];
            return null;
        }

        /// <summary>마친 단계 (0 · 1 · 2 이상) → 모서리 단계.</summary>
        private static OctaEdgeStage FromStage(int stage) => stage >= 2 ? OctaEdgeStage.Second : stage == 1 ? OctaEdgeStage.First : OctaEdgeStage.None;

        /// <summary>그 거리에서 RenderTexture 픽셀 굵기가 되는 세상 단위 반 폭.</summary>
        public static float RibbonHalfWidth(float pixels, float distance)
            => pixels * 0.5f * 2f * Mathf.Max(0.01f, distance) * Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad) / TextureSize;

        // ---------------- 메시 (모형을 만들 때 한 번) ----------------

        /// <summary>정팔면체 면 메시: 꼭짓점 6 (분야 순서 = <see cref="ResearchOctahedron.Fields"/>: 위 극 · 아래 극 · 가운데 넷) · 면 8 (극 × 가운데 이웃 둘).</summary>
        public static void FillMesh(ResearchOctahedron octahedron, List<Vector3> points, List<int> triangles)
        {
            octahedron ??= ResearchOctahedron.Default;
            points.Clear();
            triangles.Clear();
            foreach (var c in octahedron.Fields)
                points.Add(Vertex(octahedron, c));
            const int top = 0, bottom = 1;
            for (int i = 0; i < 4; i++)
            {
                int a = 2 + i, b = 2 + (i + 1) % 4;
                triangles.Add(top); triangles.Add(a); triangles.Add(b);
                triangles.Add(bottom); triangles.Add(b); triangles.Add(a);
            }
        }

        /// <summary>모서리 꺾임 기준 (°): 정팔면체 두 면 사이 = 70.5° → 모서리 12가 모두 뽑힘.</summary>
        public const float EdgeSharpAngle = 30f;

        /// <summary>면 메시에서 <see cref="HoloEdges.Extract"/>로 뽑은 모서리 (분야 쌍 + 두 끝). 모서리마다 따로 그림 (다리 단계 밝기).</summary>
        public static List<(ResearchCategory A, ResearchCategory B, Vector3 From, Vector3 To)> Edges(ResearchOctahedron octahedron)
        {
            octahedron ??= ResearchOctahedron.Default;
            var points = new List<Vector3>(6);
            var triangles = new List<int>(24);
            FillMesh(octahedron, points, triangles);
            var segments = new List<Vector3>(24);
            HoloEdges.Extract(points, triangles, EdgeSharpAngle, 0.01f, segments);
            var edges = new List<(ResearchCategory, ResearchCategory, Vector3, Vector3)>(12);
            var fields = octahedron.Fields;
            for (int s = 0; s + 1 < segments.Count; s += 2)
            {
                int a = Nearest(points, segments[s]), b = Nearest(points, segments[s + 1]);
                if (a >= 0 && b >= 0)
                    edges.Add((fields[a], fields[b], points[a], points[b]));
            }
            return edges;
        }

        private static int Nearest(List<Vector3> points, Vector3 p)
        {
            for (int i = 0; i < points.Count; i++)
                if ((points[i] - p).sqrMagnitude < 1e-6f)
                    return i;
            return -1;
        }
    }

    /// <summary>
    /// 연구 화면 ③-나 정팔면체 모형 (docs/DESIGN_research_screen.md 1-1 · 1-3 · 1-5 ⑧ · 1-10): 오른쪽 아래 작은 3D 모형 + 꼭짓점 분야 아이콘 6.
    /// - 3D: 먼 빈 자리 <see cref="Origin"/> (0, 7000, 0) (X-레이 지도 6000 · 하늘 6500과 겹치지 않음)에 코드로 만든 정팔면체 (꼭짓점 6 · 면 8) 면 메시 +
    ///   <see cref="HoloEdges.Extract"/>로 뽑은 모서리 12 (모서리마다 따로 · 카메라를 보는 띠 — 굵기로도 단계가 보이게), 재질 = 패드 홀로그램과 같은 면 · 선 재질
    ///   (실행 중에 내부 모드의 패드 설정에서 찾음 — 씬 칸 연결 없음), 밝기 = MaterialPropertyBlock
    /// - 카메라: 배경 투명 · RenderTexture <see cref="ResearchOctaView.TextureSize"/> · 연구 탭이 열려 있을 때만 켬, 회전 = <see cref="ResearchOctaView.CameraRotation"/>(Q)
    /// - 꼭짓점 아이콘 (UI, 카메라 투영 자리): 지금 분야 = 크고 밝게 · 이웃 = 보통 · 정반대 = 흐리게 (돌 때 진행에 맞춰 섞임), 누르면 그 분야로
    ///   (이웃 = 한 칸, 정반대 = 90° 두 번 — <see cref="ResearchScreenTurn.PressToward"/>), 마우스를 올리면 위 이름 줄에 분야 이름 · Lv
    /// - 모서리 = 다리 단계 (<see cref="ResearchExpansionSystem.StageOf"/>): 빈자리 · 아직 = 흐림, 1차 = 중간, 2차 = 밝음 (0.25초마다)
    /// 프레임마다 할당 없음 (메시 · 배열은 만들 때 한 번). 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    public sealed class ResearchOctaModel : MonoBehaviour
    {
        public static readonly Vector3 Origin = new Vector3(0f, 7000f, 0f);
        /// <summary>패드 홀로그램 재질 이름 (메뉴 SpaceStation/Interior/Wire Pad가 만듦) — 내부 모드 칸이 비었을 때 읽어 들인 재질에서 찾음.</summary>
        public const string FillName = "M_PadHoloFill", LineName = "M_PadHoloLine";
        /// <summary>면 = 가산 (겹칠수록 밝음): 한 겹 알파 · 밝기 배수 (강조색 × 배수 × 알파가 한 겹 빛).</summary>
        public const float FillAlpha = 0.12f, FillGain = 2.6f;
        /// <summary>마우스를 올린 꼭짓점: 밝기 더함 · 크기 배수.</summary>
        public const float HoverBrightness = 0.12f, HoverScale = 1.08f;
        private const float IconScale = 0.56f; // 원 지름 대비 아이콘 글 크기
        private const float IconBase = 46f;    // 꼭짓점 아이콘을 만드는 지름 (역할 크기는 배율로)
        private const float HaloGap = 5f;      // 지금 분야 바깥 겹 테 = 원 가장자리에서 이만큼 바깥
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Color BackColor = new Color(HudTheme.HoloDeep.r, HudTheme.HoloDeep.g, HudTheme.HoloDeep.b, 0.82f);

        private sealed class Vertex
        {
            public ResearchCategory Category;
            public Vector3 Point;
            public RectTransform Root;
            public RectTransform GlowRect;
            public Image Glow, Back, Ring, Halo;
            public TMP_Text Icon;
            public NodeOutline Outline = (NodeOutline)(-1);
            public float Size = -1f, Brightness = -1f, GlowAlpha = -1f, HaloAlpha = -1f;
            public Vector2 Position = new Vector2(float.NaN, 0f);
            public int Level, MaxLevel;
            public bool HasData;
            public string Name, IconName;
        }

        private sealed class Edge
        {
            public ResearchCategory A, B;
            public Vector3 From, To;
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public OctaEdgeStage Stage = (OctaEdgeStage)(-1);
        }

        private HoloUi _ui;
        private Action<ResearchCategory> _click;
        private RectTransform _root, _imageRect;
        private RawImage _image;
        private TMP_Text _caption;
        private readonly Vertex[] _vertices = new Vertex[6];
        private readonly List<Edge> _edges = new List<Edge>(12);
        private readonly Vector3[] _ribbon = new Vector3[4];
        private ResearchOctahedron _octahedron;

        // 3D (재질이 없으면 null — 꼭짓점 아이콘만)
        private GameObject _model;
        private Camera _camera;
        private RenderTexture _texture;
        private MeshRenderer _fill;
        private Mesh _fillMesh;
        private MaterialPropertyBlock _mpb;

        private bool _shown;
        private Quaternion _shownRotation;
        private bool _ribbonDirty = true;
        private int _hover = -1;
        private ResearchScreenLayout _captionLayout;
        private string _captionText = "";

        /// <summary>3D 모형을 그리는지 (패드 홀로그램 재질을 찾았는지).</summary>
        public bool Has3D => _model != null;

        /// <summary>모서리 수 (12 — 시험 · 확인용).</summary>
        public int EdgeCount => _edges.Count;

        /// <summary>그 모서리 단계 (확인용, 없으면 빈자리).</summary>
        public OctaEdgeStage StageOf(ResearchCategory a, ResearchCategory b)
        {
            foreach (var e in _edges)
                if ((e.A == a && e.B == b) || (e.A == b && e.B == a))
                    return e.Stage;
            return OctaEdgeStage.Empty;
        }

        /// <param name="parent">연구 탭 (층 · 카드 사이 순서)</param>
        /// <param name="click">꼭짓점을 누름 (그 분야)</param>
        public static ResearchOctaModel Create(HoloUi ui, RectTransform parent, Action<ResearchCategory> click, ResearchOctahedron octahedron = null)
        {
            var root = HoloUi.Rect("OctaModel", parent);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(ResearchTreeLayout.OctaSize, ResearchTreeLayout.OctaSize + ResearchTreeLayout.OctaCaption);
            var model = root.gameObject.AddComponent<ResearchOctaModel>();
            model._ui = ui;
            model._root = root;
            model._click = click;
            model._octahedron = octahedron ?? ResearchOctahedron.Default;
            model.Build();
            return model;
        }

        // ---------------- 재질 ----------------

        /// <summary>
        /// 패드 홀로그램 면 · 선 재질 찾기 (씬에 손으로 칸을 잇지 않음): ① 내부 모드 (Main 씬) 패드 설정의 HoloFill · HoloLine (씬이 이미 읽어 들임),
        /// ② 없으면 읽어 들인 재질 가운데 이름 <see cref="FillName"/> · <see cref="LineName"/>. 둘 다 없으면 false (모형 없이 꼭짓점 아이콘만).
        /// </summary>
        public static bool FindHoloMaterials(out Material fill, out Material line)
        {
            fill = line = null;
            var mode = FindFirstObjectByType<InteriorMode>(FindObjectsInactive.Include);
            var tuning = mode != null ? mode.PadTuning : null;
            if (tuning != null)
            {
                fill = tuning.HoloFill;
                line = tuning.HoloLine;
            }
            if (fill != null && line != null)
                return true;
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m == null)
                    continue;
                if (fill == null && m.name == FillName)
                    fill = m;
                else if (line == null && m.name == LineName)
                    line = m;
            }
            return fill != null && line != null;
        }

        // ---------------- 구성 ----------------

        private void Build()
        {
            float size = ResearchTreeLayout.OctaSize, caption = ResearchTreeLayout.OctaCaption;
            _imageRect = HoloUi.Rect("Image", _root);
            _imageRect.anchorMin = _imageRect.anchorMax = _imageRect.pivot = new Vector2(0.5f, 0.5f);
            _imageRect.anchoredPosition = new Vector2(0f, -caption * 0.5f);
            _imageRect.sizeDelta = new Vector2(size, size);
            _image = _imageRect.gameObject.AddComponent<RawImage>();
            _image.raycastTarget = false; // 빈 곳 클릭 = 고정 카드 닫기 (뒤 ClickCatcher)
            _image.color = Color.white;
            _image.enabled = false;

            _caption = _ui.Label(_root, "", 15f, TextAlignmentOptions.Bottom);
            var crt = _caption.rectTransform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.anchoredPosition = new Vector2(0f, size * 0.5f);
            crt.sizeDelta = new Vector2(size + 60f, caption);
            _caption.textWrappingMode = TextWrappingModes.NoWrap;
            HoloUi.Glow(_caption, 0.35f);

            var glows = HoloUi.Rect("Glows", _imageRect);
            HoloUi.Stretch(glows);
            var icons = HoloUi.Rect("Icons", _imageRect);
            HoloUi.Stretch(icons);
            var fields = _octahedron.Fields;
            for (int i = 0; i < _vertices.Length && i < fields.Count; i++)
                _vertices[i] = BuildVertex(icons, glows, i, fields[i]);

            if (FindHoloMaterials(out var fill, out var line))
                Build3D(fill, line);
            else
                Debug.LogWarning("[ResearchOctaModel] 패드 홀로그램 재질 (M_PadHoloFill · M_PadHoloLine)을 찾지 못해 정팔면체 모형은 꼭짓점 아이콘만 그립니다");
        }

        private Vertex BuildVertex(RectTransform parent, RectTransform glowParent, int index, ResearchCategory category)
        {
            var v = new Vertex { Category = category, Point = ResearchOctaView.Vertex(_octahedron, category) };
            v.GlowRect = HoloUi.Rect($"{category}Glow", glowParent);
            v.GlowRect.anchorMin = v.GlowRect.anchorMax = v.GlowRect.pivot = new Vector2(0.5f, 0.5f);
            v.Glow = v.GlowRect.gameObject.AddComponent<Image>();
            v.Glow.sprite = ResearchNodeSprites.Glow;
            v.Glow.raycastTarget = false;
            v.Glow.color = Color.clear;

            v.GlowRect.sizeDelta = Vector2.one * IconBase * 2.3f;

            // 모두 지름 IconBase로 한 번 만들고 역할 크기는 배율로 (ApplyLook)
            float image = ResearchNodeSprites.ImageSize(IconBase);
            float halo = (IconBase * 0.5f + HaloGap) * ResearchNodeSprites.Size / ResearchNodeSprites.RingRadius; // 테 반지름 = 원 반 + 틈
            v.Root = HoloUi.Rect(category.ToString(), parent);
            v.Root.anchorMin = v.Root.anchorMax = v.Root.pivot = new Vector2(0.5f, 0.5f);
            v.Root.sizeDelta = new Vector2(IconBase, IconBase);
            v.Halo = Child(v.Root, "Halo", ResearchNodeSprites.Ring, Color.clear, halo); // 바깥 겹 테 (지금 분야)
            v.Back = Child(v.Root, "Back", ResearchNodeSprites.CircleFill, BackColor, image);
            v.Back.raycastTarget = true; // 마우스 받기
            v.Ring = Child(v.Root, "Ring", ResearchNodeSprites.CircleOutline(NodeOutline.Solid), Color.clear, image);
            v.IconName = ResearchStatIcons.Field(null, category);
            v.Icon = _ui.Label(v.Root, HudTheme.Icon(v.IconName), IconBase * IconScale, TextAlignmentOptions.Center);
            v.Icon.rectTransform.anchorMin = v.Icon.rectTransform.anchorMax = v.Icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            v.Icon.rectTransform.anchoredPosition = Vector2.zero;
            v.Icon.rectTransform.sizeDelta = new Vector2(IconBase, IconBase);
            v.Icon.raycastTarget = false;
            v.Name = ResearchStatIcons.FieldName(null, category);

            var hit = v.Root.gameObject.AddComponent<ResearchNodeHit>();
            hit.Enter = () =>
            {
                _hover = index;
                AudioService.TryPlay(l => l.UiHover);
                RefreshCaption();
            };
            hit.Exit = () =>
            {
                if (_hover == index)
                    _hover = -1;
                RefreshCaption();
            };
            hit.Click = () => _click?.Invoke(category);
            return v;
        }

        private static Image Child(RectTransform parent, string name, Sprite sprite, Color color, float size)
        {
            var rt = HoloUi.Rect(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(size, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>코드로 만든 정팔면체 (꼭짓점 6 · 면 8) + 모서리 12 (HoloEdges) + 카메라 · RenderTexture.</summary>
        private void Build3D(Material fill, Material line)
        {
            _mpb = new MaterialPropertyBlock();
            _model = new GameObject("ResearchOctaModel3D"); // 장면 맨 위 (UI 아래에 두면 캔버스 배율을 따라감)
            _model.transform.SetPositionAndRotation(Origin, Quaternion.identity);

            var points = new List<Vector3>(6);
            var triangles = new List<int>(24);
            ResearchOctaView.FillMesh(_octahedron, points, triangles);
            _fillMesh = new Mesh { name = "ResearchOctaFill" };
            _fillMesh.SetVertices(points);
            _fillMesh.SetTriangles(triangles, 0);
            _fillMesh.colors = White(points.Count);
            _fillMesh.RecalculateBounds();
            _fill = Part("Fill", _fillMesh, fill, 0);
            _fill.GetPropertyBlock(_mpb);
            var c = HudTheme.HoloBright;
            _mpb.SetColor(BaseColor, new Color(c.r * FillGain, c.g * FillGain, c.b * FillGain, FillAlpha));
            _fill.SetPropertyBlock(_mpb);

            // 모서리 12 (HoloEdges — 두 면 사이 70.5° 꺾인 모서리), 모서리마다 따로 (다리 단계 밝기 · 굵기)
            foreach (var (a, b, from, to) in ResearchOctaView.Edges(_octahedron))
            {
                var mesh = new Mesh { name = $"ResearchOctaEdge{a}{b}" };
                mesh.SetVertices(new Vector3[4]);
                mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
                mesh.colors = White(4);
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (ResearchOctaView.Radius * 2.4f));
                var r = Part($"Edge{a}{b}", mesh, line, 1);
                _edges.Add(new Edge { A = a, B = b, From = from, To = to, Mesh = mesh, Renderer = r });
            }

            var camGo = new GameObject("ResearchOctaCamera");
            _camera = camGo.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0f, 0f, 0f, 0f); // 배경 투명 (우주 하늘이 비침)
            _camera.fieldOfView = ResearchOctaView.FieldOfView;
            _camera.aspect = 1f;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = ResearchOctaView.Distance + ResearchOctaView.Radius * 2f + 1f; // 모형만 (다른 먼 자리와 1000 떨어짐)
            _camera.depth = -49f;
            _camera.allowHDR = false; // HDR 중간 텍스처는 알파가 없음
            _camera.allowMSAA = true;
            _camera.useOcclusionCulling = false;
            _camera.enabled = false;
            _texture = new RenderTexture(ResearchOctaView.TextureSize, ResearchOctaView.TextureSize, 16, RenderTextureFormat.ARGB32)
            {
                name = "ResearchOcta",
                antiAliasing = 4,
            };
            _camera.targetTexture = _texture;
            _image.texture = _texture;
            _model.SetActive(false);
        }

        private MeshRenderer Part(string name, Mesh mesh, Material material, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_model.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r.sortingOrder = order; // 면 먼저 · 모서리 나중 (깊이를 안 쓰는 반투명)
            return r;
        }

        private static Color[] White(int n)
        {
            var colors = new Color[n];
            for (int i = 0; i < n; i++)
                colors[i] = Color.white;
            return colors;
        }

        // ---------------- 자리 · 켜고 끄기 ----------------

        /// <summary>화면 자리 (<see cref="ResearchTreeLayout.OctaRect"/>) · 배율.</summary>
        public void Place(ResearchTreeLayout layout)
        {
            var rect = layout.OctaRect;
            _root.anchoredPosition = rect.center;
            float s = layout.OctaScale;
            _root.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>연구 탭이 열려 있을 때만 카메라 · 모형을 켬.</summary>
        public void SetShown(bool on)
        {
            if (_shown == on)
                return;
            _shown = on;
            if (_camera != null)
                _camera.enabled = on;
            if (_model != null && _model.activeSelf != on)
                _model.SetActive(on);
            _image.enabled = on && _texture != null;
            if (!on)
            {
                _hover = -1;
                RefreshCaption();
            }
            _ribbonDirty = true;
        }

        // ---------------- 프레임마다 ----------------

        /// <summary>프레임마다 (회전을 넘긴 뒤): 카메라 · 모서리 띠 (돌 때만) · 꼭짓점 아이콘 자리 · 모양.</summary>
        public void Apply(ResearchScreenTurn turn)
        {
            if (!_shown || turn == null)
                return;
            var rot = ResearchOctaView.CameraRotation(turn.Rotation);
            // 같은 Q면 같은 값 (돌지 않을 때 = 띠 · 자리를 다시 계산하지 않음)
            bool moved = _ribbonDirty || rot.x != _shownRotation.x || rot.y != _shownRotation.y || rot.z != _shownRotation.z || rot.w != _shownRotation.w;
            if (moved)
            {
                _shownRotation = rot;
                _ribbonDirty = false;
                if (_camera != null)
                    _camera.transform.SetPositionAndRotation(Origin + ResearchOctaView.CameraOffset(rot), rot);
                UpdateRibbons(rot);
            }
            float e = turn.Turning ? turn.Eased : 1f;
            float size = ResearchTreeLayout.OctaSize;
            for (int i = 0; i < _vertices.Length; i++)
            {
                var v = _vertices[i];
                if (v == null)
                    continue;
                if (moved)
                {
                    var p = ResearchOctaView.Project(rot, v.Point);
                    var at = new Vector2(p.x * size, p.y * size);
                    if (at != v.Position)
                    {
                        v.Position = at;
                        v.Root.anchoredPosition = at;
                        v.GlowRect.anchoredPosition = at;
                    }
                }
                var look = ResearchOctaView.Blend(ResearchOctaView.Look(ResearchOctaView.Role(turn.Previous, v.Category)),
                    ResearchOctaView.Look(ResearchOctaView.Role(turn.Layout, v.Category)), e);
                ApplyLook(v, look, _hover == i);
            }
            if (!_captionLayout.Equals(turn.Layout))
            {
                _captionLayout = turn.Layout;
                RefreshCaption();
            }
        }

        private void ApplyLook(Vertex v, OctaVertexLook look, bool hover)
        {
            float s = look.Size * (hover ? HoverScale : 1f);
            float b = Mathf.Clamp01(look.Brightness + (hover ? HoverBrightness : 0f));
            if (Mathf.Abs(s - v.Size) > 0.05f)
            {
                v.Size = s; // 크기는 배율로만 (글 · 그림을 다시 만들지 않음 — 돌 때 프레임마다 바뀜)
                var k = new Vector3(s / IconBase, s / IconBase, 1f);
                v.Root.localScale = k;
                v.GlowRect.localScale = k;
            }
            float haloAlpha = look.Halo * b;
            if (Mathf.Abs(haloAlpha - v.HaloAlpha) > 0.003f)
            {
                v.HaloAlpha = haloAlpha;
                v.Halo.color = NodeLooks.Tint(1f, haloAlpha);
            }
            if (look.Outline != v.Outline)
            {
                v.Outline = look.Outline;
                v.Ring.sprite = ResearchNodeSprites.CircleOutline(look.Outline);
            }
            if (Mathf.Abs(b - v.Brightness) > 0.003f)
            {
                v.Brightness = b;
                v.Ring.color = NodeLooks.Tint(b);
                v.Icon.color = new Color(1f, 1f, 1f, Mathf.Clamp(b * 1.1f, 0.3f, 1f));
            }
            if (Mathf.Abs(look.Glow - v.GlowAlpha) > 0.003f)
            {
                v.GlowAlpha = look.Glow;
                var a = HudTheme.HoloBright;
                v.Glow.color = new Color(a.r, a.g, a.b, look.Glow);
            }
        }

        /// <summary>모서리 띠: 두 꼭짓점 사이 · 카메라를 보는 폭 (단계 굵기, RenderTexture 픽셀) — 미리 만든 배열만 씀.</summary>
        private void UpdateRibbons(Quaternion rot)
        {
            if (_edges.Count == 0)
                return;
            var cam = ResearchOctaView.CameraOffset(rot);
            foreach (var e in _edges)
            {
                var mid = (e.From + e.To) * 0.5f;
                var view = cam - mid;
                var dir = (e.To - e.From).normalized;
                var stage = (int)e.Stage < 0 ? OctaEdgeStage.Empty : e.Stage;
                var side = Vector3.Cross(dir, view).normalized * ResearchOctaView.RibbonHalfWidth(ResearchOctaView.EdgeWidth(stage), view.magnitude);
                _ribbon[0] = e.From - side;
                _ribbon[1] = e.From + side;
                _ribbon[2] = e.To + side;
                _ribbon[3] = e.To - side;
                e.Mesh.vertices = _ribbon; // 복사 (할당 없음)
            }
        }

        // ---------------- 0.25초마다 ----------------

        /// <summary>모서리 단계 (다리) · 꼭짓점 분야 이름 · Lv (이름 줄).</summary>
        public void Refresh(StationSimulation sim)
        {
            foreach (var e in _edges)
            {
                var stage = ResearchOctaView.EdgeStage(sim, e.A, e.B);
                if (stage == e.Stage)
                    continue;
                e.Stage = stage;
                _ribbonDirty = true; // 굵기
                e.Renderer.GetPropertyBlock(_mpb);
                var c = NodeLooks.Tint(ResearchOctaView.EdgeBrightness(stage));
                _mpb.SetColor(BaseColor, new Color(c.r, c.g, c.b, 1f));
                e.Renderer.SetPropertyBlock(_mpb);
            }
            var research = sim?.Research;
            foreach (var v in _vertices)
            {
                if (v == null)
                    continue;
                var data = research?.Find(v.Category);
                v.HasData = data != null;
                v.Level = data != null ? research.GetLevel(data) : 0;
                v.MaxLevel = data != null ? data.MaxLevel : 0;
                v.Name = ResearchStatIcons.FieldName(data, v.Category);
                string icon = ResearchStatIcons.Field(data, v.Category);
                if (icon != v.IconName)
                {
                    v.IconName = icon;
                    v.Icon.SetText(HudTheme.Icon(icon));
                }
            }
            RefreshCaption();
        }

        /// <summary>위 이름 줄: 마우스를 올린 꼭짓점의 분야 이름 · Lv · 역할 (지금 · 맞은편 = 두 번 돌기), 없으면 비움 (글은 바뀔 때만 씀).</summary>
        private void RefreshCaption()
        {
            string text = "";
            if (_hover >= 0 && _hover < _vertices.Length && _vertices[_hover] != null)
            {
                var v = _vertices[_hover];
                string lv = v.HasData ? $"Lv.{v.Level} / {v.MaxLevel}" : "준비 중";
                var role = ResearchOctaView.Role(_captionLayout, v.Category);
                string tail = role == OctaVertexRole.Current ? "  지금" : role == OctaVertexRole.Opposite ? "  맞은편 (두 번 돌기)" : "";
                text = $"<b>{v.Name}</b>  <color={HudText.Muted}>{lv}{tail}</color>";
            }
            if (text == _captionText)
                return;
            _captionText = text;
            _caption.SetText(text);
        }

        // ---------------- 정리 ----------------

        private void OnDestroy()
        {
            if (_camera != null)
            {
                _camera.targetTexture = null;
                Destroy(_camera.gameObject);
            }
            if (_texture != null)
            {
                _texture.Release();
                Destroy(_texture);
            }
            foreach (var e in _edges)
                if (e.Mesh != null)
                    Destroy(e.Mesh);
            if (_fillMesh != null)
                Destroy(_fillMesh);
            if (_model != null)
                Destroy(_model);
        }
    }
}
