using NUnit.Framework;
using ProjectS.Client.Combat;
using ProjectS.Simulation.Combat;

namespace ProjectS.Tests.EditMode.Combat
{
    public class LocalCombatControllerTests
    {
        private const uint EarlierDodgeTick = 900;
        private const uint AttackTick = 1000;
        private const uint DodgeTick = 1004;

        // Windup 8, active 3, recovery 11.
        private static readonly AttackRules _attackRules = new(new AttackTimings(8, 3, 11, 30));

        // Invulnerable for 11 ticks, on cooldown for 30.
        private static readonly DodgeRules _dodgeRules = new(new DodgeDefinition(30, 11, 4f));

        [Test]
        public void UndoAttack_DodgePredictedDuringTheRefusedWindup_KeepsTheDodgeAndDropsTheAttack()
        {
            // GIVEN
            CombatTimeline beforeAttack = IdleAfterAnEarlierDodge();
            CombatTimeline attacking = _attackRules.StartAttack(beforeAttack, AttackTick);
            CombatTimeline dodging = _dodgeRules.StartDodge(
                _dodgeRules.AdvanceTo(_attackRules.AdvanceTo(attacking, DodgeTick), DodgeTick),
                DodgeTick
            );

            // WHEN
            CombatTimeline undone = LocalCombatController.UndoAttack(dodging, beforeAttack);

            // THEN
            Assert.That(
                (undone.State, undone.StateStartTick, undone.LastDodgeStartTick, undone.HasAttacked),
                Is.EqualTo((CombatActionState.Dodge, DodgeTick, DodgeTick, false)),
                "A refused attack must give back only the attack: the dodge predicted after it keeps its state and "
                    + "its cooldown, so the next press cannot dodge before the server allows it."
            );
        }

        [Test]
        public void UndoAttack_NoDodgeSinceTheRefusedAttack_RestoresTheTimelineBeforeIt()
        {
            // GIVEN
            CombatTimeline beforeAttack = IdleAfterAnEarlierDodge();
            CombatTimeline attacking = _attackRules.StartAttack(beforeAttack, AttackTick);

            // WHEN
            CombatTimeline undone = LocalCombatController.UndoAttack(attacking, beforeAttack);

            // THEN
            Assert.That(
                undone,
                Is.EqualTo(beforeAttack),
                "A refused attack with no dodge after it must leave the timeline as it was before the attack."
            );
        }

        [Test]
        public void UndoDodge_RefusedDodge_LetsTheNextPressDodgeAtOnce()
        {
            // GIVEN
            CombatTimeline beforeDodge = _attackRules.StartAttack(default, AttackTick);
            CombatTimeline dodging = _dodgeRules.StartDodge(beforeDodge, DodgeTick);
            const uint nextPressTick = AttackTick + 22;

            // WHEN
            CombatTimeline undone = LocalCombatController.UndoDodge(dodging, beforeDodge, DodgeTick);

            // THEN
            CombatTimeline current = _dodgeRules.AdvanceTo(
                _attackRules.AdvanceTo(undone, nextPressTick),
                nextPressTick
            );
            Assert.That(
                _dodgeRules.CheckDodge(current, nextPressTick),
                Is.EqualTo(DodgeCheck.Allowed),
                "A dodge the server refused never started its cooldown, so the client must not hold back the next one."
            );
        }

        [Test]
        public void UndoDodge_AttackStartedSinceTheRefusedDodge_KeepsTheAttackAndDropsTheDodge()
        {
            // GIVEN
            CombatTimeline dodging = _dodgeRules.StartDodge(default, DodgeTick);
            const uint attackTick = DodgeTick + 11;
            CombatTimeline attacking = _attackRules.StartAttack(_dodgeRules.AdvanceTo(dodging, attackTick), attackTick);

            // WHEN
            CombatTimeline undone = LocalCombatController.UndoDodge(attacking, default, DodgeTick);

            // THEN
            Assert.That(
                (undone.State, undone.LastAttackStartTick, undone.HasDodged),
                Is.EqualTo((CombatActionState.Windup, attackTick, false)),
                "A refused dodge must give back only the dodge: the attack started after it keeps its cooldown."
            );
        }

        [Test]
        public void UndoDodge_RefusalOfAnotherDodge_ChangesNothing()
        {
            // GIVEN
            CombatTimeline dodging = _dodgeRules.StartDodge(default, DodgeTick);

            // WHEN
            CombatTimeline undone = LocalCombatController.UndoDodge(dodging, default, EarlierDodgeTick);

            // THEN
            Assert.That(
                undone,
                Is.EqualTo(dodging),
                "A refusal names the tick of its dodge; one for another dodge must not cancel the last one."
            );
        }

        // The controller advances its timeline to the attack tick before it starts the attack, as here.
        private static CombatTimeline IdleAfterAnEarlierDodge()
        {
            return _dodgeRules.AdvanceTo(_dodgeRules.StartDodge(default, EarlierDodgeTick), AttackTick);
        }
    }
}
