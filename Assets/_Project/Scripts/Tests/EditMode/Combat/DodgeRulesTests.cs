using System.Numerics;
using NUnit.Framework;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;

namespace ProjectS.Tests.EditMode.Combat
{
    public class DodgeRulesTests
    {
        private const uint StartTick = 100;
        private const float DistanceMeters = 4f;
        private const float Tolerance = 1e-4f;

        // Invulnerable for 11 ticks (350 ms at 30 ticks per second), on cooldown for 30, dashing 4 m.
        private static readonly DodgeRules _rules = new(new DodgeDefinition(30, 11, DistanceMeters));

        // Windup 8, active 3, recovery 11: Active from 8 to 10 ticks after the attack starts.
        private static readonly AttackRules _attackRules = new(new AttackTimings(8, 3, 11, 30));

        [TestCase(129u, DodgeCheck.OnCooldown)]
        [TestCase(130u, DodgeCheck.Allowed)]
        public void CheckDodge_AfterADodge_AllowsOnlyOnceTheCooldownHasPassed(uint tick, DodgeCheck expected)
        {
            // GIVEN
            CombatTimeline dodged = _rules.StartDodge(default, StartTick);

            // WHEN
            DodgeCheck check = _rules.CheckDodge(_rules.AdvanceTo(dodged, tick), tick, MovementPhase.Grounded);

            // THEN
            Assert.That(
                check,
                Is.EqualTo(expected),
                "The last tick of the 30-tick cooldown must refuse the dodge and the first tick after must allow it."
            );
        }

        [Test]
        public void CheckDodge_InTheAir_IsRefused()
        {
            // GIVEN
            CombatTimeline fresh = default;

            // WHEN
            DodgeCheck check = _rules.CheckDodge(fresh, 0, MovementPhase.Airborne);

            // THEN
            Assert.That(check, Is.EqualTo(DodgeCheck.Airborne), "A dodge needs the ground (GDD, Combat).");
        }

        [Test]
        public void CheckDodge_NeverDodged_IsAllowedFromTheFirstTick()
        {
            // GIVEN
            CombatTimeline fresh = default;

            // WHEN
            DodgeCheck check = _rules.CheckDodge(fresh, 0, MovementPhase.Grounded);

            // THEN
            Assert.That(check, Is.EqualTo(DodgeCheck.Allowed), "A character that never dodged is never on cooldown.");
        }

        [Test]
        public void CheckDodge_DuringTheAttacksActiveState_IsWrongState()
        {
            // GIVEN
            CombatTimeline attacking = _attackRules.StartAttack(default, StartTick);
            const uint activeTick = StartTick + 9;

            // WHEN
            DodgeCheck check = _rules.CheckDodge(
                _attackRules.AdvanceTo(attacking, activeTick),
                activeTick,
                MovementPhase.Grounded
            );

            // THEN
            Assert.That(
                check,
                Is.EqualTo(DodgeCheck.WrongState),
                "A dodge cannot cancel Active: the hit has already resolved as Active began."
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
            CombatTimeline dodged = _rules.StartDodge(default, StartTick);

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
            CombatTimeline dodged = _rules.StartDodge(default, StartTick);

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

        [TestCase(10u, CombatActionState.Dodge)]
        [TestCase(11u, CombatActionState.Idle)]
        public void AdvanceTo_TicksAfterTheDodgeStart_ReturnsToIdleWhenTheWindowEnds(
            uint ticksAfterStart,
            CombatActionState expected
        )
        {
            // GIVEN
            CombatTimeline dodged = _rules.StartDodge(default, StartTick);

            // WHEN
            CombatTimeline advanced = _rules.AdvanceTo(dodged, StartTick + ticksAfterStart);

            // THEN
            Assert.That(
                advanced.State,
                Is.EqualTo(expected),
                "The Dodge state lasts exactly the 11 invulnerable ticks, then the character is idle again."
            );
        }

        [Test]
        public void StartDodge_DuringWindup_EntersDodgeKeepingTheAttacksStart()
        {
            // GIVEN
            CombatTimeline attacking = _attackRules.StartAttack(default, StartTick);
            const uint windupTick = StartTick + 4;

            // WHEN
            CombatTimeline dodged = _rules.StartDodge(_attackRules.AdvanceTo(attacking, windupTick), windupTick);

            // THEN
            Assert.That(
                (dodged.State, dodged.LastDodgeStartTick, dodged.LastAttackStartTick),
                Is.EqualTo((CombatActionState.Dodge, windupTick, StartTick)),
                "A dodge cancels the Windup and counts from its own tick; the attack's cooldown still counts from its start."
            );
        }

        [Test]
        public void GetDashDisplacement_EveryTickOfTheWindow_CoversTheDistance()
        {
            // GIVEN
            const float dashYawDegrees = 30f;

            // WHEN
            Vector2 wholeDash = _rules.GetDashDisplacement(dashYawDegrees) * _rules.Definition.InvulnerabilityTicks;

            // THEN
            Assert.That(
                wholeDash.Length(),
                Is.EqualTo(DistanceMeters).Within(Tolerance),
                "The dash's ticks over the whole invulnerability window must cover the configured 4 m."
            );
        }

        [Test]
        public void GetDashYawDegrees_NoMoveInput_DashesBackwardFromTheAim()
        {
            // GIVEN
            const float aimYawDegrees = 0f;

            // WHEN
            Vector2 step = _rules.GetDashDisplacement(_rules.GetDashYawDegrees(0, 0, aimYawDegrees));

            // THEN
            Assert.That(
                Vector2.Distance(step, new Vector2(0f, -_rules.DashMetersPerTick)),
                Is.LessThanOrEqualTo(Tolerance),
                "A character standing still and aiming north must dash south, away from where it aims."
            );
        }

        [Test]
        public void GetDashYawDegrees_MoveInput_DashesInTheMoveDirection()
        {
            // GIVEN
            const sbyte fullEast = sbyte.MaxValue;
            const float aimYawDegrees = 0f;

            // WHEN
            Vector2 step = _rules.GetDashDisplacement(_rules.GetDashYawDegrees(fullEast, 0, aimYawDegrees));

            // THEN
            Assert.That(
                Vector2.Distance(step, new Vector2(_rules.DashMetersPerTick, 0f)),
                Is.LessThanOrEqualTo(Tolerance),
                "A character moving east must dash east whatever it aims at."
            );
        }
    }
}
