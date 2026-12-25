using SpaceStation.Core;
using UnityEngine;

namespace SpaceStation.Building
{
    public enum ModuleDamageVisual
    {
        None,
        Damaged,
        Repairing,
    }

    /// <summary>연구 화면 ⑧ 가동 모습 (코어와 이어짐 · 비상 연결 유예 · 멈춤) — <see cref="ModuleView.PowerLookOf"/>.</summary>
    public enum ModulePowerLook
    {
        /// <summary>가동 (코어와 이어짐) — 평소 모습.</summary>
        On,
        /// <summary>코어와 끊겼지만 비상 연결로 가동 중 — 밝기가 깜빡임 (색은 그대로, 사용자 색약).</summary>
        EmergencyBlink,
        /// <summary>멈춤 (끊김 · 유예 끝) — 어둡게 + 발광 꺼짐 (지금 그대로).</summary>
        Off,
    }

    /// <summary>
    /// 모듈 오브젝트 하나의 표시 상태를 합쳐 MaterialPropertyBlock으로 적용한다 (5-4 "불빛으로 표현").
    /// - 비활성(코어와 분리): 어둡게 + 창문·띠 발광 꺼짐
    /// - 비상 연결 유예 (연구 화면 ⑧, 사용자 결정 2026-11-30): 가동 모습 그대로 + 몸체 · 발광 밝기가 천천히 깜빡임 (1초, 남은 10초 아래로 0.4초까지 빨라짐)
    /// - 파손: 붉은 틴트 + 발광이 불규칙하게 깜빡임
    /// - 수리 중: 하늘색 틴트가 천천히 맥동
    /// - 노후: 발광 약하게 + 설정(7-2)에 따라 갈색 틴트 또는 밝은 호박색 테두리
    /// - 선택: 효율 구간 색(7-1: 청록/노랑/빨강/빨강 깜빡임) 약한 틴트 + 가장자리 빛(SelectionRim 복제 렌더러)
    /// 기본 상태(활성 + 정상 + 비선택)에서는 블록을 비워 SRP Batcher 호환을 유지한다.
    /// 깜빡임·맥동이 필요한 상태에서만 매 프레임 갱신한다.
    /// </summary>
    public sealed class ModuleView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");

        [SerializeField, Range(0f, 1f)] private float _inactiveBrightness = 0.25f;
        [Tooltip("선택 시 틴트 비율 (가장자리 빛과 함께 쓰므로 약하게). 색은 효율 구간(EfficiencyBands)")]
        [SerializeField, Range(0f, 1f)] private float _highlightTintAmount = 0.18f;
        [Tooltip("파손(경고 톤) 틴트 색과 섞는 비율")]
        [SerializeField] private Color _damagedTint = new Color(1f, 0.3f, 0.15f, 1f);
        [SerializeField, Range(0f, 1f)] private float _damagedTintAmount = 0.5f;
        [SerializeField] private Color _repairingTint = new Color(0.3f, 0.8f, 1f, 1f);
        [SerializeField, Range(0f, 1f)] private float _repairingTintAmount = 0.45f;
        [Tooltip("노후(효율 저하) 틴트")]
        [SerializeField] private Color _wornTint = new Color(0.45f, 0.35f, 0.25f, 1f);
        [SerializeField, Range(0f, 1f)] private float _wornTintAmount = 0.5f;
        [SerializeField, Range(0f, 1f)] private float _wornEmission = 0.35f;

        /// <summary>연구 화면 ⑧ 비상 연결 깜빡임 한 주기 (초) — 남은 시간이 넉넉할 때 (사용자 결정 2026-11-30 "느리게, 예 1초").</summary>
        public const float EmergencySlowPeriod = 1f;
        /// <summary>남은 시간이 0에 닿을 때의 주기 (초) — 끝이 다가올수록 빨라짐.</summary>
        public const float EmergencyFastPeriod = 0.4f;
        /// <summary>이 남은 초부터 주기가 빨라지기 시작함.</summary>
        public const float EmergencyHurrySeconds = 10f;
        /// <summary>깜빡임이 가장 어두울 때의 밝기 배율 (몸체 색 · 발광 둘 다, 1 = 평소). 멈춤 (<see cref="_inactiveBrightness"/>)보다 밝게 — 가동 중임이 보이게.</summary>
        public const float EmergencyDimBrightness = 0.45f;

