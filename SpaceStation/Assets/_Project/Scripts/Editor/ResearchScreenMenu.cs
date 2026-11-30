using SpaceStation.UI;
using UnityEditor;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 연구 화면 스위치 (PlayerPrefs research.screen2 = <see cref="ResearchPanel.NewScreenKey"/>, ⑨부터 기본 = 새 화면): 메뉴 SpaceStation/Research/New Research Screen 을
    /// 누를 때마다 새 화면 ↔ 옛 창 (체크 = 새 화면 · 설정 게임 탭 "연구 화면"과 같은 칸). 플레이 중에 바꿔도 다음 키부터 따름. 옛 창 코드와 함께 ⑪에서 지움.
    /// </summary>
    public static class ResearchScreenMenu
    {
        private const string Path = "SpaceStation/Research/New Research Screen";

        [MenuItem(Path)]
        private static void Toggle()
        {
            ResearchPanel.UseNewScreen = !ResearchPanel.UseNewScreen;
            UnityEngine.Debug.Log($"[ResearchScreen] 연구 화면 = {(ResearchPanel.UseNewScreen ? "새 화면 (기본)" : "옛 창")} (PlayerPrefs {ResearchPanel.NewScreenKey})");
        }

        [MenuItem(Path, true)]
        private static bool Validate()
        {
            Menu.SetChecked(Path, ResearchPanel.UseNewScreen);
            return true;
        }

        // ---------------- ⑥ 다리 확인용 (플레이 중에만) ----------------

        private const string DevLv3 = "SpaceStation/Research/Dev - All Fields Lv.3 (Bridge 1st)";
        private const string DevLv6 = "SpaceStation/Research/Dev - All Fields Lv.6 (Bridge 2nd)";
        private const string DevFinish = "SpaceStation/Research/Dev - Running Bridges To 97%";

        /// <summary>지금 판의 시뮬레이션 (플레이 중이 아니면 null).</summary>
        private static SpaceStation.Simulation.StationSimulation PlaySim()
        {
            if (!EditorApplication.isPlaying)
                return null;
            var station = UnityEngine.Object.FindFirstObjectByType<SpaceStation.Building.StationController>();
            return station != null ? station.Simulation : null;
        }

        [MenuItem(DevLv3)]
        private static void RaiseTo3() => RaiseFields(3);

        [MenuItem(DevLv6)]
        private static void RaiseTo6() => RaiseFields(6);

        /// <summary>모든 분야를 그 레벨 이상으로 (낮추지 않음 · 최고 레벨까지) — 다리 마름모가 시작 가능이 되는지 보기 (1차 = Lv.3 · 2차 = Lv.6).</summary>
        private static void RaiseFields(int level)
        {
            var sim = PlaySim();
            if (sim == null)
                return;
            foreach (var c in sim.Research.Categories)
                if (c != null && sim.Research.GetLevel(c) < level)
                    sim.Research.SetLevel(c, level);
            UnityEngine.Debug.Log($"[ResearchScreen] 개발: 모든 분야 Lv.{level} 이상 (다리 {(level >= 6 ? "2차" : "1차")} 조건)");
        }

        /// <summary>진행 중인 다리 단계를 97 %로 — 몇 초 뒤 정상 틱이 끝내 완료 번쩍 · 정팔면체 모서리 · 알림 · 효과를 그대로 봄.</summary>
        [MenuItem(DevFinish)]
        private static void FinishBridges()
        {
            var ex = PlaySim()?.ResearchExpansion;
            if (ex == null)
                return;
            int n = 0;
            foreach (var p in new System.Collections.Generic.List<SpaceStation.Simulation.ExpansionProject>(ex.BridgeProjects))
                if (ex.SetBridgeProgress(p.Bridge, 0.97f))
                    n++;
            UnityEngine.Debug.Log($"[ResearchScreen] 개발: 진행 중인 다리 {n}개를 97 %로");
        }

        [MenuItem(DevLv3, true)]
        [MenuItem(DevLv6, true)]
        [MenuItem(DevFinish, true)]
        private static bool ValidateDev() => PlaySim() != null;
    }
}
