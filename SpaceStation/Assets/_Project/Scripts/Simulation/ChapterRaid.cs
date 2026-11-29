using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 14-5 서사판 7장 '마지막 항로' — 공통 방문 세력 · 함대 습격(<see cref="ContactSystem"/> · <see cref="RaidFleetSystem"/>, M-338 · M-339 · M-382) 위에 얹는 쪽.
    /// 14-5a: 7장 선택 목표 표시 — 세력 하나와 '우호' 이상 (<see cref="FriendlyFlag"/>) · 습격 함대를 한 번 막아 냄 (<see cref="FleetHeldFlag"/>, 함대 단계가 끝나면).
    /// 위기 '대함대'(평판 가장 낮은 세력의 기함 단계)는 14-5b. 난수를 쓰지 않고 저장할 상태가 없음 (표시는 장 틀이 저장).
    /// </summary>
    public sealed class ChapterRaid : StationSystem
    {
        public const string SystemKey = "chapterRaid";
        public override string Key => SystemKey;

        /// <summary>방문 세력 하나라도 평판 '우호' 이상.</summary>
        public const string FriendlyFlag = "contact.friendly";
        /// <summary>함대 단계 습격이 끝남 (꺾었든 버텨서 물러갔든).</summary>
        public const string FleetHeldFlag = "raid.fleetHeld";

        private RaidFleetSystem _raid;

        private ChapterSystem Chapters => Sim.Chapters;

        protected override void OnAttached()
        {
            _raid = Sim.RaidFleet;
            if (_raid != null)
                _raid.Ended += HandleEnded;
        }

        public override void Tick(float dt)
        {
            if (Chapters == null || Sim.Contact == null || !Sim.Contact.Unlocked || Chapters.HasFlag(ChapterSystem.ScopedFlag(FriendlyFlag, Chapters.Index + 1)))
                return;
            for (int i = 0; i < ContactSystem.FactionCount; i++)
            {
                if (Sim.Contact.Tier((ContactFaction)i) >= ReputationTier.Friendly)
                {
                    Chapters.SetFlag(FriendlyFlag);
                    return;
                }
            }
        }

        private void HandleEnded(RaidStage stage, RaidOutcome outcome)
        {
            if (stage == RaidStage.Fleet)
                Chapters?.SetFlag(FleetHeldFlag);
        }
    }
}
