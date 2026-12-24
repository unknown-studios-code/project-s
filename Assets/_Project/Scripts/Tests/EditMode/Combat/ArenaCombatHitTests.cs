using NUnit.Framework;
using ProjectS.Server.Combat;
using ProjectS.Shared.Characters;
using ProjectS.Tests.EditMode.Fakes;

namespace ProjectS.Tests.EditMode.Combat
{
    public class ArenaCombatHitTests
    {
        private const uint HitTick = 1008;
        private const int HealthAfterOneHit = FakeCombatant.FullHealth - ArenaFight.Damage;

        private static readonly CharacterId _attacker = new(1);
        private static readonly CharacterId _first = new(2);
        private static readonly CharacterId _second = new(3);
        private static readonly CharacterId _third = new(4);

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

        [Test]
        public void EndTick_HitboxOpensOnATarget_HurtsItOnceAndRaisesOneHit()
        {
            // GIVEN
            _fight.Join(_attacker);
            FakeCombatant target = _fight.Join(_first);

            // The rollback also finds the attacker in its own swing, and a second collider of the target.
            _fight.SwingToHitOn(HitTick, _attacker, _attacker, _first, _first);

            // WHEN
            _fight.Combat.EndTick(HitTick);
            _fight.Combat.EndTick(HitTick + 1);

            // THEN
            Assert.That(target.Health, Is.EqualTo(HealthAfterOneHit), "Each target is hit at most once per swing.");
            Assert.That(
                _fight.Hits,
                Is.EqualTo(new[] { new HitResolution(_attacker, _first, HitOutcome.Landed) }),
                "A target that lost the damage raises one landed hit; the attacker caught in its own swing none."
            );
        }

        [Test]
        public void EndTick_BeforeTheHitTick_HurtsNobody()
        {
            // GIVEN
            _fight.Join(_attacker);
            FakeCombatant target = _fight.Join(_first);
            _fight.SwingToHitOn(HitTick, _attacker, _first);

            // WHEN
            _fight.Combat.EndTick(HitTick - 1);

            // THEN
            Assert.That(
                target.Health,
                Is.EqualTo(FakeCombatant.FullHealth),
                "A hit waits for its fixed tick: the windup has not ended yet."
            );
        }

        [Test]
        public void EndTick_AttackerAmongTheTargets_IsNotHit()
        {
            // GIVEN
            FakeCombatant attacker = _fight.Join(_attacker);
            _fight.SwingToHitOn(HitTick, _attacker, _attacker);

            // WHEN
            _fight.Combat.EndTick(HitTick);

            // THEN
            Assert.That(attacker.Health, Is.EqualTo(FakeCombatant.FullHealth), "An attacker never hits itself.");
        }

        [Test]
        public void EndTick_DeadTarget_IsSkippedWithoutUsingATargetSlot()
        {
            // GIVEN
            _fight.Join(_attacker);
            _fight.Join(_first, health: 0);

            // WHEN

            // THEN
            AssertTheTwoBehindTheFirstAreHit();
        }

        [Test]
        public void EndTick_DodgingTarget_AbsorbsTheHitWithoutUsingATargetSlot()
        {
            // GIVEN
            _fight.Join(_attacker);
            _fight.Join(_first);

            // WHEN
            _fight.Dodge(_first, HitTick);

            // THEN
            AssertTheTwoBehindTheFirstAreHit();
            Assert.That(
                _fight.Hits[0],
                Is.EqualTo(new HitResolution(_attacker, _first, HitOutcome.AbsorbedByDodge)),
                "A hit the target's dodge covers is raised as absorbed."
            );
        }

        [Test]
        public void EndTick_MoreTargetsThanTheMaximum_HurtsOnlyTheClosest()
        {
            // GIVEN
            _fight.Join(_attacker);
            FakeCombatant first = _fight.Join(_first);
            FakeCombatant second = _fight.Join(_second);
            FakeCombatant third = _fight.Join(_third);
            _fight.SwingToHitOn(HitTick, _attacker, _first, _second, _third);

            // WHEN
            _fight.Combat.EndTick(HitTick);

            // THEN
            Assert.That(
                (first.Health, second.Health, third.Health),
                Is.EqualTo((HealthAfterOneHit, HealthAfterOneHit, FakeCombatant.FullHealth)),
                "A swing hits at most its two targets, the closest ones found; the third is ignored."
            );
        }

        [Test]
        public void EndTick_AttackerDiedDuringItsWindup_HurtsNobody()
        {
            // GIVEN
            _fight.Join(_attacker, health: ArenaFight.Damage);
            FakeCombatant target = _fight.Join(_first);
            _fight.SwingToHitOn(HitTick - 1, _first, _attacker);
            _fight.SwingToHitOn(HitTick, _attacker, _first);

            // WHEN
            _fight.Combat.EndTick(HitTick - 1);
            _fight.Combat.EndTick(HitTick);

            // THEN
            Assert.That(
                target.Health,
                Is.EqualTo(FakeCombatant.FullHealth),
                "An attacker that died during its windup lands nothing."
            );
        }

        [Test]
        public void EndTick_AttackerLeftDuringItsWindup_IsDroppedUnchecked()
        {
            // GIVEN
            _fight.Join(_attacker);
            FakeCombatant target = _fight.Join(_first);
            _fight.SwingToHitOn(HitTick, _attacker, _first);
            _fight.Combat.Leave(_attacker);

            // WHEN
            _fight.Combat.EndTick(HitTick);

            // THEN
            Assert.That(
                (target.Health, _fight.HitValidator.Queries.Count),
                Is.EqualTo((FakeCombatant.FullHealth, 0)),
                "The hit of an attacker that disconnected during its windup must not cost a rollback either."
            );
        }

        [Test]
        public void EndTick_TwoHitEachOtherOnOneTick_BothDie()
        {
            // GIVEN
            FakeCombatant attacker = _fight.Join(_attacker, health: ArenaFight.Damage);
            FakeCombatant other = _fight.Join(_first, health: ArenaFight.Damage);
            _fight.SwingToHitOn(HitTick, _attacker, _first);
            _fight.SwingToHitOn(HitTick, _first, _attacker);

            // WHEN
            _fight.Combat.EndTick(HitTick);

            // THEN
            Assert.That(
                (attacker.IsDead, other.IsDead),
                Is.EqualTo((true, true)),
                "Hits on one tick land in the order they were asked for; the second attacker swung while alive."
            );
        }

        private void AssertTheTwoBehindTheFirstAreHit()
        {
            FakeCombatant second = _fight.Join(_second);
            FakeCombatant third = _fight.Join(_third);
            _fight.SwingToHitOn(HitTick, _attacker, _first, _second, _third);

            _fight.Combat.EndTick(HitTick);

            Assert.That(
                (second.Health, third.Health),
                Is.EqualTo((HealthAfterOneHit, HealthAfterOneHit)),
                "The target in front is skipped, so the two behind it are the swing's two targets."
            );
        }
    }
}
