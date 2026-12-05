using NUnit.Framework;
using ProjectS.Simulation.Combat;

namespace ProjectS.Tests.EditMode.Combat
{
    public class AttackRulesTests
    {
        private const uint StartTick = 100;

        // Windup 8, active 3, recovery 11: idle again 22 ticks after the start, on cooldown until 30.
        private static readonly AttackRules _rules = new(new AttackTimings(8, 3, 11, 30));

        [TestCase(129u, AttackCheck.OnCooldown)]
        [TestCase(130u, AttackCheck.Allowed)]
        public void CheckAttack_IdleAfterAnAttack_AllowsOnlyOnceTheCooldownHasPassed(uint tick, AttackCheck expected)
        {
            // GIVEN
            CombatTimeline started = _rules.StartAttack(default, StartTick);

            // WHEN
            AttackCheck check = _rules.CheckAttack(started, tick);

            // THEN
            Assert.That(
                check,
                Is.EqualTo(expected),
                "The last tick of the 30-tick cooldown must refuse the attack and the first tick after must allow it."
            );
        }

        [TestCase(100u)]
        [TestCase(108u)]
        [TestCase(121u)]
        public void CheckAttack_DuringTheSwing_IsWrongState(uint tick)
        {
            // GIVEN
            CombatTimeline started = _rules.StartAttack(default, StartTick);

            // WHEN
            AttackCheck check = _rules.CheckAttack(started, tick);

            // THEN
            Assert.That(
                check,
                Is.EqualTo(AttackCheck.WrongState),
                "Windup, Active and Recovery refuse attack input, before the cooldown is even considered."
            );
        }

        [Test]
        public void CheckAttack_NeverAttacked_IsAllowedFromTheFirstTick()
        {
            // GIVEN
            CombatTimeline fresh = default;

            // WHEN
            AttackCheck check = _rules.CheckAttack(fresh, 0);

            // THEN
            Assert.That(
                check,
                Is.EqualTo(AttackCheck.Allowed),
                "A character that never attacked is never on cooldown."
            );
        }

        [TestCase(0u, CombatActionState.Windup)]
        [TestCase(7u, CombatActionState.Windup)]
        [TestCase(8u, CombatActionState.Active)]
        [TestCase(10u, CombatActionState.Active)]
        [TestCase(11u, CombatActionState.Recovery)]
        [TestCase(21u, CombatActionState.Recovery)]
        [TestCase(22u, CombatActionState.Idle)]
        public void AdvanceTo_TicksAfterTheStart_ReachesThatPhase(uint ticksAfterStart, CombatActionState expected)
        {
            // GIVEN
            CombatTimeline started = _rules.StartAttack(default, StartTick);

            // WHEN
            CombatTimeline advanced = _rules.AdvanceTo(started, StartTick + ticksAfterStart);

            // THEN
            Assert.That(
                advanced.State,
                Is.EqualTo(expected),
                "Each phase must last exactly its ticks: windup 8, active 3, recovery 11."
            );
        }

        [Test]
        public void StartAttack_IdleCharacter_EntersWindupCountedFromThatTick()
        {
            // GIVEN
            CombatTimeline fresh = default;

            // WHEN
            CombatTimeline started = _rules.StartAttack(fresh, StartTick);

            // THEN
            Assert.That(
                (started.State, started.StateStartTick, started.LastAttackStartTick),
                Is.EqualTo((CombatActionState.Windup, StartTick, StartTick)),
                "An accepted attack must record Windup from the accepting tick, which the cooldown counts from."
            );
        }

        [Test]
        public void GetHitTick_AttackStarted_IsTheStartPlusTheWindup()
        {
            // GIVEN

            // WHEN
            uint hitTick = _rules.GetHitTick(StartTick);

            // THEN
            Assert.That(hitTick, Is.EqualTo(108u), "The hit resolves when the 8-tick windup ends and Active begins.");
        }
    }
}
