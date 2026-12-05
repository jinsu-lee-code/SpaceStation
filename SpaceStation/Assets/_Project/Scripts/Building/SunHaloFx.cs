using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceStation.Building
{
    /// <summary>
    /// 지구급 상징 모듈 항성 프리즘 꼭대기 작은 해의 빛 (사용자 2026-12-05 "태양이 더 크고 상징적으로 빛나게"):
    /// 화면을 향하는 부드러운 빛무리 + 그 위에서 천천히 도는 빛살 (코로나), 숨 쉬듯 밝기 · 크기가 오르내림.
    /// 해 구 메시 (Blender, 반지름 0.4 = 기둥 칸 끝까지)는 모델에 있고, 이 빛은 블룸처럼 칸 밖으로 번지는 빛이라 메시로 굽지 않는다
    /// (충돌 · 선택 없음). 모듈이 멈추면 (ModuleView.Operational = false) 빛을 끈다.
    /// 자리 · 크기는 StationArtBuilder가 Blender prism_builder의 SP_SUN · SP_SUN_R에 맞춰 넣는다 (모델 기준 좌표).
    /// </summary>
    public sealed class SunHaloFx : MonoBehaviour
    {
        [SerializeField] private Material _haloMaterial;   // 가산 부드러운 점 (M_SunHalo)
        [SerializeField] private Material _rayMaterial;    // 가산 빛살 무늬 (M_SunRays)
        [SerializeField] private Vector3 _center = new Vector3(2f, 6f, 2f);
        [Tooltip("빛무리 지름 (모델 좌표 — 칸 1 = 1)")]
        [SerializeField, Min(0.1f)] private float _haloSize = 2.1f;
        [Tooltip("빛살 지름")]
        [SerializeField, Min(0.1f)] private float _raySize = 2.9f;
        [SerializeField, Min(0.5f)] private float _breathSeconds = 3.6f;
        [Tooltip("숨쉬기 크기 폭 (0.06 = ±6%)")]
        [SerializeField, Range(0f, 0.3f)] private float _breathScale = 0.06f;
        [Tooltip("빛살이 도는 빠르기 (도/초)")]
        [SerializeField] private float _raySpinDegrees = 5f;

        private static Mesh _quad;
        private Transform _halo, _rays;
        private Renderer _haloRenderer, _rayRenderer;
        private MaterialPropertyBlock _block;
        private Color _haloBase, _rayBase;
        private ModuleView _view;
        private Camera _cam;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private void Start()
        {
            _view = GetComponentInParent<ModuleView>();
            _block = new MaterialPropertyBlock();
            if (_haloMaterial != null)
            {
                (_halo, _haloRenderer) = Make("SunHalo", _haloMaterial);
                _haloBase = _haloMaterial.GetColor(BaseColorId);
            }
            if (_rayMaterial != null)
            {
                (_rays, _rayRenderer) = Make("SunRays", _rayMaterial);
                _rayBase = _rayMaterial.GetColor(BaseColorId);
            }
        }

        private (Transform, Renderer) Make(string name, Material material)
        {
            var go = new GameObject(name);
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = _center;
            go.AddComponent<MeshFilter>().sharedMesh = Quad();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return (go.transform, r);
        }

        private void LateUpdate()
        {
            if (_halo == null && _rays == null)
                return;
            bool on = _view == null || _view.Module == null || _view.Operational;
            if (_haloRenderer != null) _haloRenderer.enabled = on;
            if (_rayRenderer != null) _rayRenderer.enabled = on;
            if (!on)
                return;
            if (_cam == null || !_cam.isActiveAndEnabled)
                _cam = Camera.main;
            if (_cam == null)
                return;
            float t = Time.time;
            float breath = Mathf.Sin(t * 2f * Mathf.PI / _breathSeconds);
            Quaternion face = _cam.transform.rotation;
            if (_halo != null)
            {
                _halo.rotation = face;
                _halo.localScale = Vector3.one * (_haloSize * (1f + _breathScale * breath));
                _block.SetColor(BaseColorId, _haloBase * (0.88f + 0.12f * breath));
                _haloRenderer.SetPropertyBlock(_block);
            }
            if (_rays != null)
            {
                _rays.rotation = face * Quaternion.Euler(0f, 0f, t * _raySpinDegrees);
                _rays.localScale = Vector3.one * (_raySize * (1f + 0.5f * _breathScale * breath));
                _block.SetColor(BaseColorId, _rayBase * (0.85f - 0.15f * breath));
                _rayRenderer.SetPropertyBlock(_block);
            }
        }

        /// <summary>가운데가 원점인 1 × 1 사각 판 (UV 0 ~ 1).</summary>
        private static Mesh Quad()
        {
            if (_quad != null)
                return _quad;
            _quad = new Mesh { name = "SunHaloQuad" };
            _quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            _quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            _quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _quad.RecalculateNormals();
            _quad.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            return _quad;
        }
    }
}
