using System.Text;
using SpaceStation.Audio;
using SpaceStation.Data;
using SpaceStation.Simulation;

namespace SpaceStation.UI
{
    /// <summary>고정 카드의 대기열 단추 (왼쪽 칸 — 연구 포인트 단추 자리).</summary>
    public enum QueueButtonMode
    {
        None,
        /// <summary>[대기열에 넣기] (지금 시작할 수 없고 넣을 수 있음).</summary>
        Add,
        /// <summary>[대기열에서 빼기] (이미 담김).</summary>
        Remove,
    }

    /// <summary>
    /// 연구 화면 ⑩-1 연구 대기열 화면 글 · 단추 (docs/DESIGN_research_screen.md 2-6, 2026-11-30) — 순수 함수 (시험: ResearchQueueTests).
    /// - 고정 카드: 지금 시작할 수 없는 노드 (빈 연구소 없음 · 자원 부족 · 앞 레벨이 연구 중 · 대기열에 담긴 앞 레벨 다음)에 [대기열에 넣기], 담긴 노드에 [대기열에서 빼기]
    ///   (왼쪽 칸 = 연구 포인트 단추 자리 — 대기열은 할인을 쓰지 않아 둘이 함께 나오지 않음). 지금 시작할 수 있으면 단추 없음 ([연구 시작]).
    /// - 노드 배지 = 차례 (① ② ③ — 줄기 Lv 숫자와 섞이지 않게 동그라미 숫자), ④ 학습 경로 칸 배지 = 담은 수 / 칸 수.
    /// - ④ 칸 카드 = 대기열 목록 (차례 · 이름 · 기다리는 까닭) + [대기열 비우기], HUD 추적기 = 한 줄 ("대기열 2/3 다음 생산 Lv.4 · 금속 모으는 중").
    /// - 무료 몫 (등급) = HUD 알림 칩 글 (<see cref="IdleChipText"/>).
    /// 글에 U+00A0 · U+2014를 쓰지 않음 (글꼴에 없음). 공통 코드 (main).
    /// </summary>
    public static class ResearchQueueUi
    {
        public const string AddText = "대기열에 넣기", RemoveText = "대기열에서 빼기", ClearText = "대기열 비우기";

        /// <summary>노드 배지 차례 글 (글꼴에 있는 동그라미 숫자 — 다섯을 넘으면 숫자).</summary>

        public static ResearchQueueRule Of(StationSimulation sim) => sim?.AutomationRules?.ResearchQueue;

        // ---------------- 대상 ----------------

        /// <summary>줄기 · ① 자동화 칸 레벨 노드의 대상.</summary>
        public static ResearchQueueEntry LevelEntry(ResearchTreeModel model, int level)
            => model != null && model.Data != null ? ResearchQueueEntry.ForLevel(model.Data, level) : default;

        /// <summary>연계 방패 · ② ~ ④ 자동화 칸의 대상.</summary>
        public static ResearchQueueEntry LinkedEntry(ResearchLinkedNode node)
            => node != null && node.Linked != null ? ResearchQueueEntry.ForLinked(node.Linked) : default;

        /// <summary>다리 마름모의 대상 = 담긴 단계 (가장 앞), 없으면 다음에 넣을 수 있는 단계 (없으면 빈 칸).</summary>
        public static ResearchQueueEntry BridgeEntry(StationSimulation sim, ResearchBridgeNode node)
        {
            if (node == null || node.Bridge == null)
                return default;
            var q = Of(sim);
            int tier = node.QueuedTier > 0 ? node.QueuedTier : q != null ? q.QueueableTier(node.Bridge) : 0;
            return tier > 0 ? ResearchQueueEntry.ForBridge(node.Bridge, tier) : default;
        }

        /// <summary>다리 대상이 지금 바로 시작할 수 있는 단계인지 (다음 단계 = 그 단계 · 시작 가능).</summary>
        public static bool BridgeCanStartNow(ResearchBridgeNode node, ResearchQueueEntry entry)
            => node != null && node.Next != null && node.Next.Tier == entry.Step && node.Next.CanStartNow;

        // ---------------- 고정 카드 단추 ----------------

        /// <summary>그 대상의 대기열 단추: 담김 = 빼기, 지금 시작할 수 있음 = 없음, 넣을 수 있음 (<see cref="ResearchQueueRule.CanAdd"/> Ok) = 넣기.</summary>
        public static QueueButtonMode Mode(StationSimulation sim, ResearchQueueEntry entry, bool canStartNow)
        {
            var q = Of(sim);
            if (q == null || !entry.IsValid || !q.Learned)
                return QueueButtonMode.None;
            if (q.IndexOf(entry) >= 0)
                return QueueButtonMode.Remove;
            if (canStartNow)
                return QueueButtonMode.None;
            return q.CanAdd(entry) == ResearchQueueAdd.Ok ? QueueButtonMode.Add : QueueButtonMode.None;
        }

