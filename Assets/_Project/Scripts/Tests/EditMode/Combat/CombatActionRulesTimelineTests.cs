using NUnit.Framework;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;

namespace ProjectS.Tests.EditMode.Combat
{
    public class CombatActionRulesTimelineTests
    {
        private const uint StartTick = 100;

        // Windup 8, active 3, recovery 11: idle again 22 ticks after the start, on cooldown until 30. The dodge protects for
        // 11 ticks (350 ms at 30 ticks per second) and is on cooldown for 30.
        private static readonly CombatActionRules _rules = new(
            new AttackTimings(8, 3, 11, 30),
            new DodgeDefinition(30, 11, 4f)
        );

        [TestCase(0u, CombatActionState.Windup)]
        [TestCase(7u, CombatActionState.Windup)]
        [TestCase(8u, CombatActionState.Active)]
        [TestCase(10u, CombatActionState.Active)]
        [TestCase(11u, CombatActionState.Recovery)]
        [TestCase(21u, CombatActionState.Recovery)]
        [TestCase(22u, CombatActionState.Idle)]
        public void AdvanceTo_TicksAfterAnAttack_ReachesThatPhase(uint ticksAfterStart, CombatActionState expected)
        {
            // GIVEN
            CombatTimeline attacked = Attack(StartTick);

            // WHEN
            CombatTimeline advanced = _rules.AdvanceTo(attacked, StartTick + ticksAfterStart);

            // THEN
            Assert.That(
                advanced.State,
                Is.EqualTo(expected),
                "Each phase must last exactly its ticks: windup 8, active 3, recovery 11."
            );
        }

        [TestCase(10u, CombatActionState.Dodge)]
        [TestCase(11u, CombatActionState.Idle)]
        public void AdvanceTo_TicksAfterADodge_ReturnsToIdleWhenTheWindowEnds(
            uint ticksAfterStart,
            CombatActionState expected
        )
        {
            // GIVEN
            CombatTimeline dodged = Dodge(default, StartTick);

            // WHEN
            CombatTimeline advanced = _rules.AdvanceTo(dodged, StartTick + ticksAfterStart);

            // THEN
            Assert.That(
                advanced.State,
                Is.EqualTo(expected),
                "The Dodge state lasts exactly the 11 invulnerable ticks, then the character is idle again."
            );
        }

        [TestCase(8u)]
        [TestCase(15u)]
        [TestCase(40u)]
        public void AdvanceTo_AttackCancelledByADodge_NeverReachesItsHit(uint ticksAfterTheAttack)
        {
            // GIVEN
            CombatTimeline dodged = Dodge(Attack(StartTick), StartTick + 4);

            // WHEN
            CombatTimeline advanced = _rules.AdvanceTo(dodged, StartTick + ticksAfterTheAttack);

            // THEN
            Assert.That(
                advanced.State,
                Is.EqualTo(CombatActionState.Dodge).Or.EqualTo(CombatActionState.Idle),
                "The swing a dodge cancelled must not come back as the ticks pass."
            );
        }

        [TestCase(0u, true)]
        [TestCase(10u, true)]
        [TestCase(11u, false)]
        public void IsInvulnerable_HitTicksAfterTheDodgeStart_CoversExactlyTheWindow(
            uint ticksAfterStart,
            bool expected
        )
        {
            // GIVEN
            CombatTimeline dodged = Dodge(default, StartTick);

            // WHEN
            bool isInvulnerable = _rules.IsInvulnerable(dodged, StartTick + ticksAfterStart);

            // THEN
            Assert.That(
                isInvulnerable,
                Is.EqualTo(expected),
                "A hit on the start tick and on the last of the 11 window ticks is absorbed; the first tick after lands."
            );
        }

        [Test]
        public void IsInvulnerable_HitBeforeTheDodgeStarted_IsNotAbsorbed()
        {
            // GIVEN
            CombatTimeline dodged = Dodge(default, StartTick);

            // WHEN
            bool isInvulnerable = _rules.IsInvulnerable(dodged, StartTick - 1);

            // THEN
            Assert.That(isInvulnerable, Is.False, "A dodge started after the hit's tick does not protect from it.");
        }

        [Test]
        public void IsInvulnerable_NeverDodged_IsFalse()
        {
            // GIVEN
            CombatTimeline fresh = default;

            // WHEN
            bool isInvulnerable = _rules.IsInvulnerable(fresh, 0);

            // THEN
            Assert.That(isInvulnerable, Is.False, "A character that never dodged is never invulnerable.");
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
