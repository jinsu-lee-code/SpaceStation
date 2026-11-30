using System;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 연구 화면 ⑧ 해 봄 기록 다리 (docs/DESIGN_research_screen.md 2-4): 탑승 체험 · 미니게임 같은 방 안 MonoBehaviour는 시뮬레이션을 모르므로
    /// 그 일이 일어난 순간 키만 알리고 (<see cref="Mark"/>), 내부 모드 (<see cref="InteriorMode"/>)가 지금 정거장의 기록
    /// (<see cref="Simulation.StationSimulation.Experience"/>)에 넣음 — 12-13 도전 과제 고리 (<see cref="InteriorStarfall.RoundEnded"/> 등)와 같은 방식.
    /// 키 = <see cref="Simulation.ExperienceKeys"/> (ride:2 · game:&lt;체험 id&gt;).
    /// </summary>
    public static class InteriorExperienceMarks
    {
        /// <summary>내부에서 해 봄 (키).</summary>
        public static event Action<string> Happened;

        /// <summary>그 일을 한 번 해 봄 — 듣는 내부 모드가 없으면 (시험 · 다른 씬) 아무것도 안 함.</summary>
        public static void Mark(string key)
        {
            if (!string.IsNullOrEmpty(key))
                Happened?.Invoke(key);
        }

        /// <summary>2단계 탑승 체험에 탐 (관람차 · 회전목마 · 후룸 · 은하철도 — 앉는 순간).</summary>
        public static void Ride2() => Mark(SpaceStation.Simulation.ExperienceKeys.Ride2);

        /// <summary>미니게임 한 판 완료 (결과가 나온 순간 = 최고 기록을 견주는 곳). id = 체험 id (예 starfall).</summary>
        public static void Game(string id) => Mark(SpaceStation.Simulation.ExperienceKeys.Game(id));
    }
}
