using SpaceStation.Audio;
using SpaceStation.Building;
using TMPro;
using UnityEngine;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 항성 프리즘 체험 ① "빛 모아 해 밝히기" (사용자 결정 2026-12-05 — 정원 넷 끝 빛 장치를 차례로 켜면 십자 수정 팔로 빛이 모여 꼭대기 해가 타오름, 값 = <see cref="StellarPrism"/>):
    /// 정원 끝 마루의 수정 렌즈를 보고 F = 렌즈가 돌기 시작하고 렌즈 너비의 빛줄기 (<see cref="LightBeamFx"/>)가 그 쪽 십자 수정 팔 속까지 뻗음 → 그 팔이 환해짐.
    /// 넷이 다 켜지면 수정 구슬에서 관을 타고 빛이 해까지 오르고 (<see cref="StellarPrism.RiseTime"/>), 해가 눈부시게 타오름 (해 빛 · 블룸 · 연꽃 빛 꽃잎 막도 환해짐) →
    /// 천천히 사그라들고 렌즈가 쉬었다가 (<see cref="StellarPrism.LensRest"/>) 다시 켤 수 있음. 밝기 표시는 색이 아니라 빛줄기 · 돎 · 크기 · 글 (색약).
    /// 빛길 퍼즐을 다 풀면 <see cref="Celebrate"/>로 렌즈 없이 같은 해 타오름을 보여 줌. 방을 나가면 처음 모습으로. 위치는 템플릿 루트 (이 물체) 기준, 시간은 실제 시간.
    /// </summary>
    public sealed class InteriorPrismSunrise : InteriorRoomDisplay
    {
        private enum Show { Gather, Rise, Blaze, Fade, Rest }

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int LevelId = Shader.PropertyToID("_Level");
        private static readonly string[] GardenNames = { "앞 별꽃 밭", "오른쪽 미로", "뒤 숲", "왼쪽 물길 마을" };

        [SerializeField] private Transform[] _lenses;
        [Tooltip("렌즈마다 빛줄기 (렌즈 → 그 쪽 수정 팔 속, 빛줄기 하나씩)")]
        [SerializeField] private LightBeamFx[] _beams;
        [Tooltip("수정 구슬 위 → 해 밑 (관을 타고 오르는 빛)")]
        [SerializeField] private LightBeamFx _rise;
        [Tooltip("렌즈 순서 (앞 · 오른쪽 · 뒤 · 왼쪽)의 십자 수정 팔")]
        [SerializeField] private Renderer[] _arms;
        [SerializeField] private Renderer _crystal;
        [SerializeField] private Renderer _sun;
        [Tooltip("빛 꽃잎 (재질 1 = 성운 막)")]
        [SerializeField] private Renderer _petals;
        [SerializeField] private TMP_FontAsset _font;

        private readonly bool[] _lit = new bool[4];
        private readonly float[] _grow = new float[4];
        private readonly float[] _spin = new float[4];
        private readonly float[] _armGlow = new float[4];
        private Quaternion[] _lensRest;
        private Show _show = Show.Gather;
        private float _t;
        private float _rise01;
        private float _blaze;            // 0 ~ 1 해 타오름 세기
        private float _shown = -1f;
        private bool _fromPuzzle;
        private MaterialPropertyBlock _block;
        private Color _armBase, _sunBase, _petalBase, _crystalBase;
        private Transform _sunPivot;
        private Light _sunLight, _crystalLight;
        private Renderer[] _beamRenderers;
        private Renderer _riseRenderer;
        private InteriorHintLine _hint;
        private float _hintTimer;

        /// <summary>렌즈 k가 켜짐 (시험 · 연출 확인용).</summary>
        public bool Lit(int k) => _lit[k];
        public int LitCount
        {
            get
            {
                int n = 0;
                foreach (bool l in _lit)
                    n += l ? 1 : 0;
                return n;
            }
        }

        /// <summary>해가 타오르는 중 (관을 오르는 빛부터 사그라들 때까지).</summary>
        public bool Blazing => _show == Show.Rise || _show == Show.Blaze || _show == Show.Fade;

        public void Configure(Transform[] lenses, LightBeamFx[] beams, LightBeamFx rise, Renderer[] arms, Renderer crystal, Renderer sun, Renderer petals, TMP_FontAsset font)
        {
            _lenses = lenses;
            _beams = beams;
            _rise = rise;
            _arms = arms;
            _crystal = crystal;
            _sun = sun;
            _petals = petals;
            _font = font;
        }

        protected override void Refresh()
        {
        }

        private bool Stopped => Polled && !Active;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _lensRest = new Quaternion[_lenses != null ? _lenses.Length : 0];
            for (int k = 0; k < _lensRest.Length; k++)
            {
                if (_lenses[k] == null)
                    continue;
                _lensRest[k] = _lenses[k].localRotation;
                int lens = k;
                var use = _lenses[k].gameObject.AddComponent<InteriorInteractable>();
                use.Tap = true;
                use.Prompt = () => _lit[lens] ? $"빛이 모이는 중  <size=80%>({LitCount} / 4)</size>" : "수정 렌즈에 빛 모으기" + (LitCount > 0 ? $"  <size=80%>({LitCount} / 4)</size>" : "");
                use.Blocked = () => LensBlocked(lens);
                use.Completed = () => LightLens(lens);
            }
            _armBase = BaseEmission(_arms != null && _arms.Length > 0 ? _arms[0] : null, 0, new Color(0.12f, 0.16f, 0.22f));
            _crystalBase = BaseEmission(_crystal, 0, new Color(0.12f, 0.16f, 0.22f));
            _sunBase = BaseEmission(_sun, 0, new Color(3.4f, 2.4f, 1.1f)) * StellarPrism.SunGlow;
            _petalBase = BaseEmission(_petals, 1, new Color(0.1f, 0.076f, 0.25f));
            if (_sun != null)
            {
                // 해 메시는 템플릿 원점 기준 → 해 가운데 피벗 아래로 옮겨 그 자리에서 커지게
                _sunPivot = new GameObject("SunPivot").transform;
                _sunPivot.SetParent(transform, false);
                _sunPivot.localPosition = StellarPrism.Sun;
                _sun.transform.SetParent(_sunPivot, true);
                _sunLight = new GameObject("SunBlazeLight").AddComponent<Light>();
                _sunLight.transform.SetParent(_sunPivot, false);
                _sunLight.transform.localPosition = Vector3.down * (StellarPrism.SunRadius + 0.6f);
                _sunLight.type = LightType.Point;
                _sunLight.range = 30f;
                _sunLight.color = new Color(1f, 0.86f, 0.62f);
                _sunLight.shadows = LightShadows.None;
                _sunLight.intensity = 0f;
                _sunLight.enabled = false;
            }
            // 수정 구슬 금빛 빛 (타오를 때 정원 · 홀 지붕 · 빛 꽃잎을 비춤 — 땅에서는 해가 4층 하늘 천장에 가려 안 보여서, 2026-12-06 플레이 확인)
            _crystalLight = new GameObject("CrystalBlazeLight").AddComponent<Light>();
            _crystalLight.transform.SetParent(transform, false);
            _crystalLight.transform.localPosition = StellarPrism.CrystalTop + Vector3.down * 3f;
            _crystalLight.type = LightType.Point;
            _crystalLight.range = 34f;
            _crystalLight.color = new Color(1f, 0.84f, 0.6f);
            _crystalLight.shadows = LightShadows.None;
            _crystalLight.intensity = 0f;
            _crystalLight.enabled = false;
            _hint = new InteriorHintLine(transform, "PrismSunriseHint", _font);
        }

        private void OnEnable()
        {
            ResetAll();
        }

        private void OnDisable()
        {
            ResetAll();
            _hint?.Show(null);
        }

        private void OnDestroy() => _hint?.Destroy();

        private static Color BaseEmission(Renderer r, int index, Color fallback)
        {
            if (r == null)
                return fallback;
            var mats = r.sharedMaterials;
            if (index < mats.Length && mats[index] != null && mats[index].HasProperty(EmissionId))
                return mats[index].GetColor(EmissionId);
            return fallback;
        }

        private string LensBlocked(int k)
        {
            if (Stopped)
                return "모듈이 멈춰 빛이 모이지 않아요";
            if (_show == Show.Rest)
                return "렌즈가 쉬는 중 · 잠시 뒤 다시";
            if (_show != Show.Gather)
                return "해가 타오르는 중";
            return _lit[k] ? "이미 빛이 모이는 중" : null;
        }

        private void LightLens(int k)
        {
            if (LensBlocked(k) != null)
                return;
            _lit[k] = true;
            _grow[k] = 0f;
            if (_beams != null && k < _beams.Length && _beams[k] != null)
                _beams[k].gameObject.SetActive(true);
            AudioService.TryPlayAt(l => l.PrismBeam, transform.TransformPoint(StellarPrism.Lenses[k]));
            AudioService.TryPlayNote(l => l.AicoreSynapseNote, LitCount - 1);   // 켤수록 위로 (도 · 레 · 파 · 솔)
            if (LitCount < 4)
            {
                var left = new System.Text.StringBuilder();
                for (int i = 0; i < 4; i++)
                {
                    if (_lit[i])
                        continue;
                    if (left.Length > 0)
                        left.Append(" · ");
                    left.Append(GardenNames[i]);
                }
                Hint($"빛 모음 {LitCount} / 4  ·  남은 렌즈: {left}");
            }
        }

        /// <summary>빛길 퍼즐을 다 풂: 렌즈 없이 해 타오름 (렌즈를 모으는 중이 아닐 때만).</summary>
        public void Celebrate()
        {
            if (_show != Show.Gather || LitCount > 0 || Stopped)
                return;
            _fromPuzzle = true;
            StartRise();
        }

        private void StartRise()
        {
            _show = Show.Rise;
            _t = 0f;
            _rise01 = 0f;
            if (_rise != null)
                _rise.gameObject.SetActive(true);
            AudioService.TryPlay(l => l.AicoreCrystalSwell);
            Hint(_fromPuzzle ? "빛길이 이어져 해가 반짝입니다" : "네 빛이 모여 수정 관을 타고 해까지 올라갑니다!");
        }

        private void ResetAll()
        {
            for (int k = 0; k < 4; k++)
            {
                _lit[k] = false;
                _grow[k] = 0f;
                _spin[k] = 0f;
                _armGlow[k] = 0f;
                if (_beams != null && k < _beams.Length && _beams[k] != null)
                    _beams[k].gameObject.SetActive(false);
                if (_lenses != null && k < _lenses.Length && _lenses[k] != null && _lensRest != null && k < _lensRest.Length)
                    _lenses[k].localRotation = _lensRest[k];
            }
            if (_rise != null)
                _rise.gameObject.SetActive(false);
            _show = Show.Gather;
            _t = 0f;
            _rise01 = 0f;
            _blaze = 0f;
            _fromPuzzle = false;
            _shown = -1f;
            if (_block != null)
                ApplyGlow(true);
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _t += dt;
            for (int k = 0; k < 4; k++)
            {
                if (_lit[k])
                    _grow[k] = Mathf.MoveTowards(_grow[k], 1f, dt / StellarPrism.BeamGrow);
                // 렌즈: 켜지면 천천히 돌기 시작 (초당 70°까지), 꺼지면 멈춤
                float want = _lit[k] && _show != Show.Rest ? 70f : 0f;
                _spin[k] = Mathf.MoveTowards(_spin[k], want, dt * 50f);
                if (_lenses != null && k < _lenses.Length && _lenses[k] != null && _spin[k] > 0.01f)
                    _lenses[k].Rotate(0f, _spin[k] * dt, 0f, Space.Self);
            }
            switch (_show)
            {
                case Show.Gather:
                    if (LitCount == 4 && _grow[0] >= 1f && _grow[1] >= 1f && _grow[2] >= 1f && _grow[3] >= 1f)
                        StartRise();
                    break;
                case Show.Rise:
                    _rise01 = Mathf.Clamp01(_t / StellarPrism.RiseTime);
                    _blaze = Mathf.SmoothStep(0f, 0.25f, _rise01);
                    if (_rise01 >= 1f)
                    {
                        _show = Show.Blaze;
                        _t = 0f;
                        AudioService.TryPlay(l => l.DscWishSparkle);
                        Hint(_fromPuzzle ? "해가 반짝입니다!" : "해가 타오릅니다!  ·  씨방 속 승강기로 해 전망대에 오르면 가까이 보여요", 9f);
                    }
                    break;
                case Show.Blaze:
                    _blaze = Mathf.Min(1f, 0.25f + _t / 1.2f) * (0.93f + 0.07f * Mathf.Sin(_t * 1.7f));   // 천천히 숨 쉬듯
                    if (_t >= (_fromPuzzle ? StellarPrism.PuzzleBlazeTime : StellarPrism.BlazeTime))
                    {
                        _show = Show.Fade;
                        _t = 0f;
                        AudioService.TryPlay(l => l.AicoreCrystalFade);
                    }
                    break;
                case Show.Fade:
                {
                    float f = Mathf.Clamp01(_t / StellarPrism.FadeTime);
                    _blaze = 1f - Mathf.SmoothStep(0f, 1f, f);
                    for (int k = 0; k < 4; k++)
                        _grow[k] = _lit[k] ? 1f - f : 0f;
                    if (f >= 1f)
                    {
                        for (int k = 0; k < 4; k++)
                        {
                            _lit[k] = false;
                            _grow[k] = 0f;
                            if (_beams != null && k < _beams.Length && _beams[k] != null)
                                _beams[k].gameObject.SetActive(false);
                        }
                        if (_rise != null)
                            _rise.gameObject.SetActive(false);
                        _show = _fromPuzzle ? Show.Gather : Show.Rest;
                        _fromPuzzle = false;
                        _t = 0f;
                    }
                    break;
                }
                case Show.Rest:
                    if (_t >= StellarPrism.LensRest)
                    {
                        _show = Show.Gather;
                        _t = 0f;
                    }
                    break;
            }
            UpdateBeams();
            ApplyGlow(false);
            if (_hintTimer > 0f)
            {
                _hintTimer -= dt;
                if (_hintTimer <= 0f)
                    _hint.Show(null);
            }
        }

        private void Hint(string text, float seconds = 5f)
        {
            _hint.Show(text);
            _hintTimer = seconds;
        }

        // ---------------- 빛 ----------------

        private void UpdateBeams()
        {
            if (_beams != null)
            {
                for (int k = 0; k < _beams.Length && k < 4; k++)
                {
                    var b = _beams[k];
                    if (b == null || !b.gameObject.activeSelf)
                        continue;
                    var from = StellarPrism.Lenses[k];
                    var end = StellarPrism.BeamEnd(k);
                    float grow = _show == Show.Fade ? 1f : Mathf.SmoothStep(0f, 1f, _grow[k]);
                    if (b.SetEnd(0, Vector3.Lerp(from + (end - from).normalized * 0.4f, end, grow)))
                        SetLevel(ref _beamRenderers, k, b, _show == Show.Fade ? _grow[k] : Mathf.Lerp(0.35f, 1f, grow));
                }
            }
            if (_rise != null && _rise.gameObject.activeSelf)
            {
                var top = StellarPrism.Sun + Vector3.down * (StellarPrism.SunRadius - 0.4f);
                float r = _show == Show.Rise ? Mathf.SmoothStep(0f, 1f, _rise01) : 1f;
                if (_rise.SetEnd(0, Vector3.Lerp(StellarPrism.CrystalTop + Vector3.up * 0.6f, top, r)))
                {
                    if (_riseRenderer == null)
                        _riseRenderer = FindShafts(_rise);
                    SetLevel(_riseRenderer, _show == Show.Fade ? _blaze : 1f);
                }
            }
        }

        private void SetLevel(ref Renderer[] cache, int k, LightBeamFx beam, float level)
        {
            if (cache == null)
                cache = new Renderer[4];
            if (cache[k] == null)
                cache[k] = FindShafts(beam);
            SetLevel(cache[k], level);
        }

        private void SetLevel(Renderer r, float level)
        {
            if (r == null)
                return;
            r.GetPropertyBlock(_block);
            _block.SetFloat(LevelId, level);
            r.SetPropertyBlock(_block);
        }

        private static Renderer FindShafts(LightBeamFx beam)
        {
            var t = beam.transform.Find("LightShafts");
            return t != null ? t.GetComponent<Renderer>() : null;
        }

        /// <summary>팔 · 수정 · 해 · 빛 꽃잎 · 해 빛 (바뀐 만큼만).</summary>
        private void ApplyGlow(bool force)
        {
            float sum = _blaze;
            for (int k = 0; k < 4; k++)
            {
                _armGlow[k] = Mathf.Max(_grow[k], _blaze);
                sum += _armGlow[k];
            }
            if (!force && Mathf.Abs(sum - _shown) < 0.002f)
                return;
            _shown = sum;
            var warm = new Color(1.5f, 1.2f, 0.75f);
            if (_arms != null)
            {
                for (int k = 0; k < 4 && k < _arms.Length; k++)
                {
                    var r = _arms[k];
                    if (r == null)
                        continue;
                    _block.Clear();
                    _block.SetColor(EmissionId, Color.Lerp(_armBase, warm * (1f + _blaze), _armGlow[k]));
                    r.SetPropertyBlock(_block);
                }
            }
            if (_crystal != null)
            {
                _block.Clear();
                _block.SetColor(EmissionId, Color.Lerp(_crystalBase, warm * 0.9f, _blaze));
                _crystal.SetPropertyBlock(_block);
            }
            if (_sun != null)
            {
                _block.Clear();
                _block.SetColor(EmissionId, _sunBase * (1f + 0.6f * _blaze));   // 전망대 바로 위라 2.2배 · 1.9배는 화면이 하얗게 덮였음 (2026-12-06)
                _sun.SetPropertyBlock(_block);
                if (_sunPivot != null)
                    _sunPivot.localScale = Vector3.one * (1f + StellarPrism.SunBlazeGrow * _blaze);   // 해 위 끝이 탑 하늘 천장 51.95 바로 밑이라 크기는 조금만 — 밝기 · 해 빛 · 블룸으로 타오름
            }
            if (_sunLight != null)
            {
                _sunLight.enabled = _blaze > 0.01f;
                _sunLight.intensity = 1.5f * _blaze;   // 해 빛이 전망대 높이라 3은 승강기 유리가 하얗게 날아갔음 (2026-12-06 "전망대 해 밝기 조금 더 낮춰줘")
            }
            if (_crystalLight != null)
            {
                _crystalLight.enabled = _blaze > 0.01f;
                _crystalLight.intensity = 3f * _blaze;
            }
            if (_petals != null && _petals.sharedMaterials.Length > 1)
            {
                _block.Clear();
                _block.SetColor(EmissionId, _petalBase * (1f + 1.4f * _blaze));
                _petals.SetPropertyBlock(_block, 1);
            }
        }
    }
}
