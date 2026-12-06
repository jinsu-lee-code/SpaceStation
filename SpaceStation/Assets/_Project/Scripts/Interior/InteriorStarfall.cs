using System.Collections.Generic;
using SpaceStation.Audio;
using SpaceStation.Building;
using SpaceStation.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 궤도 방어망 미니게임 "별똥별 막기" (사용자 2026-11-13 "포대에 앉아 조준 · 발사", 판 = <see cref="StarfallGame"/>, 값 = <see cref="OrbitalDefense"/>):
    /// 가운데 수정 부표 포대의 포수 의자를 보고 F = 앉음 → 3 · 2 · 1 → 60초 동안 하늘 면에서 바다로 떨어지는 별똥별 (<see cref="ShootingStar"/>)을
    /// 마우스로 조준해 클릭 = 포 끝 수정에서 프리즘 광선 (바깥 포대와 같은 <see cref="PrismBeamFx"/>) → 맞으면 무지개 수정 불꽃, 바다에 떨어지면 놓침.
    /// 포대 수정 무리는 조준하는 쪽으로 기움. 끝나면 맞힌 수 · 놓친 수 · 최고 기록 (글자), 클릭 = 다시, F · Esc = 내림. 실제 시간.
    /// 조준 표시 = 흰 십자 (별똥별이 겨눠지면 커지고 밝아짐 — 색 대신 크기 · 밝기, 색약).
    /// 앉으면 대각선 위 30°를 올려다보고, 별똥별은 바다 쪽 하늘 높이에서 출발해 앞쪽 바다로 비스듬히 떨어짐 — 위에서 쏘아 막음
    /// (사용자 2026-11-13 "너무 아래쪽에서 운석이 시작해 — 대각선으로 막는 정도의 시야각"). 출발 · 길 앞쪽은 앉은 처음 화면 안일 때만 (<see cref="OrbitalDefense.StarfallPathVisible"/>),
    /// 고개를 돌려 화면 밖이 된 것은 가장자리 흰 세모로 알려 줌 (사용자 "앉은 시야 밖으로 떨어지는 별똥별도 있어서 놓치기 쉬움").
    /// </summary>
    [DefaultExecutionOrder(-320)] // InteriorMode(-300)보다 먼저: 앉은 채 누른 F · Esc를 여기서 먼저 씀
    public sealed class InteriorStarfall : MonoBehaviour
    {
        /// <summary>조준 너그러움: 시선과 별똥별 머리 사이 거리 (m) = 기본 + 거리마다.</summary>
        public const float AimRadius = 0.45f, AimPerMeter = 0.035f;
        private const float AimReach = 30f, TurretLean = 0.3f;
        private static readonly Color[] Rainbow =
        {
            new Color(1f, 0.3f, 0.3f), new Color(1f, 0.62f, 0.2f), new Color(1f, 0.95f, 0.3f), new Color(0.35f, 1f, 0.45f),
            new Color(0.3f, 0.65f, 1f), new Color(0.45f, 0.38f, 1f), new Color(0.85f, 0.45f, 1f),
        };

        [Tooltip("포대 수정 무리 (원점 = 받침 윗면) — 조준하는 쪽으로 기움")]
        [SerializeField] private Transform _turret;
        [Tooltip("포수 의자 충돌체 (보고 F = 앉음)")]
        [SerializeField] private Collider _seat;
        [Tooltip("프리즘 광선 (실제 시간으로 Begin · Apply · End)")]
        [SerializeField] private PrismBeamFx _beam;
        [SerializeField] private Material _streakMaterial;
        [SerializeField] private Material _sparkMaterial;
        [SerializeField] private TMP_FontAsset _font;

        private sealed class Beam
        {
            public PrismBeamFx.Shot Shot;
            public float T;
        }

        private static int _best = -1;

        private readonly StarfallGame _game = new StarfallGame();
        private readonly List<ShootingStar> _stars = new List<ShootingStar>();
        private readonly List<Beam> _beams = new List<Beam>();
        private readonly List<Vector3> _heads = new List<Vector3>();
        private ParticleSystem _trail;
        private ParticleSystem _bursts;
        private Quaternion _turretRest;
        private Vector3 _tipLocal;
        private FirstPersonController _player;
        private bool _seated;
        private int _sitFrame = -1, _standFrame = -1;
        private Vector3 _standPoint;
        private bool _recorded;
        private int _streak;   // 연달아 맞힌 별똥별 (점수 "띵" 음높이) — 바다에 떨어뜨림 · 새 판 = 0
        private int _tickLeft = -1;   // 남은 시간 째깍 — 마지막으로 본 남은 초
        private Canvas _canvas;
        private TextMeshProUGUI _hint;
        private RectTransform _cross;
        private readonly List<RectTransform> _arrows = new List<RectTransform>();
        private Sprite _arrowSprite;
        private string _hintShown;

        public StarfallGame Game => _game;
        public bool Seated => _seated;
        public static int Best => _best;

        private InteriorGunnerSeat _gunner;

        /// <summary>같은 의자의 포수석 (템플릿이 붙임)이 지금 습격 중이라 앉을 수 있는지.</summary>
        private bool GunnerReady
        {
            get
            {
                if (_gunner == null)
                    _gunner = GetComponent<InteriorGunnerSeat>();
                return _gunner != null && !_seated && _gunner.RaidNow;
            }
        }

        public void Configure(Transform turret, Collider seat, PrismBeamFx beam, Material streak, Material spark, TMP_FontAsset font)
        {
            _turret = turret;
            _seat = seat;
            _beam = beam;
            _streakMaterial = streak;
            _sparkMaterial = spark;
            _font = font;
        }

        private void Awake()
        {
            if (_turret != null)
            {
                _turretRest = _turret.localRotation;
                _tipLocal = _turret.InverseTransformPoint(transform.TransformPoint(OrbitalDefense.TurretMuzzle));
            }
            if (_seat != null)
            {
                var use = _seat.gameObject.AddComponent<InteriorInteractable>();
                use.Tap = true;
                // 외부 위협 X1d (사용자 결정 2026-11-24): 습격 중에는 같은 의자가 포수석 — 바깥 함대를 직접 쏨 (평소엔 별똥별 막기)
                use.Prompt = () => GunnerReady ? "포수석 · 습격 함대를 쏨" : "별똥별 막기" + (_best < 0 ? "" : $"  <size=80%>(최고 기록 {_best}개)</size>");
                use.Completed = () =>
                {
                    if (GunnerReady)
                        _gunner.TryEnter();
                    else
                        Sit();
                };
            }
        }

        private void OnDisable()
        {
            // 방을 나가면 바로 내림 (판은 접음)
            ReleasePlayer();
            _game.Stop();
            ClearFlying();
            if (_turret != null)
                _turret.localRotation = _turretRest;
            ShowHint(null);
        }

        private void OnDestroy()
        {
            if (_canvas != null)
                Destroy(_canvas.gameObject);
            if (_arrowSprite != null)
            {
                Destroy(_arrowSprite.texture);
                Destroy(_arrowSprite);
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (_player == null)
                _player = FindFirstObjectByType<FirstPersonController>();
            if (_seated && _player != null && !_player.Riding)
                ClearSeat();   // 앉은 채 패드로 빠른 이동 (Teleport가 탈것을 지움)
            if (_seated)
                Controls();
            if (_game.Step(dt))
                Launch();
            // 남은 시간 째깍: 5초부터 1초마다 (보이는 남은 초가 바뀌는 순간)
            int left = _game.Current == StarfallGame.Phase.Play ? Mathf.CeilToInt(_game.Remaining) : -1;
            if (left != _tickLeft && left >= 1 && left <= 5)
                AudioService.TryPlay(l => l.GameTick);
            _tickLeft = left;
            if (_game.Current == StarfallGame.Phase.Done && !_recorded)
                Record();
            StepStars(dt);
            StepBeams(dt);
            AimTurret(dt);
            UpdateHint();
        }

        // ---------------- 앉기 ----------------

        private void Sit()
        {
            if (_seated || _player == null || Time.frameCount == _standFrame)
                return; // 내리기와 같은 프레임의 F (InteriorMode가 뒤에서 다시 부름)
            _standPoint = _player.transform.position;
            _player.RideAt(transform, transform.TransformPoint(OrbitalDefense.GunSeat), OrbitalDefense.GunEye,
                OrbitalDefense.GunSeatYaw + transform.eulerAngles.y, OrbitalDefense.GunPitch);
            _seated = true;
            _sitFrame = Time.frameCount;
            if (_seat != null)
                _seat.enabled = false;
            StartRound();
            AudioService.TryPlay(l => l.GameStart);
        }

        private void Controls()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !InputGate.EscapeConsumedThisFrame)
            {
                InputGate.ConsumeEscape();   // 내부 나가기보다 먼저
                StandUp();
                return;
            }
            if (Time.frameCount != _sitFrame && KeyBindings.WasPressed(GameAction.Interact))
            {
                StandUp();
                return;
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                Fire();
        }

        private void StandUp()
        {
            _standFrame = Time.frameCount;
            ReleasePlayer();
            _game.Stop();
            ClearFlying();
            AudioService.TryPlay(l => l.RideLeave);
        }

        private void ReleasePlayer()
        {
            if (!_seated)
                return;
            ClearSeat();
            if (_player != null)
            {
                _player.RideAt(transform, _standPoint, FirstPersonController.EyeHeight, null, 0f);
                _player.Dismount();
            }
        }

        private void ClearSeat()
        {
            _seated = false;
            if (_seat != null)
                _seat.enabled = true;
        }

        private void StartRound()
        {
            ClearFlying();
            _game.Begin();
            _recorded = false;
            _streak = 0;
        }

        /// <summary>12-13 도전 과제 공통 고리: 별똥별 막기 한 판이 끝남 (막은 수).</summary>
        public static event System.Action<int> RoundEnded;

        private void Record()
        {
            _recorded = true;
            RoundEnded?.Invoke(_game.Hits);
            InteriorExperienceMarks.Game("starfall"); // 연구 화면 ⑧ 해 봄 기록 (요격 교범 후보)
            bool record = _game.Hits > 0 && _game.Hits > _best;
            if (record)
                _best = _game.Hits;
            AudioService.TryPlay(l => record ? l.GameRecord : _game.Hits > 0 ? l.GameClear : l.GameFail);
        }

        // ---------------- 쏘기 ----------------

        private Ray AimRay()
        {
            var cam = Camera.main;
            return cam != null ? new Ray(cam.transform.position, cam.transform.forward) : new Ray(transform.position, transform.forward);
        }

        private void Fire()
        {
            if (_game.Current == StarfallGame.Phase.Done)
            {
                StartRound();   // 끝난 뒤 클릭 = 새 판
                AudioService.TryPlay(l => l.GameStart);
                return;
            }
            if (!_game.TryFire())
                return;
            AudioService.TryPlay(l => l.OdefCannonFire);
            var ray = AimRay();
            var muzzle = _turret != null ? _turret.TransformPoint(_tipLocal) : transform.TransformPoint(OrbitalDefense.TurretMuzzle);
            int pick = Pick(ray);
            Vector3 to;
            if (pick >= 0)
            {
                var star = _stars[pick];
                to = star.Head;
                star.Destroy();
                _stars.RemoveAt(pick);
                _game.Hit();
                Burst(to);
                AudioService.TryPlayNote(l => l.OdefStarBurst, Mathf.Min(++_streak, 8) - 1);   // 터짐 + 점수를 하나로 — 연달아 맞힐수록 음계로 (파6에서 멈춤)
            }
            else
            {
                to = Physics.Raycast(ray, out var hit, AimReach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point : ray.GetPoint(AimReach * 0.5f);
            }
            if (_beam != null)
                _beams.Add(new Beam { Shot = _beam.Begin(muzzle, to) });
        }

        /// <summary>시선이 겨눈 별똥별 (없으면 −1).</summary>
        private int Pick(Ray ray)
        {
            _heads.Clear();
            foreach (var s in _stars)
                _heads.Add(s.Head);
            return PickStar(ray.origin, ray.direction, _heads, AimRadius, AimPerMeter);
        }

        /// <summary>시선 (origin, dir)에 가장 가까이 겨눠진 머리: 시선과의 거리 &lt; 기본 + 거리 × perMeter, 앞에 있는 것 중 가장 가까운 것. 없으면 −1.</summary>
        public static int PickStar(Vector3 origin, Vector3 dir, IReadOnlyList<Vector3> heads, float radius, float perMeter)
        {
            dir = dir.normalized;
            int best = -1;
            float bestT = float.MaxValue;
            for (int i = 0; i < heads.Count; i++)
            {
                var v = heads[i] - origin;
                float t = Vector3.Dot(v, dir);
                if (t <= 0f)
                    continue;
                float off = (v - dir * t).magnitude;
                if (off < radius + perMeter * t && t < bestT)
                {
                    bestT = t;
                    best = i;
                }
            }
            return best;
        }

        // ---------------- 별똥별 ----------------

        private void Launch()
        {
            for (int tries = 0; tries < 16; tries++)
            {
                // 바다 쪽 하늘 높이 (대각선 위)에서 출발 → 앞쪽 바다로 비스듬히 떨어짐
                var from = OrbitalDefense.StarfallStart(Random.Range(-OrbitalDefense.StarfallStartYaw, OrbitalDefense.StarfallStartYaw),
                    Random.Range(OrbitalDefense.StarfallStartElevMin, OrbitalDefense.StarfallStartElevMax));
                var to = OrbitalDefense.StarfallLanding(Random.Range(-OrbitalDefense.StarfallLandYaw, OrbitalDefense.StarfallLandYaw),
                    Random.Range(OrbitalDefense.StarfallLandNear, OrbitalDefense.StarfallLandFar));
                if ((from - to).magnitude < 3f || !OrbitalDefense.StarfallPathVisible(from, to))
                    continue;   // 짧거나 출발 · 길 앞쪽이 앉은 처음 화면 밖이면 다시 고름
                _stars.Add(new ShootingStar(transform, _streakMaterial, transform.TransformPoint(from), transform.TransformPoint(to), _game.Speed));
                AudioService.TryPlay(l => l.OdefStarIncoming);   // 부드러운 "휘이잉" 다가옴
                return;
            }
        }

        private void StepStars(float dt)
        {
            for (int i = _stars.Count - 1; i >= 0; i--)
            {
                var s = _stars[i];
                s.Step(dt);
                if (!s.Arrived)
                {
                    if (_trail == null && _sparkMaterial != null)
                        _trail = ShootingStar.CreateSparks(transform, _sparkMaterial);
                    s.EmitTrail(_trail);
                    continue;
                }
                if (_game.Playing)
                {
                    _game.Miss();
                    _streak = 0;   // 바다에 떨어짐 = 놓침
                }
                Splash(s.To);
                s.Destroy();
                _stars.RemoveAt(i);
            }
        }

        private void StepBeams(float dt)
        {
            if (_beam == null)
                return;
            for (int i = _beams.Count - 1; i >= 0; i--)
            {
                var b = _beams[i];
                b.T += dt;
                if (b.T < _beam.Duration && b.Shot.Go != null)
                {
                    _beam.Apply(b.Shot, b.T);
                    continue;
                }
                PrismBeamFx.End(b.Shot);
                _beams.RemoveAt(i);
            }
        }

        private void ClearFlying()
        {
            foreach (var s in _stars)
                s.Destroy();
            _stars.Clear();
            foreach (var b in _beams)
                PrismBeamFx.End(b.Shot);
            _beams.Clear();
        }

        /// <summary>앉은 동안 포대 수정 무리가 조준하는 쪽으로 기움 (내리면 바로 섬).</summary>
        private void AimTurret(float dt)
        {
            if (_turret == null)
                return;
            var target = _turretRest;
            if (_seated)
            {
                var ray = AimRay();
                var aim = _turret.parent != null ? _turret.parent.InverseTransformDirection(ray.direction) : ray.direction;
                target = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, aim, TurretLean)) * _turretRest;
            }
            _turret.localRotation = Quaternion.Slerp(_turret.localRotation, target, 1f - Mathf.Exp(-dt * 8f));
        }

        // ---------------- 불꽃 ----------------

        private ParticleSystem Bursts()
        {
            if (_bursts != null || _sparkMaterial == null)
                return _bursts;
            _bursts = ShootingStar.CreateSparks(transform, _sparkMaterial);
            _bursts.name = "StarfallBursts";
            var limit = _bursts.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = 2.2f;
            return _bursts;
        }

        /// <summary>맞힌 자리: 흰 번쩍 + 무지개 수정 불꽃이 둥글게 흩어짐.</summary>
        private void Burst(Vector3 at)
        {
            var ps = Bursts();
            if (ps == null)
                return;
            ps.Emit(new ParticleSystem.EmitParams { position = at, startLifetime = 0.22f, startSize = 1.3f, startColor = Color.white, applyShapeToPosition = false }, 1);
            for (int i = 0; i < 46; i++)
            {
                ps.Emit(new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = Random.onUnitSphere * Random.Range(1.6f, 3.4f),
                    startLifetime = Random.Range(0.6f, 1.2f),
                    startSize = Random.Range(0.07f, 0.15f),
                    startColor = Color.Lerp(Rainbow[Random.Range(0, Rainbow.Length)], Color.white, 0.2f),
                    applyShapeToPosition = false,
                }, 1);
            }
        }

        /// <summary>놓친 별똥별이 바다에 떨어진 자리: 흰 물보라 빛 (위로 튀었다 잦아듦).</summary>
        private void Splash(Vector3 at)
        {
            var ps = Bursts();
            if (ps == null)
                return;
            for (int i = 0; i < 16; i++)
            {
                var v = Random.insideUnitCircle * 0.8f;
                ps.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Vector3.up * 0.05f,
                    velocity = new Vector3(v.x, Random.Range(1.2f, 2.2f), v.y),
                    startLifetime = Random.Range(0.4f, 0.8f),
                    startSize = Random.Range(0.05f, 0.1f),
                    startColor = Color.Lerp(new Color(0.75f, 0.9f, 1f), Color.white, Random.value),
                    applyShapeToPosition = false,
                }, 1);
            }
        }

        // ---------------- 안내 ----------------

        private void UpdateHint()
        {
            if (!_seated)
            {
                ShowHint(null);
                return;
            }
            string text;
            string keys = SpaceStation.UI.ExperienceHints.Keys((KeyBindings.Label(GameAction.Interact) + " · Esc", "체험 종료"));
            string aim = SpaceStation.UI.ExperienceHints.Keys(("마우스", "조준"), ("클릭", "쏘기")); // 8번 HUD H9: 키 모양 + 한 단어
            switch (_game.Current)
            {
                case StarfallGame.Phase.Countdown:
                    text = $"별똥별 막기  ·  {Mathf.CeilToInt(StarfallGame.CountdownTime - _game.PhaseTime)}\n<size=80%>{aim}    {keys}</size>";
                    break;
                case StarfallGame.Phase.Play:
                    text = $"맞힌 별똥별 {_game.Hits}  ·  남은 시간 {SpaceStation.Core.TimeText.Clock(_game.Remaining)}\n<size=80%>{aim}    {keys}</size>";
                    break;
                case StarfallGame.Phase.Done:
                    bool record = _game.Hits > 0 && _game.Hits >= _best;
                    text = $"별똥별 {_game.Hits}개를 맞혔어요 (놓친 {_game.Misses}개)  ·  " + (record ? "최고 기록!" : $"최고 {Mathf.Max(_best, 0)}개")
                         + $"\n<size=80%>{SpaceStation.UI.ExperienceHints.Keys(("클릭", "다시"))}    {keys}</size>";
                    break;
                default:
                    text = $"<size=80%>{SpaceStation.UI.ExperienceHints.Keys(("클릭", "쏘기"))}    {keys}</size>";
                    break;
            }
            ShowHint(text);
            if (_cross != null)
            {
                bool aimed = _game.Playing && Pick(AimRay()) >= 0;
                _cross.localScale = Vector3.one * (aimed ? 1.45f : 1f);
                foreach (var g in _cross.GetComponentsInChildren<Image>())
                    g.color = new Color(1f, 1f, 1f, aimed ? 1f : 0.7f);
            }
            UpdateArrows();
        }

        /// <summary>
        /// 화면 밖 별똥별: 화면 가장자리에 그쪽을 가리키는 흰 세모 (마우스로 고개를 돌려 시야 밖이 된 것 — 떨어지는 자리는 처음 화면 안).
        /// 색 대신 모양 · 밝기 (색약), 가까이 떨어질수록 진함.
        /// </summary>
        private void UpdateArrows()
        {
            var cam = Camera.main;
            int used = 0;
            if (cam != null && _canvas != null && _game.Playing)
            {
                var size = ((RectTransform)_canvas.transform).rect.size;
                foreach (var s in _stars)
                {
                    var vp = cam.WorldToViewportPoint(s.Head);
                    bool behind = vp.z < 0f;
                    if (!behind && vp.x > 0.03f && vp.x < 0.97f && vp.y > 0.03f && vp.y < 0.97f)
                        continue;
                    var dir = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
                    if (behind)
                        dir = -dir;
                    if (dir.sqrMagnitude < 1e-6f)
                        dir = Vector2.down;
                    var edge = dir * (0.44f / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y)));
                    var arrow = Arrow(used++);
                    arrow.anchoredPosition = new Vector2(edge.x * size.x, edge.y * size.y);
                    arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                    arrow.GetComponent<Image>().color = new Color(1f, 1f, 1f, Mathf.Lerp(0.95f, 0.5f, s.T / s.Duration));
                    arrow.gameObject.SetActive(true);
                }
            }
            for (int i = used; i < _arrows.Count; i++)
                _arrows[i].gameObject.SetActive(false);
        }

        private RectTransform Arrow(int i)
        {
            while (_arrows.Count <= i)
            {
                var image = new GameObject("OffscreenStar", typeof(RectTransform)).AddComponent<Image>();
                image.transform.SetParent(_canvas.transform, false);
                image.sprite = ArrowSprite();
                image.raycastTarget = false;
                var rt = image.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(34f, 34f);
                _arrows.Add(rt);
            }
            return _arrows[i];
        }

        /// <summary>위를 가리키는 흰 세모 (가장자리 부드럽게).</summary>
        private Sprite ArrowSprite()
        {
            if (_arrowSprite != null)
                return _arrowSprite;
            const int N = 32;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "OffscreenStarArrow" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float v = (y + 0.5f) / N, u = Mathf.Abs((x + 0.5f) / N - 0.5f) * 2f;
                    float a = Mathf.Clamp01(((1f - v) - u) * N * 0.5f) * Mathf.Clamp01(v * N * 0.5f);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            _arrowSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
            return _arrowSprite;
        }

        private void ShowHint(string text)
        {
            if (text == _hintShown)
                return;
            _hintShown = text;
            if (text == null)
            {
                if (_canvas != null)
                    _canvas.gameObject.SetActive(false);
                return;
            }
            EnsureCanvas();
            _canvas.gameObject.SetActive(true);
            _hint.SetText(text);
        }

        private void EnsureCanvas()
        {
            if (_canvas != null)
                return;
            var go = new GameObject("StarfallHint", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 300;
            _canvas.gameObject.AddComponent<InteriorExperienceOverlay>(); // 8번 HUD H10: 체험 중 = HUD 일부 숨김
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            var back = new GameObject("Back", typeof(RectTransform)).AddComponent<Image>();
            back.transform.SetParent(go.transform, false);
            Place(back.rectTransform, new Vector2(1000f, 112f));
            back.color = new Color(0.03f, 0.05f, 0.1f, 0.62f);
            SpaceStation.UI.ExperienceHints.Frame(back); // 사용자 2026-11-29: HUD 테크 틀 + 글자 고정
            back.raycastTarget = false;
            _hint = new GameObject("Hint", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            _hint.transform.SetParent(go.transform, false);
            Place(_hint.rectTransform, new Vector2(970f, 104f));
            if (_font != null)
                _hint.font = _font;
            _hint.fontSize = 26f;
            _hint.enableAutoSizing = true;
            _hint.fontSizeMin = 15f;
            _hint.fontSizeMax = 26f;
            _hint.color = new Color(0.92f, 0.96f, 1f);
            _hint.alignment = TextAlignmentOptions.Center;
            _hint.raycastTarget = false;
            // 조준 십자 (가운데 비운 네 막대)
            _cross = new GameObject("Cross", typeof(RectTransform)).GetComponent<RectTransform>();
            _cross.SetParent(go.transform, false);
            _cross.anchorMin = _cross.anchorMax = new Vector2(0.5f, 0.5f);
            _cross.sizeDelta = Vector2.zero;
            foreach (var (pos, size) in new[] { (new Vector2(0f, 15f), new Vector2(3f, 14f)), (new Vector2(0f, -15f), new Vector2(3f, 14f)), (new Vector2(15f, 0f), new Vector2(14f, 3f)), (new Vector2(-15f, 0f), new Vector2(14f, 3f)) })
            {
                var bar = new GameObject("Bar", typeof(RectTransform)).AddComponent<Image>();
                bar.transform.SetParent(_cross, false);
                bar.rectTransform.anchoredPosition = pos;
                bar.rectTransform.sizeDelta = size;
                bar.color = new Color(1f, 1f, 1f, 0.7f);
                bar.raycastTarget = false;
            }
        }

        private static void Place(RectTransform rt, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 92f);
            rt.sizeDelta = size;
        }
    }
}
