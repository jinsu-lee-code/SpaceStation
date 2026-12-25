using SpaceStation.Audio;
using SpaceStation.Building;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 외부 위협 X1d 포수 의자 (사용자 결정 2026-11-24 · 11-28 — 포탑 계통 모두: 방어 포탑 · 방어 포대 · 요새 포대 포수석, 궤도 방어망 = '별똥별 막기' 의자):
    /// 습격 중에 보고 F → 그 포탑 모듈 바깥 (습격 방향 쪽 면)에서 함대를 보는 화면 (<see cref="InteriorExteriorView.RenderExterior"/>, 망원경과 같은 틀) ·
    /// 마우스 = 겨눔 · 휠 = 확대 · 왼쪽 클릭 = 쏨 (식는 시간) → 겨눈 함선 · 기함 파츠를 깎음 (<see cref="RaidFleetSystem.DamageShip"/> · <see cref="RaidFleetSystem.DamagePart"/>),
    /// 화면 가운데 아래 = 겨눈 대상 이름 · 체력 (글자 — 색약), F · Esc · 오른쪽 클릭 = 일어남. 습격이 아니면 "습격이 오면 앉을 수 있어요".
    /// 판정 값 = <see cref="RaidFleetConfig"/> 포수 의자 칸. 실제 시간 (습격 중 게임 시간은 그대로 흐름).
    /// </summary>
    [DefaultExecutionOrder(-320)] // InteriorMode(-300) · 패드(-310)보다 먼저: 같은 프레임의 F · Esc를 여기서 먼저 씀
    public sealed class InteriorGunnerSeat : MonoBehaviour
    {
        [Tooltip("포수석 충돌체 (보고 F = 앉음)")]
        [SerializeField] private Collider _seat;
        [SerializeField] private TMP_FontAsset _font;
        [Tooltip("세로 시야각 (도) — 작을수록 확대")]
        [SerializeField] private Vector2 _fovRange = new Vector2(12f, 55f);
        [SerializeField] private float _startFov = 40f;
        [SerializeField] private float _yawLimit = 75f;
        [SerializeField] private Vector2 _pitchRange = new Vector2(-45f, 45f);

        private const int TextureWidth = 1600, TextureHeight = 900;

        private StationController _station;
        private RaidFleetSystem _raid;
        private RaidFleetView _fleet;
        private InteriorMode _mode;
        private FirstPersonController _player;
        private InteriorExteriorView _view;
        private ModuleInstance _module;
        private bool _active;
        private int _exitFrame = -1;
        private float _yaw, _pitch, _fov, _cooldown;
        private Vector3 _eye, _forward;
        private RenderTexture _texture;
        private Canvas _canvas;
        private TextMeshProUGUI _target, _hint, _status;
        private Image _reticle;
        private int _hits, _shots;

        public bool Active => _active;

        /// <summary>12-13 도전 과제 공통 고리: 포수석에서 쏜 탄으로 기함 파츠를 꺾음 (함교 = 기함 꺾음).</summary>
        public static event System.Action<RaidPartKind> PartDestroyed;

        [Tooltip("다른 장치와 같은 의자 (궤도 방어망 '별똥별 막기') — 상호작용은 그 장치가 습격 중에만 이쪽으로 넘김")]
        [SerializeField] private bool _shared;

        public void Configure(Collider seat, TMP_FontAsset font, bool shared = false)
        {
            _seat = seat;
            _font = font;
            _shared = shared;
        }

        /// <summary>같은 의자를 쓰는 장치가 습격 중에 부름.</summary>
        public void TryEnter() => Enter();

        private void Awake()
        {
            if (_seat == null || _shared)
                return;
            var use = _seat.gameObject.AddComponent<InteriorInteractable>();
            use.Tap = true;
            use.Prompt = () => RaidNow ? "포수석 · 앉아서 함대를 쏨" : "포수석 (습격이 오면 앉을 수 있어요)";
            use.Completed = Enter;
        }

        /// <summary>지금 앉을 수 있는 습격 중인지 (함대 표시가 있을 때).</summary>
        public bool RaidNow
        {
            get
            {
                Find();
                return _raid != null && _raid.Active && _fleet != null;
            }
        }

        private void Find()
        {
            if (_station == null)
                _station = FindFirstObjectByType<StationController>();
            if (_raid == null && _station != null && _station.Simulation != null)
                _raid = _station.Simulation.RaidFleet;
            if (_fleet == null)
                _fleet = FindFirstObjectByType<RaidFleetView>();
        }

        private void OnDisable()
        {
            if (_active)
                Exit(silent: true);
        }

        private void OnDestroy()
        {
            if (_texture != null)
            {
                _texture.Release();
                Destroy(_texture);
            }
        }

        private void Enter()
        {
            if (_active || Time.frameCount == _exitFrame || !RaidNow)
                return;
            _mode = FindFirstObjectByType<InteriorMode>();
            _player = FindFirstObjectByType<FirstPersonController>();
            _view = FindFirstObjectByType<InteriorExteriorView>();
            _module = _mode != null && _mode.Builder != null ? _mode.Builder.RoomOf(transform) : null;
            if (_player == null || _view == null || _module == null)
                return;
            // 바깥 자리: 그 포탑 모듈의 습격 방향 쪽 면 바로 바깥 (자기 껍데기에 안 가리게)
            var dir = _raid.Direction != Vector3Int.zero ? ((Vector3)_raid.Direction).normalized : Vector3.right;
            Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
            foreach (var c in _module.Cells)
            {
                lo = Vector3.Min(lo, c);
                hi = Vector3.Max(hi, c);
            }
            var center = (lo + hi) * 0.5f * GridConfig.CellSize;
            var half = (hi - lo + Vector3.one) * 0.5f * GridConfig.CellSize;
            _eye = center + Vector3.Scale(dir, half) + dir * 0.6f + Vector3.up * 0.3f;
            _forward = dir;
            _yaw = 0f;
            _pitch = 4f;
            _fov = _startFov;
            _cooldown = 0f;
            _hits = _shots = 0;
            _active = true;
            _player.Frozen = true;
            _view.Suspended = true;
            if (_seat != null)
                _seat.enabled = false;
            EnsureOverlay();
            _canvas.gameObject.SetActive(true);
            _hint.SetText(SpaceStation.UI.ExperienceHints.Keys(("마우스", "겨누기"), ("클릭", "쏘기"), ("휠", "확대"), (KeyBindings.Label(GameAction.Interact) + " · Esc", "체험 종료")));
            AudioService.TryPlay(l => l.T1TelescopeIn);
        }

        private void Exit(bool silent = false)
        {
            _active = false;
            _exitFrame = Time.frameCount;
            if (_player != null)
                _player.Frozen = false;
            if (_view != null)
                _view.Suspended = false;
            if (_seat != null)
                _seat.enabled = true;
            if (_canvas != null)
                _canvas.gameObject.SetActive(false);
            if (!silent)
                AudioService.TryPlay(l => l.T1TelescopeOut);
        }

        private Quaternion Aim => Quaternion.LookRotation(_forward, Vector3.up) * Quaternion.Euler(-_pitch, _yaw, 0f);

        private void Update()
        {
            if (!_active)
                return;
            if (_player == null || _view == null || _raid == null || !_raid.Active)
            {
                Exit(silent: _raid != null && _raid.Active);
                return;
            }
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !InputGate.EscapeConsumedThisFrame)
            {
                InputGate.ConsumeEscape();
                Exit();
                return;
            }
            if (KeyBindings.WasPressed(GameAction.Interact) || KeyBindings.WasPressed(GameAction.Pad) || (mouse != null && mouse.rightButton.wasPressedThisFrame))
            {
                Exit();
                return;
            }
            if (mouse == null)
                return;
            float k = 0.12f * Settings.GameSettings.InteriorLookSensitivity * (_fov / 60f);
            var look = mouse.delta.ReadValue() * k;
            _yaw = Mathf.Clamp(_yaw + look.x, -_yawLimit, _yawLimit);
            _pitch = Mathf.Clamp(_pitch + look.y, _pitchRange.x, _pitchRange.y);
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
                _fov = Mathf.Clamp(_fov * (scroll > 0f ? 0.8f : 1.25f), _fovRange.x, _fovRange.y);
            _cooldown = Mathf.Max(0f, _cooldown - Time.unscaledDeltaTime);
            var cfg = _raid.Config;
            var aim = _fleet.Aim(_eye, Aim * Vector3.forward, cfg.GunnerAimTolerance * (_fov / _startFov));
            ShowTarget(aim);
            if (mouse.leftButton.wasPressedThisFrame && _cooldown <= 0f)
            {
                _cooldown = _raid.GunnerCooldown(cfg.GunnerCooldown); // 외부 위협 2차 방어 갈래 요격형 = 연사
                _shots++;
                var to = aim.Valid ? aim.Point : _eye + Aim * Vector3.forward * 120f;
                _fleet.GunnerShot(_eye + Aim * Vector3.forward * 0.4f, to, aim.Valid);
                AudioService.TryPlay(l => l.UiClick);
                if (aim.Valid)
                {
                    _hits++;
                    float damage = cfg.GunnerDamage * _raid.GunnerDamageScale; // 방어 갈래 보호막형 = 관통
                    if (aim.IsPart)
                    {
                        bool wasAlive = _raid.PartAlive(aim.Part);
                        _raid.DamagePart(aim.Part, damage);
                        if (wasAlive && !_raid.PartAlive(aim.Part))
                            PartDestroyed?.Invoke(aim.Part); // 12-13 도전 과제 (포수석 탄으로 꺾음)
                    }
                    else
                    {
                        _raid.DamageShip(aim.Index, damage);
                        _raid.GunnerSplash(aim.Index, damage); // 방어 갈래 반격형 = 범위
                    }
                }
            }
        }

        private void ShowTarget(RaidFleetView.AimTarget aim)
        {
            if (!aim.Valid)
            {
                _target.SetText("<color=#9FB3C8>겨눈 함선 없음</color>");
                _reticle.rectTransform.sizeDelta = new Vector2(44f, 44f);
                _reticle.color = new Color(0.85f, 0.95f, 1f, 0.55f);
                return;
            }
            // 겨눠지면 십자가 커지고 밝아짐 (색 대신 크기 · 밝기 — 색약)
            _reticle.rectTransform.sizeDelta = new Vector2(64f, 64f);
            _reticle.color = new Color(1f, 1f, 1f, 1f);
            var s = aim.Ship;
            string name;
            float ratio;
            if (aim.IsPart && aim.Part != RaidPartKind.Bridge)
            {
                var p = s.Part(aim.Part);
                name = $"기함 {RaidFleetSystem.PartName(aim.Part)}";
                ratio = p != null && p.MaxHp > 0f ? p.Hp / p.MaxHp : 0f;
            }
            else
            {
                name = s.Class == RaidShipClass.Flagship ? (_raid.ShieldUp ? "기함 함교 (방패가 지킴)" : "기함 함교")
                    : s.Class == RaidShipClass.Escort ? $"호위함 ({(s.DamageStage == 0 ? "멀쩡" : s.DamageStage == 1 ? "연기" : "불")})" : "정찰선";
                ratio = s.MaxHp > 0f ? s.Hp / s.MaxHp : 0f;
            }
            _target.SetText($"<b>{name}</b>  {ratio * 100f:0}%");
        }

        private void LateUpdate()
        {
            if (!_active || _view == null)
                return;
            _view.RenderExterior(_texture, _eye, Aim, _fov);
            _status.SetText($"맞힘 {_hits} / {_shots}{(_cooldown > 0f ? "   · 장전 중" : "")}");
        }

        // ---------------- 화면 ----------------

        private void EnsureOverlay()
        {
            if (_texture == null)
            {
                _texture = new RenderTexture(TextureWidth, TextureHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "GunnerView" };
                _texture.Create();
            }
            if (_canvas != null)
                return;
            var go = new GameObject("GunnerOverlay", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 400;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            var view = NewChild<RawImage>(go.transform, "View");
            var vr = view.rectTransform;
            vr.anchorMin = Vector2.zero;
            vr.anchorMax = Vector2.one;
            vr.offsetMin = vr.offsetMax = Vector2.zero;
            view.texture = _texture;
            view.raycastTarget = false;
            // 십자 (가운데는 비운 네 막대) + 겨눔 테
            var reticle = new Color(0.85f, 0.95f, 1f, 0.8f);
            foreach (var (pos, size) in new[]
                     {
                         (new Vector2(-40f, 0f), new Vector2(40f, 2f)), (new Vector2(40f, 0f), new Vector2(40f, 2f)),
                         (new Vector2(0f, 40f), new Vector2(2f, 40f)), (new Vector2(0f, -40f), new Vector2(2f, 40f)),
                     })
            {
                var bar = NewChild<Image>(go.transform, "Cross");
                Center(bar.rectTransform, pos, size);
                bar.color = reticle;
                bar.raycastTarget = false;
            }
            _reticle = NewChild<Image>(go.transform, "Ring");
            Center(_reticle.rectTransform, Vector2.zero, new Vector2(44f, 44f));
            _reticle.sprite = RingSprite();
            _reticle.raycastTarget = false;
            _target = NewText(go.transform, "Target", 30f, new Color(0.95f, 0.97f, 1f));
            Center(_target.rectTransform, new Vector2(0f, -90f), new Vector2(900f, 44f));
            _target.alignment = TextAlignmentOptions.Center;
            _status = NewText(go.transform, "Status", 24f, new Color(0.8f, 0.86f, 0.92f));
            Center(_status.rectTransform, new Vector2(0f, -130f), new Vector2(900f, 36f));
            _status.alignment = TextAlignmentOptions.Center;
            _hint = NewText(go.transform, "Hint", 24f, new Color(0.8f, 0.84f, 0.9f));
            Center(_hint.rectTransform, new Vector2(0f, -500f), new Vector2(1500f, 40f));
            _hint.alignment = TextAlignmentOptions.Center;
            go.SetActive(false);
        }

        private static Sprite _ring;
        private static Sprite RingSprite()
        {
            if (_ring != null)
                return _ring;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "GunnerRing", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half;
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) / 0.06f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            _ring = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _ring;
        }

        private static T NewChild<T>(Transform parent, string name) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.AddComponent<T>();
        }

        private TextMeshProUGUI NewText(Transform parent, string name, float size, Color color)
        {
            var text = NewChild<TextMeshProUGUI>(parent, name);
            if (_font != null)
                text.font = _font;
            text.fontSize = size;
            text.color = color;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        private static void Center(RectTransform rt, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }
    }
}
