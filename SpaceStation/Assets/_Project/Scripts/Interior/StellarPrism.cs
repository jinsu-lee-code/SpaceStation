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

        // ---------------- 미니게임 ① 프리즘 빛길 퍼즐 · 체험 ③ 뱃놀이 · 미니게임 ② 연꽃 배 경주 ----------------
        /// <summary>퍼즐 판 (씨방 속 둥근 방 뒤쪽 — 승강기 관을 등짐) 가운데 · 앞 서는 자리.</summary>
        public static readonly Vector3 PuzzleBoard = new Vector3(16f, HallY + 1.02f, 18.55f);
        public static readonly Vector3 PuzzleStand = new Vector3(16f, HallY, 17.6f);
        /// <summary>연꽃 배 길 (연못 가운데 반지름 14 · 반폭 1.4 — 다리 넷 · 정원 꽃잎 아래를 지남), 선착장 (앞 왼쪽 −118°) 끝 서는 자리 · 배 둘 처음 자리.</summary>
        public const float LaneRadius = 14f, LaneHalfWidth = 1.4f, DockAngle = -118f;
        public static readonly Vector3 DockStand = new Vector3(8.465f, Floor + 0.05f, 1.829f);
        public const float DockStandYaw = 28f;
        public static readonly Vector3[] Boats = { new Vector3(9.427f, WaterY, 3.639f), new Vector3(22.573f, WaterY, 28.361f) };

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
