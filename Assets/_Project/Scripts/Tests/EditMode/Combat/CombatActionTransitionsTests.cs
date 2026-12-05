using System;
using NUnit.Framework;
using ProjectS.Simulation.Combat;

namespace ProjectS.Tests.EditMode.Combat
{
    public class CombatActionTransitionsTests
    {
        [TestCase(CombatActionState.Idle, CombatActionTrigger.AttackInput, CombatActionState.Windup)]
        [TestCase(CombatActionState.Windup, CombatActionTrigger.WindupEnd, CombatActionState.Active)]
        [TestCase(CombatActionState.Active, CombatActionTrigger.ActiveEnd, CombatActionState.Recovery)]
        [TestCase(CombatActionState.Recovery, CombatActionTrigger.RecoveryEnd, CombatActionState.Idle)]
        public void TryGetNext_AllowedPair_LeadsToTheNextState(
            CombatActionState state,
            CombatActionTrigger trigger,
            CombatActionState expected
        )
        {
            // GIVEN

            // WHEN
            bool isAllowed = CombatActionTransitions.TryGetNext(state, trigger, out CombatActionState next);

            // THEN
            Assert.That(
                (isAllowed, next),
                Is.EqualTo((true, expected)),
                $"{state} must move to {expected} on {trigger}, as the GDD's combat action diagram draws it."
            );
        }

        [TestCase(CombatActionState.Windup)]
        [TestCase(CombatActionState.Active)]
        [TestCase(CombatActionState.Recovery)]
        public void TryGetNext_AttackInputDuringAnAttack_IsRefused(CombatActionState state)
        {
            // GIVEN

            // WHEN
            bool isAllowed = CombatActionTransitions.TryGetNext(
                state,
                CombatActionTrigger.AttackInput,
                out CombatActionState next
            );

            // THEN
            Assert.That(
                (isAllowed, next),
                Is.EqualTo((false, state)),
                $"An attack must not start during {state}; the character stays in it."
            );
        }

        [Test]
        public void TryGetNext_EveryStateAndTrigger_HasADefinedOutcome(
            [Values] CombatActionState state,
            [Values] CombatActionTrigger trigger
        )
        {
            // GIVEN

            // WHEN
            bool isAllowed = CombatActionTransitions.TryGetNext(state, trigger, out CombatActionState next);

            // THEN
            Assert.That(
                Enum.IsDefined(typeof(CombatActionState), next) && (isAllowed || next == state),
                Is.True,
                $"({state}, {trigger}) must lead to a defined state, or be refused and leave the state as it was."
            );
        }
    }
}