        /// <summary>단추 상태에 대기열 단추를 넣음 (왼쪽 칸 — 연구 포인트 단추는 숨김). label = 넣기 글 (다리 = "2차 대기열에 넣기").</summary>
        public static void Apply(ref ResearchCardButtons b, QueueButtonMode mode, string label = null)
        {
            if (mode == QueueButtonMode.None)
                return;
            b.Queue = true;
            b.QueueText = mode == QueueButtonMode.Add ? label ?? AddText : RemoveText;
            b.Point = false;
            b.PointText = null;
        }

        /// <summary>담김 = 빼기 · 아니면 넣기 (소리 포함). 반환 = 바뀌었는지.</summary>
        public static bool Toggle(StationSimulation sim, ResearchQueueEntry entry)
        {
            var q = Of(sim);
            if (q == null || !entry.IsValid)
            {
                AudioService.TryPlay(l => l.UiError);
                return false;
            }
            if (q.IndexOf(entry) >= 0)
            {
                q.Remove(entry);
                AudioService.TryPlay(l => l.UiClose);
                return true;
            }
            bool ok = q.Add(entry) == ResearchQueueAdd.Ok;
            AudioService.TryPlay(l => ok ? l.UiClick : l.UiError);
            return ok;
        }

        /// <summary>④ 카드 [대기열 비우기].</summary>
        public static void Clear(StationSimulation sim)
        {
            var q = Of(sim);
            if (q == null || q.Count == 0)
                return;
            q.Clear();
            AudioService.TryPlay(l => l.UiClose);
        }

        /// <summary>고정 카드 키 줄의 Enter 글 (지금 시작할 수 없을 때만 대기열 단추가 Enter를 받음 — <see cref="EnterQueues"/>), 아니면 null.</summary>
        public static string EnterText(QueueButtonMode mode, bool canStartNow)
            => !EnterQueues(mode, canStartNow) ? null : mode == QueueButtonMode.Add ? AddText : RemoveText;

        /// <summary>Enter가 대기열 단추를 누르는지 (지금 시작할 수 있으면 Enter = 시작 — 담긴 칸은 시작하면 저절로 빠짐).</summary>
        public static bool EnterQueues(QueueButtonMode mode, bool canStartNow) => mode != QueueButtonMode.None && !canStartNow;

        // ---------------- 배지 ----------------

        /// <summary>노드 배지 글 (차례 1부터, 0 = 없음 → null).</summary>
        /// <remarks>2026-11-30 화면 확인: 동그라미 숫자 (①) 글자는 칩 안에서 너무 작음 → 밝은 칩 + 굵은 숫자 (<see cref="ResearchNodeGraphic.TagHeight"/>).</remarks>
        public static string Tag(int order) => order <= 0 ? null : order.ToString();

        private static readonly string[] Circled = { "①", "②", "③", "④", "⑤" };

        /// <summary>카드 · 목록 글의 차례 (동그라미 숫자 — 글 속에서는 Lv 숫자와 섞이지 않게).</summary>
        public static string Order(int order) => order <= 0 ? "" : order <= Circled.Length ? Circled[order - 1] : order.ToString();

        /// <summary>④ 학습 경로 칸 배지 = 담은 수 / 익힌 칸 수 (익히기 전 = null).</summary>
        public static string CountTag(StationSimulation sim)
        {
            var q = Of(sim);
            if (q == null)
                return null;
            int slots = q.LearnedSlots;
            return slots > 0 ? CountText(q.Count, slots) : null;
        }

        private static readonly string[,] CountCache = new string[6, 6];

        /// <summary>"n/m" (작은 수는 한 번 만들고 다시 씀 — 0.25초마다 할당 없게).</summary>
        private static string CountText(int n, int m)
        {
            if (n < 0 || m < 0 || n >= CountCache.GetLength(0) || m >= CountCache.GetLength(1))
                return $"{n}/{m}";
            return CountCache[n, m] ??= $"{n}/{m}";
        }

        // ---------------- 카드 글 ----------------

