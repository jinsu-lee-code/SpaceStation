using System.Collections.Generic;
using SpaceStation.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ② 후속 (사용자 결정 2026-11-29, docs/DESIGN_research_screen.md 1-3 "이동 중에만 가까운 별 입자 한 겹"):
    /// 이웃으로 돌 때만 작은 별 점 한 겹이 누른 쪽 반대로 하늘보다 빠르게 스쳐 감 (시차 = 이동감).
    /// - 자리: 우주 배경 (<see cref="ResearchSkyBackdrop"/>) 바로 앞 RawImage 한 장 (글 · 탭보다 뒤), 클릭을 받지 않음
    /// - 가벼움: 코드로 한 번 그린 투명 별 텍스처 (반복) 를 uvRect로 미끄러뜨림 — 입자 시스템 · 카메라 없음
    /// - 밝기: 회전 진행 (smoothstep 뒤) e에 대해 <see cref="MaxAlpha"/> × sin(π e) = 0 → 최대 → 0 (가장 빠른 가운데에서 가장 밝음), 돌지 않으면 꺼짐
    /// - 이동: 한 번 도는 동안 하늘 가운데가 움직이는 거리 (90°)의 <see cref="Parallax"/>배, 진행 e를 따라
    /// - 별: 듬성듬성 (텍스처 한 장 512 텍셀에 <see cref="StarsPerTile"/>개 · 서로 <see cref="MinSpacing"/> 텍셀 넘게, 화면 전체 약 60개), 크기 · 밝기 섞음,
    ///   움직이는 쪽으로 <see cref="Streak"/>배 늘인 부드러운 점 (움직임 번짐) — 작은 점이 빽빽한 무늬 금지 (환공포, 사용자)
    /// - 방향: 화면 기준 누른 쪽 반대로만 (극에서 굴림이 함께 있는 회전도 굴림은 따르지 않음)
    /// 공통 코드 (main).
    /// </summary>
    public sealed class ResearchTurnStars
    {
        public const int TextureSize = 512;
        public const int StarsPerTile = 12;
        /// <summary>별끼리 가장 가까운 거리 (텍셀, 이어 붙인 텍스처 경계를 넘어서도).</summary>
        public const float MinSpacing = 90f;
        /// <summary>텍셀 하나 = 캔버스 1.25 (1920 × 1080 기준 화면에 텍스처 약 3 × 1.7장).</summary>
        public const float TexelSize = 1.25f;
        public const float MaxAlpha = 0.6f;
        /// <summary>하늘보다 빠르게 (하늘 가운데 이동 거리의 배수).</summary>
        public const float Parallax = 1.4f;
        /// <summary>움직이는 쪽으로 늘인 배수 (움직임 번짐).</summary>
        public const float Streak = 2.4f;
        private const int Seed = 1129;

        private static Texture2D _alongX, _alongY;

        private readonly RawImage _image;
        private Vector2 _offset;   // uvRect 시작점 (0 ~ 1로 감음, 회전이 끝난 자리에서 다음 회전이 이어짐)
        private Vector2 _from;     // 이번 회전을 시작할 때의 _offset
        private ResearchScreenSide _side;

        private ResearchTurnStars(RawImage image)
        {
            _image = image;
        }

        /// <summary>parent 아래 맨 끝에 별 한 겹을 만듦 (하늘 바로 다음에 부를 것 = 하늘 앞 · 글 뒤).</summary>
        public static ResearchTurnStars Create(RectTransform parent)
        {
            var rt = HoloUi.Rect("TurnStars", parent);
            HoloUi.Stretch(rt);
            var image = rt.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.color = new Color(HudTheme.HoloBright.r, HudTheme.HoloBright.g, HudTheme.HoloBright.b, 0f);
            image.enabled = false;
            Texture(vertical: false); // 텍스처 둘은 화면을 만들 때 미리 (첫 회전 도중에 그리느라 끊기지 않게)
            Texture(vertical: true);
            return new ResearchTurnStars(image);
        }

        /// <summary>한 칸 돌기 시작 (<see cref="ResearchScreenTurn.Started"/>).</summary>
        public void Begin(ResearchScreenSide side)
        {
            _side = side;
            _from = _offset;
            _image.texture = Texture(vertical: side == ResearchScreenSide.Up || side == ResearchScreenSide.Down);
        }

        /// <summary>프레임마다 (회전을 넘긴 뒤): 돌고 있으면 밝기 · 자리, 아니면 끔.</summary>
        /// <param name="canvasSize">연구 화면 크기 (캔버스 단위)</param>
        public void Apply(ResearchScreenTurn turn, Vector2 canvasSize)
        {
            if (turn == null || !turn.Turning || _image.texture == null || canvasSize.x < 1f || canvasSize.y < 1f)
            {
                Hide();
                return;
            }
            float e = turn.Eased;
            float tile = TexelSize * TextureSize;
            float travel = Travel(canvasSize.y, ResearchSkyBackdrop.FieldOfView) / tile;
            var o = _from - ScreenFlow(_side) * (travel * e); // 그림이 ScreenFlow 쪽으로 가려면 uv 시작점은 반대로
            _offset = new Vector2(Mathf.Repeat(o.x, 1f), Mathf.Repeat(o.y, 1f));
            _image.uvRect = new Rect(_offset.x, _offset.y, canvasSize.x / tile, canvasSize.y / tile);
            var c = HudTheme.HoloBright;
            _image.color = new Color(c.r, c.g, c.b, Envelope(e));
            if (!_image.enabled)
                _image.enabled = true;
        }

        public void Hide()
        {
            if (_image.enabled)
                _image.enabled = false;
        }

        // ---------------- 순수 함수 (시험: ResearchScreenTests) ----------------

        /// <summary>밝기: 진행 (smoothstep 뒤) 0 → 최대 → 0.</summary>
        public static float Envelope(float eased) => MaxAlpha * Mathf.Sin(Mathf.PI * Mathf.Clamp01(eased));

        /// <summary>화면에서 별이 흐르는 쪽 = 누른 쪽 반대 (오른쪽 이웃 = 왼쪽으로, 위 이웃 = 아래로).</summary>
        public static Vector2 ScreenFlow(ResearchScreenSide side) => -(Vector2)ResearchScreenRotation.SideVector(side);

        /// <summary>한 번 도는 동안 별이 가는 거리 (캔버스 단위) = 하늘 가운데가 90° 도는 거리 × <see cref="Parallax"/>.</summary>
        public static float Travel(float canvasHeight, float fovDegrees)
        {
            float pixelsPerRadian = canvasHeight * 0.5f / Mathf.Tan(Mathf.Clamp(fovDegrees, 1f, 179f) * 0.5f * Mathf.Deg2Rad);
            return Parallax * (Mathf.PI * 0.5f) * pixelsPerRadian;
        }

        /// <summary>
        /// 텍스처 한 장의 별 (x · y = 가운데 텍셀, z = 반지름 텍셀, w = 밝기 0 ~ 1). 같은 seed = 같은 별.
        /// 서로 <see cref="MinSpacing"/> 넘게 (텍스처가 이어 붙는 경계 너머까지 셈), 크기 셋 (작음 70 % · 중간 23 % · 큼 7 %) · 밝기 섞음.
        /// </summary>
        public static List<Vector4> StarField(int seed)
        {
            var rng = new System.Random(seed);
            var stars = new List<Vector4>(StarsPerTile);
            for (int tries = 0; stars.Count < StarsPerTile && tries < 4000; tries++)
            {
                var p = new Vector2((float)rng.NextDouble() * TextureSize, (float)rng.NextDouble() * TextureSize);
                bool near = false;
                foreach (var s in stars)
                {
                    if (WrappedDistance(p, new Vector2(s.x, s.y)) < MinSpacing)
                    {
                        near = true;
                        break;
                    }
                }
                if (near)
                    continue;
                double kind = rng.NextDouble();
                float k = (float)rng.NextDouble();
                float radius, bright;
                if (kind < 0.7)
                {
                    radius = Mathf.Lerp(0.9f, 1.3f, k);
                    bright = Mathf.Lerp(0.35f, 0.7f, (float)rng.NextDouble());
                }
                else if (kind < 0.93)
                {
                    radius = Mathf.Lerp(1.4f, 1.8f, k);
                    bright = Mathf.Lerp(0.55f, 0.9f, (float)rng.NextDouble());
                }
                else
                {
                    radius = Mathf.Lerp(2f, 2.4f, k);
                    bright = Mathf.Lerp(0.8f, 1f, (float)rng.NextDouble());
                }
                stars.Add(new Vector4(p.x, p.y, radius, bright));
            }
            return stars;
        }

        /// <summary>이어 붙인 텍스처 위 두 점의 거리 (경계를 넘는 쪽이 가까우면 그쪽).</summary>
        public static float WrappedDistance(Vector2 a, Vector2 b)
        {
            float dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
            dx = Mathf.Min(dx, TextureSize - dx);
            dy = Mathf.Min(dy, TextureSize - dy);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // ---------------- 텍스처 ----------------

        /// <summary>움직이는 쪽으로 늘인 별 텍스처 (좌우 회전 = 가로로 · 위아래 = 세로로, 처음 쓸 때 한 번 그림). 흰색 · 알파만 (색은 RawImage).</summary>
        private static Texture2D Texture(bool vertical)
        {
            if (vertical)
                return _alongY != null ? _alongY : (_alongY = Build(true));
            return _alongX != null ? _alongX : (_alongX = Build(false));
        }

        private static Texture2D Build(bool vertical)
        {
            const int n = TextureSize;
            var alpha = new float[n * n];
            foreach (var s in StarField(Seed))
            {
                float rx = s.z * (vertical ? 1f : Streak), ry = s.z * (vertical ? Streak : 1f);
                int ex = Mathf.CeilToInt(rx * 1.7f), ey = Mathf.CeilToInt(ry * 1.7f); // exp(-2 d²)가 거의 0이 되는 곳까지
                int cx = Mathf.FloorToInt(s.x), cy = Mathf.FloorToInt(s.y);
                for (int dy = -ey; dy <= ey; dy++)
                {
                    for (int dx = -ex; dx <= ex; dx++)
                    {
                        float px = cx + dx + 0.5f - s.x, py = cy + dy + 0.5f - s.y;
                        float d2 = px * px / (rx * rx) + py * py / (ry * ry);
                        float a = s.w * Mathf.Exp(-2f * d2); // 부드러운 점 (가운데 진하고 가장자리로 사라짐)
                        if (a < 0.004f)
                            continue;
                        int x = ((cx + dx) % n + n) % n, y = ((cy + dy) % n + n) % n; // 이어 붙는 경계 너머는 반대편에
                        int i = y * n + x;
                        if (a > alpha[i])
                            alpha[i] = a;
                    }
                }
            }
            var pixels = new Color32[alpha.Length];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha[i]) * 255f));
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = vertical ? "ResearchTurnStarsY" : "ResearchTurnStarsX",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
