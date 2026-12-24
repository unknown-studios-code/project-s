using FishNet.Managing.Timing;
using NUnit.Framework;
using ProjectS.Server.Characters;
using ProjectS.Server.Combat;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Combat;
using ProjectS.Tests.EditMode.Fakes;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Combat
{
    public class HitResolverRespawnTests
    {
        private const int Capacity = 4;
        private const int Damage = 10;
        private const int FullHealth = 100;
        private const uint HitTick = 1008;
        private const uint RespawnTicks = 90;

        // The hit rewinds 5 ticks, and the RollbackManager's interpolation shows the world some ticks before that.
        private const uint RewindTick = HitTick - 5;
        private const uint ShownTick = RewindTick - HitResolver.RollbackInterpolationTicks;

        private static readonly CharacterId _attacker = new(1);
        private static readonly CharacterId _target = new(2);

        private CombatTimelineRegistry _combatants;
        private HitResolver _resolver;

        [SetUp]
        public void SetUp()
        {
            _combatants = new CombatTimelineRegistry(Capacity);
            var validator = new FakeHitValidator();
            validator.SetTargets(_attacker, new[] { _target });
            var respawner = new CharacterRespawner(
                new ArenaCharacters(Capacity),
                new SpawnPointRotation(new[] { Pose.identity }),
                RespawnTicks,
                Capacity
            );
            var timings = new AttackTimings(8, 3, 11, 30);
            var attack = new AttackDefinition(timings, 2f, 1f, 2f, Damage, 5);
            var rules = new CombatActionRules(timings, new DodgeDefinition(30, 11, 4f));
            _resolver = new HitResolver(_combatants, validator, respawner, attack, rules, Capacity);
            _combatants.Add(_attacker, new FakeDamageable(FullHealth));
        }

        // A view between two ticks rewinds past the shown tick, toward the one before it.
        [TestCase(ShownTick + 1, (byte)0, FullHealth)]
        [TestCase(ShownTick, (byte)90, FullHealth)]
        [TestCase(ShownTick, (byte)0, FullHealth - Damage)]
        [TestCase(ShownTick - 1, (byte)90, FullHealth - Damage)]
        public void ResolveDueHits_TargetCameBackNearTheRewoundTick_LandsOnlyOnceItWasBack(
            uint respawnTick,
            byte viewPercent,
            int expectedHealth
        )
        {
            // GIVEN
            ScheduleHit(viewPercent);
            var target = new FakeDamageable(FullHealth);
            _combatants.Add(_target, target);
            _combatants.SetRespawnTick(_target, respawnTick);

            // WHEN
            _resolver.ResolveDueHits(HitTick);

            // THEN
            Assert.That(
                target.Health,
                Is.EqualTo(expectedHealth),
                "A swing at the body a character left must not hurt it at its spawn point; a swing at it once "
                    + "it is back lands."
            );
        }

        [Test]
        public void ResolveDueHits_KillingHit_RecordsWhenTheTargetComesBack()
        {
            // GIVEN
            ScheduleHit(viewPercent: 0);
            _combatants.Add(_target, new FakeDamageable(Damage));

            // WHEN
            _resolver.ResolveDueHits(HitTick);

            // THEN
            _combatants.TryGetRespawnTick(_target, out uint respawnTick);
            Assert.That(
                respawnTick,
                Is.EqualTo(HitTick + RespawnTicks),
                "The server must know when a killed character comes back, to ignore later swings at its body."
            );
        }

        private void ScheduleHit(byte viewPercent)
        {
            var rewindTick = new PreciseTick(RewindTick, viewPercent);
            _resolver.Schedule(new PendingHit(_attacker, HitTick, rewindTick, aimYaw: 0));
        }
    }
}
