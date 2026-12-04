using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEngine;

namespace SpaceStation.Editor.Balance
{
    /// <summary>
    /// X1 ⑥ 봇 포수석 (사용자 결정 2026-12-05 — 5차 측정 10판에서 기함 체력이 절반 아래로 간 적이 없어 기함 드론 · 파츠가 한 번도 안 나옴).
    /// 사람처럼: 습격 중에 포수석이 있는 모듈 (방어 포탑 · 방어 포대 · 요새 포대 · 궤도 방어망, 코어와 이어진 것)이 하나라도 있으면 앉아서 쏨.
    /// 쏘는 값은 게임 그대로 (<c>RaidFleetConfig</c> 포수 피해 · 식는 시간), 습격은 1배속으로 하고 습격 내내 앉아 있다고 봄.
    /// 맞히는 몫 = <see cref="GunnerHitRate"/> (봇 도구 값 — 사람이 마우스로 겨눠 맞히는 몫). 난수를 쓰지 않음 (쏜 수를 쌓아 1이 넘을 때마다 한 발 맞음).
    /// 겨눔: 정찰 · 함대 = 체력이 가장 적은 배 (꺾을 수 있는 것부터), 기함 = 주포 둘 (포격 줄이기) → 방패 발생기 → 함교.
    /// 격납고 · 엔진은 일부러 겨누지 않음 (엔진을 꺾으면 기함이 물러가지 못해 사람이 피함, 격납고는 따로 노리지 않음).
    /// 끄면 (<see cref="UseGunner"/> = false) 예전 봇과 같은 결과.
    /// </summary>
    public sealed partial class BalanceBot
    {
        /// <summary>X1 ⑥ 포수석 스위치 (기본 켬 — 끄면 이전 봇: 쏘지 않음).</summary>
        public static bool UseGunner = true;

        /// <summary>쏜 탄 중 맞는 몫 (봇 도구 값).</summary>
        public const float GunnerHitRate = 0.6f;

        private static readonly string[] GunnerSeatModules = { "MD_Turret", "MD_Evo_DefenseBattery", "MD_Evo_Fortress", "MD_Evo_OrbitalDefense" };

        private float _gunnerShots;
        private int _gunnerSeatChecked = -1; // 0 = 없음 · 1 = 있음 · -1 = 이번 습격에서 아직 안 봄

        public int GunnerHits { get; private set; }

        private static readonly RaidPartKind[] GunnerPartOrder = { RaidPartKind.MainGunA, RaidPartKind.MainGunB, RaidPartKind.ShieldGen };

        /// <summary>틱마다 (결정과 따로, 시뮬레이션 틱 전): 습격 중이면 포수석에서 쏨.</summary>
        public void GunnerStep(float dt)
        {
            var raid = _sim.RaidFleet;
            if (!UseGunner || raid == null || !raid.Active)
            {
                _gunnerShots = 0f;
                _gunnerSeatChecked = -1;
                return;
            }
            if (_gunnerSeatChecked < 0)
                _gunnerSeatChecked = HasGunnerSeat() ? 1 : 0; // 습격마다 한 번 (앉은 자리는 습격 동안 그대로)
            if (_gunnerSeatChecked == 0)
                return;
            var cfg = raid.Config;
            if (cfg.GunnerDamage <= 0f)
                return;
            _gunnerShots += dt / Mathf.Max(0.05f, cfg.GunnerCooldown) * GunnerHitRate;
            while (_gunnerShots >= 1f && raid.Active)
            {
                _gunnerShots -= 1f;
                GunnerHits++;
                GunnerFire(raid, cfg.GunnerDamage);
            }
        }

        private bool HasGunnerSeat()
        {
            foreach (var m in _sim.Grid.Modules)
            {
                if (m.Data == null || !m.Data.IsTurret || !_sim.Connectivity.IsActive(m))
                    continue;
                foreach (var n in GunnerSeatModules)
                    if (m.Data.name == n)
                        return true;
            }
            return false;
        }

        private static void GunnerFire(RaidFleetSystem raid, float damage)
        {
            if (raid.Stage == RaidStage.Flagship)
            {
                var f = raid.Flagship;
                if (f == null)
                    return;
                if (raid.Detailed)
                {
                    foreach (var k in GunnerPartOrder)
                    {
                        if (raid.PartAlive(k))
                        {
                            raid.DamagePart(k, damage);
                            return;
                        }
                    }
                    raid.DamagePart(RaidPartKind.Bridge, damage); // 함교 = 선체 (방패가 꺾였으면 그대로)
                    return;
                }
                for (int i = 0; i < raid.Ships.Count; i++)
                    if (raid.Ships[i] == f)
                        raid.DamageShip(i, damage);
                return;
            }
            int pick = -1;
            for (int i = 0; i < raid.Ships.Count; i++)
            {
                var s = raid.Ships[i];
                if (s.Alive && (pick < 0 || s.Hp < raid.Ships[pick].Hp))
                    pick = i;
            }
            if (pick >= 0)
                raid.DamageShip(pick, damage);
        }
    }
}
