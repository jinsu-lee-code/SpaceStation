using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>연구 화면 ⑩-4 전력이 모자랄 때 (정수가 세이브 (<see cref="PowerPrioritySystem"/> 상태)에 들어가므로 끝에만 덧붙임).</summary>
    public enum PowerShedMode
    {
        /// <summary>고르게 낮춤 — 전력을 쓰는 모든 모듈의 효율이 함께 떨어짐 (지금 그대로 · 기본).</summary>
        Even = 0,
        /// <summary>차례대로 끄기 — 정한 분류 차례대로 모듈을 꺼서 남은 모듈은 제 효율로.</summary>
        Ordered = 1,
    }

    /// <summary>자원 틱이 넘기는 이번 틱 전력 형편 (끄기 전 — 입력 부족으로 멈춘 모듈은 뺌, 낮밤 · 폭풍 · 파손 배율 반영).</summary>
    public struct PowerBudget
    {
        /// <summary>발전 (보조 발전 · 배터리 방전 제외).</summary>
        public float Supply;
        /// <summary>보조 발전 (연료전지) 최대 출력 — 모자랄 때만 돎.</summary>
        public float OnDemandMax;
        public float BatteryCharge;
        public float BatteryCapacity;
        /// <summary>배터리 충방전 최대 (초당).</summary>
        public float BatteryRate;
        /// <summary>모듈 밖 수요 (진행 중인 연구 — 끄지 않음).</summary>
        public float FixedDemand;
        /// <summary>모듈 수요 배율 (정책).</summary>
        public float DemandScale;
        public float Dt;
    }

    /// <summary>⑩-4 끄기 판단에 쓰는 판 데이터 (<see cref="ResearchExpansionConfig"/> ⑩-4 칸).</summary>
    public struct PowerShedTuning
    {
        /// <summary>부하 분산 (미리 끄기): 이 초 안에 모자랄 것 같으면 지금 끔.</summary>
        public float LookAhead;
        /// <summary>다시 켤 때: 배터리가 다시 켤 모듈까지 이 초 동안 버텨야 함.</summary>
        public float Hold;
        /// <summary>다시 켤 때 수요에 더하는 여유 비율.</summary>
        public float Margin;
        /// <summary>부하 분산: 배터리를 저장량의 이 비율 아래로 쓰지 않음.</summary>
        public float Reserve;

        /// <summary>설정이 없을 때 (= <see cref="ResearchExpansionConfig"/> 기본값과 같음).</summary>
        public static PowerShedTuning Default => new PowerShedTuning { LookAhead = 20f, Hold = 30f, Margin = 0.05f, Reserve = 0.1f };
    }

    /// <summary>끄는 차례 줄 하나 (자원 틱 목록 번호 · 수요 (배율 뒤) · 분류 차례 · 꺼짐).</summary>
    public struct PowerShedEntry
    {
        public int Index;
        public float Demand;
        public int Rank;
        public bool Shed;

        public PowerShedEntry(int index, float demand, int rank, bool shed)
        {
            Index = index;
            Demand = demand;
            Rank = rank;
            Shed = shed;
        }
    }

    /// <summary>⑩-4 전력이 모자랄 때 끌 모듈을 정하는 쪽 (<see cref="ResourceSimulation.PowerShedding"/>). 꺼짐 (<see cref="Active"/> = false)이면 자원 틱이 부르지 않음 = 지금 그대로.</summary>
    public interface IPowerShedder
    {
        bool Active { get; }

        /// <summary>demands[k] = 자원 틱 목록 k번 모듈의 전력 수요 (입력 부족으로 멈춤 = 0, 정책 배율 전). 끌 모듈은 shed[k] = true. 하나라도 끄면 true.</summary>
        bool Decide(in PowerBudget budget, IReadOnlyList<float> demands, List<bool> shed);
    }

    /// <summary>
    /// 연구 화면 ⑩-4 전력 배분 우선순위 (docs/DESIGN_research_screen.md 2-6 "중형: 부족할 때 끄는 순서를 손으로 정함 / 부하 분산 (다리): 부족 예측 때 저절로", 2026-11-30) — 순수 판정 (시험 PowerPriorityTests).
    /// - 지금 (끈 상태): 전력이 모자라면 전력을 쓰는 모든 모듈의 효율이 함께 떨어짐 (<see cref="ResourceSimulation.PowerEfficiency"/>, 최소 효율까지) — 끄는 순서는 없음.
    /// - 차례대로 끄기: 건설 탭 분류 넷 (<see cref="AutomationSystem.RuleCategories"/>)의 끄는 차례대로, 같은 분류 안에서는 나중에 지은 것부터 모듈을 꺼서 남은 수요가 전력 안에 들게.
    ///   끄지 않음 (<see cref="IsProtected"/>): 코어 · 철거 못 하는 모듈 · 발전 · 배터리 · 생명 유지 (산소 · 물 · 식량 생산) — 이들은 지금 규칙 그대로 (남은 전력으로 효율).
    /// - 끄기 = 지금 모자람 (<see cref="Covers"/> 한 틱: 발전 + 보조 발전 + 배터리 방전 &lt; 수요). 다시 켜기 = 배터리가 켤 모듈까지 <see cref="PowerShedTuning.Hold"/>초를 버티고
    ///   수요 + 여유 비율도 될 때만, 중요한 차례 (늦게 끄는 것)부터 — 끄는 기준보다 늘 엄격해 깜빡거리지 않음.
    /// - 부하 분산 1차 (<see cref="ResearchEffects.PowerPriorityAuto"/>, 미리): <see cref="PowerShedTuning.LookAhead"/>초 뒤까지 발전 추세 (떨어지는 쪽만) · 배터리 (저장량의
    ///   <see cref="PowerShedTuning.Reserve"/> 남김)로 버티지 못할 것 같으면 지금 끔.
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    public static class PowerPriority
    {
        /// <summary>판정 여유 (전력 · 초당).</summary>
        public const float Tolerance = 1e-4f;

        /// <summary>차례를 정하는 분류 (건설 탭 넷 = 분류 규칙과 같음 — 진화 탭은 에셋에 쓰지 않음).</summary>
        public static IReadOnlyList<ModuleCategory> Categories => AutomationSystem.RuleCategories;

        /// <summary>기본 끄는 차례 (먼저 끄는 것부터): 산업 → 방어 → 생활 → 생산 (생산의 전력 소비 모듈은 대부분 생명 유지라 끄지 않음).</summary>
        public static readonly ModuleCategory[] DefaultOrder = { ModuleCategory.Industry, ModuleCategory.Defense, ModuleCategory.Life, ModuleCategory.Power };

        /// <summary>
        /// 끄지 않는 모듈: 코어 · 철거 못 하는 모듈 · 발전 (보조 발전 포함) · 배터리 · 생명 유지 (산소 · 물 · 식량을 만드는 모듈). 끄면 전력이 더 모자라거나 주민이 위험해짐.
        /// </summary>
        public static bool IsProtected(ModuleData data, bool core)
        {
            if (data == null || core || !data.Removable)
                return true;
            if (data.BatteryCapacity > 0f || data.BatteryRate > 0f)
                return true;
            foreach (var a in data.Production)
            {
                if (a.Amount <= 0f)
                    continue;
                if (a.Type == ResourceType.Power || a.Type == ResourceType.Oxygen || a.Type == ResourceType.Water || a.Type == ResourceType.Food)
                    return true;
            }
            return false;
        }

        /// <summary>그 모듈의 전력 소비 (자료 값 — 배율 전, 없으면 0).</summary>
        public static float PowerUse(ModuleData data)
        {
            float total = 0f;
            if (data == null)
                return total;
            foreach (var a in data.Consumption)
            {
                if (a.Type == ResourceType.Power)
                    total += a.Amount;
            }
            return total;
        }

        /// <summary>끄는 차례 (0 = 먼저 끔). 차례에 없는 분류 = 맨 뒤.</summary>
        public static int Rank(IReadOnlyList<ModuleCategory> order, ModuleCategory category)
        {
            for (int i = 0; i < order.Count; i++)
                if (order[i] == category)
                    return i;
            return order.Count;
        }

        /// <summary>순서가 분류 넷을 한 번씩 담은 차례인지 (세이브 · 설정 검사).</summary>
        public static bool IsValidOrder(IReadOnlyList<ModuleCategory> order)
        {
            if (order == null || order.Count != Categories.Count)
                return false;
            foreach (var c in Categories)
            {
                int n = 0;
                foreach (var o in order)
                    if (o == c)
                        n++;
                if (n != 1)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// 발전 · 보조 발전 · 배터리가 horizon초 동안 수요 (× (1 + margin))를 버티는지: 발전은 떨어지는 추세 (slope &lt; 0)만 따라감 (오르는 것은 믿지 않음),
        /// 배터리는 충방전 속도 안에서 · 저장량 × reserveRatio를 남기고 낼 수 있는 만큼. horizon = 한 틱이면 지금 자원 틱이 모자라는지와 같음.
        /// </summary>
        public static bool Covers(in PowerBudget b, float demand, float horizon, float reserveRatio, float margin, float slope)
        {
            float k = demand * (1f + Math.Max(0f, margin));
            float h = Math.Max(horizon, 1e-6f);
            float s = Math.Max(0f, b.Supply);
            float sEnd = Math.Max(0f, s + Math.Min(0f, slope) * h);
            float o = Math.Max(0f, b.OnDemandMax);
            float endDeficit = k - sEnd - o;
            if (endDeficit <= Tolerance)
                return true; // 발전만으로 끝까지 됨
            if (endDeficit > Math.Max(0f, b.BatteryRate) + Tolerance)
                return false; // 배터리 방전 속도를 넘음
            float avgDeficit = Math.Max(0f, k - (s + sEnd) * 0.5f - o);
            float reserve = Math.Max(0f, reserveRatio) * Math.Max(0f, b.BatteryCapacity);
            return avgDeficit <= Math.Max(0f, b.BatteryCharge - reserve) / h + Tolerance; // 그동안 배터리가 낼 수 있는 평균 (초당, 남길 몫 아래면 0)
        }

        /// <summary>끄지 않고 버티는지 (지금 한 틱 + 부하 분산이면 앞으로 <see cref="PowerShedTuning.LookAhead"/>초).</summary>
        public static bool FitsNow(in PowerBudget b, float demand, bool predictive, float slope, in PowerShedTuning t)
        {
            if (!Covers(b, demand, b.Dt, 0f, 0f, 0f))
                return false;
            return !predictive || Covers(b, demand, Math.Max(t.LookAhead, b.Dt), t.Reserve, 0f, slope);
        }

        /// <summary>다시 켜도 되는지 (배터리가 <see cref="PowerShedTuning.Hold"/>초 · 수요 + 여유 — <see cref="FitsNow"/>보다 늘 엄격).</summary>
        public static bool FitsRestore(in PowerBudget b, float demand, bool predictive, float slope, in PowerShedTuning t)
        {
            float hold = Math.Max(t.Hold, b.Dt);
            if (!Covers(b, demand, hold, 0f, t.Margin, 0f))
                return false;
            return !predictive || Covers(b, demand, Math.Max(hold, t.LookAhead), t.Reserve, t.Margin, slope);
        }

        /// <summary>
        /// 끄기 · 다시 켜기를 정함 (ordered = 끄는 차례 순 — 먼저 끄는 것부터, Shed = 지난 틱에 꺼짐. totalDemand = 끄기 전 모든 수요 (배율 뒤, 끄지 않는 모듈 · 연구 포함)).
        /// 모자라면 차례대로 더 끄고 (그 틱엔 다시 켜지 않음), 버티면 꺼 둔 것 가운데 중요한 차례 (뒤)부터 다시 켬 — 켤 수 없는 것이 나오면 거기서 멈춤 (차례를 지킴).
        /// </summary>
        public static void Plan(in PowerBudget b, float totalDemand, List<PowerShedEntry> ordered, bool predictive, float slope, in PowerShedTuning t)
        {
            float kept = totalDemand;
            for (int i = 0; i < ordered.Count; i++)
                if (ordered[i].Shed)
                    kept -= ordered[i].Demand;
            bool added = false;
            for (int i = 0; i < ordered.Count && !FitsNow(b, kept, predictive, slope, t); i++)
            {
                if (ordered[i].Shed)
                    continue;
                var e = ordered[i];
                e.Shed = true;
                ordered[i] = e;
                kept -= e.Demand;
                added = true;
            }
            if (added)
                return;
            for (int i = ordered.Count - 1; i >= 0; i--)
            {
                if (!ordered[i].Shed)
                    continue;
                if (!FitsRestore(b, kept + ordered[i].Demand, predictive, slope, t))
                    break;
                var e = ordered[i];
                e.Shed = false;
                ordered[i] = e;
                kept += e.Demand;
            }
        }

        /// <summary>끄는 차례 정렬: 분류 차례 → 같은 분류 안에서는 나중에 지은 것 (자원 틱 목록 = 그리드 순서의 뒤)부터.</summary>
        public static int CompareShedOrder(PowerShedEntry a, PowerShedEntry b)
            => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : b.Index.CompareTo(a.Index);
    }
}