        /// <summary>
        /// 노드 카드 한 줄 (키 줄 앞): 담김 = "대기열 ② · (기다리는 까닭)", 넣을 수 있음 = "대기열 1/3 · 넣으면 …", 가득 참 = "대기열이 가득 참 (3/3)" (지금 시작할 수 없을 때만), 그 밖 = null.
        /// </summary>
        public static string CardLine(StationSimulation sim, ResearchQueueEntry entry, QueueButtonMode mode, bool canStartNow)
        {
            var q = Of(sim);
            if (q == null || !entry.IsValid || !q.Learned)
                return null;
            int index = q.IndexOf(entry);
            if (index >= 0)
                return $"\n<size=82%>{HudTheme.Icon("research")} <b>대기열 {Order(index + 1)}</b> · {StatusOf(sim, q, index, true)}</size>";
            int slots = q.LearnedSlots;
            if (mode == QueueButtonMode.Add)
                return $"\n<size=82%><color={HudText.Muted}>대기열 {q.Count}/{slots} · 넣으면 연구소가 빌 때 저절로 시작 (자원 보호선 지킴 · 연구 포인트 없이)</color></size>";
            if (!canStartNow && q.CanAdd(entry) == ResearchQueueAdd.Full)
                return $"\n<size=82%>{HudTheme.Icon("warning")} <color={HudText.Orange}>대기열이 가득 참 ({q.Count}/{slots})</color></size>";
            return null;
        }

        /// <summary>
        /// 담긴 칸 하나의 지금 상태 글: 멈춤 (처리 모듈) · 자원을 모으는 중 (보호선 줄) · 조건 기다림 (까닭) · 앞 차례를 기다림 · 연구소가 비면 시작.
        /// full = 노드 카드 한 줄 (멈춤 · 보호선 줄을 다 씀), 아니면 ④ 칸 목록 한 줄 (짧게 — 멈춤은 목록 맨 위 한 줄로 따로, 카드가 길어지지 않게).
        /// </summary>
        public static string StatusOf(StationSimulation sim, ResearchQueueRule q, int index, bool full)
        {
            if (q == null || index < 0 || index >= q.Count)
                return "";
            if (!q.Active)
                return full ? $"{HudTheme.Icon("pause")} <color={HudText.Orange}>{GiverModuleName(sim)} 가동 중일 때만 돎 · 지금 멈춤</color>" : $"<color={HudText.Muted}>멈춤</color>";
            if (q.Wait == ResearchQueueWait.Resources && q.WaitIndex == index)
                return full
                    ? $"<color={HudText.Orange}>{AutomationSystem.WaitLine(sim.Automation, q.WaitingResource, q.WaitingShortfall, "시작")}</color>"
                    : $"{HudTheme.Icon(q.WaitingResource)}<color={HudText.Orange}>모으는 중 (+{System.Math.Ceiling(q.WaitingShortfall):0})</color>";
            string reason = EntryReason(sim, q.Entries[index]);
            if (reason != null)
                return $"<color={HudText.Muted}>{(full ? "조건 기다림" : "기다림")} · {reason}</color>";
            if (q.Wait == ResearchQueueWait.Resources && q.WaitIndex >= 0 && index > q.WaitIndex)
                return $"<color={HudText.Muted}>{(full ? "앞 차례가 자원을 모으는 중" : "앞 차례를 기다림")}</color>";
            return $"<color={HudText.Muted}>{(full ? "연구소가 비면 저절로 시작" : "연구소가 비면 시작")}</color>";
        }

        /// <summary>그 칸이 조건 (앞 레벨 · 앞 단계 · 등급 · 인구 · 판 고리 · 분야 레벨 · 모듈)을 기다리면 그 까닭 (옛 창 · 카드와 같은 글), 아니면 null.</summary>
        public static string EntryReason(StationSimulation sim, ResearchQueueEntry e)
        {
            if (sim == null || !e.IsValid)
                return null;
            var ex = sim.ResearchExpansion;
            switch (e.Kind)
            {
                case ResearchQueueKind.Level:
                {
                    int level = sim.Research.GetLevel(e.Category);
                    if (e.Step > level + 1)
                        return $"Lv.{e.Step - 1} 먼저";
                    var r = sim.CanStartResearch(e.Category);
                    return r == ResearchStartResult.GradeTooLow || r == ResearchStartResult.PopulationTooLow || r == ResearchStartResult.Gated
                        ? ResearchActions.Reason(sim, r, e.Category, e.Step) : null;
                }
                case ResearchQueueKind.Linked:
                {
                    if (ex == null)
                        return null;
                    var r = ex.CanStart(e.Linked);
                    return r == ExpansionStartResult.LevelTooLow || r == ExpansionStartResult.ModuleMissing ? ResearchActions.LinkedReason(sim, r, e.Linked) : null;
                }
                default:
                {
                    if (ex == null)
                        return null;
                    if (e.Step != ex.NextTier(e.Bridge))
                        return $"{e.Step - 1}차 먼저";
                    var r = ex.CanStart(e.Bridge, e.Step);
                    return r == ExpansionStartResult.LevelTooLow || r == ExpansionStartResult.PreviousTierMissing ? ResearchActions.BridgeReason(sim, r, e.Bridge, e.Step) : null;
                }
            }
        }

