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
        [TestCase(CombatActionState.Idle, CombatActionTrigger.DodgeInput, CombatActionState.Dodge)]
        [TestCase(CombatActionState.Windup, CombatActionTrigger.DodgeInput, CombatActionState.Dodge)]
        [TestCase(CombatActionState.Recovery, CombatActionTrigger.DodgeInput, CombatActionState.Dodge)]
        [TestCase(CombatActionState.Dodge, CombatActionTrigger.DodgeEnd, CombatActionState.Idle)]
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

        [TestCase(CombatActionState.Active)]
        [TestCase(CombatActionState.Dodge)]
        public void TryGetNext_DodgeInputDuringActiveOrADodge_IsRefused(CombatActionState state)
        {
            // GIVEN

            // WHEN
            bool isAllowed = CombatActionTransitions.TryGetNext(
                state,
                CombatActionTrigger.DodgeInput,
                out CombatActionState next
            );

            // THEN
            Assert.That(
                (isAllowed, next),
                Is.EqualTo((false, state)),
                $"A dodge must not start during {state}; the character stays in it."
            );
        }

        [TestCase(CombatActionTrigger.AttackInput)]
        [TestCase(CombatActionTrigger.WindupEnd)]
        [TestCase(CombatActionTrigger.ActiveEnd)]
        [TestCase(CombatActionTrigger.RecoveryEnd)]
        public void TryGetNext_AttackTriggerDuringADodge_IsRefused(CombatActionTrigger trigger)
        {
            // GIVEN

            // WHEN
            bool isAllowed = CombatActionTransitions.TryGetNext(CombatActionState.Dodge, trigger, out _);

            // THEN
            Assert.That(
                isAllowed,
                Is.False,
                $"{trigger} must not leave Dodge: only the end of the invulnerability returns the character to Idle."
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
