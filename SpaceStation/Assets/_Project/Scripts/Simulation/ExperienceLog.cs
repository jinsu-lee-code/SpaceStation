using System;
using System.Collections.Generic;
using SpaceStation.Core;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 연구 화면 ⑧ 해 봄 기록 키 (docs/DESIGN_research_screen.md 2-4). 세이브에 글로 남으므로 바꾸지 않음 (새 키는 더하기만).
    /// 기록은 그 일이 실제로 일어나는 곳이 <see cref="ExperienceLog.Mark(string)"/>만 부름 — 기록이 다른 시스템을 고치지 않음.
    /// </summary>
    public static class ExperienceKeys
    {
        /// <summary>현장 긴급 수리 완료 (내부 1인칭 — <c>StationRepairs.TryFieldRepair</c> 완료).</summary>
        public const string FieldRepair = "field-repair";
        /// <summary>사고 처리 앞머리 — 뒤에 종류 (<see cref="Incident"/>).</summary>
        public const string IncidentPrefix = "incident:";
        /// <summary>주민 요청을 들어줌.</summary>
        public const string Request = "request";
        /// <summary>광맥 하나를 다 캠 (타이쿤판 광맥).</summary>
        public const string VeinExhausted = "vein-exhausted";
        /// <summary>가동 중이던 모듈이 끊겨 멈춤 (가지가 끊김).</summary>
        public const string BranchCut = "branch-cut";
        /// <summary>2단계 탑승 체험 (관람차 · 회전목마 · 후룸 · 은하철도에 탐).</summary>
        public const string Ride2 = "ride:2";
        /// <summary>
        /// 연구 화면 ⑩-8 명소 등록: 탄 탈것 모듈 종류 앞머리 — 뒤에 모듈 에셋 이름 (<see cref="RideAt"/>, 예 ride:2:MD_Evo_FoodFactory).
        /// <see cref="Ride2"/>와 함께 남음 (탈것 승객 연구가 있는 판만 — <c>LandmarkEventSystem.MarkRide</c>).
        /// </summary>
        public const string RidePrefix = "ride:2:";
        /// <summary>직함 승진 (오른 주민 한 명마다 1).</summary>
        public const string Promotion = "promotion";
        /// <summary>미니게임 한 판 완료 앞머리 — 뒤에 체험 id (<see cref="Game"/>).</summary>
        public const string GamePrefix = "game:";
        /// <summary>침입 드론을 직접 끔 (한 대마다 1).</summary>
        public const string DroneOff = "drone-off";

        /// <summary>사고 처리 키 (종류 이름 소문자, 예 incident:leak).</summary>
        public static string Incident(IncidentKind kind) => IncidentPrefix + kind.ToString().ToLowerInvariant();

        /// <summary>미니게임 완료 키 (예 game:starfall).</summary>
        public static string Game(string id) => GamePrefix + id;

        /// <summary>⑩-8 그 탈것 모듈 종류를 탄 기록 키 (모듈 에셋 이름, 예 ride:2:MD_Evo_FoodFactory).</summary>
        public static string RideAt(string moduleAssetName) => RidePrefix + moduleAssetName;
    }

    /// <summary>
    /// 연구 화면 ⑧ 해 봄 기록 (docs/DESIGN_research_screen.md 2-4, 사용자 결정 2026-11-29 Q12 "해 보면 저절로 켜짐"): 키별 횟수.
    /// - 각 시스템 · 내부 체험이 그 일이 일어난 순간 <see cref="Mark(string)"/>만 부름 (기록은 읽기 · 셈만, 다른 시스템을 고치지 않음).
    /// - <see cref="Marked"/>를 연구 확장 (<see cref="ResearchExpansionSystem"/>)이 듣고 해 봄형 연계 연구를 켬.
    /// - 세이브 키 <see cref="SystemKey"/> (기록이 없으면 저장 칸 없음 = 전과 같음, 옛 세이브 = 빈 기록 → 바깥 비용으로 열거나 다시 해 보면 됨 — 막히지 않음, R3).
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    public sealed class ExperienceLog : StationSystem
    {
        public const string SystemKey = "experience";

        private readonly SortedDictionary<string, int> _counts = new SortedDictionary<string, int>(StringComparer.Ordinal);

        /// <summary>(키, 새 횟수) — 기록이 늘 때마다.</summary>
        public event Action<string, int> Marked;

        /// <summary>
        /// (키, 앞 횟수, 새 횟수) — 기록이 늘 때마다 <see cref="Marked"/> 바로 앞에. 연구 확장이 "이번 기록으로 조건이 막 찼는지"를 가를 때
        /// (연구 화면 ⑧ 해 봄 완료 알림, 사용자 결정 2026-11-30 — 여러 번 한꺼번에 기록해도 앞 횟수를 알 수 있게).
        /// </summary>
        public event Action<string, int, int> MarkedFrom;

        public override string Key => SystemKey;

        /// <summary>기록된 키와 횟수 (키 순서).</summary>
        public IReadOnlyDictionary<string, int> Counts => _counts;

        /// <summary>그 키의 횟수 (없으면 0).</summary>
        public int Count(string key) => key != null && _counts.TryGetValue(key, out int n) ? n : 0;

        /// <summary>한 번 해 봄.</summary>
        public void Mark(string key) => Mark(key, 1);

        /// <summary>times 번 해 봄 (승진처럼 한꺼번에 여럿). 빈 키 · 0 이하는 무시.</summary>
        public void Mark(string key, int times)
        {
            if (string.IsNullOrEmpty(key) || times <= 0)
                return;
            int before = Count(key);
            int n = before + times;
            _counts[key] = n;
            MarkedFrom?.Invoke(key, before, n);
            Marked?.Invoke(key, n);
        }

        // ---------------- 세이브 ----------------

        [Serializable]
        private sealed class State
        {
            public List<string> Keys = new List<string>();
            public List<int> Counts = new List<int>();
        }

        public override string Capture(Func<ModuleInstance, int> indexOf)
        {
            if (_counts.Count == 0)
                return null;
            var s = new State();
            foreach (var pair in _counts)
            {
                s.Keys.Add(pair.Key);
                s.Counts.Add(pair.Value);
            }
            return JsonUtility.ToJson(s);
        }

        /// <summary>복원: 저장된 횟수와 지금 횟수 중 큰 쪽 (알림 없음 — 연구 확장은 틱에서 다시 봄).</summary>
        public override void Restore(string state, Func<int, ModuleInstance> moduleAt)
        {
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            if (s == null || s.Keys == null || s.Counts == null)
                return;
            for (int i = 0; i < s.Keys.Count && i < s.Counts.Count; i++)
            {
                string key = s.Keys[i];
                if (string.IsNullOrEmpty(key) || s.Counts[i] <= 0)
                    continue;
                _counts[key] = Math.Max(Count(key), s.Counts[i]);
            }
        }
    }
}