        /// <summary>대기열을 돌리는 모듈 이름 (칸을 준 연계 연구의 필요 모듈 — 학습 경로 = AI 중추, 없으면 "처리 모듈").</summary>
        public static string GiverModuleName(StationSimulation sim)
        {
            var linked = sim?.ResearchExpansion?.Linked;
            if (linked != null)
                for (int i = 0; i < linked.Count; i++)
                    if (ResearchAutomationRow.GivesQueue(linked[i]) && linked[i].RequiredModule != null)
                        return linked[i].RequiredModule.DisplayName;
            return "처리 모듈";
        }

        /// <summary>
        /// ④ 학습 경로 칸 카드 목록 (익힌 뒤, 한 줄씩 짧게 — 카드가 자동화 카드 자리 시험 크기 안에 들게): 머리 "대기열 n/m · 앞에서부터 저절로 · 보호선 지킴",
        /// 멈춤 한 줄 (AI 중추), 담긴 칸마다 "① 이름 · 상태", 끝 줄 = 빈칸 수 · (비었으면) 넣는 법 · 저절로 시작한 수. 익히기 전 = 빈 글.
        /// </summary>
        public static string ListText(StationSimulation sim)
        {
            var q = Of(sim);
            int slots = q != null ? q.LearnedSlots : 0;
            if (slots <= 0)
                return "";
            var sb = new StringBuilder(384);
            sb.Append($"\n<b>대기열 {CountText(q.Count, slots)}</b>  <size=82%><color={HudText.Muted}>앞에서부터 저절로 · 보호선 지킴</color></size>");
            if (!q.Active)
                sb.Append($"\n<size=84%>{HudTheme.Icon("pause")} <color={HudText.Orange}>{GiverModuleName(sim)} 가동 중일 때만 돎 · 지금 멈춤</color></size>");
            for (int i = 0; i < q.Count; i++)
                sb.Append($"\n{Order(i + 1)} <b>{q.Entries[i].DisplayName}</b>  <size=82%>{StatusOf(sim, q, i, false)}</size>");
            var tail = new StringBuilder(96);
            if (q.Count < slots)
                tail.Append($"빈칸 {slots - q.Count}");
            if (q.Count == 0)
                tail.Append($" · 노드 카드의 [{AddText}]로 담음");
            if (q.StartedCount > 0)
                tail.Append(tail.Length > 0 ? " · " : "").Append($"지금까지 저절로 시작 {q.StartedCount}번");
            if (tail.Length > 0)
                sb.Append($"\n<size=82%><color={HudText.Muted}>{tail}</color></size>");
            return sb.ToString();
        }

        // ---------------- HUD ----------------

        /// <summary>HUD 연구 추적기 한 줄 (담긴 칸이 있을 때만): "대기열 2/3  다음 생산 Lv.4" + 멈춤 · 자원 모으는 중 · 조건 기다림. 없으면 null.</summary>
        public static string TrackerLine(StationSimulation sim)
        {
            var q = Of(sim);
            if (q == null || q.Count == 0)
                return null;
            string tail = !q.Active ? $"  {HudTheme.Icon("pause")}<color={HudText.Orange}>멈춤</color>"
                : q.Wait == ResearchQueueWait.Resources ? $"  <color={HudText.Orange}>{HudTheme.Icon(q.WaitingResource)} 모으는 중</color>"
                : q.Wait == ResearchQueueWait.Blocked ? $"  <color={HudText.Muted}>조건 기다림</color>" : "";
            return $"<color={HudTheme.AccentHex}>대기열</color> {CountText(q.Count, q.LearnedSlots)}  <color={HudText.Muted}>다음</color> {q.Entries[0].DisplayName}{tail}";
        }

        /// <summary>
        /// ⑩-1 무료 몫 HUD 알림 칩 글 (연구 추적기 바로 아래, 판 데이터 등급부터 — <see cref="ResearchStartable.IdleNotice"/>):
        /// "연구소가 쉬고 있어요 · 시작 가능 N · [T]" (아이콘 + 글 + 키 — 색만으로 알리지 않음).
        /// </summary>
        public static string IdleChipText(int startable, string key)
            => $"{HudTheme.Icon("research")} 연구소가 쉬고 있어요 · <color={HudText.Muted}>시작 가능</color> <b>{(startable > 9 ? "9+" : startable.ToString())}</b>  {ControlHints.Cap(key)}";
    }
}