        private Renderer[] _renderers;
        private Renderer[] _slotRenderers; // 재질 슬롯마다 한 칸 (렌더러, 재질 인덱스)
        private int[] _slotIndices;
        private Color[] _baseColors;
        private Color[] _baseEmission;
        private MaterialPropertyBlock _propertyBlock;
        private bool _operational = true;
        private bool _highlighted;
        private ModuleDamageVisual _damage;
        private bool _worn;
        private Material _rimMaterial;
        private Material _wornRimMaterial;
        private bool _wornRimStyle;
        private System.Collections.Generic.List<GameObject> _rimCopies;
        private System.Collections.Generic.List<Renderer> _rimRenderers;
        private MaterialPropertyBlock _rimBlock;
        private EfficiencyBand _band = EfficiencyBand.Normal;
        private float _seed;
        private float _emergencyLeft;  // 연구 화면 ⑧ 비상 연결 남은 초 (0 = 유예 아님)
        private float _emergencyPhase; // 깜빡임 위상 0 ~ 1 (주기가 바뀌어도 끊기지 않게 쌓음)

        public ModuleInstance Module { get; private set; }
        /// <summary>코어와 연결되어 동작 중인지 (모듈 전용 연출이 읽음). 비상 연결 유예 중도 true.</summary>
        public bool Operational => _operational;
        public ModuleDamageVisual DamageVisual => _damage;
        /// <summary>연구 화면 ⑧ 비상 연결 유예 중이라 밝기가 깜빡이는지.</summary>
        public bool EmergencyBlinking => _operational && _emergencyLeft > 0f;
        /// <summary>지금 몸체 · 발광에 곱하는 비상 연결 밝기 (유예가 아니면 1).</summary>
        public float EmergencyBrightnessNow => EmergencyBlinking ? EmergencyBrightness(_emergencyPhase) : 1f;
        /// <summary>모듈 전용 순간 연출 (예: 실드가 운석을 빗겨냄).</summary>
        public event System.Action Impulse;

        public void PlayImpulse() => Impulse?.Invoke();

        private bool Animating => _damage != ModuleDamageVisual.None || (_highlighted && _band == EfficiencyBand.Critical) || EmergencyBlinking || SupportBlinking;

        // ---------------- 받침 미리보기 (2026-12-06 4번 검증 뒤 사용자 고른 X1) ----------------

        private bool _supportPreview;

        /// <summary>고른 모듈이 부서지면 코어와 끊길 모듈 — 옅은 흰 테두리가 천천히 깜빡임 (선택 테두리는 멈춰 있음 · 노후는 호박색 — 색이 아니라 깜빡임 · 밝기로 구분).</summary>
        private bool SupportBlinking => _supportPreview && !_highlighted;

        /// <summary>받침 미리보기 테두리 색 (알파가 깜빡임).</summary>
        private static readonly Color SupportRim = new Color(2.1f, 2.2f, 2.4f, 1f); // 선택 테두리 (EfficiencyBands.NormalRim 0.6 · 1.9 · 2.4)와 같은 HDR 밝기 · 흰빛

        /// <summary>받침 미리보기 켜고 끔 (선택 컨트롤러가 고른 모듈이 바뀔 때).</summary>
        public void SetSupportPreview(bool on)
        {
            if (_supportPreview == on)
                return;
            _supportPreview = on;
            RefreshRim();
            Apply(Time.time);
        }

        // ---------------- 연구 화면 ⑧ 비상 연결 (순수 판정 — EditMode 시험이 읽음) ----------------

