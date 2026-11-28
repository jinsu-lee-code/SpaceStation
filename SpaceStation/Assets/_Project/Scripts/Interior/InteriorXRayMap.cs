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
    /// - 작은 지도 = 오른쪽 자원 창 아래 늘 보임 (천천히 돎) · M (내부) = 화면 가운데 크게 · 끌어서 돌리기 · 휠 확대 · 다시 M / ESC = 작게
    /// - 지금 방 = 밝게 + 내 위치 점, 상황 난 방 (사고 · 부탁 · 파손) = 깜빡임 + 이름 글자 (색약 — 밝기 · 깜빡임 · 글자)
    /// 내부 모드가 들어갈 때 만들고 나올 때 없앰.
    /// </summary>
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
        private TextMeshProUGUI _caption;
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

            _frame = new GameObject("XRayFrame", typeof(RectTransform)).GetComponent<RectTransform>();
            _frame.SetParent(_c.Hud, false);
            _image = _frame.gameObject.AddComponent<RawImage>();
            _image.texture = _texture;
            _image.raycastTarget = false;
            var outline = _frame.gameObject.AddComponent<Outline>(); // 지도 테두리 (홀로 하늘빛)
            outline.effectColor = new Color(0.45f, 0.85f, 1f, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);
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
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(dot.GetComponent<Collider>());
            dot.transform.SetParent(_marker, false);
            dot.transform.localScale = Vector3.one * 0.38f;
            dot.GetComponent<Renderer>().sharedMaterial = _c.Line;
            var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(stem.GetComponent<Collider>());
            stem.transform.SetParent(_marker, false);
            stem.transform.localPosition = new Vector3(0f, -0.75f, 0f);
            stem.transform.localScale = new Vector3(0.04f, 0.75f, 0.04f);
            stem.GetComponent<Renderer>().sharedMaterial = _c.Line;
            Layout();
            Rebuild();
        }

        private void OnDestroy()
        {
            if (_root != null)
                Destroy(_root.gameObject);
            if (_frame != null)
                Destroy(_frame.gameObject);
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

        private void Layout()
        {
            float size = _large ? 640f : 230f;
            _frame.anchorMin = _frame.anchorMax = _frame.pivot = _large ? new Vector2(0.5f, 0.5f) : new Vector2(1f, 1f);
            _frame.anchoredPosition = _large ? Vector2.zero : new Vector2(-24f, -330f); // 작게 = 오른쪽 자원 창 아래
            _frame.sizeDelta = new Vector2(size, size);
            _caption.fontSize = _large ? 17f : 13f;
        }

        private void Update()
        {
            if (_c?.Station == null || _c.Station.Grid == null)
                return;
            var keyboard = Keyboard.current;
            if (keyboard != null && KeyBindings.WasPressed(GameAction.XRayMap))
            {
                _large = !_large;
                Layout();
            }
            else if (_large && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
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
                _yaw += dt * 8f; // 작은 지도는 천천히 돎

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
                int issues = (_c.IncidentCount != null ? _c.IncidentCount(p.Module) : 0)
                             + (_c.RequestCount != null ? _c.RequestCount(p.Module) : 0)
                             + (damage != null && damage.IsDamaged(p.Module) ? 1 : 0);
                bool here = p.Module == current;
                bool sameFloor = false;
                foreach (var cell in p.Module.Cells)
                    if (cell.y == playerFloor)
                    {
                        sameFloor = true;
                        break;
                    }
                float k = here ? 1.7f : issues > 0 ? (blinkOn ? 1.8f : 0.35f) : sameFloor ? 0.6f : 0.25f; // 다른 층은 흐리게 (X-레이 층 겹침)
                Tint(p.Fill, k * 0.5f);
                Tint(p.Lines, k);
                if (issues > 0 && p.Module.Data != null && alerts.Count < 3)
                    alerts.Add(p.Module.Data.DisplayName);
            }
            if (_c.Builder != null && _c.Player != null)
            {
                var cell = _c.Builder.WorldToCell(_c.Player.position);
                int top = cell.y;
                if (current != null)
                    foreach (var c in current.Cells)
                        top = Mathf.Max(top, c.y);
                _marker.localPosition = new Vector3(cell.x, top + 2.1f, cell.z); // 방 꼭대기 위로 떠 있음
                _marker.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f)); // 늘 보이고 맥박 (깜빡임 꺼진 순간엔 안 보였음)
            }
            string here_ = current?.Data != null ? current.Data.DisplayName : "";
            _caption.SetText(alerts.Count > 0
                ? $"<b>지금</b> {here_}  ·  <b>상황</b> {string.Join(" · ", alerts)}" + (_large ? "\n<size=80%>끌어서 돌리기 · 휠 확대 · M / ESC 작게</size>" : "")
                : $"<b>지금</b> {here_}" + (_large ? "\n<size=80%>끌어서 돌리기 · 휠 확대 · M / ESC 작게</size>" : "  <size=80%>M 크게</size>"));
        }

        private void Tint(Renderer r, float k)
        {
            if (r == null)
                return;
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColor, new Color(0.45f * k, 0.85f * k, 1f * k, 1f));
            r.SetPropertyBlock(_mpb);
        }
    }
}
