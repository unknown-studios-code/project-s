using FishNet.Managing.Timing;
using NUnit.Framework;
using ProjectS.Server.Characters;
using ProjectS.Server.Combat;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using ProjectS.Tests.EditMode.Fakes;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Combat
{
    public class HitResolverTests
    {
        private const int Capacity = 8;
        private const int Damage = 10;
        private const int MaximumTargets = 2;
        private const int FullHealth = 100;
        private const uint HitTick = 1008;
        private const uint RespawnTicks = 90;
        private const uint InvulnerabilityTicks = 11;

        private static readonly CharacterId _attacker = new(1);
        private static readonly CharacterId _first = new(2);
        private static readonly CharacterId _second = new(3);
        private static readonly CharacterId _third = new(4);

        private static readonly AttackTimings _attack = new(8, 3, 11, 30);
        private static readonly DodgeDefinition _dodge = new(30, InvulnerabilityTicks, 4f);
        private static readonly CombatActionRules _rules = new(_attack, _dodge);

        private CombatTimelineRegistry _combatants;
        private FakeHitValidator _validator;
        private CharacterRespawner _respawner;
        private HitResolver _resolver;

        [SetUp]
        public void SetUp()
        {
            _combatants = new CombatTimelineRegistry(Capacity);
            _validator = new FakeHitValidator();
            _respawner = new CharacterRespawner(
                new ArenaCharacters(Capacity),
                new SpawnPointRotation(new[] { Pose.identity }),
                RespawnTicks,
                Capacity
            );
            var attack = new AttackDefinition(_rules.Attack, 2f, 1f, 2f, Damage, MaximumTargets);
            _resolver = new HitResolver(_combatants, _validator, _respawner, attack, _rules, Capacity);
        }

        [Test]
        public void ResolveDueHits_TargetFound_LosesTheDamage()
        {
            // GIVEN
            AddCharacter(_attacker, FullHealth);
            FakeDamageable target = AddCharacter(_first, FullHealth);
            _validator.SetTargets(_attacker, new[] { _first });
            ScheduleHit(_attacker);

            // WHEN
            _resolver.ResolveDueHits(HitTick);

            // THEN
            Assert.That(
                target.Health,
                Is.EqualTo(FullHealth - Damage),
                "A target in the hitbox loses the attack's damage."
            );
        }

        [Test]
        public void ResolveDueHits_BeforeTheHitTick_ResolvesNothing()
        {
            // GIVEN
            AddCharacter(_attacker, FullHealth);
            FakeDamageable target = AddCharacter(_first, FullHealth);
            _validator.SetTargets(_attacker, new[] { _first });
            ScheduleHit(_attacker);

            // WHEN
            _resolver.ResolveDueHits(HitTick - 1);

            // THEN
            Assert.That(
                (target.Health, _resolver.PendingHitCount),
                Is.EqualTo((FullHealth, 1)),
                "A hit waits for its fixed tick: the windup has not ended yet."
            );
        }

        [Test]
        public void ResolveDueHits_AttackerAmongTheTargets_IsNotHit()
        {
            // GIVEN
            FakeDamageable attacker = AddCharacter(_attacker, FullHealth);
            AddCharacter(_first, FullHealth);
            _validator.SetTargets(_attacker, new[] { _attacker, _first });
            ScheduleHit(_attacker);

            // WHEN
            _resolver.ResolveDueHits(HitTick);

            // THEN
            Assert.That(attacker.Health, Is.EqualTo(FullHealth), "An attacker never hits itself.");
        }

        // A dead target whose last dodge ended long ago, and a living one dodging on the hit tick.
        [TestCase(0, HitTick - 100)]
        [TestCase(FullHealth, HitTick)]
        public void ResolveDueHits_DeadOrDodgingTarget_IsSkippedWithoutUsingATargetSlot(
            int firstHealth,
            uint firstDodgeStartTick
        )
        {
            // GIVEN
            AddCharacter(_attacker, FullHealth);
            AddCharacter(_first, firstHealth);
            StartDodge(_first, firstDodgeStartTick);
            FakeDamageable second = AddCharacter(_second, FullHealth);
            FakeDamageable third = AddCharacter(_third, FullHealth);
            _validator.SetTargets(_attacker, new[] { _first, _second, _third });
            ScheduleHit(_attacker);

            // WHEN
            _resolver.ResolveDueHits(HitTick);

            // THEN
            Assert.That(
                (second.Health, third.Health),
                Is.EqualTo((FullHealth - Damage, FullHealth - Damage)),
                "A dead or dodging target is skipped, so the two living ones behind it are the swing's two targets."
            );
        }

        [Test]
        public void ResolveDueHits_MoreTargetsThanTheMaximum_HitsOnlyTheClosest()
        {
            // GIVEN
            AddCharacter(_attacker, FullHealth);
            FakeDamageable first = AddCharacter(_first, FullHealth);
            FakeDamageable second = AddCharacter(_second, FullHealth);
            FakeDamageable third = AddCharacter(_third, FullHealth);
            _validator.SetTargets(_attacker, new[] { _first, _second, _third });
            ScheduleHit(_attacker);

            // WHEN
            _resolver.ResolveDueHits(HitTick);

            // THEN
            Assert.That(
                (first.Health, second.Health, third.Health),
                Is.EqualTo((FullHealth - Damage, FullHealth - Damage, FullHealth)),
                "A swing hits at most its two targets, the closest the validator found; the third is ignored."
            );
        }

        [Test]
        public void ResolveDueHits_SameTargetFoundTwice_IsHitOnce()
        {
            // GIVEN
            AddCharacter(_attacker, FullHealth);
            FakeDamageable target = AddCharacter(_first, FullHealth);
            _validator.SetTargets(_attacker, new[] { _first, _first });
            ScheduleHit(_attacker);

            // WHEN
            _resolver.ResolveDueHits(HitTick);

            // THEN
            Assert.That(target.Health, Is.EqualTo(FullHealth - Damage), "Each target is hit at most once per swing.");
        }

        [Test]
        public void ResolveDueHits_AttackerDiedBeforeTheHitTick_LandsNoHit()
        {
            // GIVEN
            AddCharacter(_attacker, 0);
            FakeDamageable target = AddCharacter(_first, FullHealth);
            _validator.SetTargets(_attacker, new[] { _first });
            ScheduleHit(_attacker);

            // WHEN
            _resolver.ResolveDueHits(HitTick);

            // THEN
            Assert.That(
                target.Health,
                Is.EqualTo(FullHealth),
                "An attacker that died during its windup lands nothing."
            );
        }

        [Test]
        public void ResolveDueHits_AttackerLeftBeforeTheHitTick_LandsNoHit()
        {
            // GIVEN
            AddCharacter(_attacker, FullHealth);
            FakeDamageable target = AddCharacter(_first, FullHealth);
            _validator.SetTargets(_attacker, new[] { _first });
            ScheduleHit(_attacker);
            _combatants.Remove(_attacker);

            // WHEN
            _resolver.ResolveDueHits(HitTick);

            // THEN
            Assert.That(
                (target.Health, _validator.Queries.Count),
                Is.EqualTo((FullHealth, 0)),
                "The hit of an attacker that disconnected or left the arena during its windup is dropped unchecked."
            );
        }

        [Test]
        public void ResolveDueHits_TargetReachesZero_DiesAndItsRespawnIsScheduled()
        {
            // GIVEN
            AddCharacter(_attacker, FullHealth);
            FakeDamageable target = AddCharacter(_first, Damage);
            _validator.SetTargets(_attacker, new[] { _first });
            ScheduleHit(_attacker);

            // WHEN
            _resolver.ResolveDueHits(HitTick);

            // THEN
            Assert.That(
                (target.IsDead, _respawner.IsRespawnPending(_first)),
                Is.EqualTo((true, true)),
                "A target brought to zero dies, and its respawn must be scheduled."
            );
        }

        [Test]
        public void ResolveDueHits_TwoCharactersHitEachOtherOnOneTick_BothDie()
        {
            // GIVEN
            FakeDamageable attacker = AddCharacter(_attacker, Damage);
            FakeDamageable other = AddCharacter(_first, Damage);
            _validator.SetTargets(_attacker, new[] { _first });
            _validator.SetTargets(_first, new[] { _attacker });
            ScheduleHit(_attacker);
            ScheduleHit(_first);

            // WHEN
            _resolver.ResolveDueHits(HitTick);

            // THEN
            Assert.That(
                (attacker.IsDead, other.IsDead),
                Is.EqualTo((true, true)),
                "Hits on one tick resolve in queue order; the second attacker swung while alive, so both die."
            );
        }

        // The dodge's last invulnerable tick is the hit tick, then the hit tick is the first tick after the window.
        [TestCase(InvulnerabilityTicks - 1, FullHealth)]
        [TestCase(InvulnerabilityTicks, FullHealth - Damage)]
        public void ResolveDueHits_TargetDodgedTicksBeforeTheHit_AbsorbsItOnlyInsideTheWindow(
            uint ticksBeforeHit,
            int expectedHealth
        )
        {
            // GIVEN
            AddCharacter(_attacker, FullHealth);
            FakeDamageable target = AddCharacter(_first, FullHealth);
            StartDodge(_first, HitTick - ticksBeforeHit);
            _validator.SetTargets(_attacker, new[] { _first });
            ScheduleHit(_attacker);

            // WHEN
            _resolver.ResolveDueHits(HitTick);

            // THEN
            Assert.That(
                target.Health,
                Is.EqualTo(expectedHealth),
                "A hit on the last of the target's 11 invulnerable ticks is absorbed; one on the first tick after lands."
            );
        }

        private FakeDamageable AddCharacter(CharacterId character, int health)
        {
            var damageable = new FakeDamageable(health);
            _combatants.Add(character, damageable);
            return damageable;
        }

        private void StartDodge(CharacterId character, uint tick)
        {
            _combatants.SetTimeline(character, _rules.StartDodge(default, tick, MovementPhase.Grounded).Timeline);
        }

        private void ScheduleHit(CharacterId attacker)
        {
            _resolver.Schedule(new PendingHit(attacker, HitTick, new PreciseTick(HitTick - 5), aimYaw: 0));
        }
    }
}