        /// <summary>
        /// 시뮬레이션 상태 → 가동 모습: 가동 안 함 (<see cref="SpaceStation.Simulation.StationSimulation.IsRunning"/> = false) = 멈춤,
        /// 끊겼지만 유예 중 (<see cref="SpaceStation.Simulation.StationSimulation.InDisconnectGrace"/>) = 밝기 깜빡임, 나머지 = 평소. 비상 연결이 없으면 지금처럼 On / Off 둘뿐.
        /// </summary>
        public static ModulePowerLook PowerLookOf(SpaceStation.Simulation.StationSimulation sim, ModuleInstance module)
        {
            if (sim == null || module == null || !sim.IsRunning(module) || sim.IsPowerShed(module)) // 연구 화면 ⑩-4 전력 배분으로 꺼짐 = 멈춤과 같은 모습 (정보 창 글로 구분)
                return ModulePowerLook.Off;
            return sim.InDisconnectGrace(module) ? ModulePowerLook.EmergencyBlink : ModulePowerLook.On;
        }

        /// <summary>깜빡임 한 주기 (초): 남은 시간이 <see cref="EmergencyHurrySeconds"/> 이상이면 1초, 그 아래로 줄수록 0.4초까지 빨라짐.</summary>
        public static float EmergencyPeriod(float secondsLeft)
            => Mathf.Lerp(EmergencyFastPeriod, EmergencySlowPeriod, Mathf.InverseLerp(0f, EmergencyHurrySeconds, secondsLeft));

        /// <summary>위상 (0 ~ 1) → 밝기 배율: 0 = 평소 밝기 1, 0.5 = 가장 어두움 (<see cref="EmergencyDimBrightness"/>), 부드럽게 오르내림.</summary>
        public static float EmergencyBrightness(float phase)
            => Mathf.Lerp(EmergencyDimBrightness, 1f, 0.5f + 0.5f * Mathf.Cos(Mathf.Repeat(phase, 1f) * 2f * Mathf.PI));

