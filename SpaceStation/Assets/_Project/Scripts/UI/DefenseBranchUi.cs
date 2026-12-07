using System.Text;
using SpaceStation.Audio;
using SpaceStation.Data;
using SpaceStation.Simulation;

namespace SpaceStation.UI
{
    /// <summary>
    /// 외부 위협 2차 ② 방어 갈래 고르기 (CONNECT 12번, 사용자 결정 2026-12-07): 연구 화면 방어 줄기 끝 (Lv 8) 노드 카드.
    /// 조건 전 = "격추 N/20" 줄 · 조건이 차면 세 갈래 (미리 보는 것 = 괄호 + 굵게, 색만으로 구분하지 않음) + [갈래 바꾸기] (셋째 단추) · [이 갈래로 정하기] (첫 단추, 되돌릴 수 없음)
    /// · 고른 뒤 = 고른 갈래와 효과. 요격 교범 규칙 고르기 (<see cref="DefensePriorityUi"/>)와 같은 꼴.
    /// </summary>
    public static class DefenseBranchUi
    {
        public const string PickText = "이 갈래로 정하기";
        public const string CycleText = "갈래 바꾸기";

        /// <summary>카드에서 미리 보는 갈래 (화면만, 저장 안 함).</summary>
        public static DefenseBranch Preview { get; private set; } = DefenseBranch.Intercept;

        public static bool IsBranchNode(StationSimulation sim, ResearchTreeModel model, int level)
            => sim != null && sim.RaidFleet != null && model != null && model.Category == ResearchCategory.Defense
               && level == sim.RaidFleet.Config.BranchLevel;

        public static bool CanPick(StationSimulation sim, ResearchTreeModel model, int level)
            => IsBranchNode(sim, model, level) && sim.RaidFleet.CanChooseBranch;

        public static void Cycle()
        {
            int i = (int)Preview;
            Preview = i >= DefenseBranches.Count ? DefenseBranches.At(0) : (DefenseBranch)(i + 1);
        }

        public static void Pick(StationSimulation sim)
        {
            if (sim == null || sim.RaidFleet == null || !sim.RaidFleet.ChooseBranch(Preview))
                AudioService.TryPlay(l => l.UiError);
        }

        /// <summary>카드 줄 (방어 줄기 끝 노드).</summary>
        public static string CardLines(StationSimulation sim)
        {
            var raid = sim.RaidFleet;
            var c = raid.Config;
            var sb = new StringBuilder(400);
            if (raid.Branch != DefenseBranch.None)
            {
                sb.Append($"\n<size=84%><color={HudText.Muted}>방어 갈래</color> <b>{DefenseBranches.Name(raid.Branch)}</b></size>");
                sb.Append($"\n<size=82%><color={HudText.Muted}>{DefenseBranches.Describe(raid.Branch, c)}</color></size>");
                return sb.ToString();
            }
            if (!raid.CanChooseBranch)
            {
                sb.Append($"\n<size=84%><color={HudText.Muted}>방어 갈래 (요격형 · 보호막형 · 반격형 중 하나)</color></size>");
                sb.Append($"\n<size=82%><color={HudText.Muted}>열리는 조건: 이 레벨 {(raid.DefenseLevel >= c.BranchLevel ? "끝남" : "전")} · 함선 격추 {raid.KillScore}/{c.BranchKills}</color></size>");
                return sb.ToString();
            }
            sb.Append($"\n<size=84%><b>방어 갈래 고르기</b> <color={HudText.Muted}>· 한 번만 (나머지는 닫힘)</color></size>");
            for (int i = 0; i < DefenseBranches.Count; i++)
            {
                var b = DefenseBranches.At(i);
                string name = DefenseBranches.Name(b);
                sb.Append(b == Preview
                    ? $"\n<size=82%><b>[{name}]</b> {DefenseBranches.Describe(b, c)}</size>"
                    : $"\n<size=82%><color={HudText.Muted}>{name} · {DefenseBranches.Describe(b, c)}</color></size>");
            }
            return sb.ToString();
        }
    }
}
