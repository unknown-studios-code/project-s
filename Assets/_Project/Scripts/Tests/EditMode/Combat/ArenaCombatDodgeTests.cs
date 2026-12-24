using System.Linq;
using NUnit.Framework;
using ProjectS.Server.Combat;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using ProjectS.Tests.EditMode.Fakes;

namespace ProjectS.Tests.EditMode.Combat
{
    public class ArenaCombatDodgeTests
    {
        private const uint ServerTick = 1000;

        private static readonly CharacterId _dodger = new(42);
        private static readonly CharacterId _other = new(43);

        private ArenaFight _fight;

        [SetUp]
        public void SetUp()
        {
            _fight = new ArenaFight();
        }

        [TearDown]
        public void TearDown()
        {
            _fight.Dispose();
        }

        // The dodge's last protected tick is the hit's tick, then the hit's tick is the first one after the window.
        [TestCase(0u, HitOutcome.AbsorbedByDodge)]
        [TestCase(ArenaFight.DodgeTicks - 1, HitOutcome.AbsorbedByDodge)]
        [TestCase(ArenaFight.DodgeTicks, HitOutcome.Landed)]
        public void TryStartDodge_HitTicksLater_IsAbsorbedOnlyInsideTheWindow(uint ticksLater, object expected)
        {
            // GIVEN
            _fight.Join(_other);
            _fight.Join(_dodger);
            _fight.SwingToHitOn(ServerTick + ticksLater, _other, _dodger);

            // WHEN
            bool hasStarted = _fight.Dodge(_dodger, ServerTick);

            // THEN
            _fight.Combat.EndTick(ServerTick + ticksLater);
            Assert.That(hasStarted, Is.True, "An idle character on the ground may dodge.");
            Assert.That(
                _fight.Hits.Single().Outcome,
                Is.EqualTo(expected),
                "The server lands a tick's hits after its movement, so a dodge protects from its own tick to its last."
            );
        }

        [TestCase(4u)]
        [TestCase(15u)]
        public void TryStartDodge_DuringWindupOrRecovery_Starts(uint ticksAfterTheAttack)
        {
            // GIVEN
            _fight.Join(_dodger);
            _fight.Attack(_dodger, ServerTick);

            // WHEN
            bool hasStarted = _fight.Dodge(_dodger, ServerTick + ticksAfterTheAttack);

            // THEN
            Assert.That(
                hasStarted,
                Is.True,
                "A dodge cancels Windup and Recovery, as the GDD's action diagram allows."
            );
        }

        // On the tick the attack started, and in the middle of its Windup.
        [TestCase(0u)]
        [TestCase(4u)]
        public void TryStartDodge_DuringWindup_DropsTheHitOfTheSwing(uint ticksAfterTheAttack)
        {
            // GIVEN
            _fight.Join(_dodger);
            FakeCombatant target = _fight.Join(_other);
            _fight.SwingToHitOn(ServerTick + ArenaFight.WindupTicks, _dodger, _other);

            // WHEN
            _fight.Dodge(_dodger, ServerTick + ticksAfterTheAttack);

            // THEN
            _fight.Combat.EndTick(ServerTick + ArenaFight.WindupTicks);
            Assert.That(
                target.Health,
                Is.EqualTo(FakeCombatant.FullHealth),
                "A dodge from Windup cancels the attack, so its hit must not land when the windup would have ended."
            );
        }

        [Test]
        public void TryStartDodge_OnCooldown_IsRefusedAndDoesNotProtect()
        {
            // GIVEN
            _fight.Join(_other);
            _fight.Join(_dodger);
            _fight.Dodge(_dodger, ServerTick);
            const uint idleOnCooldownTick = ServerTick + 20;
            _fight.SwingToHitOn(idleOnCooldownTick, _other, _dodger);

            // WHEN
            bool hasStarted = _fight.Dodge(_dodger, idleOnCooldownTick);

            // THEN
            AssertRefused(hasStarted, nameof(CombatActionCheck.OnCooldown), idleOnCooldownTick);
            AssertIsHitOn(idleOnCooldownTick);
            Assert.That(
                _fight.Dodge(_dodger, ServerTick + ArenaFight.DodgeCooldownTicks),
                Is.True,
                "A refused dodge must not start the cooldown again."
            );
        }

        [Test]
        public void TryStartDodge_DuringActive_IsRefusedAndDoesNotProtect()
        {
            // GIVEN
            _fight.Join(_other);
            _fight.Join(_dodger);
            _fight.Attack(_dodger, ServerTick);
            const uint activeTick = ServerTick + 9;
            _fight.SwingToHitOn(activeTick, _other, _dodger);

            // WHEN
            bool hasStarted = _fight.Dodge(_dodger, activeTick);

            // THEN
            AssertRefused(hasStarted, nameof(CombatActionCheck.WrongState), activeTick);
            AssertIsHitOn(activeTick);
        }

        [Test]
        public void TryStartDodge_InTheAir_IsRefusedAndDoesNotProtect()
        {
            // GIVEN
            _fight.Join(_other);
            _fight.Join(_dodger);
            _fight.SwingToHitOn(ServerTick, _other, _dodger);

            // WHEN
            bool hasStarted = _fight.Dodge(_dodger, ServerTick, MovementPhase.Airborne);

            // THEN
            AssertRefused(hasStarted, nameof(CombatActionCheck.Airborne), ServerTick);
            AssertIsHitOn(ServerTick);
            Assert.That(_fight.Dodge(_dodger, ServerTick + 1), Is.True, "A refused dodge must start no cooldown.");
        }

        [Test]
        public void TryStartDodge_DeadCharacter_IsRefusedAsDead()
        {
            // GIVEN
            _fight.Join(_dodger, health: 0);

            // WHEN
            bool hasStarted = _fight.Dodge(_dodger, ServerTick);

            // THEN
            AssertRefused(hasStarted, "Dead", ServerTick);
        }

        private void AssertRefused(bool hasStarted, string expectedReason, uint tick)
        {
            Assert.That(
                hasStarted,
                Is.False,
                $"The dodge must be refused as {expectedReason}; the tick runs without it."
            );
            Assert.That(
                _fight.RejectionLogger.Rejections,
                Is.EqualTo(new[] { new RequestRejection(_dodger, "Dodge", expectedReason, tick) }),
                "The server log must name the character by ID, the tick and the reason, once."
            );
        }

        private void AssertIsHitOn(uint tick)
        {
            _fight.Combat.EndTick(tick);
            Assert.That(
                _fight.Hits.Last(),
                Is.EqualTo(new HitResolution(_other, _dodger, HitOutcome.Landed)),
                "A refused dodge must not protect the character."
            );
        }
    }
}
