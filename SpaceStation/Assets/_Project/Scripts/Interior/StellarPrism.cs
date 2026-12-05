using UnityEngine;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 지구급 상징 모듈 항성 프리즘 내부 값 "빛 꽃잎 연꽃" (타이쿤판 전용 — Blender BlenderWork/Symbol/sp4_builder.py와 같은 값, 원점 = 칸 (0,0,0) 가운데 · 칸 8 m,
    /// 모듈 가운데 (16, 16), 칸 = 1 ~ 3층 5 × 5 + 4층 십자 + 5 ~ 7층 기둥 = 83칸 — 외형 × 8, 높이 = 외형 y × 8 + 0.78).
    /// 잔디 둘레 + 은하수 연못 (연꽃 배 길 r 14) · 연못 위로 솟은 연꽃 홀 (북 · 씨방 속 둥근 방 = 빛길 퍼즐 · 승강기 아래 정류장) · 대각 다리 넷 ·
    /// 정원 꽃잎 넷 (앞 = 항성 발전망 별꽃 밭 · 오른쪽 = AI 중추 미로 · 뒤 = 바이오스피어 숲 · 왼쪽 = 궤도 도시) 끝마다 빛 장치 마루 ·
    /// 빛 꽃잎 (은빛 테 + 성운 막, 사용자 2026-12-05) · 프리즘 수정 = 승강기 수정 관 · 십자 수정 팔 · 무지개 고리 · 43 m 유리 꽃잎 전망대 · 해.
    /// 사용자 결정 (2026-12-05): 체험 = 빛 모아 해 밝히기 · 해 전망대 승강기 · 연꽃 배 뱃놀이, 미니게임 = 프리즘 빛길 퍼즐 · 연꽃 배 경주.
    /// 각은 x-z 평면 수학 각 (0° = +x, 90° = +z), yaw는 Unity (0° = +z, 90° = +x).
    /// </summary>
    public static class StellarPrism
    {
        public const float Floor = -1.3f;
        /// <summary>홀 바닥 (외형 1.53 + 0.42 — 정원 꽃잎 밑동 윗면과 같은 높이) · 해 전망대 바닥 · 연못 수면 · 판석 길 윗면.</summary>
        public const float HallY = 1.95f, DeckY = 43.08f, WaterY = Floor - 0.35f, PathTop = Floor + 0.025f;
        public static readonly Vector3 Center = new Vector3(16f, 0f, 16f);

        // ---------------- 연결점 ----------------
        /// <summary>스폰 = 앞 가운데 문 안 판석 고리 길 (연못 · 연꽃 · 수정 기둥을 봄).</summary>
        public static readonly Vector3 Spawn = new Vector3(16f, PathTop, -3.25f);
        public const float SpawnYaw = 0f;
        public const float DoorDepth = 3.9f;
        /// <summary>옆 문 스물 = 1층 둘레 모든 면 (체크리스트 258).</summary>
        public static readonly (Vector3Int Cell, Vector3Int Direction)[] Doors = BuildDoors();

        private static (Vector3Int, Vector3Int)[] BuildDoors()
        {
            var list = new (Vector3Int, Vector3Int)[20];
            int n = 0;
            for (int c = 0; c < 5; c++)
            {
                list[n++] = (new Vector3Int(c, 0, 0), new Vector3Int(0, 0, -1));
                list[n++] = (new Vector3Int(c, 0, 4), new Vector3Int(0, 0, 1));
                list[n++] = (new Vector3Int(0, 0, c), new Vector3Int(-1, 0, 0));
                list[n++] = (new Vector3Int(4, 0, c), new Vector3Int(1, 0, 0));
            }
            return list;
        }

        /// <summary>위아래 이동 장치 (4단계 성운 은 원판 85 %) = 뒤 오른쪽 모서리 빈 잔디 (문 패널 · 고리 길 밖), 모듈 가운데를 봄.</summary>
        public static readonly Vector3 TransitSpot = new Vector3(34.75f, Floor, 34.75f);
        public const float TransitYaw = 225f, TransitScale = 0.85f;

        // ---------------- 승강기 (해 전망대) ----------------
        /// <summary>정류장 = 씨방 속 홀 바닥 · 해 전망대 (승강기 관 = 수정 관을 꿰뚫음, 문 = −z).</summary>
        public static readonly float[] LiftStops = { HallY, DeckY };
        public const float CarRadius = 0.75f, ShaftRadius = 0.85f;

        // ---------------- 체험 ① 빛 모아 해 밝히기 ----------------
        /// <summary>정원 끝 빛 장치 마루 넷 (앞 · 오른쪽 · 뒤 · 왼쪽): 마루 가운데 (윗면 높이 y).</summary>
        public static readonly Vector3[] Terraces =
        {
            new Vector3(16f, 3.372f, -0.082f), new Vector3(32.082f, 3.372f, 16f), new Vector3(16f, 3.372f, 32.082f), new Vector3(-0.082f, 3.372f, 16f),
        };
        /// <summary>수정 렌즈 (Lens{k} 조각 원점 = 렌즈 가운데) — 받침 위 1.6 m.</summary>
        public static readonly Vector3[] Lenses =
        {
            new Vector3(16f, 4.972f, -0.782f), new Vector3(32.782f, 4.972f, 16f), new Vector3(16f, 4.972f, 32.782f), new Vector3(-0.782f, 4.972f, 16f),
        };
        /// <summary>렌즈 앞 서는 자리 (마루 안쪽 — 렌즈 · 위 수정 팔을 봄).</summary>
        public static readonly Vector3[] LensStands =
        {
            new Vector3(16f, 3.372f, 0.818f), new Vector3(31.182f, 3.372f, 16f), new Vector3(16f, 3.372f, 31.182f), new Vector3(0.818f, 3.372f, 16f),
        };
        public static readonly float[] LensStandYaws = { 180f, 90f, 0f, 270f };
        /// <summary>렌즈 쪽 십자 수정 팔 끝 (외형 팔: 가운데 0.66 · 높이 2.95 · 4° 위, 바깥 0.72 → × 8) — 같은 순서 (앞 = −z 팔).</summary>
        public static readonly Vector3[] ArmTips =
        {
            new Vector3(16f, 24.78f, 16f - 11.03f), new Vector3(16f + 11.03f, 24.78f, 16f), new Vector3(16f, 24.78f, 16f + 11.03f), new Vector3(16f - 11.03f, 24.78f, 16f),
        };
        /// <summary>해 (가운데 · 반지름 — 외형 0.4 × 8을 칸 위 경계 51.95 안으로).</summary>
        public static readonly Vector3 Sun = new Vector3(16f, 48.78f, 16f);
        public const float SunRadius = 3f;

        /// <summary>렌즈 k (앞 · 오른쪽 · 뒤 · 왼쪽)가 있는 정원 쪽 (가로 단위 방향).</summary>
        public static Vector3 GardenDir(int k)
        {
            switch (k & 3)
            {
                case 0: return Vector3.back;
                case 1: return Vector3.right;
                case 2: return Vector3.forward;
                default: return Vector3.left;
            }
        }

        /// <summary>렌즈 k 쪽 수정 팔 = 모델 조각 Arm{q} (빌더 q: 0 = +x · 1 = +z · 2 = −x · 3 = −z).</summary>
        public static int ArmOfLens(int k) => (k + 3) & 3;

        /// <summary>수정 팔 길이 (허리 고리 → 바깥 끝, 외형 0.72 × 8).</summary>
        public const float ArmLength = 0.72f * 8f;

        /// <summary>렌즈 k 쪽 수정 팔 축 위 점: 허리 고리 (가운데에서 0.66 × 8 · 높이 2.95 × 8 + 0.78) → 4° 위로 바깥을 향해 s m (끝 = <see cref="ArmLength"/>).</summary>
        public static Vector3 ArmPoint(int k, float s)
        {
            var d = GardenDir(k);
            const float tilt = 4f * Mathf.Deg2Rad;
            var axis = d * Mathf.Cos(tilt) + Vector3.up * Mathf.Sin(tilt);
            return new Vector3(16f, 2.95f * 8f + 0.78f, 16f) + d * (0.66f * 8f) + axis * s;
        }

        /// <summary>
        /// 렌즈 빛줄기 끝 = 팔 끝에서 2 m 안 (팔 몸 속 — 팔 끝 <see cref="ArmTips"/>까지 그으면 빛줄기가 바닥 5 × 5 하늘 천장 19.95 위로 잠깐 빠져나가 끊겨 보임,
        /// 체크리스트 "빛줄기는 하늘 면을 지나지 않게").
        /// </summary>
        public const float BeamArmS = 3.7f;
        public static Vector3 BeamEnd(int k) => ArmPoint(k, BeamArmS);

        /// <summary>렌즈 지름 (빛줄기 시작 = 렌즈 너비 — 체크리스트 "빛줄기는 가는 선 금지") · 팔 속 끝 지름.</summary>
        public const float LensBeamDiameter = 0.66f, ArmBeamDiameter = 0.5f;

        /// <summary>수정 구슬 위 끝 (육각 구슬이 관으로 이어지는 곳, sp4_builder crystal yt) — 네 빛이 모이면 여기서 관을 타고 해까지 빛이 오름.</summary>
        public static readonly Vector3 CrystalTop = new Vector3(16f, 24.94f, 16f);

        /// <summary>관을 타고 오르는 빛 지름 (수정 관 안 반지름 1.05 안 — 승강기 칸 0.75를 감쌈).</summary>
        public const float RiseBeamDiameter = 1.9f;

        /// <summary>
        /// 빛 모아 해 밝히기 시간 (초): 렌즈 빛줄기가 팔까지 뻗는 시간 · 넷이 모인 뒤 관을 타고 오르는 시간 · 해가 타오르는 시간 (정원에서는 해가 4층 하늘 천장에 가려 안 보여서
        /// 해 전망대까지 올라가 볼 수 있게 길게 — 2026-12-06 플레이 확인) · 빛길 퍼즐 상으로 반짝이는 시간 · 사그라드는 시간 · 다 끝나고 렌즈가 쉬는 시간.
        /// </summary>
        public const float BeamGrow = 1.4f, RiseTime = 2.6f, BlazeTime = 40f, PuzzleBlazeTime = 8f, FadeTime = 4f, LensRest = 6f;

        /// <summary>타오를 때 해가 커지는 몫 (해 위 끝 51.78 → 탑 하늘 천장 51.95 밑).</summary>
        public const float SunBlazeGrow = 0.04f;

        /// <summary>
        /// 내부 해 밝기 몫 (재질 M_SunCore 발광 × 이 값). 해 아래 끝이 해 전망대 2.7 m 위라 재질 그대로는 올려다보면 화면이 하얗게 덮였음
        /// (사용자 2026-12-06 "전망대 해 밝기 조금 더 낮춰줘") — 재질은 바깥 모델 해와 같이 쓰므로 내부에서만 낮춤. 정원 · 홀에서는 해가 하늘 천장에 가려 전망대에서만 보임.
        /// </summary>
        public const float SunGlow = 0.5f;

        // ---------------- 미니게임 ① 프리즘 빛길 퍼즐 · 체험 ③ 뱃놀이 · 미니게임 ② 연꽃 배 경주 ----------------
        /// <summary>퍼즐 판 (씨방 속 둥근 방 뒤쪽 — 승강기 관을 등짐) 가운데 · 앞 서는 자리.</summary>
        public static readonly Vector3 PuzzleBoard = new Vector3(16f, HallY + 1.02f, 18.55f);
        public static readonly Vector3 PuzzleStand = new Vector3(16f, HallY, 17.6f);
        /// <summary>퍼즐 판 크기 (짙은 판 1.1 × 0.7 · 두께 0.04, 32° 기울어 서는 자리를 봄 — 법선 (0, 0.848, −0.530)을 Unity 메시에서 잼).</summary>
        public const float PuzzleWidth = 1.1f, PuzzleHeight = 0.7f, PuzzleTilt = 32f;
        public static Vector3 PuzzleNormal => new Vector3(0f, Mathf.Cos(PuzzleTilt * Mathf.Deg2Rad), -Mathf.Sin(PuzzleTilt * Mathf.Deg2Rad));
        /// <summary>판 위쪽 (먼 가장자리 = 뒤 정원) · 오른쪽 (= 오른쪽 정원): 판은 서는 자리에서 본 모듈 지도와 같은 방향.</summary>
        public static Vector3 PuzzleUp => new Vector3(0f, Mathf.Sin(PuzzleTilt * Mathf.Deg2Rad), Mathf.Cos(PuzzleTilt * Mathf.Deg2Rad));
        public static Vector3 PuzzleRight => Vector3.right;
        /// <summary>판 윗면 가운데 (그림이 놓이는 면).</summary>
        public static Vector3 PuzzleSurface => PuzzleBoard + PuzzleNormal * 0.02f;
        /// <summary>퍼즐 앞에 선 시선 (아래로 — 판 가운데를 봄).</summary>
        public const float PuzzlePitch = 31f;

        /// <summary>연꽃 배 길 (연못 가운데 반지름 14 · 반폭 1.4 — 다리 넷 · 정원 꽃잎 아래를 지남), 선착장 (앞 왼쪽 −118°) 끝 서는 자리 · 배 둘 처음 자리.</summary>
        public const float LaneRadius = 14f, LaneHalfWidth = 1.4f, DockAngle = -118f;
        public static readonly Vector3 DockStand = new Vector3(8.465f, Floor + 0.05f, 1.829f);
        public const float DockStandYaw = 28f;
        public static readonly Vector3[] Boats = { new Vector3(9.427f, WaterY, 3.639f), new Vector3(22.573f, WaterY, 28.361f) };

        // ---------------- 체험 ③ 연꽃 배 뱃놀이 · 미니게임 ② 연꽃 배 경주 ----------------
        /// <summary>배 길 한 바퀴 (m) — s = 선착장에서 배 길을 따라 잰 거리 (반시계 = 수학 각이 커지는 쪽 · 가운데가 왼쪽).</summary>
        public static float CourseLoop => 2f * Mathf.PI * LaneRadius;
        public static float CourseWrap(float s) => Mathf.Repeat(s, CourseLoop);
        /// <summary>배 길 s의 수학 각 (도).</summary>
        public static float CourseAngle(float s) => DockAngle + s / LaneRadius * Mathf.Rad2Deg;

        /// <summary>배 길 s · 옆 off (+ = 바깥) 의 수면 자리 · 나아가는 쪽 (가로).</summary>
        public static void CoursePose(float s, float offset, out Vector3 at, out Vector3 forward)
        {
            float a = CourseAngle(s) * Mathf.Deg2Rad;
            float r = LaneRadius + offset;
            at = new Vector3(16f + r * Mathf.Cos(a), WaterY, 16f + r * Mathf.Sin(a));
            forward = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
        }

        /// <summary>배 둘 처음 자리 (s): 배 0 = 선착장 앞 · 배 1 = 반대편.</summary>
        public static float BoatStartS(int b) => b == 0 ? 0f : CourseLoop * 0.5f;

        /// <summary>뱃놀이 빠르기 (m/초 — 한 바퀴 약 63초) · 선착장에 서 있는 시간 (앉아 있으면 5초 — 경주를 고를 틈) · 앞 배와 간격.</summary>
        public const float BoatCruise = 1.4f, BoatDwell = 8f, BoatDwellSeated = 5f, BoatGap = 6f;
        /// <summary>앉은 발 자리 (배 피벗 기준 — 앉음판 가운데 아래 배 바닥, +z = 앞) · 앉은 눈높이 (눈 = 수면 + 1.08, 앞 연꽃 봉오리 등보다 45 cm 위).</summary>
        public static readonly Vector3 BoatFeet = new Vector3(0f, 0.09f, -0.4f);
        public const float BoatSeatedEye = 0.99f;
        /// <summary>배에서 내리는 자리 = 선착장 끝 서는 자리 (배 길 가운데를 봄).</summary>
        public static Vector3 BoatExit => DockStand;
        /// <summary>안내판 (선착장 끝 둥근 참 오른쪽 난간 위 — 서는 자리에서 배를 볼 때 오른쪽 앞에 보임, 보는 사람 쪽으로 돎).</summary>
        public static readonly Vector3 BoatSign = new Vector3(9.33f, Floor + 1.6f, 1.54f);
        /// <summary>경주 동안 다른 배가 비켜 서는 옆 자리 (배 길 안쪽 — 연못 북 8.4 · 안쪽 연잎 사이).</summary>
        public const float AsideOffset = -2.7f;

        /// <summary>배 길 s가 지나는 곳 이름 (화면 아래 안내 줄).</summary>
        public static string CourseSection(float s)
        {
            float a = Mathf.Repeat(CourseAngle(s) + 360f, 360f);
            if (a >= 232f && a < 252f)
                return "선착장";
            if (a >= 252f && a < 295f)
                return "별꽃 밭 꽃잎 아래";
            if (a >= 295f && a < 335f)
                return "앞 오른쪽 다리 밑";
            if (a >= 335f || a < 25f)
                return "생울타리 미로 꽃잎 아래";
            if (a < 70f)
                return "뒤 오른쪽 다리 밑";
            if (a < 115f)
                return "꽃나무 숲 · 달무지개 아래";
            if (a < 160f)
                return "뒤 왼쪽 다리 밑 · 백조";
            if (a < 205f)
                return "은하수 물길 마을 아래";
            return "앞 왼쪽 다리 밑";
        }

        /// <summary>
        /// 경주 배 옆 자리 한계 (+ = 바깥): 기본 −1.4 ~ +1.3 (배 테 반지름 1.12 — 안쪽 연잎 · 물가 테 17.55를 비킴),
        /// 선착장 끝 (−118° ± 9°) 바깥 = 0.1 (끝 둥근 참이 배 테에서 0.28 m), 백조 (150° 언저리) 바깥 = 0.9.
        /// </summary>
        public static void RaceLimits(float s, out float inner, out float outer)
        {
            inner = -1.4f;
            outer = 1.3f;
            float a = CourseAngle(s);
            float dock = Mathf.Abs(Mathf.DeltaAngle(a, DockAngle));
            if (dock < 14f)
                outer = Mathf.Lerp(0.1f, 1.3f, Mathf.InverseLerp(9f, 15f, dock));
            float swan = Mathf.Abs(Mathf.DeltaAngle(a, 151f));
            if (swan < 16f)
                outer = Mathf.Min(outer, Mathf.Lerp(0.9f, 1.3f, Mathf.InverseLerp(10f, 16f, swan)));
        }

        // ---------------- 동물 (빌더 CRITTERS — 풀꽃보다 먼저 자리를 비움) ----------------
        /// <summary>백조 둘 = 연못 바깥 띠 (배 길 · 다리 · 연잎 비킴), 원점 = 수면.</summary>
        public static readonly (string Kind, Vector3 At, float Facing)[] Swans =
        {
            ("Swan", new Vector3(1.754f, WaterY, 24.225f), 240f), ("Swan", new Vector3(1.152f, WaterY, 23.082f), 250f),
        };
        /// <summary>토끼 둘 = 앞 별꽃 밭 · 사슴 가족 = 뒤 숲 빈터 (꽃잎 면을 수평으로 고른 자리 — 비탈에선 발 넷이 닿지 않음, 원점 = 땅 + 모델 발바닥).</summary>
        public static readonly (string Kind, Vector3 At, float Facing)[] Bunnies =
        {
            ("Bunny", new Vector3(13.4f, 2.508f, 6.467f), 60f), ("Bunny", new Vector3(18.9f, 2.741f, 5.317f), 130f),
        };
        public static readonly (string Kind, Vector3 At, float Facing)[] Deer =
        {
            ("Deer", new Vector3(18.9f, 2.691f, 26.536f), 20f), ("Fawn", new Vector3(19.7f, 2.684f, 25.764f), 35f),
        };

        /// <summary>그 자리 하늘 천장 (계단꼴: 바닥 5 × 5 = 19.95 · 4층 십자 = 27.95 · 기둥 = 51.95).</summary>
        public static float CeilingAt(float x, float z)
        {
            bool inX = x >= 12.05f && x <= 19.95f, inZ = z >= 12.05f && z <= 19.95f;
            if (inX && inZ)
                return 51.95f;
            if ((inX && z >= 4.05f && z <= 27.95f) || (inZ && x >= 4.05f && x <= 27.95f))
                return 27.95f;
            return 19.95f;
        }
    }
}
