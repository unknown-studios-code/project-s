using System.Linq;
using FishNet.Managing.Timing;
using FishNet.Object.Prediction;
using NUnit.Framework;
using ProjectS.Server.Characters;
using ProjectS.Server.Combat;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using ProjectS.Tests.EditMode.Fakes;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Combat
{
    public class DodgeValidatorTests
    {
        private const int Capacity = 4;
        private const int FullHealth = 100;
        private const uint ServerTick = 1000;
        private const ReplicateState ReceivedInput = ReplicateState.Ticked | ReplicateState.Created;
        private const ReplicateState Replay = ReplicateState.Replayed | ReplicateState.Ticked | ReplicateState.Created;

        // Windup 8, active 3, recovery 11: Active from 8 to 10 ticks after the attack starts, idle again at 22.
        private static readonly AttackRules _attackRules = new(new AttackTimings(8, 3, 11, 30));

        // Invulnerable for 11 ticks, on cooldown for 30.
        private static readonly DodgeRules _dodgeRules = new(new DodgeDefinition(30, 11, 4f));

        private static readonly CharacterId _dodger = new(42);
        private static readonly CharacterId _target = new(43);

        private CombatTimelineRegistry _combatants;
        private FakeHitValidator _hitValidator;
        private HitResolver _hitResolver;
        private FakeRejectionLogger _rejectionLogger;
        private DodgeValidator _validator;
        private CombatTimeline _timelineBefore;
        private int _rejectionsBefore;

        [SetUp]
        public void SetUp()
        {
            _combatants = new CombatTimelineRegistry(Capacity);
            _hitValidator = new FakeHitValidator();
            _rejectionLogger = new FakeRejectionLogger();
            var respawner = new CharacterRespawner(
                new ArenaCharacters(Capacity),
                new SpawnPointRotation(new[] { Pose.identity }),
                90,
                Capacity
            );
            var attack = new AttackDefinition(_attackRules.Timings, 2f, 1f, 2f, 10, 5);
            _hitResolver = new HitResolver(_combatants, _hitValidator, respawner, attack, _dodgeRules, Capacity);
            _validator = new DodgeValidator(_attackRules, _dodgeRules, _combatants, _hitResolver, _rejectionLogger);
        }

        [Test]
        public void TryStartDodge_IdleCharacter_RecordsDodgeFromThatTick()
        {
            // GIVEN
            AddCharacter(_dodger, FullHealth);

            // WHEN
            bool hasStarted = _validator.TryStartDodge(Tick(ServerTick));

            // THEN
            CombatTimeline timeline = _combatants.GetTimeline(_dodger);
            Assert.That(
                (hasStarted, timeline.State, timeline.LastDodgeStartTick),
                Is.EqualTo((true, CombatActionState.Dodge, ServerTick)),
                "An accepted dodge must enter Dodge on the server from the accepting tick, which protects it."
            );
        }

        [TestCase(4u)]
        [TestCase(15u)]
        public void TryStartDodge_DuringWindupOrRecovery_CancelsTheSwingIntoDodge(uint ticksAfterAttack)
        {
            // GIVEN
            AddCharacter(_dodger, FullHealth);
            _combatants.SetTimeline(_dodger, _attackRules.StartAttack(default, ServerTick));
            uint dodgeTick = ServerTick + ticksAfterAttack;

            // WHEN
            bool hasStarted = _validator.TryStartDodge(Tick(dodgeTick));

            // THEN
            Assert.That(
                (hasStarted, _combatants.GetTimeline(_dodger).State),
                Is.EqualTo((true, CombatActionState.Dodge)),
                "A dodge cancels Windup and Recovery, as the GDD's action diagram allows."
            );
        }

        [Test]
        public void TryStartDodge_DuringWindup_DropsThePendingHit()
        {
            // GIVEN
            AddCharacter(_dodger, FullHealth);
            FakeDamageable target = AddCharacter(_target, FullHealth);
            _combatants.SetTimeline(_dodger, _attackRules.StartAttack(default, ServerTick));
            uint hitTick = _attackRules.GetHitTick(ServerTick);
            _hitResolver.Schedule(new PendingHit(_dodger, hitTick, new PreciseTick(hitTick - 5), aimYaw: 0));
            _hitValidator.SetTargets(_dodger, new[] { _target });
            _validator.TryStartDodge(Tick(ServerTick + 4));

            // WHEN
            _hitResolver.ResolveDueHits(hitTick);

            // THEN
            Assert.That(
                (target.Health, _hitResolver.PendingHitCount),
                Is.EqualTo((FullHealth, 0)),
                "A dodge from Windup cancels the attack, so its hit must not land when the windup would have ended."
            );
        }

        [Test]
        public void TryStartDodge_OnTheTickAHitOnTheDodgerResolves_TheHitIsAbsorbed()
        {
            // GIVEN
            FakeDamageable dodger = AddCharacter(_dodger, FullHealth);
            AddCharacter(_target, FullHealth);
            _combatants.SetTimeline(_target, _attackRules.StartAttack(default, ServerTick));
            uint hitTick = _attackRules.GetHitTick(ServerTick);
            _hitResolver.Schedule(new PendingHit(_target, hitTick, new PreciseTick(hitTick - 5), aimYaw: 0));
            _hitValidator.SetTargets(_target, new[] { _dodger });

            // WHEN
            // The server resolves a tick's hits after the tick's movement replicates, where the dodge is decided.
            _validator.TryStartDodge(Tick(hitTick));
            _hitResolver.ResolveDueHits(hitTick);

            // THEN
            Assert.That(
                dodger.Health,
                Is.EqualTo(FullHealth),
                "A dodge accepted on the hit tick protects from that tick on, so the hit resolving then is absorbed."
            );
        }

        [Test]
        public void TryStartDodge_OnCooldown_IsRejectedAndLoggedWithoutChange()
        {
            // GIVEN
            AddCharacter(_dodger, FullHealth);
            _validator.TryStartDodge(Tick(ServerTick));
            TakeSnapshot();
            const uint idleOnCooldownTick = ServerTick + 20;

            // WHEN
            bool hasStarted = _validator.TryStartDodge(Tick(idleOnCooldownTick));

            // THEN
            AssertRejectedWithoutChange(hasStarted, nameof(DodgeCheck.OnCooldown), idleOnCooldownTick);
        }

        [Test]
        public void TryStartDodge_DuringActive_IsRejectedAsWrongStateWithoutChange()
        {
            // GIVEN
            AddCharacter(_dodger, FullHealth);
            _combatants.SetTimeline(_dodger, _attackRules.StartAttack(default, ServerTick));
            TakeSnapshot();
            const uint activeTick = ServerTick + 9;

            // WHEN
            bool hasStarted = _validator.TryStartDodge(Tick(activeTick));

            // THEN
            AssertRejectedWithoutChange(hasStarted, nameof(DodgeCheck.WrongState), activeTick);
        }

        [Test]
        public void TryStartDodge_DeadCharacter_IsRejectedAsDeadWithoutChange()
        {
            // GIVEN
            AddCharacter(_dodger, 0);
            TakeSnapshot();

            // WHEN
            bool hasStarted = _validator.TryStartDodge(Tick(ServerTick));

            // THEN
            AssertRejectedWithoutChange(hasStarted, "Dead", ServerTick);
        }

        [Test]
        public void TryStartDodge_ReplayedTick_IsNotValidatedAgain()
        {
            // GIVEN
            AddCharacter(_dodger, FullHealth);
            _validator.TryStartDodge(Tick(ServerTick));
            TakeSnapshot();

            // WHEN
            bool hasStarted = _validator.TryStartDodge(
                new MovementTick(_dodger, ServerTick + 20, Replay, MovementPhase.Grounded)
            );

            // THEN
            Assert.That(
                (hasStarted, _rejectionLogger.Rejections.Count - _rejectionsBefore, _combatants.GetTimeline(_dodger)),
                Is.EqualTo((false, 0, _timelineBefore)),
                "A replayed tick was decided when it first ran: it must be neither logged nor recorded again."
            );
        }

        [Test]
        public void TryStartDodge_InTheAir_IsRejectedAndLoggedAndChangesNothing()
        {
            // GIVEN
            AddCharacter(_dodger, FullHealth);
            var tick = new MovementTick(_dodger, ServerTick, ReceivedInput, MovementPhase.Airborne);

            // WHEN
            bool hasStarted = _validator.TryStartDodge(tick);

            // THEN
            Assert.That(hasStarted, Is.False, "A dodge in the air must be refused, whatever the client sent.");
            Assert.That(
                _rejectionLogger.Rejections.Single().Reason,
                Is.EqualTo(nameof(DodgeCheck.Airborne)),
                "The refusal must be logged once, with its reason."
            );
            Assert.That(
                _combatants.GetTimeline(_dodger).HasDodged,
                Is.False,
                "A refused dodge must neither protect the character nor start its cooldown."
            );
        }

        private static MovementTick Tick(uint serverTick)
        {
            return new MovementTick(_dodger, serverTick, ReceivedInput, MovementPhase.Grounded);
        }

        private FakeDamageable AddCharacter(CharacterId character, int health)
        {
            var damageable = new FakeDamageable(health);
            _combatants.Add(character, damageable);
            return damageable;
        }

        private void TakeSnapshot()
        {
            _timelineBefore = _combatants.GetTimeline(_dodger);
            _rejectionsBefore = _rejectionLogger.Rejections.Count;
        }

        private void AssertRejectedWithoutChange(bool hasStarted, string expectedReason, uint tick)
        {
            Assert.That(
                hasStarted,
                Is.False,
                $"The dodge must be refused as {expectedReason}; the tick runs without it."
            );
            Assert.That(
                _rejectionLogger.Rejections.Skip(_rejectionsBefore),
                Is.EqualTo(new[] { new RequestRejection(_dodger, "Dodge", expectedReason, tick) }),
                "The server log must name the character by ID, the tick and the reason, once."
            );
            Assert.That(
                _combatants.GetTimeline(_dodger),
                Is.EqualTo(_timelineBefore),
                "A refused dodge must leave the character's combat timeline as it was."
            );
        }
    }
}