        /// <param name="wornRimMaterial">7-2 노후 테두리 재질 (모든 모듈 공용, null이면 테두리 방식 없음)</param>
        public void Initialize(ModuleInstance module, Material rimMaterial = null, Material wornRimMaterial = null, bool wornRimStyle = false)
        {
            Module = module;
            _rimMaterial = rimMaterial;
            _wornRimMaterial = wornRimMaterial;
            _wornRimStyle = wornRimStyle;
            _seed = Random.value * 100f;
            _propertyBlock = new MaterialPropertyBlock();
            _renderers = GetComponentsInChildren<Renderer>();
            // 재질 슬롯 단위로 색을 기억한다 (모델 한 메시에 Hull/Accent 등 여러 재질이 있을 때 슬롯마다 다른 색 유지)
            var slotRenderers = new System.Collections.Generic.List<Renderer>();
            var slotIndices = new System.Collections.Generic.List<int>();
            var baseColors = new System.Collections.Generic.List<Color>();
            var baseEmission = new System.Collections.Generic.List<Color>();
            foreach (var r in _renderers)
            {
                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    slotRenderers.Add(r);
                    slotIndices.Add(m);
                    baseColors.Add(mat != null && mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.white);
                    baseEmission.Add(mat != null && mat.HasProperty(EmissionColorId) && mat.IsKeywordEnabled("_EMISSION")
                        ? mat.GetColor(EmissionColorId) : Color.black);
                }
            }
            _slotRenderers = slotRenderers.ToArray();
            _slotIndices = slotIndices.ToArray();
            _baseColors = baseColors.ToArray();
            _baseEmission = baseEmission.ToArray();
            Apply(0f);
        }

        /// <summary>코어와 연결되어 동작 중인지. false면 어둡게 + 불이 꺼진다.</summary>
        public void SetOperational(bool operational)
        {
            if (_operational == operational)
                return;
            _operational = operational;
            Apply(Time.time);
        }

        /// <summary>
        /// 연구 화면 ⑧ 비상 연결 남은 초 (0 = 유예 아님 → 깜빡임 끝). <see cref="StationController"/>가 유예 중인 모듈만 프레임마다 넘김.
        /// 유예가 시작 · 끝날 때만 블록을 다시 칠함 (그 사이 깜빡임은 <see cref="Update"/>).
        /// </summary>
        public void SetEmergencyLink(float secondsLeft)
        {
            secondsLeft = secondsLeft > 0f ? secondsLeft : 0f;
            bool was = _emergencyLeft > 0f;
            _emergencyLeft = secondsLeft;
            if (was == secondsLeft > 0f)
                return;
            _emergencyPhase = 0f; // 시작 = 평소 밝기에서
            Apply(Time.time);
        }

        public void SetHighlighted(bool highlighted)
        {
            if (_highlighted == highlighted)
                return;
            _highlighted = highlighted;
            RefreshRim();
            Apply(Time.time);
        }

        /// <summary>7-2: 노후 표시 방식 (true = 밝은 테두리, false = 갈색 틴트). 설정이 바뀌면 StationController가 모든 뷰에 알린다.</summary>
        public void SetWornRimStyle(bool rim)
        {
            if (_wornRimStyle == rim)
                return;
            _wornRimStyle = rim;
            RefreshRim();
            Apply(Time.time);
        }

        /// <summary>7-1: 선택 테두리·틴트 색을 정하는 효율 구간 (선택 컨트롤러가 갱신).</summary>
        public void SetEfficiencyBand(EfficiencyBand band)
        {
            if (_band == band)
                return;
            _band = band;
            Apply(Time.time);
        }

        public void SetDamageVisual(ModuleDamageVisual damage)
        {
            if (_damage == damage)
                return;
            _damage = damage;
            Apply(Time.time);
        }

        /// <summary>내구도가 낮아 효율이 떨어진 상태 (4-3).</summary>
        public void SetWorn(bool worn)
        {
            if (_worn == worn)
                return;
            _worn = worn;
            RefreshRim();
            Apply(Time.time);
        }

        private void Update()
        {
            if (EmergencyBlinking)
                _emergencyPhase = Mathf.Repeat(_emergencyPhase + Time.deltaTime / EmergencyPeriod(_emergencyLeft), 1f);
            if (Animating)
                Apply(Time.time);
        }

        private void Apply(float time)
        {
            if (_slotRenderers == null)
                return;

            ApplyRimColor(time);
            bool normal = _operational && !_highlighted && _damage == ModuleDamageVisual.None && !_worn && !EmergencyBlinking;
            float emissionScale = EmissionScale(time);
            float emergency = EmergencyBrightnessNow; // 연구 화면 ⑧ 비상 연결: 몸체 · 발광 밝기만 (색 그대로)
            for (int i = 0; i < _slotRenderers.Length; i++)
            {
                if (normal)
                {
                    _slotRenderers[i].SetPropertyBlock(null, _slotIndices[i]);
                    continue;
                }

                Color color = _baseColors[i];
                if (_damage == ModuleDamageVisual.Damaged)
                    color = Color.Lerp(color, _damagedTint, _damagedTintAmount);
                else if (_damage == ModuleDamageVisual.Repairing)
                    color = Color.Lerp(color, _repairingTint, _repairingTintAmount * (0.6f + 0.4f * Mathf.Sin(time * 3f)));
                else if (_worn && !_wornRimStyle) // 테두리 방식이면 원래 색 유지 (발광만 약하게)
                    color = Color.Lerp(color, _wornTint, _wornTintAmount);
                if (_highlighted)
                    color = Color.Lerp(color, EfficiencyBands.Tint(_band), _highlightTintAmount);
                color.a = _baseColors[i].a; // 반투명 재질(온실 유리)은 상태 색이 바뀌어도 투명도 유지
                if (!_operational)
                    color = new Color(color.r * _inactiveBrightness, color.g * _inactiveBrightness, color.b * _inactiveBrightness, color.a);
                else if (emergency < 1f)
                    color = new Color(color.r * emergency, color.g * emergency, color.b * emergency, color.a);

                _propertyBlock.Clear();
                _propertyBlock.SetColor(BaseColorId, color);
                if (_baseEmission[i].maxColorComponent > 0f)
                    _propertyBlock.SetColor(EmissionColorId, _baseEmission[i] * (emissionScale * emergency));
                _slotRenderers[i].SetPropertyBlock(_propertyBlock, _slotIndices[i]);
            }
        }

        /// <summary>창문·띠 발광 배율. 비활성 0, 파손은 불규칙 깜빡임, 노후는 약하게.</summary>
        private float EmissionScale(float time)
        {
            if (!_operational)
                return 0f;
            if (_damage == ModuleDamageVisual.Damaged)
            {
                // 짧게 꺼졌다 켜지는 불규칙 깜빡임
                float n = Mathf.PerlinNoise(time * 7f, _seed);
                return n > 0.55f ? 0.08f : 0.6f + 0.4f * n;
            }
            if (_damage == ModuleDamageVisual.Repairing)
                return 0.5f;
            return _worn ? _wornEmission : 1f;
        }

        /// <summary>
        /// 가장자리 빛: 각 메시를 SelectionRim 셰이더 재질로 한 번 더 그리는 복제본을 처음 필요할 때 만든다.
        /// 선택 중이면 선택 재질(효율 구간 색 MPB), 아니고 노후 + 테두리 방식이면 공용 노후 재질(MPB 없음 → 노후 모듈이 많아도 배처 유지).
        /// 복제본은 원본 렌더러의 자식이라 회전하는 부품(태양광 패널 등)도 따라간다. 상태 틴트 대상(_renderers)에는 포함되지 않는다.
        /// </summary>
        private void RefreshRim()
        {
            var material = _highlighted || _supportPreview ? _rimMaterial
                : _worn && _wornRimStyle ? _wornRimMaterial
                : null;
            if (material != null)
                EnsureRimCopies();
            if (_rimCopies == null)
                return;
            bool visible = material != null;
            for (int i = 0; i < _rimCopies.Count; i++)
            {
                var copy = _rimCopies[i];
                if (copy == null)
                    continue;
                if (visible)
                {
                    var rr = _rimRenderers[i];
                    if (rr.sharedMaterial != material)
                    {
                        var mats = rr.sharedMaterials;
                        for (int m = 0; m < mats.Length; m++)
                            mats[m] = material;
                        rr.sharedMaterials = mats;
                    }
                    if (!_highlighted && !_supportPreview)
                        rr.SetPropertyBlock(null); // 노후 테두리: 재질 색 그대로
                }
                copy.SetActive(visible);
            }
            ApplyRimColor(Time.time);
        }

        private void EnsureRimCopies()
        {
            if (_rimCopies != null || _rimMaterial == null || _renderers == null)
                return;
            _rimCopies = new System.Collections.Generic.List<GameObject>();
            _rimRenderers = new System.Collections.Generic.List<Renderer>();
            foreach (var r in _renderers)
            {
                var filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null)
                    continue;
                var copy = new GameObject(r.name + "_Rim");
                copy.transform.SetParent(r.transform, false); // 원본의 위치·회전·스케일을 그대로 따름
                copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var rr = copy.AddComponent<MeshRenderer>();
                var mats = new Material[filter.sharedMesh.subMeshCount];
                for (int m = 0; m < mats.Length; m++)
                    mats[m] = _rimMaterial;
                rr.sharedMaterials = mats;
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rr.receiveShadows = false;
                copy.SetActive(false);
                _rimCopies.Add(copy);
                _rimRenderers.Add(rr);
            }
        }

        /// <summary>가장자리 빛 색 = 효율 구간 색 (Critical은 깜빡임). 선택된 모듈 하나만 블록을 쓰므로 배처 영향 없음.</summary>
        private void ApplyRimColor(float time)
        {
            if ((!_highlighted && !_supportPreview) || _rimRenderers == null)
                return;
            _rimBlock ??= new MaterialPropertyBlock();
            _rimBlock.Clear();
            if (_highlighted)
                _rimBlock.SetColor(RimColorId, EfficiencyBands.Rim(_band, time));
            else
            {
                float k = 0.2f + 0.5f * (0.5f + 0.5f * Mathf.Sin(time * 4f)); // 받침 미리보기: 약 1.6초 주기로 밝기가 오르내림 (가장 밝을 때 선택 테두리의 70% — 100%면 모듈이 하얗게 덮였음)
                _rimBlock.SetColor(RimColorId, new Color(SupportRim.r * k, SupportRim.g * k, SupportRim.b * k, 1f));
            }
            foreach (var r in _rimRenderers)
            {
                if (r != null)
                    r.SetPropertyBlock(_rimBlock);
            }
        }
    }
}
