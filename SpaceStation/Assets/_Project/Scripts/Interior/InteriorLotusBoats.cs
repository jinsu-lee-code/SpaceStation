using SpaceStation.Audio;
using SpaceStation.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 항성 프리즘 체험 ③ "연꽃 배 뱃놀이" + 미니게임 ② "연꽃 배 경주" (사용자 결정 2026-12-05, 값 = <see cref="StellarPrism"/>, 경주 판 = <see cref="LotusRaceGame"/>):
    /// 연잎 배 둘이 은하수 연못 배 길 (반지름 14 — 다리 넷 · 정원 꽃잎 아래)을 천천히 돌고 (<see cref="StellarPrism.BoatCruise"/>), 앞 왼쪽 선착장 끝에 한 척씩 섬 (8초, 앉아 있으면 5초 뒤 출발 · 앞 배와 6 m 간격).
    /// 선착장 끝에서 배를 보고 F = 앉기, 정차 중 다시 F = 선착장에 내림, 달리는 중 F는 안내만. 앉은 시선은 배를 따라 돎 (출렁임은 따라가지 않음), 화면 아래 = 지나는 곳 이름.
    /// 정차한 배에 앉아 스페이스 = 경주: 다른 배는 배 길 안쪽으로 비켜 서고, 3 · 2 · 1 → 배가 빨리 나아가며 A · D (← · →)로 옆으로 비킴 →
    /// 떠다니는 연잎에 부딪히면 연잎이 가라앉고 배가 느려짐 → 결승선 (선착장 6 m 앞)에서 기록 (초) · 최고 기록 → 선착장에 섬 (다시 스페이스 = 새 경주). Esc = 그만두기 (뱃놀이로 돌아감).
    /// 선착장 안내판 = 다음 배 · 경주 최고 기록 (색 대신 글 · 깜빡임). 모듈이 멈추면 돌던 배는 선착장까지 와서 기다림 (경주도 못 함). 위치는 템플릿 루트 기준, 시간은 실제 시간.
    /// </summary>
    [DefaultExecutionOrder(-320)] // InteriorMode(-300)보다 먼저: 앉은 채 누른 F · Esc를 여기서 먼저 씀
    public sealed class InteriorLotusBoats : InteriorRoomDisplay
    {
        private const float Accel = 0.45f, Brake = 0.55f, SideSpeed = 0.9f;
        private const float SignInterval = 0.5f;

        [Tooltip("배 피벗 둘 (원점 = 배 가운데 수면, +z = 배 길 앞)")]
        [SerializeField] private Transform[] _boats;
        [Tooltip("배마다 타는 상자 (피벗 자식 — 정차한 배만 켬)")]
        [SerializeField] private Collider[] _seats;
        [Tooltip("떠다니는 연잎 (경주) · 그 위 작은 꽃잎 · 빛나는 꽃술 (어두운 물 위에서 보이게 — 2026-12-06 플레이 확인, 잎만은 물에 묻혔음)")]
        [SerializeField] private Material _padMaterial;
        [SerializeField] private Material _flowerMaterial;
        [SerializeField] private Material _glowMaterial;
        [SerializeField] private TMP_FontAsset _font;

        private static float _best = -1f;

        private float[] _s, _v, _off, _offTarget, _yaw;
        private bool[] _armed;
        private int _docked = -1;
        private float _timer;
        private int _ride = -1;
        private int _sitFrame = -1;
        private float _noteTimer;
        private string _note;
        private float _paddleSent;
        private Transform _anchor;
        private FirstPersonController _player;
        private TextMeshPro _signText;
        private float _signTimer;
        private InteriorHintLine _hint;
        private LotusRaceGame _race;
        private int _raceBoat = -1;
        private int _raceCount;
        private bool _recorded;
        private bool _resultAtDock;   // 경주를 마치고 선착장에 선 배 (결과를 보여 줌 — 떠나면 끔)
        private bool _lastRecord;
        private int _tickLeft = -1;
        private Transform[] _pads;
        private Mesh _padMesh;

        public bool Riding => _ride >= 0;
        public int DockedBoat => _docked;
        public float BoatS(int b) => _s != null ? _s[b] : 0f;
        public float BoatOffset(int b) => _off != null ? _off[b] : 0f;
        public LotusRaceGame Race => _race;
        public bool Racing => _race != null && (_race.Current == LotusRaceGame.Phase.Countdown || _race.Current == LotusRaceGame.Phase.Race || _race.Current == LotusRaceGame.Phase.Coast);
        public static float Best => _best;

        public void Configure(Transform[] boats, Collider[] seats, Material padMaterial, Material flowerMaterial, Material glowMaterial, TMP_FontAsset font)
        {
            _boats = boats;
            _seats = seats;
            _padMaterial = padMaterial;
            _flowerMaterial = flowerMaterial;
            _glowMaterial = glowMaterial;
            _font = font;
        }

        protected override void Refresh()
        {
        }

        private bool Stopped => Polled && !Active;

        private void Awake()
        {
            if (_boats == null || _boats.Length == 0)
                return;
            int n = _boats.Length;
            float loop = StellarPrism.CourseLoop;
            _s = new float[n];
            _v = new float[n];
            _off = new float[n];
            _offTarget = new float[n];
            _yaw = new float[n];
            _armed = new bool[n];
            for (int b = 0; b < n; b++)
            {
                _s[b] = StellarPrism.CourseWrap(StellarPrism.BoatStartS(b));
                _armed[b] = _s[b] > loop * 0.5f;
                if (_s[b] < 0.01f)
                    _docked = b;
                if (_seats != null && b < _seats.Length && _seats[b] != null)
                {
                    int boat = b;
                    var use = _seats[b].gameObject.AddComponent<InteriorInteractable>();
                    use.Tap = true;
                    use.Prompt = () => "연꽃 배 타기" + (_best > 0f ? $"  <size=80%>(경주 최고 {Seconds(_best)})</size>" : "");
                    use.Blocked = () => boat != _docked ? "곧 출발" : null;
                    use.Completed = () => Sit(boat);
                }
            }
            _anchor = new GameObject("LotusRideAnchor").transform;
            _anchor.SetParent(transform, false);
            BuildSign();
            BuildPads();
            _hint = new InteriorHintLine(transform, "LotusBoatHint", _font);
            _timer = StellarPrism.BoatDwell;
            Apply();
            UpdateColliders();
        }

        private void OnDisable()
        {
            ReleasePlayer();
            if (Racing && _raceBoat >= 0)
                EndRaceAtDock(_raceBoat, false);
            if (_paddleSent > 0f)
                AudioService.SetRideLoop(l => l.OportPaddleLoop, 0f);
            _paddleSent = 0f;
            _hint?.Show(null);
        }

        private void OnDestroy()
        {
            _hint?.Destroy();
            if (_padMesh != null)
                Destroy(_padMesh);
        }

        private void Update()
        {
            if (_s == null)
                return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (_player == null)
                _player = FindFirstObjectByType<FirstPersonController>();
            if (_ride >= 0 && (_player == null || !_player.Riding))
            {
                if (Racing && _ride == _raceBoat)
                    AbortRace();
                ClearRide();   // 패드 순간이동 등으로 탄 상태가 끊김
            }
            Controls();
            if (Racing)
                RaceStep(dt);
            else
            {
                Dock(dt);
                for (int b = 0; b < _boats.Length; b++)
                {
                    if (b != _docked)
                        Move(b, dt);
                }
            }
            for (int b = 0; b < _boats.Length; b++)
            {
                if (b != _raceBoat)
                {
                    _off[b] = Mathf.MoveTowards(_off[b], _offTarget[b], SideSpeed * dt);
                    _yaw[b] = Mathf.MoveTowards(_yaw[b], 0f, 20f * dt);
                }
            }
            Apply();
            if (_ride >= 0)
                PlaceAnchor();
            UpdatePads(dt);
            UpdatePaddleSound();
            UpdateSign(dt);
            UpdateHint(dt);
        }

        private void Controls()
        {
            if (_ride < 0 || Time.frameCount == _sitFrame)
                return;
            var keyboard = Keyboard.current;
            if (Racing && keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !InputGate.EscapeConsumedThisFrame)
            {
                InputGate.ConsumeEscape();
                if (_race.Current != LotusRaceGame.Phase.Coast)
                    AbortRace();
                return;
            }
            if (KeyBindings.WasPressed(GameAction.Interact))
            {
                if (_ride == _docked && !Racing)
                    StandUp();
                else
                    Note(Racing ? "경주 중 · Esc = 그만두기" : $"선착장에 서면 {KeyBindings.Label(GameAction.Interact)}로 내림");
                return;
            }
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame && _ride == _docked && !Racing)
            {
                if (Stopped)
                    Note("운행이 멈춰 경주할 수 없어요");
                else
                    StartRace();
            }
        }

        private void Note(string text)
        {
            _note = text;
            _noteTimer = 2f;
        }

        // ---------------- 뱃놀이 ----------------

        private void Move(int b, float dt)
        {
            float loop = StellarPrism.CourseLoop;
            float s = _s[b];
            float v = _v[b] > StellarPrism.BoatCruise ? Mathf.MoveTowards(_v[b], StellarPrism.BoatCruise, Brake * dt) : Mathf.Min(StellarPrism.BoatCruise, _v[b] + Accel * dt);
            // 멈출 자리: 선착장 (한 바퀴 돌아온 배) · 앞 배 뒤 6 m
            float stop = _armed[b] ? loop - s : float.MaxValue;
            stop = Mathf.Min(stop, LeadGap(b) - StellarPrism.BoatGap);
            if (stop < float.MaxValue)
                v = Mathf.Min(v, Mathf.Sqrt(2f * Brake * Mathf.Max(0f, stop)));
            if (stop <= 0.002f)
                v = 0f;
            _v[b] = v;
            s += v * dt;
            if (_armed[b] && s >= loop - 0.003f)
            {
                s = 0f;
                _v[b] = 0f;
                _armed[b] = false;
                if (_docked < 0)
                    Arrive(b);
            }
            else if (!_armed[b] && s > loop * 0.5f)
                _armed[b] = true;
            _s[b] = StellarPrism.CourseWrap(s);
        }

        /// <summary>바로 앞 배까지 배 길 거리 (가는 쪽으로).</summary>
        private float LeadGap(int b)
        {
            float best = float.MaxValue;
            for (int o = 0; o < _boats.Length; o++)
            {
                if (o == b)
                    continue;
                float gap = StellarPrism.CourseWrap(_s[o] - _s[b]);
                if (gap > 1e-4f)
                    best = Mathf.Min(best, gap);
            }
            return best;
        }

        private void Arrive(int b)
        {
            _docked = b;
            _timer = StellarPrism.BoatDwell;
            AudioService.TryPlayAt(l => l.OportBoatDock, _boats[b].position);   // 선착장 나무에 "툭"
            UpdateColliders();
        }

        private void Dock(float dt)
        {
            if (_docked < 0 || Stopped)
                return;   // 모듈이 멈춤: 선착장에서 기다림
            _timer -= dt;
            if (_ride == _docked)
                _timer = Mathf.Min(_timer, _resultAtDock ? StellarPrism.BoatDwellSeated * 2f : StellarPrism.BoatDwellSeated);
            if (_timer > 0f)
                return;
            _v[_docked] = 0f;
            _docked = -1;
            _resultAtDock = false;
            PlayNear(l => l.RideBoard);
            UpdateColliders();
        }

        /// <summary>노 젓기 소리 (탄 동안 2D 루프): 탄 배가 나아가는 빠르기만큼 크기 · 높이 (경주는 더 높게), 서면 끔.</summary>
        private void UpdatePaddleSound()
        {
            float speed = _ride >= 0 && _ride != _docked ? _v[_ride] / StellarPrism.BoatCruise : 0f;
            float level = Mathf.Clamp01(speed);
            if (level <= 0f && _paddleSent <= 0f)
                return;
            _paddleSent = level;
            AudioService.SetRideLoop(l => l.OportPaddleLoop, level, 0.9f + 0.1f * Mathf.Min(speed, 2.6f));
        }

        /// <summary>배 자세: 배 길 위 (옆 자리) + 물 위 살짝 출렁임 (위아래 1.2 cm · 옆 1.2° · 앞뒤 0.8°, 배마다 박자가 다름) + 경주 중 방향 트는 각.</summary>
        private void Pose(int b, out Vector3 pos, out Quaternion yaw, out Quaternion sway)
        {
            StellarPrism.CoursePose(_s[b], _off[b], out var at, out var forward);
            float t = Time.unscaledTime;
            pos = at + Vector3.up * (0.012f * Mathf.Sin(1.4f * t + 1.7f * b));
            yaw = Quaternion.LookRotation(forward) * Quaternion.Euler(0f, _yaw[b], 0f);
            sway = Quaternion.Euler(0.8f * Mathf.Sin(0.9f * t + 2f * b), 0f, 1.2f * Mathf.Sin(1.1f * t + b));
        }

        private void Apply()
        {
            for (int b = 0; b < _boats.Length; b++)
            {
                Pose(b, out var p, out var yaw, out var sway);
                _boats[b].localPosition = p;
                _boats[b].localRotation = yaw * sway;
            }
        }

        private void UpdateColliders()
        {
            if (_seats == null)
                return;
            for (int b = 0; b < _seats.Length; b++)
            {
                if (_seats[b] != null)
                    _seats[b].enabled = _ride < 0 && b == _docked && !Racing;
            }
        }

        // ---------------- 플레이어 ----------------

        private void Sit(int b)
        {
            if (_ride >= 0 || _player == null || b != _docked)
                return;
            _ride = b;
            _sitFrame = Time.frameCount;
            PlaceAnchor();
            _player.RideAt(_anchor, _anchor.position, StellarPrism.BoatSeatedEye, _anchor.eulerAngles.y, 0f);
            UpdateColliders();
            AudioService.TryPlay(l => l.RideBoard);
        }

        private void StandUp()
        {
            _player.RideAt(transform, transform.TransformPoint(StellarPrism.BoatExit), FirstPersonController.EyeHeight, transform.eulerAngles.y + StellarPrism.DockStandYaw);
            _player.Dismount();
            ClearRide();
            AudioService.TryPlay(l => l.RideLeave);
        }

        private void ReleasePlayer()
        {
            if (_ride < 0 || _player == null)
            {
                _ride = -1;
                return;
            }
            _player.Teleport(transform.TransformPoint(StellarPrism.BoatExit), transform.eulerAngles.y + StellarPrism.DockStandYaw);
            ClearRide();
        }

        private void ClearRide()
        {
            _ride = -1;
            _resultAtDock = false;
            UpdateColliders();
        }

        /// <summary>앉은 자리 고정점 = 출렁이지 않는 배 자세의 발 자리 (앞 = 배 길 앞 + 경주 중 방향 트는 각).</summary>
        private void PlaceAnchor()
        {
            Pose(_ride, out var p, out var yaw, out _);
            _anchor.localPosition = p + yaw * StellarPrism.BoatFeet;
            _anchor.localRotation = yaw;
        }

        private void PlayNear(System.Func<SoundLibrary, SoundCue> cue)
        {
            if (_player == null)
                return;
            var p = transform.InverseTransformPoint(_player.transform.position) - StellarPrism.DockStand;
            if (_ride >= 0)
                AudioService.TryPlay(cue);
            else if (p.sqrMagnitude < 144f)
                AudioService.TryPlayAt(cue, transform.TransformPoint(StellarPrism.DockStand));
        }

        // ---------------- 경주 ----------------

        private void StartRace()
        {
            if (_race == null)
                _race = new LotusRaceGame(StellarPrism.CourseLoop, s =>
                {
                    StellarPrism.RaceLimits(s, out float inner, out float outer);
                    return (inner, outer);
                });
            _race.Begin(++_raceCount * 7919 + Random.Range(0, 100000));
            _raceBoat = _ride;
            _docked = -1;
            _resultAtDock = false;
            _recorded = false;
            _tickLeft = -1;
            for (int b = 0; b < _boats.Length; b++)
                _offTarget[b] = b == _raceBoat ? 0f : StellarPrism.AsideOffset;   // 다른 배는 배 길 안쪽으로 비켜 섬
            UpdateColliders();
            ShowPads(true);
            AudioService.TryPlay(l => l.GameStart);
        }

        private void RaceStep(float dt)
        {
            int rb = _raceBoat;
            // 다른 배: 그 자리에서 서서히 멈추고 안쪽으로 비켜 섬
            for (int b = 0; b < _boats.Length; b++)
            {
                if (b == rb)
                    continue;
                _v[b] = Mathf.MoveTowards(_v[b], 0f, Brake * dt);
                _s[b] = StellarPrism.CourseWrap(_s[b] + _v[b] * dt);
                _race.SetAside(_s[b], _off[b]);
            }
            float steer = 0f;
            var keyboard = Keyboard.current;
            if (_ride == rb && keyboard != null)
            {
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
                    steer -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
                    steer += 1f;
            }
            var before = _race.Current;
            float x0 = _race.X;
            int hit = _race.Step(dt, steer);
            if (_race.Current == LotusRaceGame.Phase.Countdown)
            {
                int left = Mathf.CeilToInt(_race.CountdownLeft);
                if (left != _tickLeft)
                    AudioService.TryPlay(l => l.GameTick);
                _tickLeft = left;
            }
            if (before == LotusRaceGame.Phase.Countdown && _race.Current == LotusRaceGame.Phase.Race)
                AudioService.TryPlay(l => l.RideBoard);   // 출발
            if (hit >= 0)
            {
                AudioService.TryPlay(l => l.FxFlumeSplash);
                AudioService.TryPlay(l => l.GameMiss, 0.6f);
            }
            if (before == LotusRaceGame.Phase.Race && _race.Current == LotusRaceGame.Phase.Coast && !_recorded)
                Record();
            _s[rb] = StellarPrism.CourseWrap(_race.S);
            _off[rb] = _race.X;
            _v[rb] = _race.Speed;
            // 옆으로 비키는 만큼 배 머리를 틂 (최대 ± 18°)
            float side = dt > 1e-5f ? (_race.X - x0) / dt : 0f;
            float turn = _race.Speed > 0.1f ? Mathf.Atan2(side, _race.Speed) * Mathf.Rad2Deg : 0f;
            _yaw[rb] = Mathf.MoveTowards(_yaw[rb], Mathf.Clamp(turn, -18f, 18f), 90f * dt);
            if (_race.Current == LotusRaceGame.Phase.Done)
                EndRaceAtDock(rb, true);
        }

        private void Record()
        {
            _recorded = true;
            InteriorExperienceMarks.Game("lotus-race"); // 연구 화면 ⑧ 체험 기록
            _lastRecord = _best < 0f || _race.Time < _best;
            if (_lastRecord)
                _best = _race.Time;
            AudioService.TryPlay(l => _lastRecord ? l.GameRecord : l.GameClear);
        }

        /// <summary>경주 끝 (선착장에 섬) 또는 방을 나감: 경주 배 = 선착장에 선 배, 다른 배는 배 길로 돌아감.</summary>
        private void EndRaceAtDock(int rb, bool arrived)
        {
            _s[rb] = 0f;
            _v[rb] = 0f;
            _off[rb] = 0f;
            _yaw[rb] = 0f;
            _armed[rb] = false;
            for (int b = 0; b < _boats.Length; b++)
                _offTarget[b] = 0f;
            _race.SetAside(-1f, 0f);
            if (_race.Current != LotusRaceGame.Phase.Done)
                _race.Stop();
            _raceBoat = -1;
            ShowPads(false);
            if (arrived)
            {
                Arrive(rb);
                _resultAtDock = _ride == rb;
            }
            else
            {
                _docked = rb;
                _timer = StellarPrism.BoatDwell;
                UpdateColliders();
            }
        }

        /// <summary>Esc = 그만두기: 세는 중이면 선착장에 그대로, 달리는 중이면 뱃놀이처럼 천천히 한 바퀴를 마저 돌아 선착장으로.</summary>
        private void AbortRace()
        {
            int rb = _raceBoat;
            if (rb < 0)
                return;
            if (_race.Current == LotusRaceGame.Phase.Countdown)
            {
                EndRaceAtDock(rb, false);
                AudioService.TryPlay(l => l.RideLeave);
                return;
            }
            _race.Stop();
            _race.SetAside(-1f, 0f);
            _armed[rb] = true;
            for (int b = 0; b < _boats.Length; b++)
                _offTarget[b] = 0f;
            _raceBoat = -1;
            ShowPads(false);
            Note("경주를 그만뒀어요 · 선착장으로 돌아가요");
            AudioService.TryPlay(l => l.GameFail);
        }

        // ---------------- 떠다니는 연잎 ----------------

        private void BuildPads()
        {
            if (_padMaterial == null)
                return;
            _padMesh = PadMesh(LotusRaceGame.PadRadius);
            _pads = new Transform[LotusRaceGame.PadCount];
            for (int i = 0; i < _pads.Length; i++)
            {
                var go = new GameObject("RacePad" + i);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = _padMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { _padMaterial, _flowerMaterial != null ? _flowerMaterial : _padMaterial, _glowMaterial != null ? _glowMaterial : _padMaterial };
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.SetActive(false);
                _pads[i] = go.transform;
            }
        }

        /// <summary>연잎 한 장 (둥근 잎 + 홈 하나 · 가운데가 살짝 솟음, 아래 = 수면) + 잎 위 작은 꽃 (꽃잎 다섯 · 빛나는 꽃술) — 하위 메시 셋 (잎 · 꽃잎 · 꽃술).</summary>
        private static Mesh PadMesh(float radius)
        {
            const int n = 20;
            const float notch = 0.32f;
            var v = new System.Collections.Generic.List<Vector3>();
            var leaf = new System.Collections.Generic.List<int>();
            var petals = new System.Collections.Generic.List<int>();
            var glow = new System.Collections.Generic.List<int>();
            v.Add(new Vector3(0f, 0.022f, 0f));
            for (int i = 0; i <= n; i++)
            {
                float a = notch + (2f * Mathf.PI - 2f * notch) * i / n;
                v.Add(new Vector3(radius * Mathf.Cos(a), 0.008f, radius * Mathf.Sin(a)));
            }
            for (int i = 0; i < n; i++)
            {
                leaf.Add(0);
                leaf.Add(2 + i);
                leaf.Add(1 + i);
            }
            // 꽃잎 다섯 (잎 가운데에서 살짝 위로 벌어진 마름모 — 위에서 보는 면)
            var flower = new Vector3(-0.08f, 0.03f, 0.04f);
            for (int k = 0; k < 5; k++)
            {
                float a = k * 2f * Mathf.PI / 5f + 0.3f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var s = new Vector3(-d.z, 0f, d.x);
                int b = v.Count;
                v.Add(flower);
                v.Add(flower + d * 0.07f + s * 0.045f + Vector3.up * 0.025f);
                v.Add(flower + d * 0.16f + Vector3.up * 0.06f);
                v.Add(flower + d * 0.07f - s * 0.045f + Vector3.up * 0.025f);
                petals.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });   // 위에서 보아 시계 방향 = 위를 보는 면
            }
            // 빛나는 꽃술 (작은 육각 판)
            int c = v.Count;
            v.Add(flower + Vector3.up * 0.05f);
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f;
                v.Add(flower + new Vector3(0.035f * Mathf.Cos(a), 0.045f, 0.035f * Mathf.Sin(a)));
            }
            for (int k = 0; k < 6; k++)
                glow.AddRange(new[] { c, c + 1 + (k + 1) % 6, c + 1 + k });
            var mesh = new Mesh { name = "RacePad" };
            mesh.SetVertices(v);
            mesh.subMeshCount = 3;
            mesh.SetTriangles(leaf, 0);
            mesh.SetTriangles(petals, 1);
            mesh.SetTriangles(glow, 2);
            var uv = new Vector2[v.Count];
            for (int i = 0; i < v.Count; i++)
                uv[i] = new Vector2(0.5f + v[i].x / (2f * radius), 0.5f + v[i].z / (2f * radius));
            mesh.uv = uv;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void ShowPads(bool on)
        {
            if (_pads == null)
                return;
            foreach (var p in _pads)
                p.gameObject.SetActive(on);
        }

        private void UpdatePads(float dt)
        {
            if (_pads == null || _race == null || !Racing)
                return;
            var pads = _race.Pads;
            for (int i = 0; i < _pads.Length && i < pads.Length; i++)
            {
                var p = pads[i];
                var t = _pads[i];
                if (p.Hit && p.Sink > 1.2f)
                {
                    if (t.gameObject.activeSelf)
                        t.gameObject.SetActive(false);
                    continue;
                }
                StellarPrism.CoursePose(p.S, p.X, out var at, out var forward);
                float sink = p.Hit ? p.Sink / 1.2f : 0f;
                t.localPosition = at + Vector3.up * (0.004f + 0.006f * Mathf.Sin(1.3f * p.Bob) - 0.25f * sink);
                t.localRotation = Quaternion.LookRotation(forward) * Quaternion.Euler(28f * sink, 40f * p.Bob + 37f * i, 0f);
                t.localScale = Vector3.one * (1f - 0.4f * sink);
            }
        }

        // ---------------- 안내판 · 안내 줄 (색 대신 글 · 깜빡임) ----------------

        private static string Seconds(float s) => $"{s:0.0}초";

        private void BuildSign()
        {
            var font = _font != null ? _font : Font;
            if (font == null)
                return;
            var go = new GameObject("LotusBoatSign");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = StellarPrism.BoatSign;
            _signText = go.AddComponent<TextMeshPro>();
            _signText.font = font;
            _signText.fontSize = 1.5f;
            _signText.color = new Color(0.98f, 0.95f, 0.86f);
            _signText.alignment = TextAlignmentOptions.Center;
            _signText.textWrappingMode = TextWrappingModes.NoWrap;
            _signText.rectTransform.sizeDelta = new Vector2(2.0f, 0.6f);
        }

        /// <summary>안내판을 보는 사람 쪽으로 (가로로만).</summary>
        private void FaceSign()
        {
            var cam = Camera.main;
            if (_signText == null || cam == null)
                return;
            var away = _signText.transform.position - cam.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 1e-4f)
                _signText.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }

        /// <summary>다음 배가 선착장에 서기까지 (초, 대략).</summary>
        public float SecondsUntilBoat()
        {
            if (_docked >= 0)
                return 0f;
            float best = float.MaxValue, loop = StellarPrism.CourseLoop;
            for (int b = 0; b < _boats.Length; b++)
                best = Mathf.Min(best, (loop - _s[b]) / StellarPrism.BoatCruise);
            return best < float.MaxValue ? best : 0f;
        }

        private void UpdateSign(float dt)
        {
            if (_signText == null)
                return;
            FaceSign();
            _signTimer -= dt;
            if (_signTimer > 0f)
                return;
            _signTimer = SignInterval;
            bool blink = Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f;
            string status;
            if (Racing)
                status = "경주 중!";
            else if (_docked >= 0 && Stopped)
                status = "운행 멈춤 · 배 대기";
            else if (_docked >= 0 && _timer < 2f)
                status = blink ? "곧 출발" : "";
            else if (_docked >= 0)
                status = $"배 도착 · 타세요 ({KeyBindings.Label(GameAction.Interact)})";
            else
                status = $"다음 배 약 {TimeText.Clock(SecondsUntilBoat())}";
            string race = _best > 0f ? $"경주 최고 {Seconds(_best)}" : "타서 스페이스 = 경주";
            _signText.SetText($"연꽃 배\n<size=58%>{status}</size>\n<size=48%>{race}</size>");
        }

        private void UpdateHint(float dt)
        {
            if (_noteTimer > 0f)
                _noteTimer -= dt;
            if (_ride < 0)
            {
                _hint.Show(null);
                return;
            }
            string f = KeyBindings.Label(GameAction.Interact);
            string text;
            if (Racing && _ride == _raceBoat)
            {
                string keys = "\n<size=80%>" + SpaceStation.UI.ExperienceHints.Keys(("A · D", "방향"), ("Esc", "그만두기")) + "</size>";
                switch (_race.Current)
                {
                    case LotusRaceGame.Phase.Countdown:
                        text = $"연꽃 배 경주  ·  {Mathf.CeilToInt(_race.CountdownLeft)}  ·  떠다니는 연잎을 피하세요" + keys;
                        break;
                    case LotusRaceGame.Phase.Race:
                        text = $"{Seconds(_race.Time)}  ·  부딪힘 {_race.Bumps}" + (_best > 0f ? $"  ·  최고 {Seconds(_best)}" : "") + keys;
                        break;
                    default:
                        text = $"결승! 기록 {Seconds(_race.Time)}  ·  부딪힘 {_race.Bumps}" + (_lastRecord ? "  ·  최고 기록!" : $"  ·  최고 {Seconds(_best)}");
                        break;
                }
            }
            else if (_noteTimer > 0f && _note != null)
                text = _note;
            else if (_ride == _docked)
            {
                string keys = SpaceStation.UI.ExperienceHints.Keys(("스페이스", _resultAtDock ? "다시 경주" : "연꽃 배 경주"), (f, "체험 종료"));
                text = _resultAtDock && _race != null
                    ? $"기록 {Seconds(_race.Time)}  ·  부딪힘 {_race.Bumps}" + (_lastRecord ? "  ·  최고 기록!" : $"  ·  최고 {Seconds(_best)}") + "\n<size=80%>" + keys + "</size>"
                    : "선착장  ·  곧 뱃놀이 출발\n<size=80%>" + keys + "</size>";
            }
            else
                text = "연꽃 배 · " + StellarPrism.CourseSection(_s[_ride]);
            _hint.Show(text);
        }
    }
}
