using System.Collections.Generic;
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
    /// <summary>The HitResolved event of <see cref="HitResolver"/>; its damage rules are in HitResolverTests.</summary>
    public class HitResolverEventTests
    {
        private const int Capacity = 4;
        private const int FullHealth = 100;
        private const uint HitTick = 1008;

        private static readonly CharacterId _attacker = new(1);
        private static readonly CharacterId _target = new(2);

        // Invulnerable for 11 ticks, on cooldown for 30.
        private static readonly CombatActionRules _rules = new(
            new AttackTimings(8, 3, 11, 30),
            new DodgeDefinition(30, 11, 4f)
        );

        private readonly List<HitResolution> _resolutions = new();
        private CombatTimelineRegistry _combatants;
        private FakeHitValidator _validator;
        private HitResolver _resolver;

        [SetUp]
        public void SetUp()
        {
            _resolutions.Clear();
            _combatants = new CombatTimelineRegistry(Capacity);
            _validator = new FakeHitValidator();
            var respawner = new CharacterRespawner(
                new ArenaCharacters(Capacity),
                new SpawnPointRotation(new[] { Pose.identity }),
                90,
                Capacity
            );
            var attack = new AttackDefinition(_rules.Attack, 2f, 1f, 2f, 10, 2);
            _resolver = new HitResolver(_combatants, _validator, respawner, attack, _rules, Capacity);
            _resolver.HitResolved += OnResolverHitResolved;
            _combatants.Add(_attacker, new FakeDamageable(FullHealth));
            _combatants.Add(_target, new FakeDamageable(FullHealth));
            _validator.SetTargets(_attacker, new[] { _attacker, _target });
            _resolver.Schedule(new PendingHit(_attacker, HitTick, new PreciseTick(HitTick - 5), aimYaw: 0));
        }

        [TearDown]
        public void TearDown()
        {
            _resolver.HitResolved -= OnResolverHitResolved;
        }

        [Test]
        public void ResolveDueHits_TargetHit_RaisesOneLandedResolution()
        {
            // GIVEN

            // WHEN
            _resolver.ResolveDueHits(HitTick);

            // THEN
            Assert.That(
                _resolutions,
                Is.EqualTo(new[] { new HitResolution(_attacker, _target, HitOutcome.Landed) }),
                "A target that lost the damage raises one landed resolution; the attacker caught in its own swing none."
            );
        }

        [Test]
        public void ResolveDueHits_TargetDodgingOnTheHitTick_RaisesOneAbsorbedResolution()
        {
            // GIVEN
            CombatTimeline dodging = _rules.StartDodge(default, HitTick, MovementPhase.Grounded).Timeline;
            _combatants.SetTimeline(_target, dodging);

            // WHEN
            _resolver.ResolveDueHits(HitTick);

            // THEN
            Assert.That(
                _resolutions,
                Is.EqualTo(new[] { new HitResolution(_attacker, _target, HitOutcome.AbsorbedByDodge) }),
                "A hit the target's dodge covers raises one resolution absorbed by the dodge."
            );
        }

        private void OnResolverHitResolved(HitResolution resolution)
        {
            _resolutions.Add(resolution);
        }
    }
}
