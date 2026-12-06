using SpaceStation.Audio;
using UnityEngine;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 진화 모듈 내부 유리 엘리베이터 (사용자 결정 2026-10-29 "유리 엘리베이터 탑승" — 여러 층 진화 모듈 공통, 첫 사용 = 거주 타워):
    /// 캡슐이 층 사이를 실제로 오르내리고, 캡슐 안에서 층 버튼을 누른 플레이어는 함께 실려 감 (<see cref="FirstPersonController.Ride"/>).
    /// 층마다 샤프트 문짝 두 장은 캡슐이 그 층에 서 있을 때만 열림 (빈 샤프트로 떨어지지 않게 — 문짝에 충돌 상자).
    /// 움직이기 전 문이 다 닫힌 뒤 출발, 도착하면 그 층 문이 열림. 템플릿 빌더(InteriorTemplateBuilder)가 configure에서 붙임.
    /// 위치는 모두 템플릿 루트(이 물체) 기준. 시간은 실제 시간 (내부 모드는 게임 배속과 무관하게 걷는 것과 같게).
    /// </summary>
    public sealed class InteriorLift : MonoBehaviour
    {
        [SerializeField] private Transform _car;
        [Tooltip("층마다 캡슐 높이 이동량 (0 = 모델에 놓인 자리 = 1층)")]
        [SerializeField] private float[] _stops;
        [SerializeField] private Transform[] _doorsLeft;
        [SerializeField] private Transform[] _doorsRight;
        [Tooltip("문짝이 옆으로 열리는 거리 (m)")]
        [SerializeField] private float _doorTravel = 0.52f;
        [Tooltip("문 열림 방향 (템플릿 기준, 오른쪽 문짝이 이쪽으로)")]
        [SerializeField] private Vector3 _doorAxis = Vector3.right;
        [Tooltip("샤프트 가운데 (템플릿 기준, y = 1층 캡슐 바닥)")]
        [SerializeField] private Vector3 _center;
        [Tooltip("캡슐 안쪽 반지름 — 이 안에 선 플레이어만 실림")]
        [SerializeField] private float _innerRadius = 0.85f;
        [SerializeField] private float _speed = 1.8f;
        [SerializeField] private float _doorSpeed = 1.6f;

        private Vector3 _carBase;
        private Vector3[] _leftBase, _rightBase;
        private float[] _open;
        private float _y;
        private int _level;
        private int _target = -1;
        private float _from, _travel, _t;
        private FirstPersonController _rider;
        // 2026-11-25 사운드 (SOUND_LIST_NEW 4-1 · D-6): 1단계 방 = 깨끗한 자기 부상 · 2단계 이상 = 밝은 종 · 유리 울림, 모두 3D
        private ObjectLoop _moveLoop;
        private int _stage = -1;

        /// <summary>이 엘리베이터가 놓인 방 모듈이 2단계 이상인지 (처음 쓸 때 한 번 읽음, 방을 못 찾으면 1단계 소리).</summary>
        private bool Bright
        {
            get
            {
                if (_stage < 0)
                {
                    var room = InteriorRoomDisplay.RoomOf(transform);
                    var mode = room != null ? FindFirstObjectByType<InteriorMode>() : null;
                    if (mode != null && mode.Builder != null)
                        _stage = mode.Builder.StageFor(room);
                }
                return _stage >= 2;
            }
        }

        /// <summary>캡슐 안 사람 귀 높이 (샤프트 가운데, 월드) — 캡슐 물체의 원점은 방 원점이라 (템플릿 빌더) 소리 자리는 이것으로.</summary>
        private Vector3 CarPoint => transform.TransformPoint(_center + Vector3.up * (_y + 1.2f));

        /// <summary>버튼을 누름 (<see cref="InteriorLiftButton.Press"/>) — 그 버튼 자리 3D.</summary>
        public void PlayButton(Vector3 at) => AudioService.TryPlayAt(l => Bright ? l.LiftButton2 : l.LiftButton1, at);

        public int Level => _level;
        public int StopCount => _stops != null ? _stops.Length : 0;
        public bool Moving => _target >= 0;
        /// <summary>가는 중인 층 (멈춰 있으면 -1) — 버튼 층 글자가 목적지만 깜빡이게.</summary>
        public int Target => _target;
        /// <summary>샤프트 가운데 (템플릿 기준, y = 1층 캡슐 바닥) · 층마다 높이 이동량 · 안쪽 반지름 — 걷기 격자가 층을 잇는 데 (빛 기둥 자리 찾기).</summary>
        public Vector3 Center => _center;
        public float StopOffset(int level) => _stops[level];
        public float InnerRadius => _innerRadius;

        public void Configure(Transform car, float[] stops, Transform[] doorsLeft, Transform[] doorsRight, Vector3 center, Vector3 doorAxis, float innerRadius)
        {
            _car = car;
            _stops = stops;
            _doorsLeft = doorsLeft;
            _doorsRight = doorsRight;
            _center = center;
            _doorAxis = doorAxis;
            _innerRadius = innerRadius;
        }

        private void Awake()
        {
            int n = StopCount;
            _carBase = _car != null ? _car.localPosition : Vector3.zero;
            _open = new float[n];
            _leftBase = new Vector3[n];
            _rightBase = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                _leftBase[i] = _doorsLeft[i] != null ? _doorsLeft[i].localPosition : Vector3.zero;
                _rightBase[i] = _doorsRight[i] != null ? _doorsRight[i].localPosition : Vector3.zero;
            }
        }

        private void Start()
        {
            // 내부를 다시 지으면 (패드로 모듈 놓기 · 연결 바뀜) 새 캡슐이 1층에서 시작해, 위층 캡슐 안에 서 있던 플레이어가 빈 샤프트로 떨어졌음 (2026-11-06 코드 검토)
            // → 플레이어가 캡슐 자리 안 · 어느 층 높이에 서 있으면 캡슐을 그 층에 두고 문을 연 채로 시작
            var player = FindFirstObjectByType<FirstPersonController>();
            if (player == null || _car == null)
                return;
            var p = transform.InverseTransformPoint(player.transform.position) - _center;
            if (new Vector2(p.x, p.z).magnitude >= _innerRadius)
                return;
            for (int i = 1; i < StopCount; i++)
            {
                if (Mathf.Abs(p.y - _stops[i]) > 1.2f)
                    continue;
                _level = i;
                _y = _stops[i];
                _car.localPosition = _carBase + Vector3.up * _y;
                _open[i] = 1f;
                break;
            }
        }

        private void OnDisable()
        {
            // 내부에서 나가거나 방이 꺼지면 실려 가던 플레이어를 내려놓고 캡슐은 목표 층에 바로 세움
            if (_target >= 0)
                Arrive(false);
        }

        /// <summary>플레이어 발이 캡슐 안 (캡슐 바닥 높이 근처 · 안쪽 반지름 안)인지.</summary>
        public bool Contains(Vector3 worldFeet)
        {
            var p = transform.InverseTransformPoint(worldFeet) - (_center + Vector3.up * _y);
            return new Vector2(p.x, p.z).magnitude < _innerRadius && p.y > -0.3f && p.y < 1.2f;
        }

        /// <summary>호출 버튼: 캡슐을 level 층으로 (이미 그 층이면 문만 열린 채).</summary>
        public void Call(int level)
        {
            if (!Moving && level != _level)
                Begin(level, null);
        }

        /// <summary>캡슐 안 층 버튼: 캡슐 안에 선 플레이어를 싣고 level 층으로.</summary>
        public void Ride(int level, FirstPersonController player)
        {
            if (Moving || level == _level || level < 0 || level >= StopCount)
                return;
            Begin(level, player != null && Contains(player.transform.position) ? player : null);
        }

        private void Begin(int level, FirstPersonController rider)
        {
            _target = level;
            _from = _y;
            _travel = Mathf.Max(0.01f, Mathf.Abs(_stops[level] - _y) / _speed);
            _t = -1f; // 문이 다 닫힐 때까지 기다림
            _rider = rider;
            if (_rider != null)
                _rider.Ride(_car);
            if (_moveLoop == null && _car != null)
            {
                // 움직이는 동안 캡슐에 붙은 3D 루프 (문이 다 닫힌 뒤 · 빠르기만큼 — Update)
                _moveLoop = AudioService.AttachLoop(l => Bright ? l.LiftMove2Loop : l.LiftMove1Loop, _car);
                if (_moveLoop != null)
                {
                    _moveLoop.Level = 0f;
                    _moveLoop.transform.position = CarPoint;   // 캡슐의 자식이라 이 자리째 오르내림
                }
            }
        }

        private void Update()
        {
            if (_car == null || StopCount == 0)
                return;
            float dt = Time.unscaledDeltaTime;
            // 문: 캡슐이 서 있는 층만 열림
            bool allClosed = true;
            for (int i = 0; i < StopCount; i++)
            {
                float want = !Moving && i == _level ? 1f : 0f;
                _open[i] = Mathf.MoveTowards(_open[i], want, _doorSpeed * dt);
                float e = Mathf.SmoothStep(0f, 1f, _open[i]);
                var axis = _doorAxis.normalized * (_doorTravel * e);
                if (_doorsLeft[i] != null)
                    _doorsLeft[i].localPosition = _leftBase[i] - axis;
                if (_doorsRight[i] != null)
                    _doorsRight[i].localPosition = _rightBase[i] + axis;
                if (_open[i] > 0.001f)
                    allClosed = false;
            }
            if (!Moving)
            {
                if (_moveLoop != null)
                    _moveLoop.Level = 0f;
                return;
            }
            if (_t < 0f)
            {
                if (!allClosed)
                    return;
                _t = 0f;
            }
            _t += dt / _travel;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t));
            _y = Mathf.Lerp(_from, _stops[_target], k);
            _car.localPosition = _carBase + Vector3.up * _y;
            if (_moveLoop != null)
            {
                float u = Mathf.Clamp01(_t);
                _moveLoop.Level = 0.35f + 0.65f * Mathf.Clamp01(4f * u * (1f - u));   // 가운데 (가장 빠를 때) 가장 큼
            }
            if (_t >= 1f)
                Arrive();
        }

        /// <param name="sound">도착 "띵" + 문 열림 (내부를 나가거나 방이 꺼져 바로 세울 땐 끔)</param>
        private void Arrive(bool sound = true)
        {
            _y = _stops[_target];
            if (_car != null)
                _car.localPosition = _carBase + Vector3.up * _y;
            _level = _target;
            _target = -1;
            if (_rider != null)
                _rider.Dismount();
            _rider = null;
            if (_moveLoop != null)
                _moveLoop.Level = 0f;
            if (sound && _car != null)
                AudioService.TryPlayAt(l => Bright ? l.LiftArrive2 : l.LiftArrive1, CarPoint);
        }
    }
}
