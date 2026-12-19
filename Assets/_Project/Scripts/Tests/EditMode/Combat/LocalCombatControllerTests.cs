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

        // The controller advances its timeline to the attack tick before it starts the attack, as here.
        private static CombatTimeline IdleAfterAnEarlierDodge()
        {
            return _dodgeRules.AdvanceTo(_dodgeRules.StartDodge(default, EarlierDodgeTick), AttackTick);
        }
    }
}
