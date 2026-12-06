using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>13-1 절정 결과 3등급 (REDESIGN P3-2). 합격/불합격이 아니라 결과가 갈리고, 어느 쪽이든 다음 장으로 넘어간다 (P3-3).</summary>
    public enum ChapterOutcome
    {
        /// <summary>깔끔히 버팀.</summary>
        Clean,
        /// <summary>피해를 입고 버팀.</summary>
        Hurt,
        /// <summary>일부를 잃음.</summary>
        Lost,
    }

    /// <summary>
    /// 13-1 절정 사건 하나 (순수 C#). 종류마다 진행과 결과 판정을 따로 가진다 (사용자 결정 2026-10-15: 절정마다 전용 기준).
    /// <see cref="ChapterSystem"/>이 절정 단계에서 매 틱 진행시키고, <see cref="Finished"/>가 되면 <see cref="Outcome"/>을 읽는다.
    /// </summary>
    public abstract class ChapterClimax
    {
        protected StationSimulation Sim { get; private set; }
        protected ChapterClimaxSettings Settings { get; private set; }

        public bool Finished { get; protected set; }
        public ChapterOutcome Outcome { get; protected set; }
        /// <summary>결과 사유 한 줄 (결과 화면).</summary>
        public string Summary { get; protected set; } = "";
        /// <summary>진행 표시 (0~1).</summary>
        public virtual float Progress => Finished ? 1f : 0f;
        /// <summary>진행 중 안내 한 줄 (HUD).</summary>
        public virtual string Status => "";

        public static ChapterClimax Create(ChapterClimaxKind kind)
        {
            switch (kind)
            {
                case ChapterClimaxKind.MeteorBarrage:
                    return new MeteorBarrageClimax();
                case ChapterClimaxKind.LongNight:
                    return new LongNightClimax();
                case ChapterClimaxKind.DirectionalShower:
                    return new DirectionalShowerClimax();
                case ChapterClimaxKind.GreatMigration:
                    return new GreatMigrationClimax();
                case ChapterClimaxKind.DebrisBand:
                    return new DebrisBandClimax();
                case ChapterClimaxKind.StellarStorm:
                    return new StellarStormClimax();
                case ChapterClimaxKind.Inquiry:
                    return new InquiryClimax();
                case ChapterClimaxKind.Armada:
                    return new ArmadaClimax();
                default:
                    return new NoClimax();
            }
        }

        internal void Attach(StationSimulation sim, ChapterClimaxSettings settings)
        {
            Sim = sim;
            Settings = settings ?? new ChapterClimaxSettings();
        }

        /// <summary>절정 시작 (새로 시작할 때만, 복원은 <see cref="Restore"/>).</summary>
        internal abstract void Begin();

        internal abstract void Tick(float dt);

        /// <summary>절정이 끝나거나 장 틀이 사라질 때 (구독 해제).</summary>
        internal virtual void Detach() { }

        internal virtual string Capture() => null;

        internal virtual void Restore(string state) { }

        protected static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return $"{s / 60}:{s % 60:00}";
        }
    }

    /// <summary>절정 없음: 시작하자마자 '깔끔히 버팀'.</summary>
    internal sealed class NoClimax : ChapterClimax
    {
        internal override void Begin()
        {
            Finished = true;
            Outcome = ChapterOutcome.Clean;
        }

        internal override void Tick(float dt) { }
    }

    /// <summary>
    /// 13-4 1장 절정 '첫 긴 밤' (사용자 결정 2026-10-18): 시작하면 바로 해가 지고 정해진 길이(180초)의 밤이 이어짐
    /// (<see cref="DayNightCycle.OverrideNight"/> — 끝나면 새벽). 밤 동안 운석(파 수 × 파당 개수)을 고르게 나눠 보냄.
    /// 새벽 뒤 정리 시간이 지나면 판정 = 밤 동안 산소 · 물 · 식량 중 하나라도 바닥이었던 시간 + 파괴 개수.
    /// </summary>
    internal sealed class LongNightClimax : ChapterClimax
    {
        private float _start;
        private float _elapsed;
        private int _meteors;
        private float _shortage;
        private int _damaged;
        private int _destroyedAtStart;
        private bool _subscribed;

        private float Night => Settings.NightSeconds;
        private float Total => Night + Settings.SettleSeconds;
        private int Meteors => Settings.Waves;
        private int Destroyed => Math.Max(0, Sim.Session.ModulesDestroyed - _destroyedAtStart);

        public override float Progress => Finished ? 1f : Total > 0f ? Mathf.Clamp01(_elapsed / Total) : 1f;

        public override string Status
        {
            get
            {
                string loss = $"바닥 {Mathf.FloorToInt(_shortage)}초 · 파괴 {Destroyed}"; // 카드 한 줄 (파손 수는 결과 요약에)
                if (_elapsed < Night)
                {
                    int left = Mathf.CeilToInt(Night - _elapsed);
                    return $"새벽까지 {left / 60}:{left % 60:00} · 운석 {_meteors}/{Meteors} · {loss}";
                }
                return $"새벽 · 피해 정리 중 · {loss}";
            }
        }

        internal override void Begin()
        {
            _start = Sim.ElapsedSeconds;
            _elapsed = 0f;
            _meteors = 0;
            _shortage = 0f;
            _damaged = 0;
            _destroyedAtStart = Sim.Session.ModulesDestroyed;
            Sim.DayNight.OverrideNight(_start, Night);
            Subscribe();
        }

        internal override void Tick(float dt)
        {
            if (Finished)
                return;
            _elapsed += dt;
            if (_elapsed <= Night && IsShort())
                _shortage += dt;
            while (_meteors < Meteors && _elapsed >= Night * (_meteors + 1) / (Meteors + 1))
            {
                FireMeteor();
                _meteors++;
            }
            if (_elapsed >= Total)
                Judge();
        }

        private bool IsShort()
        {
            var r = Sim.Resources;
            return r.Population > 0 && (r.IsDepleted(ResourceType.Oxygen) || r.IsDepleted(ResourceType.Water) || r.IsDepleted(ResourceType.Food));
        }

        private void FireMeteor()
        {
            foreach (var e in Sim.EventPool)
            {
                if (!(e is MeteorEventData))
                    continue;
                Sim.ForceNextMeteorHits(Settings.HitsPerWave);
                if (Sim.Events.Trigger(e))
                    return;
                Sim.ForceNextMeteorHits(0);
            }
        }

        private void Judge()
        {
            int destroyed = Destroyed;
            if (destroyed > Settings.HurtMaxDestroyed || _shortage > Settings.HurtMaxShortageSeconds + 1e-3f)
                Outcome = ChapterOutcome.Lost;
            else if (destroyed == 0 && _shortage <= Settings.CleanMaxShortageSeconds + 1e-3f)
                Outcome = ChapterOutcome.Clean;
            else
                Outcome = ChapterOutcome.Hurt;
            Summary = $"생명 유지 바닥 {Mathf.FloorToInt(_shortage)}초 · 파손 {_damaged}개 · 파괴 {destroyed}개";
            Finished = true;
            Detach(); // 덮은 밤 · 새벽은 지우지 않음 (끝난 뒤 원래 새벽까지 낮으로 덮은 구간이 남아 있을 수 있음)
        }

        private void HandleDamaged(DamageInfo info) => _damaged++;

        private void Subscribe()
        {
            if (_subscribed)
                return;
            Sim.Damage.Damaged += HandleDamaged;
            _subscribed = true;
        }

        internal override void Detach()
        {
            if (!_subscribed)
                return;
            Sim.Damage.Damaged -= HandleDamaged;
            _subscribed = false;
        }

        [Serializable]
        private sealed class State
        {
            public float Start;
            public float Elapsed;
            public int Meteors;
            public float Shortage;
            public int Damaged;
            public int DestroyedAtStart;
        }

        internal override string Capture() => JsonUtility.ToJson(new State
        {
            Start = _start,
            Elapsed = _elapsed,
            Meteors = _meteors,
            Shortage = _shortage,
            Damaged = _damaged,
            DestroyedAtStart = _destroyedAtStart,
        });

        internal override void Restore(string state)
        {
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            if (s != null)
            {
                _start = s.Start;
                _elapsed = s.Elapsed;
                _meteors = s.Meteors;
                _shortage = s.Shortage;
                _damaged = s.Damaged;
                _destroyedAtStart = s.DestroyedAtStart;
            }
            Sim.DayNight.OverrideNight(_start, Night); // 덮은 밤은 저장하지 않으므로 다시 덮음
            Subscribe();
        }
    }

    /// <summary>
    /// 13-1 그레이박스 절정: 운석 연타. 일정 간격으로 파(파당 피해 개수 고정)를 보내고, 마지막 파 뒤 정리 시간이 지나면 판정.
    /// 판정 = 절정 동안 파손된 수 · 파괴된 수 — 파괴가 기준을 넘으면 일부를 잃음, 파괴 0 + 파손 기준 이하면 깔끔히, 그 사이는 피해를 입고.
    /// </summary>
    internal sealed class MeteorBarrageClimax : ChapterClimax
    {
        private int _wavesFired;
        private float _timer;
        private float _elapsed;
        private int _damaged;
        private int _destroyedAtStart;
        private bool _subscribed;

        public override float Progress
        {
            get
            {
                if (Finished)
                    return 1f;
                float total = (Settings.Waves - 1) * Settings.WaveInterval + Settings.SettleSeconds;
                return total > 0f ? Mathf.Clamp01(_elapsed / total) : 1f;
            }
        }

        public override string Status => _wavesFired < Settings.Waves
            ? $"운석 {_wavesFired}/{Settings.Waves}파 · 파손 {_damaged} · 파괴 {Destroyed}"
            : $"피해 정리 중 · 파손 {_damaged} · 파괴 {Destroyed}";

        private int Destroyed => Math.Max(0, Sim.Session.ModulesDestroyed - _destroyedAtStart);

        internal override void Begin()
        {
            _wavesFired = 0;
            _timer = 0f; // 첫 파는 바로
            _elapsed = 0f;
            _damaged = 0;
            _destroyedAtStart = Sim.Session.ModulesDestroyed;
            Subscribe();
        }

        internal override void Tick(float dt)
        {
            if (Finished)
                return;
            _elapsed += dt;
            _timer -= dt;
            if (_timer > 0f)
                return;
            if (_wavesFired < Settings.Waves)
            {
                FireWave();
                _wavesFired++;
                _timer = _wavesFired < Settings.Waves ? Settings.WaveInterval : Settings.SettleSeconds;
                return;
            }
            Judge();
        }

        private void FireWave()
        {
            foreach (var e in Sim.EventPool)
            {
                if (!(e is MeteorEventData))
                    continue;
                Sim.ForceNextMeteorHits(Settings.HitsPerWave);
                if (Sim.Events.Trigger(e))
                    return;
                Sim.ForceNextMeteorHits(0);
            }
        }

        private void Judge()
        {
            int destroyed = Destroyed;
            if (destroyed > Settings.HurtMaxDestroyed)
                Outcome = ChapterOutcome.Lost;
            else if (destroyed == 0 && _damaged <= Settings.CleanMaxDamaged)
                Outcome = ChapterOutcome.Clean;
            else
                Outcome = ChapterOutcome.Hurt;
            Summary = $"파손 {_damaged}개 · 파괴 {destroyed}개";
            Finished = true;
            Detach();
        }

        private void HandleDamaged(DamageInfo info) => _damaged++;

        private void Subscribe()
        {
            if (_subscribed)
                return;
            Sim.Damage.Damaged += HandleDamaged;
            _subscribed = true;
        }

        internal override void Detach()
        {
            if (!_subscribed)
                return;
            Sim.Damage.Damaged -= HandleDamaged;
            _subscribed = false;
        }

        [Serializable]
        private sealed class State
        {
            public int Waves;
            public float Timer;
            public float Elapsed;
            public int Damaged;
            public int DestroyedAtStart;
        }

        internal override string Capture() => JsonUtility.ToJson(new State
        {
            Waves = _wavesFired,
            Timer = _timer,
            Elapsed = _elapsed,
            Damaged = _damaged,
            DestroyedAtStart = _destroyedAtStart,
        });

        internal override void Restore(string state)
        {
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            if (s != null)
            {
                _wavesFired = s.Waves;
                _timer = s.Timer;
                _elapsed = s.Elapsed;
                _damaged = s.Damaged;
                _destroyedAtStart = s.DestroyedAtStart;
            }
            Subscribe();
        }
    }

    /// <summary>
    /// 13-5c 2장 절정 '큰 유성우' (사용자 결정 2026-10-18): 예보(길게) → 한 방향 N파 → 곧바로 다른 방향 예보(짧게) → N파 (방향 수만큼, 같은 방향 연속 없음).
    /// 공통 유성우 틀의 특별 유성우(<see cref="MeteorShowerSystem.BeginRaid"/>, 이름 = 절정 제목, M-20)를 써서 예보 · 붉은 면 · 명중 판정이 평소 유성우와 같다.
    /// 예보 중인 평소 유성우는 거두고, 떨어지는 중이면 끝나길 기다림. 마지막 방향 뒤 남은 파손이 모두 고쳐지거나 파괴될 때까지(최대 정리 시간) 기다려 판정:
    /// 깔끔 = 파괴 0 + 막아 낸 비율(포탑 격추 · 실드가 빗겨내 빗나감 · 파손 면역) 기준 이상 / 피해 = 파괴 기준 이하 / 그 밖 = 일부를 잃음. 파손 수는 결과에 정보로만.
    /// </summary>
    internal sealed class DirectionalShowerClimax : ChapterClimax
    {
        private int _directionsDone;
        private bool _started;
        private Vector3Int _last;
        private int _meteors, _blocked, _armored, _damaged, _destroyedAtStart;
        private float _settle = -1f; // 정리 중 남은 시간 (음수 = 아직 떨어지는 중)
        private bool _subscribed;

        private MeteorShowerSystem Shower => Sim.MeteorShower;
        private string Label => string.IsNullOrEmpty(Settings.Title) ? "큰 유성우" : Settings.Title;
        private int Destroyed => Math.Max(0, Sim.Session.ModulesDestroyed - _destroyedAtStart);
        private bool Ours => _started && Shower.IsRaid && Shower.Label == Label;

        public override float Progress
        {
            get
            {
                if (Finished)
                    return 1f;
                float steps = Settings.ShowerDirections + 1f; // 방향마다 + 정리
                float done = _directionsDone;
                if (Ours && Shower.Phase == MeteorShowerSystem.ShowerPhase.Falling)
                    done += (float)Shower.WavesDone / Math.Max(1, Shower.Waves);
                if (_settle >= 0f)
                    done = Settings.ShowerDirections + 1f - _settle / Math.Max(1f, Settings.SettleSeconds);
                return Mathf.Clamp01(done / steps);
            }
        }

        public override string Status
        {
            get
            {
                string blocked = $"막음 {_blocked}/{_meteors}";
                if (_settle >= 0f)
                    return $"피해 정리 {Clock(_settle)} · 남은 파손 {Sim.Damage.DamagedCount} · 파괴 {Destroyed} · {blocked}";
                if (!Ours)
                    return "지나가는 유성우가 끝나길 기다리는 중";
                string step = $"방향 {_directionsDone + 1}/{Settings.ShowerDirections} · {MeteorShowerSystem.DirectionName(Shower.Direction)}"; // 카드에 절정 이름이 이미 있음
                return Shower.Phase == MeteorShowerSystem.ShowerPhase.Warning
                    ? $"{step} 예보 {Clock(Shower.TimeLeft)} · {blocked}"
                    : $"{step} {Shower.WavesDone}/{Shower.Waves}파 · {blocked}";
            }
        }

        private static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return $"{s / 60}:{s % 60:00}";
        }

        internal override void Begin()
        {
            _directionsDone = 0;
            _started = false;
            _last = Vector3Int.zero;
            _meteors = _blocked = _armored = _damaged = 0;
            _settle = -1f;
            _destroyedAtStart = Sim.Session.ModulesDestroyed;
            Subscribe();
            StartNext();
        }

        internal override void Tick(float dt)
        {
            if (Finished)
                return;
            if (_settle >= 0f)
            {
                _settle -= dt;
                if (_settle <= 0f || Sim.Damage.DamagedCount == 0)
                    Judge();
                return;
            }
            if (!_started)
            {
                StartNext();
                return;
            }
            if (Shower.Phase != MeteorShowerSystem.ShowerPhase.Idle)
                return;
            _started = false; // 이 방향이 다 떨어짐
            _directionsDone++;
            if (_directionsDone < Settings.ShowerDirections)
            {
                StartNext();
                return;
            }
            _settle = Math.Max(0.01f, Settings.SettleSeconds);
            if (Sim.Damage.DamagedCount == 0)
                Judge();
        }

        private void StartNext()
        {
            if (Shower.Active && !Shower.IsRaid)
                Shower.CancelWarning(); // 예보 중인 평소 유성우는 거둠 (떨어지는 중이면 끝나길 기다림)
            if (Shower.Active)
                return;
            float warning = _directionsDone == 0 ? Settings.ShowerFirstWarning : Settings.ShowerNextWarning;
            _started = Shower.BeginRaid(warning, Settings.Waves, Settings.HitsPerWave, null, Label, _directionsDone == 0 ? Vector3Int.zero : _last);
            if (_started)
                _last = Shower.Direction;
        }

        private void Judge()
        {
            int destroyed = Destroyed;
            float ratio = _meteors > 0 ? (float)_blocked / _meteors : 1f;
            if (destroyed == 0 && ratio >= Settings.CleanMinBlocked - 1e-4f)
                Outcome = ChapterOutcome.Clean;
            else if (destroyed <= Settings.HurtMaxDestroyed)
                Outcome = ChapterOutcome.Hurt;
            else
                Outcome = ChapterOutcome.Lost;
            string armored = _armored > 0 ? $", 장갑 격벽 {_armored}" : "";
            Summary = $"운석 {_meteors}개 중 {_blocked}개 막음 ({ratio * 100f:0}%{armored}) · 파손 {_damaged} · 파괴 {destroyed}";
            Finished = true;
            Detach();
        }

        private void HandleResolved(MeteorFlight flight)
        {
            if (Finished || !Ours || flight == null)
                return;
            _meteors++;
            if (flight.Hit == null || flight.Immune)
                _blocked++;
            else if (flight.Hit.Data != null && flight.Hit.Data.IsDecoy)
            {
                _blocked++; // 사용자 결정 2026-10-25 (13-8 측정): 장갑 격벽이 대신 맞은 것도 막음 (설명 "예보를 보고 앞면을 가리세요")
                _armored++;
            }
        }

        private void HandleDamaged(DamageInfo info)
        {
            if (!Finished)
                _damaged++;
        }

        private void Subscribe()
        {
            if (_subscribed)
                return;
            Sim.MeteorResolved += HandleResolved;
            Sim.Damage.Damaged += HandleDamaged;
            _subscribed = true;
        }

        internal override void Detach()
        {
            if (!_subscribed)
                return;
            Sim.MeteorResolved -= HandleResolved;
            Sim.Damage.Damaged -= HandleDamaged;
            _subscribed = false;
        }

        [Serializable]
        private sealed class State
        {
            public int DirectionsDone;
            public bool Started;
            public Vector3Int Last;
            public int Meteors;
            public int Blocked;
            public int Armored;
            public int Damaged;
            public int DestroyedAtStart;
            public float Settle;
        }

        internal override string Capture() => JsonUtility.ToJson(new State
        {
            DirectionsDone = _directionsDone,
            Started = _started,
            Last = _last,
            Meteors = _meteors,
            Blocked = _blocked,
            Armored = _armored,
            Damaged = _damaged,
            DestroyedAtStart = _destroyedAtStart,
            Settle = _settle,
        });

        internal override void Restore(string state)
        {
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            if (s != null)
            {
                _directionsDone = s.DirectionsDone;
                _started = s.Started;
                _last = s.Last;
                _meteors = s.Meteors;
                _blocked = s.Blocked;
                _armored = s.Armored;
                _damaged = s.Damaged;
                _destroyedAtStart = s.DestroyedAtStart;
                _settle = s.Settle;
            }
            Subscribe(); // 유성우 자체(방향 · 남은 시간 · 파)는 공통 틀이 저장
        }
    }

    /// <summary>
    /// 13-6c · 14-1d 이민선을 연달아 보내는 위기의 공통 몸통: 섞인 종족 배 N척(<see cref="ArkShipSystem.SendConvoy"/>, 배마다 평소처럼 게임을 멈추고
    /// 받기 · 빈 집만큼 · 거부) — 첫 배는 시작 뒤 <see cref="ChapterClimaxSettings.MigrationFirstLead"/>, 그다음은 앞 배에 답하고
    /// <see cref="ChapterClimaxSettings.MigrationInterval"/> 뒤. 판정 = 받은 인원 비율 · 떠난 주민(위기 동안 인구가 줄어든 수) · 생명 유지 바닥 시간:
    /// 깔끔 = 60% 이상 · 0명 · 0초 / 빠듯 = 30% 이상 · 3명 이하 · 60초 이하 / 그 밖 = 마지막 등급 (값은 장 데이터).
    /// </summary>
    internal abstract class ConvoyClimax : ChapterClimax
    {
        protected int _sent, _answered, _offered, _accepted, _departed;
        protected float _shortage;
        private bool _subscribed;

        protected ArkShipSystem Ark => Sim.GetSystem<ArkShipSystem>();
        protected int Ships => Settings.MigrationShips;
        protected string Tally => $"받음 {_accepted}/{_offered} · 떠남 {_departed}";

        /// <summary>"배 2/4 도착" · "배 2/4 곰 6명 · 0:40 뒤".</summary>
        protected string ShipStep()
        {
            var ark = Ark;
            string step = $"배 {Math.Min(Ships, _answered + 1)}/{Ships}";
            if (ark != null && ark.Pending != null && ark.Pending.Convoy)
                return $"{step} 도착";
            if (ark != null && ark.ConvoyComing)
                return $"{step} {ark.SpeciesName(ark.NextShip.Species)} {ark.NextShip.Size}명 · {Clock(ark.TimeLeft)} 뒤";
            return step;
        }

        /// <summary>새로 시작: 셈을 비우고 구독, 이민선이 있으면 첫 배 (없으면 false — 봇 · 시험).</summary>
        protected bool BeginConvoy()
        {
            _sent = _answered = _offered = _accepted = _departed = 0;
            _shortage = 0f;
            Subscribe();
            if (Ark == null)
                return false;
            SendNext(Settings.MigrationFirstLead);
            return true;
        }

        protected void TickShortage(float dt)
        {
            var r = Sim.Resources;
            if (r.Population > 0 && (r.IsDepleted(ResourceType.Oxygen) || r.IsDepleted(ResourceType.Water) || r.IsDepleted(ResourceType.Food)))
                _shortage += dt;
        }

        protected void SendNext(float seconds)
        {
            var ark = Ark;
            if (ark == null || ark.Pending != null)
                return; // 평소 배가 아직 답을 기다리면 그 뒤에
            ark.SendConvoy(_sent, Settings.MigrationSizeMin, Settings.MigrationSizeMax, seconds);
            _sent++;
        }

        protected void Judge(string extra = "")
        {
            float ratio = _offered > 0 ? (float)_accepted / _offered : 1f;
            bool Within(float minAccepted, int maxDeparted, float maxShortage) =>
                ratio >= minAccepted - 1e-4f && _departed <= maxDeparted && _shortage <= maxShortage + 1e-3f;
            if (Within(Settings.CleanMinAccepted, Settings.CleanMaxDeparted, Settings.CleanMaxShortageSeconds))
                Outcome = ChapterOutcome.Clean;
            else if (Within(Settings.HurtMinAccepted, Settings.HurtMaxDeparted, Settings.HurtMaxShortageSeconds))
                Outcome = ChapterOutcome.Hurt;
            else
                Outcome = ChapterOutcome.Lost;
            Summary = $"이주민 {_offered}명 중 {_accepted}명 받음 ({ratio * 100f:0}%) · 떠난 주민 {_departed}명 · 생명 유지 바닥 {Mathf.FloorToInt(_shortage)}초{extra}";
            Finished = true;
            Detach();
        }

        private void HandleResolved(ArkShip ship, ShipAnswer answer, int boarded)
        {
            if (Finished || ship == null || !ship.Convoy)
                return;
            _answered++;
            _offered += ship.Size;
            _accepted += boarded;
        }

        private void HandlePopulation(int delta, PopulationChangeReason reason)
        {
            if (!Finished && delta < 0)
                _departed -= delta;
        }

        protected void Subscribe()
        {
            if (_subscribed)
                return;
            var ark = Ark;
            if (ark != null)
                ark.Resolved += HandleResolved;
            Sim.Population.PopulationChanged += HandlePopulation;
            _subscribed = true;
        }

        internal override void Detach()
        {
            if (!_subscribed)
                return;
            var ark = Ark;
            if (ark != null)
                ark.Resolved -= HandleResolved;
            Sim.Population.PopulationChanged -= HandlePopulation;
            _subscribed = false;
        }
    }

    /// <summary>
    /// 13-6c 3장 절정 '대이주' (사용자 결정 2026-10-18 · 19): 이민선 3척 · 첫 배 20초 · 간격 45초 (<see cref="ConvoyClimax"/>).
    /// 마지막 배에 답한 뒤 정리 시간(90초) 동안 더 지켜보고 판정. 결과 이름 = 넉넉히 맞이함 · 빠듯하게 맞이함 · 많은 이를 놓침. 유성우는 평소대로.
    /// </summary>
    internal sealed class GreatMigrationClimax : ConvoyClimax
    {
        private float _settle = -1f; // 정리 중 남은 시간 (음수 = 아직 배가 옴)

        public override float Progress
        {
            get
            {
                if (Finished)
                    return 1f;
                float steps = Ships + 1f; // 배마다 + 정리
                float done = _settle >= 0f ? Ships + 1f - _settle / Math.Max(1f, Settings.SettleSeconds) : _answered;
                return Mathf.Clamp01(done / steps);
            }
        }

        public override string Status => _settle >= 0f
            ? $"정리 {Clock(_settle)} · {Tally} · 바닥 {Mathf.FloorToInt(_shortage)}초"
            : $"{ShipStep()} · {Tally}";

        internal override void Begin()
        {
            _settle = -1f;
            if (!BeginConvoy())
                _settle = 0.01f; // 이민선이 없는 판 (봇 · 시험) → 바로 판정
        }

        internal override void Tick(float dt)
        {
            if (Finished)
                return;
            TickShortage(dt);
            if (_settle >= 0f)
            {
                _settle -= dt;
                if (_settle <= 0f)
                    Judge();
                return;
            }
            if (_answered >= Ships)
            {
                _settle = Math.Max(0.01f, Settings.SettleSeconds);
                return;
            }
            if (_sent == _answered)
                SendNext(Settings.MigrationInterval); // 앞 배에 답함 → 다음 배
        }

        [Serializable]
        private sealed class State
        {
            public int Sent;
            public int Answered;
            public int Offered;
            public int Accepted;
            public int Departed;
            public float Shortage;
            public float Settle;
        }

        internal override string Capture() => JsonUtility.ToJson(new State
        {
            Sent = _sent,
            Answered = _answered,
            Offered = _offered,
            Accepted = _accepted,
            Departed = _departed,
            Shortage = _shortage,
            Settle = _settle,
        });

        internal override void Restore(string state)
        {
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            if (s != null)
            {
                _sent = s.Sent;
                _answered = s.Answered;
                _offered = s.Offered;
                _accepted = s.Accepted;
                _departed = s.Departed;
                _shortage = s.Shortage;
                _settle = s.Settle;
            }
            Subscribe(); // 오는 배 · 답을 기다리는 배는 이민선 시스템이 저장
        }
    }

    /// <summary>
    /// 14-2d 5장 위기 '항성 폭풍' (사용자 결정 2026-11-01): 예고 뒤 6분 동안 바깥 칸 우주 방사선 3배(main M-120 <see cref="RadiationSystem.SpaceMultiplier"/>) +
    /// 발열 1.5배 · 방열판 효율 절반 — 안쪽으로 숨으면 더워지는 딜레마. 힘든 주민이 있으면 30초마다 떠남 (1 + 힘든 주민 ÷ 50명, 대피 정원은 힘든 주민에서 빠짐).
    /// 판정 = 떠난 주민 · 과열 파손 · 생명 유지 바닥 (깔끔 3명 · 0개 · 0초 / 빠듯 30명 · 5개 · 60초 / 그 밖). 결과 이름 = 무사한 안쪽 · 그을린 바깥 · 타 버린 자리.
    /// </summary>
    internal sealed class StellarStormClimax : ChapterClimax
    {
        private float _left, _leaveTimer, _shortage;
        private int _departed;
        /// <summary>과열로 파손된 모듈 자리 — 수리 뒤 또 파손돼도 하나로 셈 (11-01 측정: 안쪽 위험 모듈 2개가 수리 · 파손을 되풀이해 9개로 불어남. 되풀이 값은 수리비로 이미 치름).</summary>
        private readonly HashSet<Vector3Int> _damaged = new HashSet<Vector3Int>();
        private bool _subscribed;

        public override float Progress => Finished ? 1f : Mathf.Clamp(1f - _left / Settings.StormSeconds, 0f, 0.99f);

        public override string Status => $"{Clock(_left)} 남음 · 떠남 {_departed} · 과열 파손 {_damaged.Count}"; // 장 카드는 "위기 이름 + 이 줄"

        internal override void Begin()
        {
            _left = Settings.StormSeconds;
            _leaveTimer = _shortage = 0f;
            _departed = 0;
            _damaged.Clear();
            Apply();
            Subscribe();
        }

        /// <summary>폭풍 배율을 켬 (시작 · 복원 — 배율은 저장하지 않음).</summary>
        private void Apply()
        {
            Sim.Radiation.SpaceMultiplier = Settings.StormSpaceMultiplier;
            Sim.Heat.OutputScale = Settings.StormHeatOutput;
            Sim.Heat.RemovalScale = Settings.StormHeatRemoval;
        }

        internal override void Tick(float dt)
        {
            if (Finished)
                return;
            var r = Sim.Resources;
            if (r.Population > 0 && (r.IsDepleted(ResourceType.Oxygen) || r.IsDepleted(ResourceType.Water) || r.IsDepleted(ResourceType.Food)))
                _shortage += dt;
            TickLeaving(dt);
            _left -= dt;
            if (_left <= 0f)
                Judge();
        }

        /// <summary>힘든 주민이 있는 동안 간격마다 떠남 (대피 정원은 힘든 주민에서 이미 빠짐). 없으면 시계를 되돌림 — 잠깐 힘들었다고 바로 떠나지 않게.</summary>
        private void TickLeaving(float dt)
        {
            int stressed = Sim.Residents != null ? Sim.Residents.StressedCount : 0;
            if (stressed <= 0)
            {
                _leaveTimer = 0f;
                return;
            }
            _leaveTimer += dt;
            if (_leaveTimer < Settings.StormLeaveInterval)
                return;
            _leaveTimer -= Settings.StormLeaveInterval;
            Sim.Population.Remove(1 + stressed / Settings.StormLeavePer, PopulationChangeReason.Environment);
        }

        private void Judge()
        {
            bool Within(int maxDeparted, int maxDamaged, float maxShortage) =>
                _departed <= maxDeparted && _damaged.Count <= maxDamaged && _shortage <= maxShortage + 1e-3f;
            if (Within(Settings.CleanMaxDeparted, Settings.CleanMaxDamaged, Settings.CleanMaxShortageSeconds))
                Outcome = ChapterOutcome.Clean;
            else if (Within(Settings.HurtMaxDeparted, Settings.HurtMaxDamaged, Settings.HurtMaxShortageSeconds))
                Outcome = ChapterOutcome.Hurt;
            else
                Outcome = ChapterOutcome.Lost;
            Summary = $"떠난 주민 {_departed}명 · 과열 파손 {_damaged.Count}개 · 생명 유지 바닥 {Mathf.FloorToInt(_shortage)}초";
            Finished = true;
            Detach();
        }

        private void HandlePopulation(int delta, PopulationChangeReason reason)
        {
            if (!Finished && delta < 0)
                _departed -= delta;
        }

        /// <summary>위험 수준으로 달아오른 모듈이 파손되면 과열 파손 (운석에 맞은 파손은 세지 않음).</summary>
        private void HandleDamaged(DamageInfo info)
        {
            if (!Finished && info != null && Sim.Heat.IsDanger(info.Module))
                _damaged.Add(info.Module.Origin);
        }

        private void Subscribe()
        {
            if (_subscribed)
                return;
            Sim.Population.PopulationChanged += HandlePopulation;
            Sim.Damage.Damaged += HandleDamaged;
            _subscribed = true;
        }

        internal override void Detach()
        {
            Sim.Radiation.SpaceMultiplier = 1f;
            Sim.Heat.OutputScale = 1f;
            Sim.Heat.RemovalScale = 1f;
            if (!_subscribed)
                return;
            Sim.Population.PopulationChanged -= HandlePopulation;
            Sim.Damage.Damaged -= HandleDamaged;
            _subscribed = false;
        }

        [Serializable]
        private sealed class State
        {
            public float Left;
            public float LeaveTimer;
            public float Shortage;
            public int Departed;
            public List<Vector3Int> Damaged = new List<Vector3Int>();
        }

        internal override string Capture() => JsonUtility.ToJson(new State
        {
            Left = _left,
            LeaveTimer = _leaveTimer,
            Shortage = _shortage,
            Departed = _departed,
            Damaged = new List<Vector3Int>(_damaged),
        });

        internal override void Restore(string state)
        {
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            if (s != null)
            {
                _left = s.Left;
                _leaveTimer = s.LeaveTimer;
                _shortage = s.Shortage;
                _departed = s.Departed;
                _damaged.Clear();
                foreach (var cell in s.Damaged)
                    _damaged.Add(cell);
            }
            Apply();
            Subscribe();
        }
    }

    /// <summary>
    /// 14-4 6장 위기 '물음의 시간' (사용자 결정 2026-11-02): 6분 동안 종족 대표 청원 4건이 90초마다 옴 (<see cref="SocialEventSystem.SendPetition"/>, 게임을 멈추고 답을 고름).
    /// 앞서 내린 결정을 근거로 물음. 긴장도가 '팽팽함' 이상이면 30초마다 주민이 떠남 (1명 · '곧 터질 듯'이면 3명).
    /// 판정 = 떠난 주민 · 끝 긴장도 · 생명 유지 바닥 (깔끔 3명 · 50 아래 · 0초 / 빠듯 30명 · 75 아래 · 60초 / 그 밖). 결과 이름 = 이어진 믿음 · 금 간 믿음 · 등 돌린 무리.
    /// </summary>
    internal sealed class InquiryClimax : ChapterClimax
    {
        private float _left, _timer, _leaveTimer, _shortage;
        private int _sent, _answered, _departed;
        private bool _subscribed;

        private SocialEventSystem Social => Sim.GetSystem<SocialEventSystem>();
        private float TensionValue => Sim.GetSystem<TensionSystem>()?.Value ?? 0f;
        private int Petitions => Social != null ? Settings.InquiryPetitions : 0;

        public override float Progress => Finished ? 1f : Mathf.Clamp(1f - _left / Settings.InquirySeconds, 0f, 0.99f);

        public override string Status => $"{Clock(_left)} 남음 · 청원 {_answered}/{Petitions} · 떠남 {_departed}"; // 장 카드는 "위기 이름 + 이 줄", 긴장도는 카드 아래 줄

        internal override void Begin()
        {
            _left = Settings.InquirySeconds;
            _timer = Settings.InquiryFirstLead;
            _leaveTimer = _shortage = 0f;
            _sent = _answered = _departed = 0;
            Subscribe();
        }

        internal override void Tick(float dt)
        {
            if (Finished)
                return;
            var r = Sim.Resources;
            if (r.Population > 0 && (r.IsDepleted(ResourceType.Oxygen) || r.IsDepleted(ResourceType.Water) || r.IsDepleted(ResourceType.Food)))
                _shortage += dt;
            TickLeaving(dt);
            _left = Mathf.Max(0f, _left - dt);
            TickPetitions(dt);
            if (_left <= 0f && _sent <= _answered) // 시간이 다 되면 남은 청원은 보내지 않고, 답을 기다리는 청원이 없으면 판정 (청원이 막혀 위기가 끝나지 않던 것, 11-23)
                Judge();
        }

        private void TickPetitions(float dt)
        {
            var social = Social;
            if (social == null || _left <= 0f || _sent >= Petitions || _sent > _answered)
                return;
            _timer -= dt;
            if (_timer > 0f || social.Busy)
                return;
            if (social.SendPetition(Settings.Title, _sent, Petitions))
                _sent++;
            else
            {
                _sent = _answered = Petitions; // 남은 청원이 없음
            }
        }

        private void TickLeaving(float dt)
        {
            var social = Social;
            int level = social != null ? social.EffectiveLevel : 0;
            int leave = level >= 3 ? Settings.InquiryLeaveCritical : level == 2 ? Settings.InquiryLeaveTense : 0;
            if (leave <= 0)
            {
                _leaveTimer = 0f;
                return;
            }
            _leaveTimer += dt;
            if (_leaveTimer < Settings.InquiryLeaveInterval)
                return;
            _leaveTimer -= Settings.InquiryLeaveInterval;
            Sim.Population.Remove(leave, PopulationChangeReason.Crisis);
        }

        private void Judge()
        {
            float tension = TensionValue;
            bool Within(int maxDeparted, float maxTension, float maxShortage) =>
                _departed <= maxDeparted && tension < maxTension && _shortage <= maxShortage + 1e-3f;
            if (Within(Settings.CleanMaxDeparted, Settings.CleanMaxTension, Settings.CleanMaxShortageSeconds))
                Outcome = ChapterOutcome.Clean;
            else if (Within(Settings.HurtMaxDeparted, Settings.HurtMaxTension, Settings.HurtMaxShortageSeconds))
                Outcome = ChapterOutcome.Hurt;
            else
                Outcome = ChapterOutcome.Lost;
            Summary = $"떠난 주민 {_departed}명 · 끝 긴장도 {tension:0} · 생명 유지 바닥 {Mathf.FloorToInt(_shortage)}초";
            Finished = true;
            Detach();
        }

        private void HandleResolved(SocialPending pending, int answer)
        {
            if (Finished || pending == null || !pending.Petition)
                return;
            _answered++;
            _timer = Settings.InquiryInterval * Sim.Effects.Policy(PolicyStat.CrisisWarning);
        }

        private void HandlePopulation(int delta, PopulationChangeReason reason)
        {
            if (!Finished && delta < 0)
                _departed -= delta;
        }

        private void Subscribe()
        {
            if (_subscribed)
                return;
            var social = Social;
            if (social != null)
                social.Resolved += HandleResolved;
            Sim.Population.PopulationChanged += HandlePopulation;
            _subscribed = true;
        }

        internal override void Detach()
        {
            if (!_subscribed)
                return;
            var social = Social;
            if (social != null)
                social.Resolved -= HandleResolved;
            Sim.Population.PopulationChanged -= HandlePopulation;
            _subscribed = false;
        }

        [Serializable]
        private sealed class State
        {
            public float Left;
            public float Timer;
            public float LeaveTimer;
            public float Shortage;
            public int Sent;
            public int Answered;
            public int Departed;
        }

        internal override string Capture() => JsonUtility.ToJson(new State
        {
            Left = _left,
            Timer = _timer,
            LeaveTimer = _leaveTimer,
            Shortage = _shortage,
            Sent = _sent,
            Answered = _answered,
            Departed = _departed,
        });

        internal override void Restore(string state)
        {
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            if (s != null)
            {
                _left = s.Left;
                _timer = s.Timer;
                _leaveTimer = s.LeaveTimer;
                _shortage = s.Shortage;
                _sent = s.Sent;
                _answered = s.Answered;
                _departed = s.Departed;
            }
            Subscribe(); // 답을 기다리는 청원은 사회 사건 시스템이 저장
        }
    }

    /// <summary>
    /// 14-5b 7장 위기 '대함대' (사용자 결정 2026-11-30): 평판이 가장 낮은 세력(같으면 무법 선단 먼저)이 기함 단계로 바로 옴 — 공통 함대 습격
    /// (<see cref="RaidFleetSystem.Start"/>, M-338 · M-339 · M-382 세부 전투는 함대 설정이 정함). 앞 습격 · 유성우가 진행 중이면 끝난 뒤.
    /// 기함이 꺾이거나 물러가면 (물러갈 때 남긴 큰 포격이 끝날 때까지 기다림) 정리 시간 뒤 판정:
    /// 잃음 = 주민 0명 (엔딩 '홀로 남은 AI' — 위기 동안 빈 정거장은 게임 오버가 아님, <see cref="ChapterRaid"/>) / 깔끔 = 기함을 꺾음 + 떠난 주민 기준 이하 / 그 밖 = 피해.
    /// 함선 · 체력 · 남은 시간은 함대 습격이 저장 (이 쪽은 부른 세력 · 결과 · 정리 시간 · 떠난 주민만).
    /// </summary>
    internal sealed class ArmadaClimax : ChapterClimax
    {
        private bool _requested;
        private ContactFaction _faction = ContactFaction.Outlaw;
        private RaidOutcome _result = RaidOutcome.None;
        private bool _awaitShower;
        private float _settle = -1f;
        private int _departed;
        private bool _subscribed;

        private RaidFleetSystem Raid => Sim.RaidFleet;
        private bool Ours => _requested && Raid != null && Raid.Active && Raid.Stage == RaidStage.Flagship && Raid.Faction == _faction;
        private string FactionName => ContactConfig.FactionName(_faction);

        public override float Progress
        {
            get
            {
                if (Finished)
                    return 1f;
                if (_result != RaidOutcome.None)
                    return 0.99f;
                var f = Ours ? Raid.Flagship : null;
                return f != null && f.MaxHp > 0f ? Mathf.Clamp(1f - f.Hp / f.MaxHp, 0f, 0.98f) : 0f;
            }
        }

        public override string Status
        {
            get
            {
                if (_result != RaidOutcome.None)
                    return _awaitShower ? $"기함이 물러가며 마지막 포격 · 떠남 {_departed}" : $"피해 정리 {Clock(_settle)} · 떠남 {_departed}";
                if (!Ours)
                    return Raid == null ? "함대 설정 없음" : $"{FactionName} 기함이 다가오는 중 · 떠남 {_departed}";
                var f = Raid.Flagship;
                int hp = f != null && f.MaxHp > 0f ? Mathf.CeilToInt(f.Hp / f.MaxHp * 100f) : 0;
                return $"{FactionName} 기함 {hp}% · {Clock(Raid.TimeLeft)} 남음 · 떠남 {_departed}"; // 장 카드는 "위기 이름 + 이 줄"
            }
        }

        internal override void Begin()
        {
            _requested = false;
            _result = RaidOutcome.None;
            _awaitShower = false;
            _settle = -1f;
            _departed = 0;
            _faction = LowestFaction();
            Subscribe();
            TryRequest();
        }

        /// <summary>평판이 가장 낮은 세력 (같으면 무법 선단 · 상인 연합 · 학술 함대 순).</summary>
        private ContactFaction LowestFaction()
        {
            var contact = Sim.Contact;
            if (contact == null)
                return ContactFaction.Outlaw;
            var order = new[] { ContactFaction.Outlaw, ContactFaction.Merchant, ContactFaction.Scholar };
            var best = order[0];
            foreach (var f in order)
                if (contact.Reputation(f) < contact.Reputation(best))
                    best = f;
            return best;
        }

        /// <summary>앞 습격이 없으면 기함 단계를 부름 (유성우가 진행 중이면 함대 습격이 끝난 뒤 시작함).</summary>
        private void TryRequest()
        {
            var raid = Raid;
            if (_requested || raid == null || raid.Active || raid.Pending)
                return;
            raid.Start(RaidStage.Flagship, _faction, ContactConfig.FactionName(_faction));
            _requested = true;
        }

        internal override void Tick(float dt)
        {
            if (Finished)
                return;
            if (Sim.Resources.Population <= 0 && Sim.Session.HasEverHadPopulation)
            {
                Judge(); // 주민이 모두 떠남 = 잃음 (기함이 남아 있어도)
                return;
            }
            if (Raid == null)
            {
                Judge(); // 함대 설정이 없는 판 (봇 · 시험) → 바로 판정
                return;
            }
            if (!_requested)
            {
                TryRequest();
                return;
            }
            if (_result == RaidOutcome.None)
                return;
            if (_awaitShower)
            {
                if (Sim.MeteorShower != null && Sim.MeteorShower.Active)
                    return;
                _awaitShower = false;
                _settle = Math.Max(0.01f, Settings.SettleSeconds);
            }
            _settle -= dt;
            if (_settle <= 0f)
                Judge();
        }

        private void Judge()
        {
            int population = Sim.Resources.Population;
            if (population <= 0 && Sim.Session.HasEverHadPopulation)
                Outcome = ChapterOutcome.Lost;
            else if (_result == RaidOutcome.Defeated && _departed <= Settings.CleanMaxDeparted)
                Outcome = ChapterOutcome.Clean;
            else
                Outcome = ChapterOutcome.Hurt;
            string fleet = _result == RaidOutcome.Defeated ? "기함을 꺾음" : _result == RaidOutcome.Retreated ? "기함이 물러감" : Raid == null ? "함대 없음" : "기함과 싸우는 중";
            Summary = population <= 0 && Sim.Session.HasEverHadPopulation
                ? $"{FactionName} · 주민이 모두 떠남 · 코어만 남음"
                : $"{FactionName} · {fleet} · 떠난 주민 {_departed}명";
            Finished = true;
            Detach();
        }

        private void HandleEnded(RaidStage stage, RaidOutcome outcome)
        {
            if (Finished || !_requested || stage != RaidStage.Flagship || _result != RaidOutcome.None)
                return;
            _result = outcome;
            _awaitShower = outcome == RaidOutcome.Retreated; // 물러가며 남긴 큰 포격이 끝날 때까지
            _settle = Math.Max(0.01f, Settings.SettleSeconds);
        }

        private void HandlePopulation(int delta, PopulationChangeReason reason)
        {
            if (!Finished && delta < 0)
                _departed -= delta;
        }

        private void Subscribe()
        {
            if (_subscribed)
                return;
            if (Raid != null)
                Raid.Ended += HandleEnded;
            Sim.Population.PopulationChanged += HandlePopulation;
            _subscribed = true;
        }

        internal override void Detach()
        {
            if (!_subscribed)
                return;
            if (Raid != null)
                Raid.Ended -= HandleEnded;
            Sim.Population.PopulationChanged -= HandlePopulation;
            _subscribed = false;
        }

        [Serializable]
        private sealed class State
        {
            public bool Requested;
            public int Faction;
            public int Result;
            public bool AwaitShower;
            public float Settle;
            public int Departed;
        }

        internal override string Capture() => JsonUtility.ToJson(new State
        {
            Requested = _requested,
            Faction = (int)_faction,
            Result = (int)_result,
            AwaitShower = _awaitShower,
            Settle = _settle,
            Departed = _departed,
        });

        internal override void Restore(string state)
        {
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            if (s != null)
            {
                _requested = s.Requested;
                _faction = (ContactFaction)Mathf.Clamp(s.Faction, 0, ContactSystem.FactionCount - 1);
                _result = (RaidOutcome)s.Result;
                _awaitShower = s.AwaitShower;
                _settle = s.Settle;
                _departed = s.Departed;
            }
            Subscribe(); // 함선 · 체력 · 남은 시간은 함대 습격이 저장
        }
    }

    /// <summary>
    /// 14-1d 4장 위기 '파편 띠' (사용자 결정 2026-10-26): 띠가 정거장을 감싸는 동안(6분) 위기가 시작될 때 비어 있던 칸에는 짓기 · 옮기기 불가
    /// (main M-50 <see cref="IBuildZone"/> — 철거한 자리 다시 짓기 · 재건축 · 합성은 같은 칸이라 됨). 그동안 이민선 4척이 90초 간격으로 옴 (<see cref="ConvoyClimax"/>).
    /// 띠가 지나가고 배에 다 답하면 판정 (대이주 기준). 결과 이름 = 넉넉한 수용 · 빠듯한 수용 · 많은 이의 이탈.
    /// </summary>
    internal sealed class DebrisBandClimax : ConvoyClimax, IBuildZone
    {
        private readonly HashSet<Vector3Int> _cells = new HashSet<Vector3Int>();
        private float _bandLeft;

        /// <summary>띠가 남은 시간 (0 이하 = 지나감).</summary>
        public float BandLeft => _bandLeft;
        public bool BandActive => !Finished && _bandLeft > 0f;

        public override float Progress
        {
            get
            {
                if (Finished)
                    return 1f;
                float band = 1f - _bandLeft / Settings.BandSeconds;
                float ships = Ships > 0 ? (float)_answered / Ships : 1f;
                return Mathf.Clamp(Math.Min(band, ships), 0f, 0.99f);
            }
        }

        public override string Status => BandActive // 장 카드는 "위기 이름 + 이 줄"로 보여 줌 (이름을 다시 쓰지 않음)
            ? $"{Clock(_bandLeft)} 남음 · {ShipStep()} · {Tally}"
            : $"지나감 · {ShipStep()} · {Tally}";

        // ---------------- 칸 (IBuildZone) ----------------

        public bool Allows(Vector3Int cell) => _cells.Contains(cell);

        public string Reason => $"파편 띠가 감싸는 중 · 새 칸에는 {Clock(_bandLeft)} 뒤에 지을 수 있음 (모듈이 있던 칸은 지금도)";

        private void SnapshotCells()
        {
            _cells.Clear();
            foreach (var m in Sim.Grid.Modules)
                foreach (var c in m.Cells)
                    _cells.Add(c);
        }

        private void HoldZone() => Sim.BuildZone = this;

        private void ReleaseZone()
        {
            if (ReferenceEquals(Sim.BuildZone, this))
                Sim.BuildZone = null;
        }

        // ---------------- 진행 ----------------

        internal override void Begin()
        {
            SnapshotCells();
            _bandLeft = Settings.BandSeconds;
            HoldZone();
            BeginConvoy();
        }

        internal override void Tick(float dt)
        {
            if (Finished)
                return;
            TickShortage(dt);
            if (_bandLeft > 0f)
            {
                _bandLeft -= dt;
                if (_bandLeft <= 0f)
                {
                    ReleaseZone();
                    Sim.Report("파편 띠가 지나갔습니다 · 새 칸에 다시 지을 수 있습니다", true);
                }
            }
            bool shipsDone = Ark == null || _answered >= Ships;
            if (!shipsDone && _sent == _answered)
                SendNext(_sent == 0 ? Settings.MigrationFirstLead : Settings.MigrationInterval); // 첫 배가 평소 배에 막혔으면 그 뒤에
            if (_bandLeft <= 0f && shipsDone)
                Judge();
        }

        internal override void Detach()
        {
            base.Detach();
            ReleaseZone();
        }

        // ---------------- 세이브 ----------------

        [Serializable]
        private sealed class State
        {
            public int Sent;
            public int Answered;
            public int Offered;
            public int Accepted;
            public int Departed;
            public float Shortage;
            public float BandLeft;
            public List<Vector3Int> Cells = new List<Vector3Int>();
        }

        internal override string Capture()
        {
            var s = new State
            {
                Sent = _sent,
                Answered = _answered,
                Offered = _offered,
                Accepted = _accepted,
                Departed = _departed,
                Shortage = _shortage,
                BandLeft = _bandLeft,
            };
            s.Cells.AddRange(_cells);
            return JsonUtility.ToJson(s);
        }

        internal override void Restore(string state)
        {
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            if (s != null)
            {
                _sent = s.Sent;
                _answered = s.Answered;
                _offered = s.Offered;
                _accepted = s.Accepted;
                _departed = s.Departed;
                _shortage = s.Shortage;
                _bandLeft = s.BandLeft;
                _cells.Clear();
                foreach (var c in s.Cells)
                    _cells.Add(c);
            }
            if (_bandLeft > 0f)
                HoldZone();
            Subscribe(); // 오는 배 · 답을 기다리는 배는 이민선 시스템이 저장
        }
    }
}
