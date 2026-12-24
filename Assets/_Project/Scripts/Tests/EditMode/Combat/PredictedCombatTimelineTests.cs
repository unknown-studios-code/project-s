using NUnit.Framework;
using ProjectS.Client.Combat;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;

namespace ProjectS.Tests.EditMode.Combat
{
    public class PredictedCombatTimelineTests
    {
        private const uint CooldownTicks = 30;
        private const uint DodgeDurationTicks = 11;
        private const uint AttackTick = 1000;
        private const uint DodgeTick = AttackTick + 4;
        private const uint AttackAfterDodgeTick = DodgeTick + DodgeDurationTicks;

        private PredictedCombatTimeline _timeline;

        [SetUp]
        public void SetUp()
        {
            // Windup 8, active 3, recovery 11.
            var attackRules = new AttackRules(new AttackTimings(8, 3, 11, CooldownTicks));
            var dodgeRules = new DodgeRules(new DodgeDefinition(CooldownTicks, DodgeDurationTicks, 4f));
            _timeline = new PredictedCombatTimeline(attackRules, dodgeRules);
        }

        [Test]
        public void UndoAttack_RefusedAttack_LetsTheNextPressAttackAtOnce()
        {
            // GIVEN
            _timeline.TryStartAttack(AttackTick);

            // WHEN
            _timeline.UndoAttack();

            // THEN
            Assert.That(
                _timeline.TryStartAttack(AttackTick + 1),
                Is.True,
                "An attack the server refused never started its cooldown, so the client must not hold back the next one."
            );
        }

        [TestCase(DodgeTick + CooldownTicks - 1, false)]
        [TestCase(DodgeTick + CooldownTicks, true)]
        public void UndoAttack_DodgeStartedSinceTheRefusedAttack_KeepsTheDodgeCooldown(uint pressTick, bool expected)
        {
            // GIVEN
            _timeline.TryStartAttack(AttackTick);
            _timeline.TryStartDodge(DodgeTick, MovementPhase.Grounded);

            // WHEN
            _timeline.UndoAttack();

            // THEN
            Assert.That(
                _timeline.TryStartDodge(pressTick, MovementPhase.Grounded),
                Is.EqualTo(expected),
                "A refused attack must give back only the attack: the next press cannot dodge before the server allows it."
            );
        }

        [TestCase(AttackAfterDodgeTick - 1, false)]
        [TestCase(AttackAfterDodgeTick, true)]
        public void UndoAttack_DodgeStartedSinceTheRefusedAttack_AllowsAnAttackOnceTheDodgeEnds(
            uint pressTick,
            bool expected
        )
        {
            // GIVEN
            _timeline.TryStartAttack(AttackTick);
            _timeline.TryStartDodge(DodgeTick, MovementPhase.Grounded);

            // WHEN
            _timeline.UndoAttack();

            // THEN
            Assert.That(
                _timeline.TryStartAttack(pressTick),
                Is.EqualTo(expected),
                "Only the dodge still running may hold back the next attack, not the cooldown of the refused one."
            );
        }

        [Test]
        public void UndoAttack_DodgeBeforeItWasRefusedToo_LetsTheNextPressDodgeAtOnce()
        {
            // GIVEN
            _timeline.TryStartDodge(DodgeTick, MovementPhase.Grounded);
            _timeline.TryStartAttack(AttackAfterDodgeTick);
            _timeline.UndoDodge(DodgeTick);

            // WHEN
            _timeline.UndoAttack();

            // THEN
            Assert.That(
                _timeline.TryStartDodge(AttackAfterDodgeTick + 1, MovementPhase.Grounded),
                Is.True,
                "Giving back a refused attack must not bring back the refused dodge before it, nor its cooldown."
            );
        }

        [Test]
        public void UndoDodge_RefusedDodge_LetsTheNextPressDodgeAtOnce()
        {
            // GIVEN
            _timeline.TryStartAttack(AttackTick);
            _timeline.TryStartDodge(DodgeTick, MovementPhase.Grounded);

            // WHEN
            _timeline.UndoDodge(DodgeTick);

            // THEN
            Assert.That(
                _timeline.TryStartDodge(DodgeTick + 1, MovementPhase.Grounded),
                Is.True,
                "A dodge the server refused never started its cooldown, so the client must not hold back the next one."
            );
        }

        [TestCase(AttackAfterDodgeTick + CooldownTicks - 1, false)]
        [TestCase(AttackAfterDodgeTick + CooldownTicks, true)]
        public void UndoDodge_AttackStartedSinceTheRefusedDodge_KeepsTheAttackCooldown(uint pressTick, bool expected)
        {
            // GIVEN
            _timeline.TryStartDodge(DodgeTick, MovementPhase.Grounded);
            _timeline.TryStartAttack(AttackAfterDodgeTick);

            // WHEN
            _timeline.UndoDodge(DodgeTick);

            // THEN
            Assert.That(
                _timeline.TryStartAttack(pressTick),
                Is.EqualTo(expected),
                "A refused dodge must give back only the dodge: the attack started after it keeps its cooldown."
            );
        }

        [Test]
        public void UndoDodge_AttackItCancelledWasRefusedToo_LetsTheNextPressAttackAtOnce()
        {
            // GIVEN
            _timeline.TryStartAttack(AttackTick);
            _timeline.TryStartDodge(DodgeTick, MovementPhase.Grounded);
            _timeline.UndoAttack();

            // WHEN
            _timeline.UndoDodge(DodgeTick);

            // THEN
            Assert.That(
                _timeline.TryStartAttack(DodgeTick + 1),
                Is.True,
                "Giving back a refused dodge must not bring back the refused attack before it, nor its cooldown."
            );
        }

        [Test]
        public void UndoDodge_RefusalOfAnotherDodge_ChangesNothing()
        {
            // GIVEN
            _timeline.TryStartDodge(DodgeTick, MovementPhase.Grounded);

            // WHEN
            _timeline.UndoDodge(DodgeTick - CooldownTicks);

            // THEN
            Assert.That(
                _timeline.TryStartDodge(DodgeTick + CooldownTicks - 1, MovementPhase.Grounded),
                Is.False,
                "A refusal names the tick of its dodge; one for another dodge must not cancel the last one."
            );
        }
    }
}
