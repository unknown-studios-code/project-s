using NUnit.Framework;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;

namespace ProjectS.Tests.EditMode.Combat
{
    public class CombatActionRulesTests
    {
        private const uint StartTick = 100;

        // Windup 8, active 3, recovery 11: idle again 22 ticks after the start, on cooldown until 30. The dodge protects for
        // 11 ticks (350 ms at 30 ticks per second) and is on cooldown for 30.
        private static readonly CombatActionRules _rules = new(
            new AttackTimings(8, 3, 11, 30),
            new DodgeDefinition(30, 11, 4f)
        );

        [TestCase(129u, CombatActionCheck.OnCooldown)]
        [TestCase(130u, CombatActionCheck.Allowed)]
        public void StartAttack_IdleAfterAnAttack_AllowsOnlyOnceTheCooldownHasPassed(
            uint tick,
            CombatActionCheck expected
        )
        {
            // GIVEN
            CombatTimeline attacked = Attack(StartTick);

            // WHEN
            CombatActionResult result = _rules.StartAttack(attacked, tick);

            // THEN
            Assert.That(
                result.Check,
                Is.EqualTo(expected),
                "The last tick of the 30-tick cooldown must refuse the attack and the first tick after must allow it."
            );
        }

        [TestCase(100u)]
        [TestCase(108u)]
        [TestCase(121u)]
        public void StartAttack_DuringTheSwing_IsWrongState(uint tick)
        {
            // GIVEN
            CombatTimeline attacked = Attack(StartTick);

            // WHEN
            CombatActionResult result = _rules.StartAttack(attacked, tick);

            // THEN
            Assert.That(
                result.Check,
                Is.EqualTo(CombatActionCheck.WrongState),
                "Windup, Active and Recovery refuse attack input, before the cooldown is even considered."
            );
        }

        [TestCase(110u, CombatActionCheck.WrongState)]
        [TestCase(111u, CombatActionCheck.Allowed)]
        public void StartAttack_AfterADodge_AllowsOnceTheDodgeHasEnded(uint tick, CombatActionCheck expected)
        {
            // GIVEN
            CombatTimeline dodged = Dodge(default, StartTick);

            // WHEN
            CombatActionResult result = _rules.StartAttack(dodged, tick);

            // THEN
            Assert.That(
                result.Check,
                Is.EqualTo(expected),
                "A dodge refuses attacks for its 11 ticks, and a caller must not have to end it first."
            );
        }

        [Test]
        public void StartAttack_NeverAttacked_IsAllowedFromTheFirstTick()
        {
            // GIVEN
            CombatTimeline fresh = default;

            // WHEN
            CombatActionResult result = _rules.StartAttack(fresh, 0);

            // THEN
            Assert.That(result.IsAllowed, Is.True, "A character that never attacked is never on cooldown.");
        }

        [Test]
        public void StartAttack_IdleCharacter_EntersWindupCountedFromThatTick()
        {
            // GIVEN
            CombatTimeline fresh = default;

            // WHEN
            CombatTimeline started = _rules.StartAttack(fresh, StartTick).Timeline;

            // THEN
            Assert.That(
                (started.State, started.StateStartTick, started.LastAttackStartTick),
                Is.EqualTo((CombatActionState.Windup, StartTick, StartTick)),
                "An accepted attack must record Windup from the accepting tick, which the cooldown counts from."
            );
        }

        [Test]
        public void StartAttack_Refused_GivesBackTheTimelineAsItWas()
        {
            // GIVEN
            CombatTimeline attacked = Attack(StartTick);

            // WHEN
            CombatActionResult result = _rules.StartAttack(attacked, StartTick + 25);

            // THEN
            Assert.That(result.Timeline, Is.EqualTo(attacked), "A refused action must change nothing.");
        }

        [TestCase(129u, CombatActionCheck.OnCooldown)]
        [TestCase(130u, CombatActionCheck.Allowed)]
        public void StartDodge_AfterADodge_AllowsOnlyOnceTheCooldownHasPassed(uint tick, CombatActionCheck expected)
        {
            // GIVEN
            CombatTimeline dodged = Dodge(default, StartTick);

            // WHEN
            CombatActionResult result = _rules.StartDodge(dodged, tick, MovementPhase.Grounded);

            // THEN
            Assert.That(
                result.Check,
                Is.EqualTo(expected),
                "The last tick of the 30-tick cooldown must refuse the dodge and the first tick after must allow it."
            );
        }

        [Test]
        public void StartDodge_InTheAir_IsRefused()
        {
            // GIVEN
            CombatTimeline fresh = default;

            // WHEN
            CombatActionResult result = _rules.StartDodge(fresh, 0, MovementPhase.Airborne);

            // THEN
            Assert.That(
                result.Check,
                Is.EqualTo(CombatActionCheck.Airborne),
                "A dodge needs the ground (GDD, Combat)."
            );
        }

        [Test]
        public void StartDodge_NeverDodged_IsAllowedFromTheFirstTick()
        {
            // GIVEN
            CombatTimeline fresh = default;

            // WHEN
            CombatActionResult result = _rules.StartDodge(fresh, 0, MovementPhase.Grounded);

            // THEN
            Assert.That(result.IsAllowed, Is.True, "A character that never dodged is never on cooldown.");
        }

        [TestCase(107u, CombatActionCheck.Allowed)]
        [TestCase(108u, CombatActionCheck.WrongState)]
        [TestCase(110u, CombatActionCheck.WrongState)]
        [TestCase(111u, CombatActionCheck.Allowed)]
        public void StartDodge_DuringAnAttack_CancelsWindupAndRecoveryButNotActive(
            uint tick,
            CombatActionCheck expected
        )
        {
            // GIVEN
            CombatTimeline attacked = Attack(StartTick);

            // WHEN
            CombatActionResult result = _rules.StartDodge(attacked, tick, MovementPhase.Grounded);

            // THEN
            Assert.That(
                result.Check,
                Is.EqualTo(expected),
                "A dodge cannot cancel Active: the hit has already resolved as Active began."
            );
        }

        [Test]
        public void StartDodge_DuringWindup_EntersDodgeKeepingTheAttacksStart()
        {
            // GIVEN
            const uint windupTick = StartTick + 4;

            // WHEN
            CombatTimeline dodged = Dodge(Attack(StartTick), windupTick);

            // THEN
            Assert.That(
                (dodged.State, dodged.LastDodgeStartTick, dodged.LastAttackStartTick),
                Is.EqualTo((CombatActionState.Dodge, windupTick, StartTick)),
                "A dodge cancels the Windup and counts from its own tick; the attack's cooldown still counts from its start."
            );
        }

        private static CombatTimeline Attack(uint tick)
        {
            return _rules.StartAttack(default, tick).Timeline;
        }

        private static CombatTimeline Dodge(CombatTimeline timeline, uint tick)
        {
            return _rules.StartDodge(timeline, tick, MovementPhase.Grounded).Timeline;
        }
    }
}
