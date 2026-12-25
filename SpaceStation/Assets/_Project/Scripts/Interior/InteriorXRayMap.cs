using System;
using System.Collections.Generic;
using SpaceStation.Building;
using SpaceStation.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 8번 X-레이 지도 (사용자 결정 2026-11-29 — 젤다 신수 X-레이 지도처럼: 3D 축소 모형 + 빛나는 외곽선 + 옅은 면):
    /// 정거장 모든 모듈을 패드 홀로그램 메시 (<see cref="PadHoloSet"/>)로 멀리 떨어진 자리에 쌓고 전용 카메라로 찍어 화면에 띄움.
    /// - 작은 지도 = 오른쪽 자원 창 아래 늘 보임 (천천히 돎) · M (내부) = 화면 가운데 크게 · 끌어서 돌리기 · 휠 확대 · 다시 M / Esc = 작게
    /// - 지금 방 = 밝게 + 내 위치 점, 상황 난 방 (사고 · 부탁 · 파손) = 깜빡임 + 이름 글자 (색약 — 밝기 · 깜빡임 · 글자)
    /// 내부 모드가 들어갈 때 만들고 나올 때 없앰.
    /// </summary>
    [DefaultExecutionOrder(-310)] // 내부 모드 (-300)보다 먼저 — Esc로 큰 지도만 닫고 내부 나가기는 안 함
    public sealed class InteriorXRayMap : MonoBehaviour
    {
        public sealed class Context
        {
            public StationController Station;
            public InteriorBuilder Builder;
            public Transform Player;
            public Func<ModuleInstance> CurrentRoom;
            public Func<ModuleInstance, int> RequestCount;
            public Func<ModuleInstance, int> IncidentCount;
            /// <summary>8번 HUD H7: 사고 자리 · 도구 자리를 채우고 그 사고 아이콘 이름 (없으면 null).</summary>
            public Func<List<Vector3>, string> ToolSpots;
            public PadHoloSet Set;
            public Material Fill;
            public Material Line;
            public TMP_FontAsset Font;
            public RectTransform Hud;
        }

        private static readonly Vector3 Origin = new Vector3(0f, 6000f, 0f);
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private const int SmallSize = 256, LargeSize = 768;

        private sealed class Piece
        {
            public ModuleInstance Module;
            public Renderer Fill, Lines;
        }

        private Context _c;
        private Transform _root;
        private Camera _camera;
        private RenderTexture _texture;
        private RawImage _image;
        private RectTransform _frame;
        private RectTransform _dim;
        private Canvas _dimCanvas;
        private Canvas _frameCanvas;
        private FirstPersonController _fp;
        private bool _froze; // 큰 지도가 시점을 멈췄는지 (다른 것이 멈춘 건 안 건드림)

        /// <summary>큰 지도가 열려 있음 (시점 · 이동 멈춤).</summary>
        public bool IsLarge => _large;

        private static InteriorXRayMap s_current;

        /// <summary>
        /// 합본 (사용자 확인 2026-12-06 — 엔드리스에서 자원 창 아래 튜토리얼 카드와 작은 지도가 겹침): 작은 지도가 보이면 그 아래 끝
        /// (지도 아래 방 이름 줄까지), 없거나 크게 · 숨김이면 null. 자원 창 아래에 붙는 카드가 이 아래로 비켜 감.
        /// </summary>
        public static RectTransform VisibleSmallBottom
        {
            get
            {
                var map = s_current;
                if (map == null || map._large || map._frame == null || !map._frame.gameObject.activeInHierarchy)
                    return null;
                return map._caption != null ? map._caption.rectTransform : map._frame;
            }
        }

        private bool _hidden;

        // 8번 HUD H5: 목적지 고르기 (위아래 장치 F) — 갈 수 있는 방만 밝게, 고른 방 깜빡임, 아래에 "→ 이름" + 키 줄
        private Func<ModuleInstance> _destSelected;
        private readonly HashSet<ModuleInstance> _destStops = new HashSet<ModuleInstance>();
        private string _destKeys;
        private ModuleInstance _destToward;   // 사고 · 부탁 쪽으로 가는 목적지 (2026-12-22)
        private string _destNote;

        public bool ChoosingDestination => _destSelected != null;

        public void ShowDestinations(IEnumerable<ModuleInstance> stops, Func<ModuleInstance> selected, string keys, ModuleInstance toward = null, string towardNote = null)
        {
            _destStops.Clear();
            foreach (var m in stops)
                if (m != null)
                    _destStops.Add(m);
            _destSelected = selected;
            _destKeys = keys;
            _destToward = toward;
            _destNote = towardNote;
            _large = true;
            Layout();
        }

        public void HideDestinations()
        {
            if (_destSelected == null)
                return;
            _destSelected = null;
            _destToward = null;
            _destStops.Clear();
            _large = false;
            Layout();
        }

        /// <summary>8번 HUD H10: 체험하는 동안 지도를 숨김 (카메라도 쉼).</summary>
        public void SetHidden(bool hidden)
        {
            if (_hidden == hidden || (hidden && _destSelected != null)) // 목적지 고르는 중엔 지도가 먼저 (안내 줄이 잠깐 켜져도 접지 않음)
                return;
            _hidden = hidden;
            if (hidden && _large)
            {
                _large = false;
                Layout();
            }
            if (_frame != null)
                _frame.gameObject.SetActive(!hidden);
            if (_camera != null)
                _camera.enabled = !hidden;
        }
        private RectTransform _resourcePanel; // 작은 지도는 이 창 아래 끝을 따라감 (줄 수가 바뀌어 높이가 변함)
        private readonly Vector3[] _corners = new Vector3[4];
        private TextMeshProUGUI _caption;

        // 8번 HUD H7: 사고 자리 · 쓸 도구 자리 아이콘 (지도 위에 떠서 깜빡임, 늘 카메라를 봄)
        private readonly List<Vector3> _toolSpots = new List<Vector3>();
        private readonly List<TextMeshPro> _toolIcons = new List<TextMeshPro>();

        private void UpdateToolIcons()
        {
            string icon = _c.ToolSpots != null ? _c.ToolSpots(_toolSpots) : null;
            int n = icon != null && _c.Builder != null ? _toolSpots.Count : 0;
            while (_toolIcons.Count < n)
            {
                var go = new GameObject("ToolIcon");
                go.transform.SetParent(_root, false);
                var t = go.AddComponent<TextMeshPro>();
                t.alignment = TextAlignmentOptions.Center;
                t.fontSize = 4f;
                t.rectTransform.sizeDelta = new Vector2(1f, 1f);
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.GetComponent<MeshRenderer>().sortingOrder = 103;
                _toolIcons.Add(t);
            }
            bool on = Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.5f;
            for (int i = 0; i < _toolIcons.Count; i++)
            {
                var t = _toolIcons[i];
                bool show = i < n;
                if (t.gameObject.activeSelf != show)
                    t.gameObject.SetActive(show);
                if (!show)
                    continue;
                var p = _c.Builder.WorldToCellPoint(_toolSpots[i]);
                t.transform.localPosition = new Vector3(p.x, p.y + 0.5f + 0.35f, p.z);
                t.transform.rotation = _camera.transform.rotation; // 늘 카메라를 봄
                t.SetText(SpaceStation.UI.HudTheme.Icon(icon));
                t.alpha = on ? 1f : 0.45f; // 깜빡임 (밝기)
            }
        }
        private readonly List<Piece> _pieces = new List<Piece>();
        private MaterialPropertyBlock _mpb;
        private Transform _marker;
        private bool _large;
        private float _yaw = 35f, _pitch = 35f, _zoom = 1f, _radius = 4f;
        private Vector3 _center;
        private int _version = -1;

        public bool Large => _large;

        public static InteriorXRayMap Create(Transform parent, Context context)
        {
            if (context?.Set == null || context.Fill == null || context.Line == null || context.Hud == null)
                return null;
            var go = new GameObject("XRayMap");
            go.transform.SetParent(parent, false);
            var map = go.AddComponent<InteriorXRayMap>();
            map._c = context;
            map.Build();
            return map;
        }

        private void Build()
        {
            _mpb = new MaterialPropertyBlock();
            _root = new GameObject("XRayModel").transform;
            _root.position = Origin;
            var camGo = new GameObject("XRayCamera");
            camGo.transform.SetParent(transform, false);
            _camera = camGo.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.015f, 0.035f, 0.06f, 0.88f);
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 400f;
            _camera.fieldOfView = 30f;
            _texture = new RenderTexture(LargeSize, LargeSize, 16, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            _camera.targetTexture = _texture;

            _dim = new GameObject("XRayDim", typeof(RectTransform)).GetComponent<RectTransform>(); // 크게 볼 때 뒤 화면 어둡게
            _dim.SetParent(_c.Hud, false);
            _dim.anchorMin = Vector2.zero;
            _dim.anchorMax = Vector2.one;
            _dim.offsetMin = _dim.offsetMax = Vector2.zero;
            _dimCanvas = _dim.gameObject.AddComponent<Canvas>();
            _dimCanvas.overrideSorting = true;
            _dimCanvas.sortingOrder = 50;
            var dimImg = _dim.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0f, 0.01f, 0.03f, 0.82f); // 지도 뒤 방 · 자원 창이 비쳐 보였음
            dimImg.raycastTarget = false;
            _frame = new GameObject("XRayFrame", typeof(RectTransform)).GetComponent<RectTransform>();
            _frame.SetParent(_c.Hud, false);
            _frameCanvas = _frame.gameObject.AddComponent<Canvas>();
            var back = _frame.gameObject.AddComponent<Image>(); // 어두운 바탕판 (모형 카메라 알파만으론 뒤 방이 비쳐 보였음)
            back.color = new Color(0.008f, 0.02f, 0.035f, 0.94f);
            back.raycastTarget = false;
            var imageRt = new GameObject("XRayImage", typeof(RectTransform)).GetComponent<RectTransform>();
            imageRt.SetParent(_frame, false);
            imageRt.anchorMin = Vector2.zero;
            imageRt.anchorMax = Vector2.one;
            imageRt.offsetMin = imageRt.offsetMax = Vector2.zero;
            _image = imageRt.gameObject.AddComponent<RawImage>();
            _image.texture = _texture;
            _image.raycastTarget = false;
            BuildBorder();
            var rp = FindFirstObjectByType<SpaceStation.UI.ResourcePanel>(FindObjectsInactive.Include);
            _resourcePanel = rp != null ? rp.transform as RectTransform : null;
            var captionGo = new GameObject("XRayCaption", typeof(RectTransform));
            captionGo.transform.SetParent(_frame, false);
            _caption = captionGo.AddComponent<TextMeshProUGUI>();
            if (_c.Font != null)
                _caption.font = _c.Font;
            _caption.fontSize = 15f;
            _caption.alignment = TextAlignmentOptions.Bottom;
            _caption.raycastTarget = false;
            var crt = _caption.rectTransform;
            crt.anchorMin = new Vector2(0f, 0f);
            crt.anchorMax = new Vector2(1f, 0f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = new Vector2(0f, -2f);
            crt.sizeDelta = new Vector2(0f, 44f);

            // 내 위치 핀 = 방 위에 떠 있는 점 + 아래로 내린 줄 (방 안에 두면 모형에 가려졌음)
            _marker = new GameObject("Me").transform;
            _marker.SetParent(_root, false);
            // 플레이어 = 서 있는 그 자리의 붉은 형광 작은 점 (사용자 2026-11-29 — 신수 지도의 노란 네모처럼, 떠 있는 핀 X)
            // 모형은 깊이를 안 쓰는 반투명이라 맨 마지막에 그리면 (sortingOrder) 방 안에 있어도 선 · 면에 안 가림
            _mpb ??= new MaterialPropertyBlock();
            // 둘 다 덮어 그리기 재질 (덧셈 재질은 하늘빛 모형 위에서 흰색이 됐음)
            _halo = MarkerPart(PrimitiveType.Sphere, Vector3.one * 0.28f, _c.Line, new Color(1f, 0.08f, 0.14f, 0.45f), 100).transform;
            MarkerPart(PrimitiveType.Sphere, Vector3.one * 0.14f, _c.Line, PinCore, 101);
            Layout();
            Rebuild();
            s_current = this;
        }

        private void OnDestroy()
        {
            if (s_current == this)
                s_current = null;
            if (_root != null)
                Destroy(_root.gameObject);
            if (_frame != null)
                Destroy(_frame.gameObject);
            if (_dim != null)
                Destroy(_dim.gameObject);
            if (_froze && _fp != null)
                _fp.Frozen = false;
            if (_texture != null)
            {
                if (_camera != null)
                    _camera.targetTexture = null;
                _texture.Release();
                Destroy(_texture);
            }
        }

        /// <summary>모든 모듈을 다시 쌓음 (그리드가 바뀌었을 때).</summary>
        private void Rebuild()
        {
            foreach (var p in _pieces)
                if (p.Fill != null)
                    Destroy(p.Fill.transform.parent.gameObject);
            _pieces.Clear();
            var grid = _c.Station.Grid;
            Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
            foreach (var m in grid.Modules)
            {
                if (m?.Data == null)
                    continue;
                foreach (var cell in m.Cells)
                {
                    min = Vector3.Min(min, cell);
                    max = Vector3.Max(max, cell);
                }
                var entry = _c.Set.Find(m.Data);
                var t = new GameObject(m.Data.name).transform;
                t.SetParent(_root, false);
                t.localPosition = new Vector3(m.Origin.x, m.Origin.y + 0.5f, m.Origin.z);
                t.localRotation = GridDirections.ToQuaternion(m.Rotation);
                var piece = new Piece { Module = m };
                if (entry != null && entry.Fill != null)
                {
                    piece.Fill = Primitive(t, entry.Fill, _c.Fill);
                    piece.Lines = entry.Lines != null ? Primitive(t, entry.Lines, _c.Line) : null;
                }
                else
                {
                    // 홀로그램 메시가 없는 모듈 (진화 등) = 칸마다 옅은 상자
                    foreach (var cell in m.Cells)
                    {
                        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Destroy(box.GetComponent<Collider>());
                        box.transform.SetParent(_root, false);
                        box.transform.localPosition = new Vector3(cell.x, cell.y + 0.5f, cell.z);
                        box.transform.localScale = Vector3.one * 0.92f;
                        var r = box.GetComponent<Renderer>();
                        r.sharedMaterial = _c.Fill;
                        box.transform.SetParent(t, true);
                        if (piece.Fill == null)
                            piece.Fill = r;
                    }
                }
                _pieces.Add(piece);
            }
            if (min.x > max.x)
                min = max = Vector3.zero;
            _center = (min + max) * 0.5f + Vector3.up * 0.5f;
            _radius = Mathf.Max(2f, (max - min).magnitude * 0.5f + 1.5f);
            BuildGrid(min, max);
            _version = grid.Modules.Count;
        }

        private Renderer _grid;

        /// <summary>바닥 격자 (칸 선, 정거장 둘레 두 칸 더) — 신수 지도처럼 모형이 판 위에 떠 있게.</summary>
        private void BuildGrid(Vector3 min, Vector3 max)
        {
            if (_grid != null)
                Destroy(_grid.gameObject);
            int x0 = Mathf.FloorToInt(min.x) - 2, x1 = Mathf.CeilToInt(max.x) + 2, z0 = Mathf.FloorToInt(min.z) - 2, z1 = Mathf.CeilToInt(max.z) + 2;
            float y = min.y - 0.02f;
            var verts = new List<Vector3>();
            var idx = new List<int>();
            for (int x = x0; x <= x1; x++)
            {
                idx.Add(verts.Count); verts.Add(new Vector3(x - 0.5f, y, z0 - 0.5f));
                idx.Add(verts.Count); verts.Add(new Vector3(x - 0.5f, y, z1 + 0.5f));
            }
            for (int z = z0; z <= z1; z++)
            {
                idx.Add(verts.Count); verts.Add(new Vector3(x0 - 0.5f, y, z - 0.5f));
                idx.Add(verts.Count); verts.Add(new Vector3(x1 + 0.5f, y, z - 0.5f));
            }
            var mesh = new Mesh { name = "XRayGrid" };
            mesh.SetVertices(verts);
            mesh.SetIndices(idx, MeshTopology.Lines, 0);
            var go = new GameObject("Grid");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            _grid = go.AddComponent<MeshRenderer>();
            _grid.sharedMaterial = _c.Line;
            _grid.GetPropertyBlock(_mpb ?? (_mpb = new MaterialPropertyBlock()));
            _mpb.SetColor(BaseColor, new Color(0.08f, 0.2f, 0.28f, 1f));
            _grid.SetPropertyBlock(_mpb);
        }

        private static Renderer Primitive(Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject("Part");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        private static readonly Color PinCore = new Color(1f, 0.2f, 0.27f, 1f); // 붉은 형광 (사용자 2026-11-29), 둘레는 옅은 붉은 번짐
        private static readonly Color DamageRed = new Color(1f, 0.16f, 0.22f, 1f);
        private Transform _halo;

        private Renderer MarkerPart(PrimitiveType type, Vector3 scale, Material material, Color color, int order)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_marker, false);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.sortingOrder = order; // 모형 · 격자보다 나중에 (늘 보임)
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColor, color);
            r.SetPropertyBlock(_mpb);
            return r;
        }

        /// <summary>지도 테두리 = 옅은 가는 선 네 변 + 밝은 모서리 꺾쇠 (홀로 창 느낌, 색이 아니라 밝기로 구분) — 연구 화면 ②와 같은 함수 (HoloUi.CornerBrackets).</summary>
        private void BuildBorder() => SpaceStation.UI.HoloUi.CornerBrackets(_frame, arm: 22f, thickness: 3f, edge: 1.5f);

        /// <summary>작은 지도 자리 = 자원 창 아래 끝 + 12 (오른쪽 끝 맞춤), 자원 창이 숨었으면 오른쪽 위 배속 단추 아래.</summary>
        private Vector2 SmallPosition()
        {
            var fallback = new Vector2(-24f, -96f);
            if (_c.Hud == null)
                return fallback;
            var hud = _c.Hud;
            Rect r = hud.rect;
            if (_resourcePanel == null || !_resourcePanel.gameObject.activeInHierarchy)
            {
                // 2026-12-06 (B1): 자원 창이 숨어도 오른쪽 위 튜토리얼 카드가 있으면 그 아래로
                hud.GetWorldCorners(_corners);
                float colMin = hud.TransformPoint(new Vector3(r.xMax - 480f, 0f, 0f)).x;
                if (SpaceStation.UI.HudNotices.TryAboveBottom(colMin, _corners[2].x, float.MaxValue, out float cardBottom))
                    return new Vector2(fallback.x, hud.InverseTransformPoint(new Vector3(0f, cardBottom, 0f)).y - r.yMax - 12f);
                return fallback;
            }
            _resourcePanel.GetWorldCorners(_corners); // 0 = 왼아래 · 2 = 오른위
            float bottomWorld = _corners[0].y;
            // 2026-12-06 4번 검증 (사용자 고른 B1): 자원 창 아래 튜토리얼 카드 (알림 위 칸으로 등록)가 있으면 그 아래로 — 작은 지도가 카드 글을 가렸음 (판 1 · 3)
            float slack = 40f * hud.lossyScale.y;
            if (SpaceStation.UI.HudNotices.TryAboveBottom(_corners[0].x, _corners[2].x, bottomWorld + slack, out float below))
                bottomWorld = Mathf.Min(bottomWorld, below);
            Vector3 bottomRight = hud.InverseTransformPoint(new Vector3(_corners[2].x, bottomWorld, 0f));
            // 앵커 = 오른쪽 위 → 오른쪽 위 꼭짓점 기준 오프셋
            float x = Mathf.Min(-8f, bottomRight.x - r.xMax);
            float y = bottomRight.y - r.yMax - 12f;
            return new Vector2(x, y);
        }

        private void Layout()
        {
            float size = _large && _c.Hud != null ? Mathf.Min(_c.Hud.rect.height * 0.82f, _c.Hud.rect.width * 0.7f) : 230f;
            _dim.gameObject.SetActive(_large);
            if (_frameCanvas != null)
            {
                _frameCanvas.overrideSorting = _large;
                _frameCanvas.sortingOrder = 51;
            }
            // 큰 지도 = 시점 · 이동 멈춤 (끌어 돌리기가 시점까지 돌렸음)
            if (_fp == null && _c.Player != null)
                _fp = _c.Player.GetComponent<FirstPersonController>();
            if (_fp != null)
            {
                if (_large && !_fp.Frozen)
                {
                    _fp.Frozen = true;
                    _froze = true;
                }
                else if (!_large && _froze)
                {
                    _fp.Frozen = false;
                    _froze = false;
                }
            }
            _frame.anchorMin = _frame.anchorMax = _frame.pivot = _large ? new Vector2(0.5f, 0.5f) : new Vector2(1f, 1f);
            _frame.anchoredPosition = _large ? Vector2.zero : SmallPosition(); // 작게 = 오른쪽 자원 창 아래
            _frame.sizeDelta = new Vector2(size, size);
            _caption.fontSize = _large ? 17f : 13f;
        }

        private void Update()
        {
            if (_c?.Station == null || _c.Station.Grid == null)
                return;
            var keyboard = Keyboard.current;
            if (keyboard != null && KeyBindings.WasPressed(GameAction.XRayMap) && (_large || _fp == null || !_fp.Frozen))
            {
                _large = !_large;
                Layout();
            }
            else if (_large && _destSelected == null && keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !InputGate.EscapeConsumedThisFrame)
            {
                InputGate.ConsumeEscape(); // 내부 나가기보다 먼저
                _large = false;
                Layout();
            }
            if (_c.Station.Grid.Modules.Count != _version)
                Rebuild();

            float dt = Time.unscaledDeltaTime;
            var mouse = Mouse.current;
            if (_large && mouse != null)
            {
                if (mouse.leftButton.isPressed)
                {
                    var d = mouse.delta.ReadValue();
                    _yaw += d.x * 0.3f;
                    _pitch = Mathf.Clamp(_pitch - d.y * 0.3f, -10f, 80f);
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    _zoom = Mathf.Clamp(_zoom * (scroll > 0f ? 0.88f : 1.14f), 0.4f, 2f);
            }
            else
            {
                _yaw += dt * 8f; // 작은 지도는 천천히 돎
                if (!_large)
                    _frame.anchoredPosition = SmallPosition(); // 자원 창 높이가 바뀌면 따라감
            }

            var rot = Quaternion.Euler(_pitch, _yaw, 0f);
            float dist = _radius / Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * _zoom;
            var focus = Origin + _center;
            _camera.transform.SetPositionAndRotation(focus - rot * Vector3.forward * dist, rot);
            _camera.farClipPlane = dist + _radius * 2f + 5f;

            // 지금 방 · 상황 난 방
            var current = _c.CurrentRoom != null ? _c.CurrentRoom() : null;
            int playerFloor = _c.Builder != null && _c.Player != null ? _c.Builder.WorldToCell(_c.Player.position).y : 0;
            bool blinkOn = Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.45f;
            var alerts = new List<string>();
            var damage = _c.Station.Simulation != null ? _c.Station.Simulation.Damage : null;
            foreach (var p in _pieces)
            {
                bool damaged = damage != null && damage.IsDamaged(p.Module);
                int issues = (_c.IncidentCount != null ? _c.IncidentCount(p.Module) : 0)
                             + (_c.RequestCount != null ? _c.RequestCount(p.Module) : 0)
                             + (damaged ? 1 : 0);
                bool here = p.Module == current;
                bool sameFloor = false;
                foreach (var cell in p.Module.Cells)
                    if (cell.y == playerFloor)
                    {
                        sameFloor = true;
                        break;
                    }
                float k = damaged ? (blinkOn ? 1.6f : 0.4f) // 손상 = 붉은색 + 밝기 깜빡임 (사용자 2026-11-29)
                    : here ? 1.7f : issues > 0 ? (blinkOn ? 1.8f : 0.35f) : sameFloor ? 0.6f : 0.25f; // 다른 층은 흐리게 (X-레이 층 겹침)
                if (_destSelected != null && !damaged) // H5 목적지 고르기: 고른 방 깜빡임 · 갈 수 있는 방 밝게 · 나머지 아주 흐리게
                    k = p.Module == _destSelected() ? (blinkOn ? 2.0f : 1.2f) : p.Module == _destToward ? 1.4f : _destStops.Contains(p.Module) ? 0.9f : here ? 0.6f : 0.12f;
                var color = damaged ? DamageRed : Holo;
                Tint(p.Fill, color, k * 0.5f);
                Tint(p.Lines, color, k);
                if (issues > 0 && p.Module.Data != null && alerts.Count < 3)
                    alerts.Add(damaged ? p.Module.Data.DisplayName + " 손상" : p.Module.Data.DisplayName);
            }
            if (_c.Builder != null && _c.Player != null)
            {
                // 칸 좌표 그대로 (모형 칸 = 칸 가운데 ±0.5, 바닥 = 칸 y) + 가슴 높이 1.2 m
                var p = _c.Builder.WorldToCellPoint(_c.Player.position);
                _marker.localPosition = new Vector3(p.x, p.y + 0.5f + 1.2f / InteriorGeometry.CellSize, p.z);
                _marker.localScale = Vector3.one * (_large ? 1f : 1.7f); // 작은 지도에선 점이 너무 작아짐
                _halo.localScale = Vector3.one * (0.28f + 0.06f * Mathf.Sin(Time.unscaledTime * 6f)); // 핵은 그대로 · 번짐만 맥박
                UpdateToolIcons();
            }
            string here_ = current?.Data != null ? current.Data.DisplayName : "";
            if (_destSelected != null)
            {
                var sel = _destSelected();
                string note = sel != null && sel == _destToward ? $"  {_destNote}" : "";
                _caption.SetText($"<b>→ {(sel?.Data != null ? sel.Data.DisplayName : "")}</b>{note}\n<size=80%>{_destKeys}</size>");
                return;
            }
            _caption.SetText(alerts.Count > 0
                ? $"<b>지금</b> {here_}  ·  <b>상황</b> {string.Join(" · ", alerts)}" + (_large ? "\n<size=80%>끌어서 돌리기 · 휠 확대 · M / Esc 작게</size>" : "")
                : $"<b>지금</b> {here_}" + (_large ? "\n<size=80%>끌어서 돌리기 · 휠 확대 · M / Esc 작게</size>" : "  <size=80%>M 크게</size>"));
        }

        private static readonly Color Holo = new Color(0.45f, 0.85f, 1f, 1f);

        private void Tint(Renderer r, Color c, float k)
        {
            if (r == null)
                return;
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColor, new Color(c.r * k, c.g * k, c.b * k, 1f));
            r.SetPropertyBlock(_mpb);
        }
    }
}
