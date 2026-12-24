using FishNet.Managing.Timing;
using NUnit.Framework;
using ProjectS.Shared.Characters;
using ProjectS.Tests.EditMode.Fakes;

namespace ProjectS.Tests.EditMode.Combat
{
    public class ArenaCombatRespawnTests
    {
        private const uint DeathTick = 1008;
        private const uint RespawnTick = DeathTick + ArenaFight.RespawnTicks;

        private static readonly CharacterId _killer = new(1);
        private static readonly CharacterId _target = new(2);
        private static readonly CharacterId _attacker = new(3);

        private ArenaFight _fight;
        private FakeCombatant _dead;

        [SetUp]
        public void SetUp()
        {
            _fight = new ArenaFight();
            _fight.Join(_killer);
            _fight.Join(_attacker);
            _dead = _fight.Join(_target, health: ArenaFight.Damage);
            _fight.SwingToHitOn(DeathTick, _killer, _target);
            _fight.Combat.EndTick(DeathTick);
        }

        [TearDown]
        public void TearDown()
        {
            _fight.Dispose();
        }

        [Test]
        public void StartTick_RespawnDelayPassed_BringsTheDeadBackOnce()
        {
            // GIVEN
            _fight.Combat.StartTick(RespawnTick - 1);
            int respawnCountBefore = _dead.RespawnCount;

            // WHEN
            _fight.Combat.StartTick(RespawnTick);
            _fight.Combat.StartTick(RespawnTick + 1);

            // THEN
            Assert.That(
                (respawnCountBefore, _dead.RespawnCount),
                Is.EqualTo((0, 1)),
                "A combatant comes back when its delay has passed, not a tick earlier, and only once."
            );
        }

        [Test]
        public void StartTick_DeadCombatantLeft_DoesNotBringItBack()
        {
            // GIVEN
            _fight.Combat.Leave(_target);

            // WHEN
            _fight.Combat.StartTick(RespawnTick);

            // THEN
            Assert.That(_dead.RespawnCount, Is.Zero, "A character already back in the pool must not be moved.");
        }

        // The hit rewinds 5 ticks, and the RollbackManager's interpolation shows the world 5 ticks before that. A view
        // between two ticks also shows part of the tick before.
        [TestCase(9u, (byte)0, FakeCombatant.FullHealth)]
        [TestCase(10u, (byte)90, FakeCombatant.FullHealth)]
        [TestCase(10u, (byte)0, FakeCombatant.FullHealth - ArenaFight.Damage)]
        [TestCase(11u, (byte)90, FakeCombatant.FullHealth - ArenaFight.Damage)]
        public void EndTick_SwingSoonAfterTheTargetCameBack_LandsOnlyIfTheAttackerSawItBack(
            uint ticksAfterTheRespawn,
            byte viewPercent,
            int expectedHealth
        )
        {
            // GIVEN
            uint hitTick = RespawnTick + ticksAfterTheRespawn;
            uint attackTick = hitTick - ArenaFight.WindupTicks;
            _fight.HitValidator.SetTargets(_attacker, new[] { _target });
            _fight.Attack(_attacker, attackTick, new PreciseTick(attackTick - 5, viewPercent));
            _fight.Combat.StartTick(RespawnTick);

            // WHEN
            _fight.Combat.EndTick(hitTick);

            // THEN
            Assert.That(
                _dead.Health,
                Is.EqualTo(expectedHealth),
                "A swing at the body a character left must not hurt it at its spawn point; a swing at it once "
                    + "it is back lands."
            );
        }
    }
}
