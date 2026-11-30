using System.Collections;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceStation.Building
{
    /// <summary>
    /// 외부 위협 X1c 바깥 표시 (사용자 결정 2026-11-28 — 엔드리스 지구급 엔드 컨텐츠): 습격 함선이 정거장 둘레 (습격 방향 쪽)에 떠 있고, 시뮬레이션 상태대로 부서진다.
    /// - 크기 = 정거장에 맞춤: 기함 길이 = 정거장 긴 변 × 0.8 (최소 30칸), 호위함 = 기함의 1/5, 정찰선 = 1/12.
    /// - 정찰선 = 꺾이면 바로 부서짐 (앞뒤 토막 · 날개가 흩어짐) / 호위함 = 손상 1단계 연기 → 2단계 불 + 날개 하나가 떨어져 나감 → 꺾이면 폭발 · 토막 /
    ///   기함 = 파츠가 꺾이면 그 자리 폭발 · 불 · 연기 · 어두워짐 (방패 발생기가 살아 있는 동안 방패 막), 함교가 꺾이면 잇따른 폭발 뒤 토막이 흩어짐.
    /// - 포격탄이 날아오면 함선 포구 섬광 + 궤적, 함선이 깎이면 맞은 자리 불꽃.
    /// - 포탑 노림 조준 테 (연구 화면 ⑩-7 후속, 사용자 결정 2026-11-30): 노림 글이 보이는 판 (무료 등급 · 요격 교범)에서 습격 중 포탑 반격이 지금 노리는 함선 · 기함 파츠에
    ///   화면을 향하는 고리 (틈 넷이 천천히 돎 + 밝기 숨쉬기 — 색만으로 구분하지 않음), 대상이 바뀌면 미끄러져 옮겨 감 · 습격이 끝나면 사라짐 (<see cref="RingTargetsFor"/>).
    ///   기본 기함 "파츠 무작위" = 살아 있는 파츠마다 옅은 작은 테 (꺾이면 그 테가 사라짐) · 반격할 포탑 (가동률 &gt; 0)이 없으면 숨김 (사용자 결정 2026-11-30).
    /// 판정은 바꾸지 않음 (<see cref="RaidFleetSystem"/>을 읽기만). 시간은 게임 시간 (조준 테만 화면 시간 — 배속 · 멈춤과 상관없이 같은 빠르기).
    /// </summary>
    public sealed class RaidFleetView : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Model
        {
            public RaidShipClass Class;
            public ContactFaction Faction;
            public GameObject Prefab;
        }

        [SerializeField] private StationController _station;
        [SerializeField] private List<Model> _models = new List<Model>();
        [Header("효과 재질 (운석 연출과 같은 것)")]
        [SerializeField] private Material _flashMaterial;
        [SerializeField] private Material _sparkMaterial;
        [SerializeField] private Material _smokeMaterial;
        [SerializeField] private Material _trailMaterial;
        [SerializeField] private Material _shieldMaterial;
        [Header("크기 (칸)")]
        [SerializeField, Range(0.3f, 1.5f)] private float _flagshipToStation = 0.8f;
        [SerializeField, Min(5f)] private float _flagshipMin = 30f;
        [SerializeField, Min(2f)] private float _escortRatio = 5f;
        [SerializeField, Min(2f)] private float _scoutRatio = 12f;
        [SerializeField, Min(0f)] private float _standOff = 8f;
        [Header("포탑 노림 조준 테 (⑩-7 — 재질 = 위 섬광 재질 재사용, 밝기 = MaterialPropertyBlock)")]
        [SerializeField, ColorUsage(false, true)] private Color _ringColor = new Color(1.7f, 1.95f, 2.3f, 1f);
        [SerializeField, Min(0f)] private float _ringSpinDegrees = 24f;
        [SerializeField, Min(0.2f)] private float _ringBreathSeconds = 1.6f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private sealed class ShipVis
        {
            public RaidShip Ship;
            public int Index;
            public GameObject Root;
            /// <summary>가져온 모델 (받침 아래 — 방패 거품 · 연기 · 불은 받침에 붙으므로 모델만 재면 함선 크기).</summary>
            public Transform Model;
            public readonly Dictionary<string, Transform> Parts = new Dictionary<string, Transform>();
            public float Length;
            public Vector3 Home;
            public int Stage;
            public float LastHp;
            public bool Dead;
            public float Phase;
            public readonly List<GameObject> Fx = new List<GameObject>();
            public readonly HashSet<RaidPartKind> Downed = new HashSet<RaidPartKind>();
            public GameObject Shield;
        }

        private RaidFleetSystem _raid;
        private MeteorFx _meteorFx;
        private readonly List<ShipVis> _ships = new List<ShipVis>();
        private RaidStage _shownStage;
        private bool _spawned;
        private Vector3 _dir = Vector3.right, _u = Vector3.forward, _v = Vector3.up;
        private Vector3 _stationCenter;
        private float _stationRadius = 5f, _flagshipLength = 30f;
        private float _arrive;
        private MaterialPropertyBlock _block;
        private OrbitCameraController _camera;
        private float _cameraMax = -1f;

        // 조준 테 (⑩-7)
        private const int RingArcs = 4;
        private const int RingSteps = 14;
        private const float RingGapDegrees = 26f;
        /// <summary>테 반지름 = 대상을 감싸는 구 × 이 값 (2026-12-01 1.08 → 0.55: 대상을 다 감싸는 큰 테 대신 노릴 자리를 짚는 조준점).</summary>
        public const float RingReach = 0.55f;
        /// <summary>테 밝기 배율 (2026-12-01: 실드 돔 안에서 옅었음 — 직렬화된 색 값은 그대로 두고 곱함).</summary>
        public const float RingBoost = 1.4f;
        /// <summary>조준 눈금: 호 가운데마다 안쪽으로 뻗는 짧은 눈금 (반지름 대비 길이) — 가운데가 노릴 자리라는 것을 모양으로.</summary>
        public const float RingTickLength = 0.42f;
        private Camera _viewCam;
        private readonly List<RingVis> _rings = new List<RingVis>();
        private readonly List<RingTarget> _ringWant = new List<RingTarget>();
        private readonly List<Transform> _ringAnchors = new List<Transform>();
        private readonly List<bool> _ringAnchorFaint = new List<bool>();
        private readonly List<bool> _ringUsed = new List<bool>();
        private readonly List<bool> _ringTaken = new List<bool>();
        private MaterialPropertyBlock _ringBlock;
        private readonly List<Vector3> _ringVerts = new List<Vector3>();
        private readonly List<Color> _ringColors = new List<Color>();
        private readonly List<Vector2> _ringUv = new List<Vector2>();
        private readonly List<int> _ringTris = new List<int>();
        private float _ringSpin, _ringNextPick;

        /// <summary>지금 떠 있는 함선 루트 (포수 의자 조준 · 확인용, 꺾인 것 제외).</summary>
        public IEnumerable<(RaidShip Ship, int Index, Transform Root)> LiveShips
        {
            get
            {
                foreach (var s in _ships)
                    if (!s.Dead && s.Root != null)
                        yield return (s.Ship, s.Index, s.Root.transform);
            }
        }

        /// <summary>기함 파츠의 월드 위치 (포수 의자 조준, 없으면 false).</summary>
        public bool TryGetPart(RaidPartKind kind, out Transform part)
        {
            part = null;
            foreach (var s in _ships)
                if (s.Ship.Class == RaidShipClass.Flagship && !s.Dead && s.Parts.TryGetValue(PartName(kind), out part))
                    return part != null;
            return false;
        }

        public static string PartName(RaidPartKind kind)
        {
            switch (kind)
            {
                case RaidPartKind.MainGunA: return "Part_GunL";
                case RaidPartKind.MainGunB: return "Part_GunR";
                case RaidPartKind.ShieldGen: return "Part_Shield";
                case RaidPartKind.Hangar: return "Part_Hangar";
                case RaidPartKind.Engine: return "Part_Engine";
                default: return "Part_Bridge";
            }
        }

        private void Start()
        {
            if (_station == null)
                _station = FindFirstObjectByType<StationController>();
            _raid = _station != null && _station.Simulation != null ? _station.Simulation.RaidFleet : null;
            if (_raid == null)
            {
                enabled = false;
                return;
            }
            _block = new MaterialPropertyBlock();
            _camera = FindFirstObjectByType<OrbitCameraController>();
            _viewCam = _camera != null ? _camera.GetComponent<Camera>() : null;
            _raid.PartDestroyed += HandlePart;
            _raid.Ended += HandleEnded;
            _meteorFx = FindFirstObjectByType<MeteorFx>();
            if (_meteorFx != null)
                _meteorFx.Launched += HandleLaunched;
            RenderPipelineManager.beginCameraRendering += HandleBeginCamera;
            RenderPipelineManager.endCameraRendering += HandleEndCamera;
        }

        private void OnDestroy()
        {
            if (_raid != null)
            {
                _raid.PartDestroyed -= HandlePart;
                _raid.Ended -= HandleEnded;
            }
            if (_meteorFx != null)
                _meteorFx.Launched -= HandleLaunched;
            RenderPipelineManager.beginCameraRendering -= HandleBeginCamera;
            RenderPipelineManager.endCameraRendering -= HandleEndCamera;
            foreach (var r in _rings)
                if (r.Mesh != null)
                    Destroy(r.Mesh);
        }

        private void Update()
        {
            if (_raid == null)
                return;
            if (_raid.Active && !_spawned)
                Spawn(); // 습격마다 한 번 (모델이 없는 함선은 건너뜀 — 매 프레임 다시 만들지 않게)
            FitCamera(_raid.Active);
            if (!_raid.Active)
                return;
            if (_raid.Direction != Vector3Int.zero && ((Vector3)_raid.Direction).normalized != _dir)
                Layout(); // 첫 포격이 방향을 정함
            float dt = Time.deltaTime;
            _arrive = Mathf.Min(1f, _arrive + dt / 4f);
            float ease = 1f - Mathf.Pow(1f - _arrive, 3f);
            foreach (var s in _ships)
            {
                if (s.Dead || s.Root == null)
                    continue;
                s.Phase += dt;
                var bob = _v * Mathf.Sin(s.Phase * 0.4f + s.Index) * s.Length * 0.02f + _u * Mathf.Sin(s.Phase * 0.27f + s.Index * 2f) * s.Length * 0.015f;
                var far = s.Home + _dir * (_flagshipLength * 2.5f);
                s.Root.transform.position = Vector3.Lerp(far, s.Home, ease) + bob;
                s.Root.transform.rotation = Quaternion.LookRotation(-_dir, _v) * Quaternion.Euler(Mathf.Sin(s.Phase * 0.3f + s.Index) * 2f, 0f, Mathf.Sin(s.Phase * 0.21f) * 3f);
                TrackDamage(s);
            }
        }

        /// <summary>조준 테는 함선이 움직인 뒤 (같은 프레임) 따라감 — 화면 시간 (배속 · 멈춤과 상관없이 같은 빠르기로 돌고 숨쉼).</summary>
        private void LateUpdate() => UpdateRing(Time.unscaledDeltaTime);

        /// <summary>습격 중에는 카메라가 함대까지 물러날 수 있게 (끝나면 원래 최대 거리).</summary>
        private void FitCamera(bool raid)
        {
            if (_camera == null || _camera.Rig == null)
                return;
            if (_cameraMax < 0f)
                _cameraMax = _camera.Rig.MaxDistance;
            float want = raid && _ships.Count > 0
                ? Mathf.Max(_cameraMax, (_stationRadius + _standOff + _flagshipLength * 1.3f) * 1.6f)
                : _cameraMax;
            if (!Mathf.Approximately(_camera.Rig.MaxDistance, want))
                _camera.Rig.MaxDistance = want;
        }

        // ---------------- 나타남 · 자리 ----------------

        private void Spawn()
        {
            Clear(false);
            _spawned = true;
            _shownStage = _raid.Stage;
            MeasureStation();
            _flagshipLength = Mathf.Max(_flagshipMin, _stationRadius * 2f * _flagshipToStation);
            for (int i = 0; i < _raid.Ships.Count; i++)
            {
                var ship = _raid.Ships[i];
                var prefab = ModelFor(ship.Class, _raid.Faction);
                if (prefab == null)
                    continue;
                // 받침 (root) 아래에 모델: 가져온 모델은 코 −Z · 위 +Y이고 FBX 뿌리 회전이 모양을 잡고 있어 덮어쓰면 함선이 세로로 섬 (플레이 확인 2026-11-28)
                //  → 뿌리 회전은 두고 반 바퀴 돌려 코 = 받침 +Z, 모델 가운데 = 받침 원점 (흔들림 · 방패 거품 · 부서짐이 가운데 기준)
                var root = new GameObject($"Raid_{ship.Class}_{i}");
                root.transform.SetParent(transform, false);
                var model = Instantiate(prefab, root.transform);
                model.name = prefab.name;
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.localRotation;
                model.transform.position += root.transform.position - RenderCenter(model);
                var vis = new ShipVis { Ship = ship, Index = i, Root = root, Model = model.transform, LastHp = ship.Hp, Stage = ship.DamageStage, Phase = i * 1.7f };
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Part_"))
                    {
                        t.name = PartSuffix.Replace(t.name, ""); // 같은 Blender 파일의 둘째 · 셋째 세력 = "Part_GunL.001" → "Part_GunL"
                        vis.Parts[t.name] = t;
                    }
                foreach (var c in root.GetComponentsInChildren<Collider>(true))
                    Destroy(c);
                float want = ship.Class == RaidShipClass.Flagship ? _flagshipLength
                    : ship.Class == RaidShipClass.Escort ? _flagshipLength / _escortRatio : _flagshipLength / _scoutRatio;
                float have = ModelLength(root);
                root.transform.localScale = Vector3.one * (have > 1e-3f ? want / have : 1f);
                vis.Length = want;
                if (ship.Class == RaidShipClass.Flagship && _raid.ShieldUp)
                    vis.Shield = ShieldBubble(root.transform, want);
                _ships.Add(vis);
            }
            _arrive = 0f;
            Layout();
        }

        private void MeasureStation()
        {
            var grid = _station.Grid;
            Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
            bool any = false;
            foreach (var m in grid.Modules)
                foreach (var c in m.Cells)
                {
                    lo = Vector3.Min(lo, c);
                    hi = Vector3.Max(hi, c);
                    any = true;
                }
            if (!any)
            {
                lo = hi = Vector3.zero;
            }
            _stationCenter = (lo + hi) * 0.5f * GridConfig.CellSize;
            var ext = (hi - lo + Vector3.one) * GridConfig.CellSize;
            _stationRadius = Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z)) * 0.5f;
        }

        private void Layout()
        {
            _dir = _raid.Direction != Vector3Int.zero ? ((Vector3)_raid.Direction).normalized : Vector3.right;
            _v = Mathf.Abs(Vector3.Dot(_dir, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
            _u = Vector3.Cross(_v, _dir).normalized;
            _v = Vector3.Cross(_dir, _u).normalized;
            bool flagship = _raid.Stage == RaidStage.Flagship;
            float escortL = _flagshipLength / _escortRatio;
            var anchor = _stationCenter + _dir * (_stationRadius + _standOff + (flagship ? _flagshipLength * 0.55f : escortL * 2f));
            int side = 0;
            foreach (var s in _ships)
            {
                if (s.Ship.Class == RaidShipClass.Flagship)
                {
                    s.Home = anchor + _v * _flagshipLength * 0.12f;
                    continue;
                }
                int k = side++;
                float sign = k % 2 == 0 ? 1f : -1f;
                int rank = k / 2 + 1;
                float spread = flagship ? _flagshipLength * 0.45f + rank * s.Length * 1.3f : rank * s.Length * 1.5f - s.Length * 0.6f;
                s.Home = anchor + _u * sign * spread - _dir * (flagship ? _flagshipLength * 0.25f : 0f) + _v * ((k % 3) - 1) * s.Length * 0.4f;
            }
        }

        private GameObject ModelFor(RaidShipClass cls, ContactFaction fac)
        {
            foreach (var m in _models)
                if (m != null && m.Class == cls && m.Faction == fac && m.Prefab != null)
                    return m.Prefab;
            foreach (var m in _models)
                if (m != null && m.Class == cls && m.Prefab != null)
                    return m.Prefab;
            return null;
        }

        private static readonly System.Text.RegularExpressions.Regex PartSuffix = new System.Text.RegularExpressions.Regex(@"\.\d+$");

        private static Vector3 RenderCenter(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0)
                return go.transform.position;
            var b = rs[0].bounds;
            foreach (var r in rs)
                b.Encapsulate(r.bounds);
            return b.center;
        }

        private static float ModelLength(GameObject root)
        {
            var rs = root.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0)
                return 1f;
            var b = rs[0].bounds;
            foreach (var r in rs)
                b.Encapsulate(r.bounds);
            var size = root.transform.InverseTransformVector(b.size);
            return Mathf.Max(Mathf.Abs(size.x), Mathf.Max(Mathf.Abs(size.y), Mathf.Abs(size.z)));
        }

        // ---------------- 손상 ----------------

        private void TrackDamage(ShipVis s)
        {
            var ship = s.Ship;
            if (ship.Hp < s.LastHp - 1e-4f)
                HitSpark(s);
            s.LastHp = ship.Hp;
            if (!ship.Alive)
            {
                Break(s, ship.Class == RaidShipClass.Flagship);
                return;
            }
            int stage = ship.DamageStage;
            if (stage > s.Stage)
            {
                // 크기 = 함선 길이 비율 (2026-11-28 플레이 확인: 0.06 · 0.05면 호위함 연기 · 불이 카메라 거리에서 안 보임 → 2.5 ~ 3배)
                if (stage >= 1 && s.Stage < 1)
                    s.Fx.Add(Smoke(s.Root.transform, RandomOn(s), s.Length * 0.16f));
                if (stage >= 2 && s.Stage < 2)
                {
                    var at = RandomOn(s);
                    s.Fx.Add(Fire(s.Root.transform, at, s.Length * 0.14f));
                    s.Fx.Add(Smoke(s.Root.transform, at, s.Length * 0.2f));
                    if (ship.Class == RaidShipClass.Escort)
                        Detach(s, s.Index % 2 == 0 ? "Part_WingL" : "Part_WingR", 0.6f);
                }
                s.Stage = stage;
            }
            if (s.Shield != null && !_raid.ShieldUp)
            {
                StartCoroutine(Pop(s.Shield));
                s.Shield = null;
            }
        }

        private void HandlePart(RaidPart part)
        {
            foreach (var s in _ships)
            {
                if (s.Ship.Class != RaidShipClass.Flagship || s.Dead || !s.Downed.Add(part.Kind))
                    continue;
                if (!s.Parts.TryGetValue(PartName(part.Kind), out var t) || t == null)
                    return;
                var at = Center(t);
                Explode(at, s.Length * 0.06f);
                s.Fx.Add(Fire(t, t.InverseTransformPoint(at), s.Length * 0.07f));
                s.Fx.Add(Smoke(t, t.InverseTransformPoint(at), s.Length * 0.09f));
                Darken(t);
                // 무력화된 파츠는 조금 비틀려 처짐 (몸에서 떨어지지는 않음)
                t.localRotation *= Quaternion.Euler(Random.Range(-8f, 8f), Random.Range(-6f, 6f), Random.Range(-10f, 10f));
                if (part.Kind == RaidPartKind.ShieldGen && s.Shield != null)
                {
                    StartCoroutine(Pop(s.Shield));
                    s.Shield = null;
                }
            }
        }

        private void HandleEnded(RaidStage stage, RaidOutcome outcome)
        {
            if (outcome == RaidOutcome.Defeated)
            {
                foreach (var s in _ships)
                    if (!s.Dead)
                        Break(s, s.Ship.Class == RaidShipClass.Flagship);
                StartCoroutine(ClearLater(6f));
            }
            else
                StartCoroutine(Leave());
            _shownStage = RaidStage.None;
            _spawned = false;
        }

        private IEnumerator Leave()
        {
            var leaving = new List<ShipVis>(_ships);
            _ships.Clear();
            float t = 0f;
            var start = new List<Vector3>();
            foreach (var s in leaving)
                start.Add(s.Root != null ? s.Root.transform.position : Vector3.zero);
            while (t < 4f)
            {
                t += Time.deltaTime;
                float k = t / 4f;
                for (int i = 0; i < leaving.Count; i++)
                    if (leaving[i].Root != null && !leaving[i].Dead)
                        leaving[i].Root.transform.position = start[i] + _dir * k * k * _flagshipLength * 3f;
                yield return null;
            }
            foreach (var s in leaving)
                if (s.Root != null)
                    Destroy(s.Root);
        }

        private IEnumerator ClearLater(float seconds)
        {
            var old = new List<ShipVis>(_ships);
            _ships.Clear();
            yield return new WaitForSeconds(seconds);
            foreach (var s in old)
                if (s.Root != null)
                    Destroy(s.Root);
        }

        private void Clear(bool keepDead)
        {
            foreach (var s in _ships)
                if (s.Root != null && !(keepDead && s.Dead))
                    Destroy(s.Root);
            _ships.Clear();
        }

        /// <summary>꺾임: 폭발 + 토막 · 파츠가 흩어짐 (기함 = 잇따른 폭발).</summary>
        private void Break(ShipVis s, bool big)
        {
            if (s.Dead)
                return;
            s.Dead = true;
            if (s.Shield != null)
            {
                Destroy(s.Shield);
                s.Shield = null;
            }
            StartCoroutine(BreakRoutine(s, big));
        }

        private IEnumerator BreakRoutine(ShipVis s, bool big)
        {
            int bursts = big ? 7 : 1;
            for (int i = 0; i < bursts && s.Root != null; i++)
            {
                Explode(s.Root.transform.TransformPoint(RandomOn(s)), s.Length * (big ? 0.08f : 0.25f));
                if (big)
                    yield return new WaitForSeconds(0.25f);
            }
            if (s.Root == null)
                yield break;
            var parts = new List<Transform>(s.Parts.Values);
            foreach (var p in parts)
                if (p != null)
                    Detach(s, p.name, big ? 0.35f : 0.9f);
            Explode(s.Root.transform.position, s.Length * (big ? 0.2f : 0.35f));
        }

        /// <summary>파츠 하나를 함선에서 떼어 돌며 멀어지다 사라지게.</summary>
        private void Detach(ShipVis s, string part, float speed)
        {
            if (!s.Parts.TryGetValue(part, out var t) || t == null)
                return;
            s.Parts.Remove(part);
            var center = s.Root.transform.position;
            t.SetParent(transform, true);
            var away = (Center(t) - center);
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Random.onUnitSphere;
            away = (away + Random.insideUnitSphere * 0.4f).normalized;
            StartCoroutine(Drift(t, away * s.Length * speed * 0.12f, Random.insideUnitSphere * 40f, 7f));
        }

        private IEnumerator Drift(Transform t, Vector3 velocity, Vector3 spin, float life)
        {
            float time = 0f;
            var scale = t.localScale;
            while (t != null && time < life)
            {
                float dt = Time.deltaTime;
                time += dt;
                t.position += velocity * dt;
                t.rotation = Quaternion.Euler(spin * dt) * t.rotation;
                if (time > life - 1.5f)
                    t.localScale = scale * Mathf.Clamp01((life - time) / 1.5f);
                yield return null;
            }
            if (t != null)
                Destroy(t.gameObject);
        }

        // ---------------- 포격 · 맞음 ----------------

        private void HandleLaunched(Vector3 contact, float flightTime)
        {
            if (_raid == null || !_raid.Active || _meteorFx == null || string.IsNullOrEmpty(_meteorFx.ShotRaidLabel))
                return;
            var shooter = PickShooter(out var muzzle);
            if (shooter == null)
                return;
            float size = shooter.Length * 0.03f;
            StartCoroutine(Flash(muzzle, size));
            StartCoroutine(Tracer(muzzle, contact, size * 0.5f));
        }

        private ShipVis PickShooter(out Vector3 muzzle)
        {
            muzzle = Vector3.zero;
            var alive = new List<ShipVis>();
            foreach (var s in _ships)
                if (!s.Dead && s.Root != null)
                    alive.Add(s);
            if (alive.Count == 0)
                return null;
            var s0 = alive[Random.Range(0, alive.Count)];
            Transform from = null;
            if (s0.Ship.Class == RaidShipClass.Flagship)
            {
                var guns = new List<Transform>();
                foreach (var k in new[] { RaidPartKind.MainGunA, RaidPartKind.MainGunB })
                    if (!s0.Downed.Contains(k) && s0.Parts.TryGetValue(PartName(k), out var g) && g != null)
                        guns.Add(g);
                from = guns.Count > 0 ? guns[Random.Range(0, guns.Count)] : null;
            }
            muzzle = from != null ? Center(from) - _dir * s0.Length * 0.15f : s0.Root.transform.position - _dir * s0.Length * 0.45f;
            return s0;
        }

        private void HitSpark(ShipVis s)
        {
            if (s.Root == null)
                return;
            Sparks(s.Root.transform.TransformPoint(RandomOn(s)) - _dir * s.Length * 0.1f, s.Length * 0.03f, 14);
        }

        private Vector3 RandomOn(ShipVis s)
        {
            // 모델 중심 둘레의 겉 근처 (지역 좌표 — 크기 배율 전)
            float l = s.Length / Mathf.Max(1e-3f, s.Root.transform.localScale.x);
            return new Vector3(Random.Range(-0.18f, 0.18f) * l, Random.Range(-0.05f, 0.12f) * l, Random.Range(-0.4f, 0.4f) * l);
        }

        private static Vector3 Center(Transform t)
        {
            var r = t.GetComponent<Renderer>();
            return r != null ? r.bounds.center : t.position;
        }

        private void Darken(Transform t)
        {
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(_block);
                _block.SetColor(EmissionId, Color.black);
                r.SetPropertyBlock(_block);
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.HasProperty(BaseColorId))
                    {
                        _block.SetColor(BaseColorId, m.GetColor(BaseColorId) * 0.35f);
                        break;
                    }
                r.SetPropertyBlock(_block);
            }
        }

        // ---------------- 포탑 노림 조준 테 (⑩-7 후속, 사용자 결정 2026-11-30) ----------------

        /// <summary>
        /// 조준 테 하나가 붙을 곳: 함선 번호 (<see cref="RaidFleetSystem.Ships"/>) + 기함 파츠 (OnPart 아니면 함선 전체).
        /// Faint = 옅은 작은 테 (기본 기함 "파츠 무작위" — 맞을 수 있는 살아 있는 파츠마다 하나), 아니면 큰 테 하나 (규칙 · 함교 · 함선 전체).
        /// </summary>
        public struct RingTarget
        {
            public int Ship;
            public bool OnPart;
            public RaidPartKind Part;
            public bool Faint;
        }

        /// <summary>
        /// 조준 테 대상 (순수 — 시험 DefensePriorityTests, into를 비우고 채워 돌려줌): 습격 중 · 노림 글이 보이는 판 (<see cref="DefensePriority.Shown"/> = 무료 등급 또는 요격 교범) ·
        /// 반격할 포탑이 있음 (<see cref="DefensePriority.CanCounter"/>)이면 포탑 반격이 지금 노리는 대상 (<see cref="RaidFleetSystem.CounterTargetNow"/> — 습격 창 · 포탑 정보 창 노림 줄과 같은 것):
        /// 기본 기함 "파츠 무작위" = 살아 있는 파츠마다 옅은 테 (파츠 차례), 그 밖 = 큰 테 하나. 그 밖 = 비어 있음 (숨김). 읽기만 (난수 · 상태 그대로).
        /// </summary>
        public static List<RingTarget> RingTargetsFor(StationSimulation sim, List<RingTarget> into)
        {
            into.Clear();
            var raid = sim != null ? sim.RaidFleet : null;
            if (raid == null || !raid.Active || !DefensePriority.Shown(sim) || !DefensePriority.CanCounter(sim))
                return into;
            var t = raid.CounterTargetNow;
            if (!t.Valid || t.Ship >= raid.Ships.Count)
                return into;
            if (t.RandomPart)
            {
                foreach (var p in raid.Ships[t.Ship].Parts)
                    if (p.Alive)
                        into.Add(new RingTarget { Ship = t.Ship, OnPart = true, Part = p.Kind, Faint = true });
                return into;
            }
            into.Add(new RingTarget { Ship = t.Ship, OnPart = t.HasPart, Part = t.HasPart ? t.Part : RaidPartKind.Bridge });
            return into;
        }

        /// <summary>테 하나 (붙은 대상 · 가운데 · 크기 · 나타남 · 큰 테 / 옅은 테 사이).</summary>
        private sealed class RingVis
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public Mesh Mesh;
            public Transform On;
            public bool Faint;
            public bool Shown;
            public readonly List<Renderer> Meshes = new List<Renderer>();
            public Vector3 Center;
            public float Radius, Reach, MeshWidth = -1f, Fade;
            /// <summary>1 = 큰 테, 0 = 옅은 작은 테 (바뀔 때 부드럽게).</summary>
            public float Weight = 1f;
        }

        /// <summary>지금 테 (개발 메뉴 기록용): 붙은 대상 이름 · 반지름 · 옅음, 없으면 "없음".</summary>
        public string RingDebug
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                foreach (var r in _rings)
                {
                    if (!r.Shown || r.On == null)
                        continue;
                    if (sb.Length > 0)
                        sb.Append(" · ");
                    sb.Append($"{r.On.name} (반지름 {r.Radius:0.0}{(r.Faint ? " · 옅음" : "")} · 나타남 {r.Fade:0.00})");
                }
                return sb.Length > 0 ? sb.ToString() : "없음";
            }
        }

        /// <summary>대상 고르기 (0.2초마다 — 반격할 포탑 판정이 모듈 전체를 훑으므로 매 프레임 X) · 테마다 따라가기 · 돌기 · 숨쉬기.</summary>
        private void UpdateRing(float dt)
        {
            if (_viewCam == null)
                _viewCam = Camera.main;
            if (Time.unscaledTime >= _ringNextPick)
            {
                _ringNextPick = Time.unscaledTime + 0.2f;
                PickRings();
            }
            bool any = false;
            foreach (var r in _rings)
                any |= StepRing(r, dt);
            if (!any)
                return;
            _ringSpin = Mathf.Repeat(_ringSpin + _ringSpinDegrees * dt, 360f);
            float breath = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / Mathf.Max(0.2f, _ringBreathSeconds));
            foreach (var r in _rings)
            {
                if (!r.Shown || r.Renderer == null)
                    continue;
                // 숨쉬기 = 모든 테가 같은 박자, 옅은 테 = 큰 테 밝기의 45 % (2026-12-01 더 밝게: 바닥 0.4 → 0.6 · 전체 × RingBoost — 실드 돔 안에서도 보이게)
                float glow = Mathf.Lerp(0.6f, 1f, breath) * r.Fade * Mathf.Lerp(0.45f, 1f, r.Weight) * RingBoost;
                _ringBlock.SetColor(BaseColorId, new Color(_ringColor.r * glow, _ringColor.g * glow, _ringColor.b * glow, 1f));
                r.Renderer.SetPropertyBlock(_ringBlock);
                if (_viewCam != null)
                    PoseRing(r, _viewCam);
            }
        }

        /// <summary>
        /// 대상마다 테를 맞춤: ① 같은 대상에 이미 붙은 테는 그대로 (큰 테 ↔ 옅은 테만 바뀜) ② 남은 대상 = 대상을 잃은 (아직 보이는) 테가 미끄러져 옮겨 감 (1.3배 벌어졌다 조여 듦),
        /// 없으면 새 테 (1.8배에서 조여 듦) ③ 대상이 없어진 테 (꺾인 파츠 · 습격 끝 · 등급 전 · 반격할 포탑 없음) = 0.25초에 사라짐.
        /// </summary>
        private void PickRings()
        {
            RingTargetsFor(_station != null ? _station.Simulation : null, _ringWant);
            _ringAnchors.Clear();
            _ringAnchorFaint.Clear();
            foreach (var w in _ringWant)
            {
                var a = RingAnchor(w);
                if (a != null && !_ringAnchors.Contains(a))
                {
                    _ringAnchors.Add(a);
                    _ringAnchorFaint.Add(w.Faint);
                }
            }
            _ringUsed.Clear();
            for (int i = 0; i < _rings.Count; i++)
                _ringUsed.Add(false);
            _ringTaken.Clear();
            for (int i = 0; i < _ringAnchors.Count; i++)
            {
                int found = -1;
                for (int j = 0; j < _rings.Count && found < 0; j++)
                    if (!_ringUsed[j] && _rings[j].On != null && _rings[j].On == _ringAnchors[i])
                        found = j;
                if (found >= 0)
                {
                    _ringUsed[found] = true;
                    _rings[found].Faint = _ringAnchorFaint[i];
                }
                _ringTaken.Add(found >= 0);
            }
            for (int i = 0; i < _ringAnchors.Count; i++)
            {
                if (_ringTaken[i])
                    continue;
                int pick = -1;
                for (int j = 0; j < _rings.Count && pick < 0; j++) // 대상을 잃은 (보이는) 테부터 — 미끄러져 옮겨 감
                    if (!_ringUsed[j] && _rings[j].Shown)
                        pick = j;
                for (int j = 0; j < _rings.Count && pick < 0; j++) // 쉬는 테
                    if (!_ringUsed[j])
                        pick = j;
                if (pick < 0)
                {
                    _rings.Add(new RingVis());
                    _ringUsed.Add(false);
                    pick = _rings.Count - 1;
                }
                _ringUsed[pick] = true;
                Attach(_rings[pick], _ringAnchors[i], _ringAnchorFaint[i]);
            }
            for (int j = 0; j < _rings.Count; j++)
                if (!_ringUsed[j])
                    _rings[j].On = null;
        }

        private static void Attach(RingVis r, Transform anchor, bool faint)
        {
            bool glide = r.Shown && r.Fade > 0f;
            r.On = anchor;
            r.Faint = faint;
            r.Meshes.Clear();
            foreach (var m in anchor.GetComponentsInChildren<Renderer>())
                if (m is MeshRenderer || m is SkinnedMeshRenderer)
                    r.Meshes.Add(m);
            if (glide)
                r.Radius *= 1.3f; // 옮겨 갈 때 한 번 벌어졌다 조여 듦 (다시 겨눔 — 색 대신 움직임으로)
            else
                r.Shown = false; // 새로 나타남 (StepRing이 처음 자리 · 크기를 잡음)
        }

        /// <summary>테 하나 따라가기 (대상 가운데 · 크기 · 굵기) · 나타남 / 사라짐. 보이면 true.</summary>
        private bool StepRing(RingVis r, float dt)
        {
            if (r.On != null && TargetBounds(r, out var b) && EnsureRing(r))
            {
                float reach = b.extents.magnitude; // 대상을 감싸는 구
                float screen = ScreenUnit(_viewCam, b.center);
                // 조준점 (2026-12-01 사용자: "크기를 줄이더라도 조준점을 가져가야 하는 위치를 알려주는 느낌") = 대상 가운데에 작게 —
                // 대상을 다 감싸지 않음 (구의 RingReach배). 작은 파츠도 멀리서 보이게 화면 높이 반의 4.5 % · 옅은 테 3 % 아래로 안 작아짐
                float radius = Mathf.Max(reach * RingReach, screen * (r.Faint ? 0.03f : 0.045f));
                if (!r.Shown)
                {
                    r.Center = b.center;
                    r.Radius = radius * 1.8f; // 처음 = 크게 시작해 조여 듦
                    r.Reach = reach;
                    r.Fade = 0f;
                    r.Weight = r.Faint ? 0f : 1f;
                }
                r.Shown = true;
                float k = 1f - Mathf.Exp(-9f * dt);
                r.Center = Vector3.Lerp(r.Center, b.center, k);
                r.Radius = Mathf.Lerp(r.Radius, radius, k);
                r.Reach = Mathf.Lerp(r.Reach, reach, k);
                r.Fade = Mathf.MoveTowards(r.Fade, 1f, dt * 4f);
                r.Weight = Mathf.MoveTowards(r.Weight, r.Faint ? 0f : 1f, dt * 3f);
                // 굵기 (2026-12-01 더 굵게): 큰 테 = 반지름 14 % · 화면 높이 반 1.3 % 아래로 안 가늘어짐, 옅은 테 = 8 % · 0.7 % (가늘지만 가는 선 X)
                float width = Mathf.Lerp(Mathf.Max(r.Radius * 0.08f, screen * 0.007f), Mathf.Max(r.Radius * 0.14f, screen * 0.013f), r.Weight);
                float ratio = Mathf.Clamp(width / Mathf.Max(1e-3f, r.Radius), 0.03f, 0.35f);
                if (Mathf.Abs(ratio - r.MeshWidth) > 0.004f)
                    BuildRingMesh(r, ratio);
            }
            else if (r.Shown)
            {
                r.Fade = Mathf.MoveTowards(r.Fade, 0f, dt * 4f);
                if (r.Fade <= 0f)
                {
                    r.Shown = false;
                    r.On = null;
                }
            }
            return r.Shown;
        }

        /// <summary>테를 붙일 곳: 파츠면 그 파츠 (모델에 없으면 큰 테 = 함선 · 옅은 테 = 건너뜀), 아니면 함선 모델.</summary>
        private Transform RingAnchor(RingTarget want)
        {
            foreach (var s in _ships)
            {
                if (s.Index != want.Ship || s.Dead || s.Root == null)
                    continue;
                if (want.OnPart && s.Parts.TryGetValue(PartName(want.Part), out var part) && part != null)
                    return part;
                if (want.Faint)
                    return null;
                return s.Model != null ? s.Model : s.Root.transform;
            }
            return null;
        }

        /// <summary>대상 겉 (모델 메시만 — 연기 · 불 · 방패 거품 · 떨어져 나간 날개는 뺌).</summary>
        private static bool TargetBounds(RingVis r, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var m in r.Meshes)
            {
                if (m == null || !m.transform.IsChildOf(r.On))
                    continue;
                if (any)
                    bounds.Encapsulate(m.bounds);
                else
                {
                    bounds = m.bounds;
                    any = true;
                }
            }
            return any;
        }

        /// <summary>그 거리에서 화면 높이 반이 몇 단위인지 (원근 = 거리 × tan(시야각 / 2)).</summary>
        private static float ScreenUnit(Camera cam, Vector3 at)
        {
            if (cam == null)
                return 0f;
            if (cam.orthographic)
                return cam.orthographicSize;
            float d = Vector3.Dot(at - cam.transform.position, cam.transform.forward);
            return Mathf.Max(0f, d) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        }

        private bool EnsureRing(RingVis r)
        {
            if (r.Go != null)
                return true;
            var mat = _flashMaterial != null ? _flashMaterial : _trailMaterial; // 새 셰이더 · 재질 없음 (섬광 = URP 입자 Unlit 더하기)
            if (mat == null)
                return false;
            r.Go = new GameObject("RaidTargetRing");
            r.Go.transform.SetParent(transform, false);
            r.Mesh = new Mesh { name = "RaidTargetRing" };
            r.Mesh.MarkDynamic();
            r.Go.AddComponent<MeshFilter>().sharedMesh = r.Mesh;
            r.Renderer = r.Go.AddComponent<MeshRenderer>();
            r.Renderer.sharedMaterial = mat;
            r.Renderer.shadowCastingMode = ShadowCastingMode.Off;
            r.Renderer.receiveShadows = false;
            r.Renderer.lightProbeUsage = LightProbeUsage.Off;
            r.Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.Renderer.forceRenderingOff = true; // 바깥 궤도 카메라가 그릴 때만 켬 (HandleBeginCamera)
            r.MeshWidth = -1f;
            if (_ringBlock == null)
                _ringBlock = new MaterialPropertyBlock();
            return true;
        }

        /// <summary>
        /// 반지름 1 고리 (가운데 선 기준, 굵기 = ratio): 호 넷 + 틈 넷, 호 끝은 가늘고 옅게 (정점 알파) — 앞뒤 두 면 (재질이 뒷면을 버리므로 어느 쪽에서 봐도 보이게).
        /// </summary>
        private void BuildRingMesh(RingVis r, float ratio)
        {
            r.MeshWidth = ratio;
            _ringVerts.Clear();
            _ringColors.Clear();
            _ringUv.Clear();
            _ringTris.Clear();
            float half = ratio * 0.5f;
            float span = 360f / RingArcs - RingGapDegrees;
            for (int a = 0; a < RingArcs; a++)
            {
                float start = a * 360f / RingArcs + RingGapDegrees * 0.5f;
                int first = _ringVerts.Count;
                for (int i = 0; i <= RingSteps; i++)
                {
                    float u = (float)i / RingSteps;
                    float angle = (start + span * u) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    float taper = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) / 0.22f);
                    float w = half * Mathf.Lerp(0.35f, 1f, taper);
                    _ringVerts.Add(dir * (1f - w));
                    _ringVerts.Add(dir * (1f + w));
                    var c = new Color(1f, 1f, 1f, taper);
                    _ringColors.Add(c);
                    _ringColors.Add(c);
                    _ringUv.Add(new Vector2(u, 0f));
                    _ringUv.Add(new Vector2(u, 1f));
                }
                for (int i = 0; i < RingSteps; i++)
                {
                    int p = first + i * 2;
                    _ringTris.Add(p); _ringTris.Add(p + 1); _ringTris.Add(p + 2);
                    _ringTris.Add(p + 1); _ringTris.Add(p + 3); _ringTris.Add(p + 2);
                    _ringTris.Add(p); _ringTris.Add(p + 2); _ringTris.Add(p + 1);
                    _ringTris.Add(p + 1); _ringTris.Add(p + 2); _ringTris.Add(p + 3);
                }
            }
            // 조준 눈금 (2026-12-01): 호 가운데마다 안쪽으로 짧은 눈금 — 바깥 = 굵고 밝게, 안쪽 끝 = 가늘고 옅게 (가운데가 노릴 자리)
            for (int a = 0; a < RingArcs; a++)
            {
                float angle = (a * 360f / RingArcs + 180f / RingArcs) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                var side = new Vector3(-dir.y, dir.x, 0f);
                var outer = dir * (1f - half * 0.5f);
                var inner = dir * Mathf.Max(0.12f, 1f - half - RingTickLength);
                float wOut = half * 0.9f, wIn = half * 0.35f;
                int p = _ringVerts.Count;
                _ringVerts.Add(outer - side * wOut);
                _ringVerts.Add(outer + side * wOut);
                _ringVerts.Add(inner - side * wIn);
                _ringVerts.Add(inner + side * wIn);
                var cOut = new Color(1f, 1f, 1f, 1f);
                var cIn = new Color(1f, 1f, 1f, 0.55f);
                _ringColors.Add(cOut);
                _ringColors.Add(cOut);
                _ringColors.Add(cIn);
                _ringColors.Add(cIn);
                _ringUv.Add(new Vector2(0.5f, 0f));
                _ringUv.Add(new Vector2(0.5f, 1f));
                _ringUv.Add(new Vector2(0.5f, 0f));
                _ringUv.Add(new Vector2(0.5f, 1f));
                _ringTris.Add(p); _ringTris.Add(p + 1); _ringTris.Add(p + 2);
                _ringTris.Add(p + 1); _ringTris.Add(p + 3); _ringTris.Add(p + 2);
                _ringTris.Add(p); _ringTris.Add(p + 2); _ringTris.Add(p + 1);
                _ringTris.Add(p + 1); _ringTris.Add(p + 2); _ringTris.Add(p + 3);
            }
            r.Mesh.Clear();
            r.Mesh.SetVertices(_ringVerts);
            r.Mesh.SetColors(_ringColors);
            r.Mesh.SetUVs(0, _ringUv);
            r.Mesh.SetTriangles(_ringTris, 0);
            r.Mesh.RecalculateBounds();
        }

        /// <summary>
        /// 화면을 향하게 (카메라와 같은 회전 = 화면에서 늘 동그라미) + 틈이 돎 (모든 테가 같이). 대상 앞 (카메라 쪽 감싸는 구 겉)으로 당겨 선체에 가리지 않게 하고,
        /// 당긴 만큼 줄여 화면 크기는 그대로.
        /// </summary>
        private void PoseRing(RingVis r, Camera cam)
        {
            var eye = cam.transform.position;
            var to = eye - r.Center;
            float d = to.magnitude;
            float off = d > 1e-3f ? Mathf.Min(r.Reach, d * 0.5f) : 0f;
            float shrink = !cam.orthographic && d > 1e-3f ? (d - off) / d : 1f;
            var pos = d > 1e-3f ? r.Center + to * (off / d) : r.Center;
            r.Go.transform.SetPositionAndRotation(pos, cam.transform.rotation * Quaternion.Euler(0f, 0f, _ringSpin));
            r.Go.transform.localScale = Vector3.one * (r.Radius * shrink / Mathf.Max(1e-4f, transform.lossyScale.x));
        }

        /// <summary>바깥 궤도 카메라 (+ 편집기 씬 뷰)가 그릴 때만 테를 켬 — 창 너머 · 포수 의자 화면은 사람이 겨누는 곳이라 안 그림 (1인칭 화면엔 노림 글도 없음).</summary>
        private void HandleBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            bool mine = cam != null && (cam == _viewCam || cam.cameraType == CameraType.SceneView);
            foreach (var r in _rings)
            {
                if (r.Renderer == null)
                    continue;
                bool show = mine && r.Shown;
                if (show)
                    PoseRing(r, cam);
                r.Renderer.forceRenderingOff = !show;
            }
        }

        private void HandleEndCamera(ScriptableRenderContext context, Camera cam)
        {
            foreach (var r in _rings)
                if (r.Renderer != null)
                    r.Renderer.forceRenderingOff = true;
        }

        // ---------------- 포수 의자 (X1d) ----------------

        /// <summary>포수 의자가 겨눈 대상 (함선 하나 또는 기함 파츠).</summary>
        public struct AimTarget
        {
            public bool Valid;
            public RaidShip Ship;
            public int Index;
            public bool IsPart;
            public RaidPartKind Part;
            public Vector3 Point;
            public float Angle;
        }

        /// <summary>
        /// 시선 (바깥 좌표)에 가장 가까운 함선 · 기함 파츠: 각 = 시선과 대상 가운데 사이 − 대상이 화면에서 차지하는 반지름 (각), 허용 각 안에서 가장 작은 것.
        /// 기함은 살아 있는 파츠 (주포 · 방패 발생기 · 격납고 · 엔진)와 함교를 따로 겨눔.
        /// </summary>
        public AimTarget Aim(Vector3 origin, Vector3 dir, float toleranceDeg)
        {
            var best = new AimTarget { Angle = float.MaxValue };
            dir = dir.normalized;
            foreach (var s in _ships)
            {
                if (s.Dead || s.Root == null || !s.Ship.Alive)
                    continue;
                if (s.Ship.Class == RaidShipClass.Flagship && _raid.Detailed)
                {
                    foreach (RaidPartKind k in System.Enum.GetValues(typeof(RaidPartKind)))
                    {
                        if (k != RaidPartKind.Bridge && !_raid.PartAlive(k))
                            continue;
                        if (!s.Parts.TryGetValue(PartName(k), out var t) || t == null)
                            continue;
                        Consider(ref best, s, true, k, Bounds(t), origin, dir);
                    }
                    continue;
                }
                Consider(ref best, s, false, RaidPartKind.Bridge, Bounds(s.Root.transform), origin, dir);
            }
            best.Valid = best.Ship != null && best.Angle <= toleranceDeg;
            return best;
        }

        private static void Consider(ref AimTarget best, ShipVis s, bool part, RaidPartKind kind, Bounds b, Vector3 origin, Vector3 dir)
        {
            var to = b.center - origin;
            float dist = to.magnitude;
            if (dist < 1e-3f || Vector3.Dot(to, dir) <= 0f)
                return;
            float radius = Mathf.Atan2(b.extents.magnitude * 0.7f, dist) * Mathf.Rad2Deg;
            float angle = Mathf.Max(0f, Vector3.Angle(dir, to) - radius);
            // 같은 각이면 작은 대상 (파츠)을 먼저
            if (angle < best.Angle - 1e-3f || (Mathf.Abs(angle - best.Angle) < 1e-3f && part && !best.IsPart))
            {
                var ray = new Ray(origin, dir);
                var point = b.IntersectRay(ray, out float d) ? origin + dir * d : b.ClosestPoint(origin + dir * dist);
                best = new AimTarget { Ship = s.Ship, Index = s.Index, IsPart = part, Part = kind, Point = point, Angle = angle };
            }
        }

        private static Bounds Bounds(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0)
                return new Bounds(t.position, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs)
                if (r is MeshRenderer)
                    b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>포수 의자 발사 광선 (바깥 좌표) + 맞은 자리 불꽃.</summary>
        public void GunnerShot(Vector3 from, Vector3 to, bool hit)
        {
            float size = Mathf.Max(0.3f, _flagshipLength * 0.012f);
            StartCoroutine(Tracer(from, to, size));
            if (hit)
                Sparks(to, size * 2f, 18);
        }

        // ---------------- 효과 (운석 연출과 같은 재질 · 메시로 굽지 않음) ----------------

        private void Explode(Vector3 at, float scale)
        {
            StartCoroutine(Flash(at, scale));
            Sparks(at, scale, 28);
            Smoke(transform, transform.InverseTransformPoint(at), scale * 0.8f, burst: true);
        }

        private IEnumerator Flash(Vector3 at, float scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = _flashMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.55f, 0.2f);
            light.range = 6f * scale;
            var block = new MaterialPropertyBlock();
            float t = 0f;
            const float duration = 0.5f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = t / duration;
                go.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.6f, k) * scale;
                light.intensity = (1f - k) * 5f;
                block.SetColor(BaseColorId, new Color(2.5f, 1.2f, 0.4f, 1f) * (1f - k));
                r.SetPropertyBlock(block);
                yield return null;
            }
            Destroy(go);
        }

        private IEnumerator Tracer(Vector3 from, Vector3 to, float width)
        {
            var go = new GameObject("RaidTracer");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = _trailMaterial;
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            float t = 0f;
            const float duration = 0.35f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = t / duration;
                var head = Vector3.Lerp(from, to, Mathf.Min(1f, k * 1.6f));
                var tail = Vector3.Lerp(from, to, Mathf.Max(0f, k * 1.6f - 0.5f));
                lr.SetPosition(0, tail);
                lr.SetPosition(1, head);
                lr.startWidth = width * (1f - k);
                lr.endWidth = width * 1.6f * (1f - k);
                yield return null;
            }
            Destroy(go);
        }

        private void Sparks(Vector3 at, float scale, int count)
        {
            var go = new GameObject("RaidSparks");
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.2f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f * scale, 6f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f * scale, 0.2f * scale);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.35f), new Color(1f, 0.45f, 0.15f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count, (short)(count * 3 / 2)) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.1f * scale;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _sparkMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
        }

        /// <summary>계속 피어오르는 연기 (부모를 따라감, 원인 = 손상된 함선 · 파츠).</summary>
        private GameObject Smoke(Transform parent, Vector3 local, float scale, bool burst = false)
        {
            var go = new GameObject("RaidSmoke");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = !burst;
            main.duration = burst ? 0.6f : 5f;
            if (burst)
                main.stopAction = ParticleSystemStopAction.Destroy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f * scale, 0.8f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f * scale, 1.6f * scale);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.16f, 0.15f, 0.15f, 0.55f), new Color(0.3f, 0.28f, 0.27f, 0.4f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = burst ? 0f : 6f;
            if (burst)
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 8, 12) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f * scale;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _smokeMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return go;
        }

        /// <summary>계속 타는 불 (부모를 따라감).</summary>
        private GameObject Fire(Transform parent, Vector3 local, float scale)
        {
            var go = new GameObject("RaidFire");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f * scale, 1.4f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f * scale, 0.55f * scale);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.6f, 0.2f), new Color(1f, 0.35f, 0.08f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 30f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f * scale;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _sparkMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return go;
        }

        private GameObject ShieldBubble(Transform ship, float length)
        {
            if (_shieldMaterial == null)
                return null;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "RaidShield";
            go.transform.SetParent(ship, false);
            float s = 1f / Mathf.Max(1e-3f, ship.localScale.x);
            // 함선 비율 (폭 0.6 · 높이 0.4 · 길이 1) × 여유 — 엔진 · 주포 끝까지 덮게 (0.62 길이면 뒤쪽 엔진이 거품 밖으로 나왔음)
            go.transform.localScale = new Vector3(length * 0.78f, length * 0.55f, length * 1.2f) * s;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = _shieldMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private IEnumerator Pop(GameObject shield)
        {
            if (shield == null)
                yield break;
            var r = shield.GetComponent<Renderer>();
            var start = shield.transform.localScale;
            var block = new MaterialPropertyBlock();
            float t = 0f;
            while (shield != null && t < 0.6f)
            {
                t += Time.deltaTime;
                float k = t / 0.6f;
                shield.transform.localScale = start * (1f + 0.15f * k);
                block.SetColor(BaseColorId, new Color(1f, 1f, 1f, 1f - k));
                r.SetPropertyBlock(block);
                yield return null;
            }
            if (shield != null)
                Destroy(shield);
        }
    }
}
