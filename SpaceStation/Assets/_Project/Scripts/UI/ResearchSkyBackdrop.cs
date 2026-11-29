using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ② 우주 배경 (docs/DESIGN_research_screen.md 1-2 "가"): 하늘만 그리는 전용 카메라 → 화면 크기 RenderTexture → 연구 화면 맨 뒤 RawImage.
    /// - 카메라 자리 = 먼 빈 자리 (0, 6500, 0) (X-레이 지도 (0, 6000, 0)와 겹치지 않게), 하늘만 (cullingMask 0 · clearFlags Skybox)
    /// - 하늘 재질 = 연구 화면 전용 복사본 (칸이 비면 처음 열 때 지금 게임 하늘 RenderSettings.skybox를 복사 — 사용자 결정 2026-11-29),
    ///   노출 (_Exposure, 있을 때만) 0.8 고정 = 낮밤 영향 없음
    /// - 열려 있을 때만 카메라가 돎 (<see cref="Show"/> · <see cref="Hide"/>). 화면 해상도가 바뀌면 텍스처를 다시 만듦. 정거장 카메라 (Camera.main)는 건드리지 않음
    /// - 회전 = <see cref="Rotation"/> (연구 화면이 프레임마다 넣는 Q) × 아주 느린 흔들림 <see cref="Drift"/> (② 후속 2026-11-29: 가만히 있어도 하늘이 제자리에서 천천히 떠돎,
    ///   하늘 카메라에만 — Q · ③ 정팔면체 모형에는 섞지 않음)
    /// 캔버스가 Screen Space Overlay라 연구 화면의 지지직 페이드 (CanvasGroup)에 배경도 함께 흐려짐.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public sealed class ResearchSkyBackdrop : MonoBehaviour
    {
        public static readonly Vector3 Origin = new Vector3(0f, 6500f, 0f);
        private const float Exposure = 0.8f;
        /// <summary>하늘 카메라 세로 시야각 (°) — 돌 때 가까운 별 (<see cref="ResearchTurnStars"/>)의 이동 거리도 이것으로 잼.</summary>
        public const float FieldOfView = 60f;

        /// <summary>흔들림 좌우 · 위아래 최대 (°).</summary>
        public const float DriftYaw = 3f, DriftPitch = 2f;
        /// <summary>흔들림 큰 물결 주기 (초) — 더 느린 물결 (131 · 109초) · 펄린 (23 · 29초)이 섞여 되풀이가 눈에 띄지 않음.</summary>
        public const float DriftYawPeriod = 84f, DriftPitchPeriod = 72f;
        /// <summary>
        /// 하늘 비틀기 (2026-11-29 확인): 분야 방향 여섯 = 하늘 상자 면 한가운데라 지금 하늘 (Purple_2K)에서는 거의 별만 보임 →
        /// 처음 여는 생산 화면에 은하 중심이 왼쪽 위 1/4 (가운데 기둥 · 왼쪽 이웃 탭을 피함), 왼쪽 이웃 에너지로 돌면 성운 끝이 이어지게 돌려 둠. 다른 하늘이면 값만 다시 고름.
        /// </summary>
        public static readonly Quaternion SkyOffset = Quaternion.Euler(10.24f, 157.18f, 327.02f);
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");

        private Material _source;
        private Material _sky;
        private Camera _camera;
        private RenderTexture _texture;
        private RawImage _image;
        private float _shownAt;

        /// <summary>배경 카메라 회전 (연구 화면의 Q, 흔들림은 섞지 않은 값).</summary>
        public Quaternion Rotation { get; set; } = Quaternion.identity;

        /// <summary>
        /// 연 뒤 지난 시간 (초, unscaled)의 흔들림 = 카메라 기준 위아래 (x) · 좌우 (y) 각 (°). 0초 = 0 (처음 여는 화면의 은하 자리 그대로),
        /// 늘 ±<see cref="DriftPitch"/> · ±<see cref="DriftYaw"/> 안 (쌓여서 멀리 가지 않고 제자리에서 떠돎). 순수 함수 (시험: ResearchScreenTests).
        /// </summary>
        public static Vector2 DriftAngles(float seconds)
        {
            float t = Mathf.Max(0f, seconds);
            float pitch = Wave(t, DriftPitchPeriod, 109f, 29f, 5.1f, 7.9f);
            float yaw = Wave(t, DriftYawPeriod, 131f, 23f, 11.3f, 3.7f);
            return new Vector2(pitch * DriftPitch, yaw * DriftYaw);
        }

        /// <summary>흔들림 회전 (카메라 기준 — Q 뒤에 곱함).</summary>
        public static Quaternion Drift(float seconds)
        {
            var a = DriftAngles(seconds);
            return Quaternion.Euler(a.x, a.y, 0f);
        }

        /// <summary>-1 ~ 1: 느린 사인 (0.5) + 더 느린 사인 (0.3) + 펄린 (0.2, 0초 값을 빼서) — 셋 다 0초에 0.</summary>
        private static float Wave(float t, float period, float slowPeriod, float noiseSeconds, float seedX, float seedY)
        {
            const float Tau = Mathf.PI * 2f;
            float noise = Mathf.PerlinNoise(seedX + t / noiseSeconds, seedY) - Mathf.PerlinNoise(seedX, seedY);
            float v = 0.5f * Mathf.Sin(Tau * t / period) + 0.3f * Mathf.Sin(Tau * t / slowPeriod) + 0.2f * Mathf.Clamp(noise, -1f, 1f);
            return Mathf.Clamp(v, -1f, 1f);
        }

        private Quaternion CameraRotation => SkyOffset * Rotation * Drift(Time.unscaledTime - _shownAt);

        public Camera Camera => _camera;

        /// <param name="sky">연구 화면 전용 하늘 재질 (null이면 열 때 RenderSettings.skybox 복사)</param>
        public static ResearchSkyBackdrop Create(RectTransform parent, Material sky)
        {
            var rt = HoloUi.Rect("SkyBackdrop", parent);
            HoloUi.Stretch(rt);
            var image = rt.gameObject.AddComponent<RawImage>();
            image.color = Color.white;
            image.raycastTarget = false; // 클릭 막기는 연구 화면의 어두운 바탕이 맡음
            image.enabled = false;       // 첫 그림이 나오기 전엔 안 보임 (하늘이 없는 장면 = 어두운 바탕만)
            var backdrop = rt.gameObject.AddComponent<ResearchSkyBackdrop>();
            backdrop._image = image;
            backdrop._source = sky;
            return backdrop;
        }

        /// <summary>열 때: 카메라 · 텍스처 준비 + 카메라 켬.</summary>
        public void Show()
        {
            if (!EnsureCamera())
                return;
            EnsureTexture();
            _shownAt = Time.unscaledTime; // 흔들림은 열 때마다 0에서
            _camera.transform.SetPositionAndRotation(Origin, CameraRotation);
            _camera.enabled = true;
            _image.enabled = true;
        }

        /// <summary>닫을 때: 카메라만 끔 (텍스처는 마지막 그림 그대로 — 사라지는 페이드 동안 보임).</summary>
        public void Hide()
        {
            if (_camera != null)
                _camera.enabled = false;
        }

        private void LateUpdate()
        {
            if (_camera == null || !_camera.enabled)
                return;
            EnsureTexture();
            _camera.transform.SetPositionAndRotation(Origin, CameraRotation);
        }

        private bool EnsureCamera()
        {
            if (_camera != null)
                return true;
            if (_sky == null)
            {
                var source = _source != null ? _source : RenderSettings.skybox;
                if (source == null)
                    return false; // 하늘이 없는 장면 = 배경 없이 (어두운 바탕만)
                _sky = new Material(source) { name = source.name + " (연구 화면)" };
                if (_sky.HasProperty(ExposureId))
                    _sky.SetFloat(ExposureId, Exposure);
            }
            var go = new GameObject("ResearchSkyCamera"); // 장면 맨 위 (UI 아래에 두면 캔버스 크기를 따라감)
            _camera = go.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.Skybox;
            _camera.cullingMask = 0; // 하늘만
            _camera.fieldOfView = FieldOfView;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 10f;
            _camera.depth = -50f;
            _camera.allowHDR = false;
            _camera.allowMSAA = false;
            _camera.useOcclusionCulling = false;
            _camera.enabled = false;
            go.AddComponent<Skybox>().material = _sky;
            return true;
        }

        private void EnsureTexture()
        {
            int w = Mathf.Max(16, Screen.width), h = Mathf.Max(16, Screen.height);
            if (_texture != null && _texture.width == w && _texture.height == h)
                return;
            if (_texture != null)
            {
                _camera.targetTexture = null;
                _texture.Release();
                Destroy(_texture);
            }
            _texture = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32) { name = "ResearchSky" };
            _camera.targetTexture = _texture;
            _image.texture = _texture;
        }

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
            if (_sky != null)
                Destroy(_sky);
        }
    }
}
