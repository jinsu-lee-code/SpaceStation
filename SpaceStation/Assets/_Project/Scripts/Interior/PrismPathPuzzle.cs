using System.Collections.Generic;
using UnityEngine;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 항성 프리즘 미니게임 "프리즘 빛길 퍼즐" 판 (사용자 결정 2026-12-05 — 수정을 돌려 빛줄기를 네 정원 받침에 닿게, 단계 셋 · 기록 = 돌린 횟수). Unity 없이 시험하는 순수 규칙.
    /// 판 = 7 × 7 칸 지도 (서는 자리에서 본 모듈 그대로 — 아래 = 앞 정원 · 오른쪽 = 오른쪽 정원 · 위 = 뒤 정원 · 왼쪽 = 왼쪽 정원), 가운데 = 큰 프리즘 (네 쪽으로 빛을 냄).
    /// 칸 = 빈칸 · 바위 (빛을 막음) · 수정 (한쪽 거울 — 빗면이 보는 모서리 쪽 두 면으로 들어온 빛만 90° 꺾고, 등으로 들어온 빛은 막음).
    /// 수정을 고르면 시계 방향으로 90°씩 돎 (한 번 = 한 번 돌림). 판 밖 네 둘레의 정원 받침 (변 · 자리)마다 빛줄기가 나가 닿으면 켜짐 — 넷 다 켜지면 단계 완료.
    /// 빛줄기끼리는 그냥 지나감. 기록 = 세 단계 돌린 횟수 합 (적을수록 좋음), 단계마다 가장 적게 돌려 푸는 수 = <see cref="Par"/>.
    /// </summary>
    public sealed class PrismPathPuzzle
    {
        public const int Size = 7, Center = 3, Stages = 3;

        public enum Cell : byte { Empty, Rock, Crystal, Source }

        /// <summary>판 둘레 (정원): 앞 = 아래 (y = −1) · 오른쪽 (x = 7) · 뒤 = 위 (y = 7) · 왼쪽 (x = −1) — 렌즈 순서와 같음.</summary>
        public enum Side { Front, Right, Back, Left }

        /// <summary>
        /// 단계 지도 (위 줄 = y 6 · 뒤 정원 쪽): '.' 빈칸 · '#' 바위 · 'S' 프리즘 · '0' ~ '3' 수정 (처음 방향 — 0 = 빗면이 오른쪽 위 · 1 = 오른쪽 아래 · 2 = 왼쪽 아래 · 3 = 왼쪽 위).
        /// 1 = 수정 하나씩 꺾음 (빛줄기 둘씩 엇갈림), 2 = 두 번 꺾어 옆으로 비킴 (곧장 나가는 길은 바위), 3 = 빛줄기가 엇갈려 지나감 · 길 밖 수정 둘.
        /// 풀린 빛길이 네 갈래 같은 쪽으로 도는 바람개비 (卍 꼴)가 되지 않게 꺾는 쪽 · 거리를 섞음 (2026-12-06 플레이 확인 — 처음 1 · 2단계 답이 그 꼴이었음).
        /// </summary>
        private static readonly string[][] Maps =
        {
            new[]
            {
                "...3...",
                "#......",
                ".......",
                "..0S.2.",
                ".......",
                "...1..#",
                ".......",
            },
            new[]
            {
                "...#...",
                "...32..",
                ".....0.",
                "#3.S.1#",
                ".2.2.1.",
                ".......",
                "...#...",
            },
            new[]
            {
                "..#3...",
                "2...0..",
                ".1...2.",
                "..0S1..",
                "..1...#",
                "...30..",
                ".....#.",
            },
        };

        /// <summary>단계마다 정원 받침 자리 (변 · 그 변을 따라 칸 번호 — 앞 · 뒤 = x, 오른쪽 · 왼쪽 = y), 순서 = 앞 · 오른쪽 · 뒤 · 왼쪽.</summary>
        private static readonly int[][] Receivers =
        {
            new[] { 2, 6, 5, 1 },
            new[] { 5, 4, 4, 2 },
            new[] { 4, 6, 0, 2 },
        };

        /// <summary>단계마다 가장 적게 돌려 푸는 수 (모든 방향을 다 따져 본 값 — 시험이 다시 셈).</summary>
        public static readonly int[] Par = { 6, 12, 14 };

        private static readonly Vector2Int[] Dirs = { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };

        /// <summary>빛줄기 하나 (판 칸 좌표 — 칸 (i, j) 가운데 = (i + 0.5, j + 0.5)): 지나는 점 · 나간 변 (막히면 null) · 닿은 받침.</summary>
        public sealed class Beam
        {
            public readonly List<Vector2> Points = new List<Vector2>();
            public Side? Exit;
            public int ExitIndex;
            public bool Blocked;
        }

        private readonly Cell[,] _cells = new Cell[Size, Size];
        private readonly int[,] _turn = new int[Size, Size];
        private readonly int[,] _start = new int[Size, Size];
        private readonly Beam[] _beams = { new Beam(), new Beam(), new Beam(), new Beam() };
        private readonly bool[] _lit = new bool[4];
        private readonly List<Vector2Int> _crystals = new List<Vector2Int>();

        public bool Running { get; private set; }
        public bool Finished { get; private set; }
        public int Stage { get; private set; }
        /// <summary>이번 단계에 돌린 수 · 지금까지 (끝난 단계 + 이번 단계) 합.</summary>
        public int Turns { get; private set; }
        public int TotalTurns { get; private set; }
        public IReadOnlyList<Beam> Beams => _beams;
        public IReadOnlyList<Vector2Int> Crystals => _crystals;

        public PrismPathPuzzle()
        {
            Load(0);
        }

        public Cell At(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size ? _cells[x, y] : Cell.Empty;
        /// <summary>수정 방향 (0 = 빗면이 오른쪽 위 · 1 = 오른쪽 아래 · 2 = 왼쪽 아래 · 3 = 왼쪽 위).</summary>
        public int Turn(int x, int y) => _turn[x, y];
        /// <summary>정원 받침 자리 (이번 단계).</summary>
        public int ReceiverIndex(Side side) => Receivers[Stage][(int)side];
        public bool Lit(Side side) => _lit[(int)side];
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

        /// <summary>넷 다 켜짐 (단계 완료).</summary>
        public bool Solved => _lit[0] && _lit[1] && _lit[2] && _lit[3];

        /// <summary>처음부터: 1단계 · 돌린 수 0.</summary>
        public void Begin()
        {
            Running = true;
            Finished = false;
            TotalTurns = 0;
            Load(0);
        }

        /// <summary>판 밖 (쉬는 모습): 1단계 처음 판을 보여 줌.</summary>
        public void Stop()
        {
            Running = false;
            Finished = false;
            TotalTurns = 0;
            Load(0);
        }

        /// <summary>수정을 한 번 돌림 (시계 방향 90°). 수정이 아니거나 판 중이 아니거나 이미 풀린 단계면 false.</summary>
        public bool Rotate(int x, int y)
        {
            if (!Running || Solved || At(x, y) != Cell.Crystal)
                return false;
            _turn[x, y] = (_turn[x, y] + 1) & 3;
            Turns++;
            TotalTurns++;
            Trace();
            return true;
        }

        /// <summary>다음 단계로 (풀린 단계에서만). 마지막 단계였으면 끝 (true).</summary>
        public bool Advance()
        {
            if (!Running || !Solved)
                return Finished;
            if (Stage + 1 >= Stages)
            {
                Running = false;
                Finished = true;
                return true;
            }
            Load(Stage + 1);
            return false;
        }

        private void Load(int stage)
        {
            Stage = stage;
            Turns = 0;
            _crystals.Clear();
            var map = Maps[stage];
            for (int row = 0; row < Size; row++)
            {
                int y = Size - 1 - row;
                for (int x = 0; x < Size; x++)
                {
                    char c = map[row][x];
                    _turn[x, y] = 0;
                    switch (c)
                    {
                        case '#':
                            _cells[x, y] = Cell.Rock;
                            break;
                        case 'S':
                            _cells[x, y] = Cell.Source;
                            break;
                        case '0': case '1': case '2': case '3':
                            _cells[x, y] = Cell.Crystal;
                            _turn[x, y] = c - '0';
                            _crystals.Add(new Vector2Int(x, y));
                            break;
                        default:
                            _cells[x, y] = Cell.Empty;
                            break;
                    }
                    _start[x, y] = _turn[x, y];
                }
            }
            Trace();
        }

        /// <summary>빗면이 보는 모서리 (x, y 부호).</summary>
        public static Vector2Int Face(int turn)
        {
            switch (turn & 3)
            {
                case 0: return new Vector2Int(1, 1);
                case 1: return new Vector2Int(1, -1);
                case 2: return new Vector2Int(-1, -1);
                default: return new Vector2Int(-1, 1);
            }
        }

        /// <summary>
        /// 빛이 d로 나아가다 방향 turn인 수정을 만남 → 꺾인 방향 (등으로 들어오면 null).
        /// 빗면이 보는 두 면 (x면 · y면)으로 들어온 빛만: x면으로 들어오면 빗면이 보는 y쪽으로, y면으로 들어오면 x쪽으로 나감.
        /// </summary>
        public static Vector2Int? Reflect(Vector2Int d, int turn)
        {
            var f = Face(turn);
            if (d.x != 0 && -d.x == f.x)
                return new Vector2Int(0, f.y);
            if (d.y != 0 && -d.y == f.y)
                return new Vector2Int(f.x, 0);
            return null;
        }

        private void Trace()
        {
            for (int k = 0; k < 4; k++)
                _lit[k] = false;
            for (int k = 0; k < 4; k++)
            {
                var beam = _beams[k];
                TraceBeam(_cells, _turn, Dirs[k], beam);
                if (beam.Exit.HasValue && Receivers[Stage][(int)beam.Exit.Value] == beam.ExitIndex)
                    _lit[(int)beam.Exit.Value] = true;
            }
        }

        private static readonly HashSet<int> Seen = new HashSet<int>();

        private static void TraceBeam(Cell[,] cells, int[,] turns, Vector2Int d, Beam beam)
        {
            beam.Points.Clear();
            beam.Exit = null;
            beam.ExitIndex = -1;
            beam.Blocked = false;
            var p = new Vector2Int(Center, Center);
            beam.Points.Add(new Vector2(Center + 0.5f, Center + 0.5f));
            Seen.Clear();
            for (int step = 0; step < 200; step++)
            {
                p += d;
                var mid = new Vector2(p.x + 0.5f, p.y + 0.5f);
                var edge = mid - (Vector2)d * 0.5f;
                if (p.x < 0 || p.y < 0 || p.x >= Size || p.y >= Size)
                {
                    beam.Exit = p.y < 0 ? Side.Front : p.x >= Size ? Side.Right : p.y >= Size ? Side.Back : Side.Left;
                    beam.ExitIndex = p.y < 0 || p.y >= Size ? p.x : p.y;
                    beam.Points.Add(mid);   // 판 밖 받침 자리 가운데까지
                    return;
                }
                var cell = cells[p.x, p.y];
                if (cell == Cell.Rock || cell == Cell.Source)
                {
                    beam.Points.Add(edge);
                    beam.Blocked = true;
                    return;
                }
                if (cell == Cell.Crystal)
                {
                    var turned = Reflect(d, turns[p.x, p.y]);
                    if (!turned.HasValue)
                    {
                        beam.Points.Add(edge);   // 수정 등에 막힘
                        beam.Blocked = true;
                        return;
                    }
                    beam.Points.Add(mid);
                    d = turned.Value;
                    int key = (p.x * Size + p.y) * 4 + (d.x == 0 ? (d.y > 0 ? 0 : 2) : (d.x > 0 ? 1 : 3));
                    if (!Seen.Add(key))
                    {
                        beam.Blocked = true;   // 돌고 도는 빛 (거울 고리) — 여기서 멈춤
                        return;
                    }
                }
            }
            beam.Blocked = true;
        }

        /// <summary>
        /// 이 단계를 가장 적게 돌려 푸는 수 (모든 수정 방향 4ⁿ을 다 따져 봄 — 시험 · 값 확인용, 판 중엔 <see cref="Par"/>를 씀). 못 풀면 −1.
        /// </summary>
        public static int SolveMinTurns(int stage)
        {
            var g = new PrismPathPuzzle();
            g.Load(stage);
            int n = g._crystals.Count;
            int best = -1;
            var beam = new Beam();
            var lit = new bool[4];
            int total = 1 << (2 * n);
            for (int code = 0; code < total; code++)
            {
                int cost = 0;
                for (int i = 0; i < n; i++)
                {
                    var c = g._crystals[i];
                    int q = (code >> (2 * i)) & 3;
                    g._turn[c.x, c.y] = q;
                    cost += (q - g._start[c.x, c.y] + 4) & 3;
                }
                if (best >= 0 && cost >= best)
                    continue;
                lit[0] = lit[1] = lit[2] = lit[3] = false;
                for (int k = 0; k < 4; k++)
                {
                    TraceBeam(g._cells, g._turn, Dirs[k], beam);
                    if (beam.Exit.HasValue && Receivers[stage][(int)beam.Exit.Value] == beam.ExitIndex)
                        lit[(int)beam.Exit.Value] = true;
                }
                if (lit[0] && lit[1] && lit[2] && lit[3])
                    best = cost;
            }
            return best;
        }
    }
}
