using System.Collections.Generic;
using SpaceStation.Audio;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Interior;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 12-13 타이쿤판 도전 과제 판정 (목록 = docs/achievements.md, 사용자 승인 2026-11-29). 게임 씬의 시뮬레이션 호스트가 붙임 — 자유 건설 판은 붙이지 않음.
    /// 1초마다 상태를 보고 (등급 · 모듈 수 · 인구 · 만족도 · 평판 · 전력 · 위기 없는 시간), 사건을 들음 (합성 · 습격 끝 · 파츠 · 사회 사건 · 내부 공통 고리).
    /// 달성하면 아래 알림 줄 + 기록 소리. 기록은 <see cref="AchievementBook"/> (판을 넘어 누적).
    /// </summary>
    public sealed class AchievementTracker : MonoBehaviour
    {
        private static readonly HashSet<string> TurretFamily = new HashSet<string> { "MD_Turret", "MD_Evo_DefenseBattery", "MD_Evo_Fortress", "MD_Evo_OrbitalDefense" };

        private StationSimulation _sim;
        private AchievementBook _book;
        private float _nextPoll;
        private float _lastElapsed = -1f;
        private float _satisfiedSeconds, _calmSeconds, _blackoutSeconds;
        private int _lastGrade = -1;
        private bool _showerTracked, _showerDamaged;
        private bool _firstPartSeen;
        private PlagueSystem.PlaguePhase _lastPlague;

        public AchievementBook Book => _book;

        public void Init(StationSimulation sim, AchievementBook book)
        {
            _sim = sim;
            _book = book;
            _book.Unlocked += HandleUnlocked;
            if (_sim.Synthesis != null)
                _sim.Synthesis.Completed += HandleSynthesis;
            if (_sim.Crisis != null)
                _sim.Crisis.Chosen += HandleCrisisChosen;
            if (_sim.RaidFleet != null)
            {
                _sim.RaidFleet.Ended += HandleRaidEnded;
                _sim.RaidFleet.PartDestroyed += HandlePartDestroyed;
            }
            _sim.Damage.Damaged += HandleDamaged;
            if (_sim.Residents != null)
                _sim.Residents.Promoted += HandlePromoted;
            var corruption = _sim.GetSystem<CorruptionSystem>();
            if (corruption != null)
                corruption.Chosen += HandleCorruptionChosen;
            InteriorGunnerSeat.PartDestroyed += HandleGunnerPart;
            InteriorStarfall.RoundEnded += HandleStarfall;
            InteriorFireworkShow.ShowFinished += HandleFireworks;
            InteriorMode.AnyEntered += HandleEntered;
            InteriorMode.AnyRequestCompleted += HandleRequest;
            InteriorInteractable.AnyCompleted += HandleInteract;
        }

        private void OnDestroy()
        {
            if (_book != null)
                _book.Unlocked -= HandleUnlocked;
            if (_sim != null)
            {
                if (_sim.Synthesis != null)
                    _sim.Synthesis.Completed -= HandleSynthesis;
                if (_sim.Crisis != null)
                    _sim.Crisis.Chosen -= HandleCrisisChosen;
                if (_sim.RaidFleet != null)
                {
                    _sim.RaidFleet.Ended -= HandleRaidEnded;
                    _sim.RaidFleet.PartDestroyed -= HandlePartDestroyed;
                }
                _sim.Damage.Damaged -= HandleDamaged;
                if (_sim.Residents != null)
                    _sim.Residents.Promoted -= HandlePromoted;
                var corruption = _sim.GetSystem<CorruptionSystem>();
                if (corruption != null)
                    corruption.Chosen -= HandleCorruptionChosen;
            }
            InteriorGunnerSeat.PartDestroyed -= HandleGunnerPart;
            InteriorStarfall.RoundEnded -= HandleStarfall;
            InteriorFireworkShow.ShowFinished -= HandleFireworks;
            InteriorMode.AnyEntered -= HandleEntered;
            InteriorMode.AnyRequestCompleted -= HandleRequest;
            InteriorInteractable.AnyCompleted -= HandleInteract;
        }

        private void Update()
        {
            if (_sim == null || _book == null || Time.unscaledTime < _nextPoll)
                return;
            _nextPoll = Time.unscaledTime + 1f;
            float elapsed = _sim.ElapsedSeconds;
            float dt = _lastElapsed < 0f ? 0f : Mathf.Max(0f, elapsed - _lastElapsed);
            _lastElapsed = elapsed;
            if (_sim.Session.IsGameOver)
                return;
            Poll(dt);
        }

        private void Poll(float dt)
        {
            var p = _sim.Progression;
            int grade = p.HighestGradeIndex;
            for (int i = 1; i <= 7; i++)
                if (grade >= i)
                    _book.Unlock("G" + i);
            if (_lastGrade >= 0 && _lastGrade < 5 && grade >= 5 && _sim.Exile != null && _sim.Exile.ExiledCount == 0)
                _book.Unlock("H8"); // 추방 0으로 국가급
            _lastGrade = grade;
            var symbol = _sim.GetSystem<SymbolSystem>();
            if (symbol != null && symbol.Started)
                _book.Unlock("G8");

            int modules = StationProgression.CountModules(_sim.Grid);
            _book.Progress("B5", modules);
            _book.Progress("B6", modules);
            var kinds = new HashSet<ModuleData>();
            int adjacency = 0;
            foreach (var m in _sim.Grid.Modules)
            {
                if (m?.Data == null)
                    continue;
                if (_sim.Synthesis != null && _sim.Synthesis.IsRecipeResult(m.Data))
                    kinds.Add(m.Data);
                adjacency += _sim.Adjacency.GetApplied(m).Count;
            }
            _book.Progress("B7", kinds.Count);
            _book.Progress("B8", adjacency);

            _book.Progress("L2", _sim.Resources.Population);
            _book.Progress("L3", _sim.Resources.Population);
            _satisfiedSeconds = _sim.Population.Satisfaction >= 90f ? _satisfiedSeconds + dt : 0f;
            if (_satisfiedSeconds >= 600f)
                _book.Unlock("L1");
            if (_sim.Contact != null)
                foreach (ContactFaction f in System.Enum.GetValues(typeof(ContactFaction)))
                    if (_sim.Contact.Tier(f) == ReputationTier.Allied)
                        _book.Unlock("L8");

            // 전력 0 (수요는 있음)으로 1분
            bool blackout = _sim.Resources.GetProduction(ResourceType.Power) <= 0.01f && _sim.Resources.GetConsumption(ResourceType.Power) > 0.01f;
            _blackoutSeconds = blackout ? _blackoutSeconds + dt : 0f;
            if (_blackoutSeconds >= 60f)
                _book.Unlock("H7");

            // 위기 없는 시간 (도시급 이상에서 30분)
            var shower = _sim.MeteorShower;
            var plague = _sim.GetSystem<PlagueSystem>();
            var corruption = _sim.GetSystem<CorruptionSystem>();
            bool crisis = (shower != null && shower.Phase != MeteorShowerSystem.ShowerPhase.Idle)
                          || (_sim.RaidFleet != null && _sim.RaidFleet.Active)
                          || (_sim.Crisis != null && _sim.Crisis.Phase != SocialCrisisSystem.CrisisPhase.Calm)
                          || (plague != null && plague.Phase != PlagueSystem.PlaguePhase.Calm)
                          || (corruption != null && corruption.Phase != CorruptionSystem.CorruptionPhase.Calm)
                          || _sim.Damage.DamagedCount > 0;
            _calmSeconds = crisis || p.GradeIndex < 4 ? 0f : _calmSeconds + dt;
            if (_calmSeconds >= 1800f)
                _book.Unlock("H4");

            // 유성우를 손상 없이 (습격 포격은 빼고)
            if (shower != null)
            {
                bool falling = shower.Phase != MeteorShowerSystem.ShowerPhase.Idle && !shower.IsRaid;
                if (falling && !_showerTracked)
                {
                    _showerTracked = true;
                    _showerDamaged = false;
                }
                else if (!falling && _showerTracked)
                {
                    _showerTracked = false;
                    if (!_showerDamaged)
                        _book.Unlock("C1");
                }
            }

            // 역병 진정
            if (plague != null)
            {
                if (_lastPlague == PlagueSystem.PlaguePhase.Outbreak && plague.Phase == PlagueSystem.PlaguePhase.Calm)
                    _book.Unlock("C7");
                _lastPlague = plague.Phase;
            }
        }

        private void HandleUnlocked(AchievementDef def)
        {
            _sim?.Report($"도전 과제 달성 · {def.Name}", true);
            AudioService.TryPlay(l => l.GameRecord);
        }

        private void HandleSynthesis(SynthesisJob job, ModuleInstance result)
        {
            int stage = job?.Recipe != null ? job.Recipe.Stage : 0;
            if (stage == 1) _book.Unlock("B1");
            if (stage == 2) _book.Unlock("B2");
            if (stage == 3) _book.Unlock("B3");
            if (result?.Data != null && result.Data.name.Contains("StellarPrism"))
                _book.Unlock("B4");
        }

        private void HandleCrisisChosen(SocialCrisisSystem.Choice choice) => _book.Unlock("C2");

        private void HandleCorruptionChosen(CorruptionSystem.Choice choice)
        {
            if (choice == CorruptionSystem.Choice.Audit)
                _book.Unlock("C8");
        }

        private void HandleRaidEnded(RaidStage stage, RaidOutcome outcome)
        {
            _firstPartSeen = false;
            if (outcome != RaidOutcome.Defeated)
                return;
            if (stage == RaidStage.Scout) _book.Unlock("C3");
            if (stage == RaidStage.Fleet) _book.Unlock("C4");
            if (stage == RaidStage.Flagship) _book.Unlock("C5");
            if (stage == RaidStage.Fleet || stage == RaidStage.Flagship)
            {
                bool turret = false;
                foreach (var m in _sim.Grid.Modules)
                    if (m?.Data != null && TurretFamily.Contains(m.Data.name))
                    {
                        turret = true;
                        break;
                    }
                if (!turret)
                    _book.Unlock("H3");
            }
        }

        private void HandlePartDestroyed(RaidPart part)
        {
            if (_firstPartSeen || part == null)
                return;
            _firstPartSeen = true;
            if (part.Kind == RaidPartKind.Engine)
                _book.Unlock("H2");
        }

        private void HandleDamaged(DamageInfo info)
        {
            if (_showerTracked)
                _showerDamaged = true;
        }

        private void HandlePromoted(IReadOnlyList<Resident> promoted)
        {
            if (promoted != null && promoted.Count > 0)
                _book.Unlock("L4");
        }

        private void HandleGunnerPart(RaidPartKind kind)
        {
            _book.Unlock("C6");
            if (kind == RaidPartKind.Bridge)
                _book.Unlock("H6");
        }

        private void HandleStarfall(int hits)
        {
            if (hits >= 30)
                _book.Unlock("H1");
        }

        private void HandleFireworks() => _book.Unlock("H5");

        private void HandleEntered(ModuleInstance module) => _book.Unlock("L5");

        private void HandleRequest() => _book.Count("L7");

        private void HandleInteract(InteriorInteractable item)
        {
            var parent = item.transform.parent;
            _book.AddKey("L6", item.name + "@" + (parent != null ? parent.name : ""));
        }
    }
}
