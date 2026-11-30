using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEngine;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 연구 화면 ⑩-2 다음 위험 예고 (2026-11-30, docs/DESIGN_research_screen.md 2-6 "다음 위험 예고" · 2-3 사고 대응 훈련):
    /// - 무료 몫 (판 데이터 등급부터): 방 상태 화면에 "사고 잦음" 칩 — 그 방에서 뽑힐 무게가 기준 (판 데이터) 이상인 사고 종류 (<see cref="FrequentKinds"/>).
    /// - 연구 몫 (사고 대응 훈련): 다음 사고 방 · 종류 + 남은 시간 (<see cref="TryGetForecast"/>) — 사고 난수 (<see cref="CopyableRandom"/>)의 복사본으로
    ///   TrySpawn과 같은 순서 (방 순서 → 방마다 종류 뽑기, 같은 함수 <see cref="SpawnRooms"/> · <see cref="PickIn"/>)를 미리 따라감. 원래 난수 · 시계는 읽기만 →
    ///   예고를 켜든 끄든 사고 시각 · 종류 · 난수 순서가 같음 (예고는 보이기만, 세이브 없음).
    /// 예고는 "지금 그대로면": 플레이어가 다른 방으로 가거나 옆방이 새로 지어지거나 · 열 · 이웃이 바뀌면 다음 계산에서 바뀜, 뽑힌 종류의 소품 자리를 못 찾으면
    /// (드묾) 실제로는 그 방의 다른 종류 · 다음 방. 사고 중 (다음 간격은 끝난 뒤 정함) · 튜토리얼 중 (저절로 안 생김)에는 예고 없음.
    /// </summary>
    public sealed partial class InteriorIncidents
    {
        /// <summary>지금 내부의 사고 (밖이면 null) — 방 상태 화면 (<see cref="InteriorStatusScreens"/>)이 읽음.</summary>
        public static InteriorIncidents Current { get; private set; }

        private CopyableRandom _forecastRng;
        private readonly List<ModuleInstance> _forecastRooms = new List<ModuleInstance>();
        private readonly List<ModuleInstance> _forecastNeighbors = new List<ModuleInstance>();
        private readonly List<InnerHit> _forecastHits = new List<InnerHit>();
        private readonly List<InnerHit> _noticeHits = new List<InnerHit>();
        private Func<ModuleInstance, System.Random, IncidentKind?> _forecastPick;
        private int _forecastFrame = -1;
        private bool _forecastHas;
        private ModuleInstance _forecastRoom;
        private IncidentKind _forecastKind;

        /// <summary>
        /// 사고를 찾아볼 방 (TrySpawn · 예고 공통): 지금 방이 내부 배치에 있으면 지은 옆방들 (그리드 이웃 순서) → <see cref="InteriorIncidentRules.OrderRooms{T}"/>로 섞고 지금 방을 넣음.
        /// 지금 방이 없으면 false (뽑지 않음).
        /// </summary>
        private bool SpawnRooms(System.Random rng, bool forced, List<ModuleInstance> rooms, List<ModuleInstance> neighbors)
        {
            rooms.Clear();
            if (_layout == null || CurrentRoom == null || !_layout.Contains(CurrentRoom))
                return false;
            _station.Grid.GetNeighborModules(CurrentRoom, neighbors);
            foreach (var n in neighbors)
            {
                if (_layout.Contains(n) && n != CurrentRoom && _builder.RoomParent(n) != null)
                    rooms.Add(n);
            }
            InteriorIncidentRules.OrderRooms(rng, rooms, CurrentRoom, forced);
            return true;
        }

        /// <summary>그 방에서 종류 하나 뽑기 (TrySpawn · 예고 공통): 무게 (<see cref="Biased"/>) · 차단기 가능 · 직전과 다른 것, 난수 하나.</summary>
        private IncidentKind? PickIn(ModuleInstance room, IReadOnlyList<IncidentKind> kinds, List<InnerHit> hits, bool canTrip, System.Random rng)
            => InteriorIncidentRules.Pick(Biased(kinds, hits, room), canTrip, _last, rng.NextDouble());

        /// <summary>
        /// 다음 사고 예고: 사고가 날 방 · 종류 · 남은 초 (지금 시계 그대로 — 실제 시간, 안에 있는 동안만 줄어듦). 사고 중 · 튜토리얼 중 · 밖 · 뽑힐 방이 없으면 false.
        /// 한 프레임에 한 번만 계산 (방 화면 여럿이 함께 읽음).
        /// </summary>
        public bool TryGetForecast(out ModuleInstance room, out IncidentKind kind, out float secondsLeft)
        {
            room = null;
            kind = default;
            secondsLeft = 0f;
            if (_layout == null || _eye == null || _active != null || TutorialHold)
                return false;
            if (_forecastFrame != Time.frameCount)
            {
                _forecastFrame = Time.frameCount;
                _forecastHas = Plan(out _forecastRoom, out _forecastKind);
            }
            if (!_forecastHas)
                return false;
            room = _forecastRoom;
            kind = _forecastKind;
            secondsLeft = Mathf.Max(0f, _timer);
            return true;
        }

        /// <summary>원래 난수를 복사해 TrySpawn과 같은 순서로 따라감 (원래 난수 · 시계는 그대로).</summary>
        private bool Plan(out ModuleInstance room, out IncidentKind kind)
        {
            room = null;
            kind = default;
            if (_forecastRng == null)
                _forecastRng = _rng.Copy();
            else
                _forecastRng.CopyFrom(_rng);
            if (!SpawnRooms(_forecastRng, false, _forecastRooms, _forecastNeighbors))
                return false;
            if (_forecastPick == null)
            {
                _forecastPick = (r, rng) =>
                {
                    var kinds = KindsFor(r);
                    HitsFor(r, _forecastHits);
                    return PickIn(r, kinds, _forecastHits, InteriorIncidentRules.CanTrip(r.Data), rng);
                };
            }
            return InteriorIncidentRules.Predict(_forecastRng, _forecastRooms, _forecastPick, out room, out kind);
        }

        /// <summary>
        /// "사고 잦음" (무료 몫): 그 방에서 낼 수 있는 종류 가운데 뽑힐 무게가 threshold 이상인 것 (<see cref="InteriorIncidentRules.FrequentKinds"/>, TrySpawn과 같은 무게 · 같은 종류 표).
        /// 내부 배치에 없는 방 = 없음.
        /// </summary>
        public bool FrequentKinds(ModuleInstance room, float threshold, List<IncidentKind> result)
        {
            result.Clear();
            if (room == null || _layout == null || !_layout.Contains(room))
                return false;
            var kinds = KindsFor(room);
            HitsFor(room, _noticeHits);
            bool filterFrequent = Has(_noticeHits, InnerFace.FilterFrequent);
            var heat = Sim.Heat;
            return InteriorIncidentRules.FrequentKinds(kinds, k => InteriorIncidentRules.KindWeight(k, filterFrequent, heat, room),
                InteriorIncidentRules.CanTrip(room.Data), threshold, result) > 0;
        }

        /// <summary>개발 메뉴 (확인용): 다음 사고까지 남은 시간을 seconds 이하로 (사고 중 · 튜토리얼 중이면 안 함). 바꿨으면 true.</summary>
        public bool DevSetTimer(float seconds)
        {
            if (_active != null || TutorialHold)
                return false;
            _timer = Mathf.Min(_timer, Mathf.Max(0f, seconds));
            return true;
        }
    }
}
