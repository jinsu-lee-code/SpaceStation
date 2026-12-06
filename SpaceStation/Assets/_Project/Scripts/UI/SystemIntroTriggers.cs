using SpaceStation.Core;
using SpaceStation.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceStation.UI
{
    /// <summary>
    /// 새 시스템 처음 안내 카드를 띄울 때를 봄 (<see cref="SystemIntroCards"/>, 사용자 2026-11-29). 1초마다 아직 안 본 것만 확인.
    /// 공통 = 묶음 선택 · 열 관리 · 배전 범위 · 함대 습격(포수석). 판 전용은 partial <see cref="CheckEdition"/> (타이쿤판 = 광맥 · 비리 · 공급 사슬).
    /// 시뮬레이션이 있는 장면에 저절로 붙음.
    /// </summary>
    public sealed partial class SystemIntroTriggers : MonoBehaviour
    {
        private SimulationHost _host;
        private SpaceStation.Building.ModuleSelectionController _selection;
        private float _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded += (_, __) => Attach();
            Attach();
        }

        private static void Attach()
        {
            var host = FindFirstObjectByType<SimulationHost>();
            if (host != null && host.GetComponent<SystemIntroTriggers>() == null)
                host.gameObject.AddComponent<SystemIntroTriggers>();
        }

        private void Awake()
        {
            _host = GetComponent<SimulationHost>();
        }

        private void Update()
        {
            if (Time.unscaledTime < _next)
                return;
            _next = Time.unscaledTime + 1f;
            var sim = _host != null ? _host.Simulation : null;
            if (sim == null)
                return;
            if (!SystemIntroCards.Seen("group"))
            {
                if (_selection == null)
                    _selection = FindFirstObjectByType<SpaceStation.Building.ModuleSelectionController>();
                if (_selection != null && _selection.Selected != null)
                    SystemIntroCards.Offer("group", "module", "묶음 선택", "모듈 여러 개를 묶어 한 번에 옮길 수 있어요",
                        ExperienceHints.Keys(("Shift+클릭", "더하기"), (KeyBindings.Label(GameAction.SelectBranch), "가지"), (KeyBindings.Label(GameAction.Move), "옮기기")));
            }
            if (sim.Heat != null)
            {
                if (!SystemIntroCards.Seen("heat") && sim.Heat.Active)
                    SystemIntroCards.Offer("heat", "inc_fire", "열 관리", "발열 모듈 옆 방은 따뜻해지거나 과열돼요 · 과열되면 불이 잦아요",
                        ExperienceHints.Keys((KeyBindings.Label(GameAction.HeatMap), "열 지도")));
                if (!SystemIntroCards.Seen("overload"))
                {
                    foreach (var m in sim.Grid.Modules)
                    {
                        if (sim.Heat.IsOverloaded(m))
                        {
                            SystemIntroCards.Offer("overload", "power", "배전 범위", $"발전기 · 배터리에서 {sim.Heat.GridRange}칸 밖 모듈은 차단기가 자주 내려가요"); // 판 설정값 (타이쿤 3) + 연구 화면 ⑦ 부하 분산
                            break;
                        }
                    }
                }
            }
            if (!SystemIntroCards.Seen("raid") && sim.RaidFleet != null && sim.RaidFleet.Active)
                SystemIntroCards.Offer("raid", "adj_crosshair", "함대 습격", "포탑 모듈 안 포수석에 앉으면 직접 겨눠 쏠 수 있어요",
                    ExperienceHints.Keys((KeyBindings.Label(GameAction.EnterInterior), "들어가기")));
            CheckEdition(sim);
        }

        /// <summary>판 전용 시스템 (타이쿤판은 SystemIntroTriggers.Tycoon.cs).</summary>
        partial void CheckEdition(StationSimulation sim);
    }
}
