using SpaceStation.UI;
using UnityEditor;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 연구 화면 ⑧ 연계 가지 확인용 개발 메뉴 (플레이 중 · 새 연구 화면이 열려 있을 때만, 2026-11-30): 지금 보이는 분야의 해 봄형 연계 연구에 해 봄 기록을 넣음.
    /// 실제로 해 본 것과 같은 길 (<see cref="SpaceStation.Simulation.ExperienceLog.Mark(string, int)"/> → 연구 확장이 듣고 켬 → 화면 완료 연출 · 알림) — 연구 확장 코드를 따로 부르지 않음.
    /// 하나씩 = 빠진 키 하나에 1회 (n/m 배지가 한 칸씩), 모두 = 그 분야 해 봄형을 모두 채움 (줄 레벨 전이면 설정에 따라 "해 봄 완료 · Lv.N에 닿으면 켜짐").
    /// </summary>
    public static class ResearchLinkedDevMenu
    {
        private const string DevOne = "SpaceStation/Research/Dev - Linked: Mark One Experience (Shown Field)";
        private const string DevAll = "SpaceStation/Research/Dev - Linked: Mark All Experience (Shown Field)";

        /// <summary>지금 판의 시뮬레이션 (플레이 중이 아니면 null).</summary>
        private static SpaceStation.Simulation.StationSimulation PlaySim()
        {
            if (!EditorApplication.isPlaying)
                return null;
            var station = UnityEngine.Object.FindFirstObjectByType<SpaceStation.Building.StationController>();
            return station != null ? station.Simulation : null;
        }

        [MenuItem(DevOne)]
        private static void MarkOne() => Mark(all: false);

        [MenuItem(DevAll)]
        private static void MarkAll() => Mark(all: true);

        private static void Mark(bool all)
        {
            var sim = PlaySim();
            var screen = ResearchScreen.Instance;
            if (sim == null || sim.Experience == null || sim.ResearchExpansion == null || screen == null || !screen.IsOpen)
            {
                UnityEngine.Debug.Log("[ResearchScreen] 개발: 새 연구 화면 [연구] 탭을 연 채로 누르세요");
                return;
            }
            var field = screen.Front.Shown.Center;
            int marked = 0;
            foreach (var l in sim.ResearchExpansion.Linked)
            {
                if (l == null || !l.IsExperience || l.ComingSoon || l.Category != field || sim.ResearchExpansion.IsDone(l))
                    continue;
                foreach (var key in l.ExperienceKeyList)
                {
                    int missing = l.ExperienceCount - sim.Experience.Count(key);
                    if (missing <= 0)
                        continue;
                    sim.Experience.Mark(key, all ? missing : 1);
                    marked++;
                    if (!all)
                    {
                        UnityEngine.Debug.Log($"[ResearchScreen] 개발: 해 봄 기록 {key} +1 ({l.DisplayName})");
                        return;
                    }
                }
            }
            UnityEngine.Debug.Log(marked > 0
                ? $"[ResearchScreen] 개발: {field} 해 봄형 연계 연구 기록 {marked}개를 채움"
                : $"[ResearchScreen] 개발: {field}에 채울 해 봄 기록이 없음 (해 봄형이 없거나 이미 켜짐)");
        }

        [MenuItem(DevOne, true)]
        [MenuItem(DevAll, true)]
        private static bool Validate() => PlaySim() != null && ResearchScreen.IsOpenNow;

        // ---------------- ⑩-1 (2026-11-30) ----------------

        private const string DevAutomation = "SpaceStation/Research/Dev - Automation: Mark Experience (Learning Path)";

        /// <summary>
        /// ⑩-1 연구 대기열 확인용: 자동화 줄 해 봄형 연계 연구 (학습 경로 = 뇌 미로 · 시냅스)의 해 봄 기록을 채움 (위 메뉴와 같은 길 — 기록만 넣고 연구 확장이 듣고 켬).
        /// 자동화 분야는 연구 화면 가운데 분야가 아니라 위 메뉴로는 못 채움. 대기열이 돌려면 처리 모듈 (AI 중추)이 가동 중이어야 함 (없으면 ④ 칸 카드에 "멈춤").
        /// </summary>
        [MenuItem(DevAutomation)]
        private static void MarkAutomation()
        {
            var sim = PlaySim();
            if (sim == null || sim.Experience == null || sim.ResearchExpansion == null)
                return;
            int marked = 0;
            foreach (var l in sim.ResearchExpansion.Linked)
            {
                if (l == null || !l.IsExperience || l.ComingSoon || l.Category != SpaceStation.Data.ResearchCategory.Automation || sim.ResearchExpansion.IsDone(l))
                    continue;
                foreach (var key in l.ExperienceKeyList)
                {
                    int missing = l.ExperienceCount - sim.Experience.Count(key);
                    if (missing <= 0)
                        continue;
                    sim.Experience.Mark(key, missing);
                    marked++;
                }
            }
            UnityEngine.Debug.Log(marked > 0
                ? $"[ResearchScreen] 개발: 자동화 줄 해 봄 기록 {marked}개를 채움 (켜지려면 정비 자동화 완료 · 줄 레벨, 대기열이 돌려면 AI 중추 가동)"
                : "[ResearchScreen] 개발: 자동화 줄에 채울 해 봄 기록이 없음 (해 봄형이 없거나 이미 켜짐)");
        }

        [MenuItem(DevAutomation, true)]
        private static bool ValidateAutomation() => PlaySim() != null;
    }
}
