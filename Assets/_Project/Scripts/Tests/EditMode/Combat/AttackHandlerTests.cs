using System.Linq;
using FishNet.Managing.Timing;
using NUnit.Framework;
using ProjectS.Server.Characters;
using ProjectS.Server.Combat;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using ProjectS.Tests.EditMode.Fakes;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Combat
{
    public class AttackHandlerTests
    {
        private const int Capacity = 4;
        private const int MaximumRequestsPerWindow = 5;
        private const uint RateWindowTicks = 30;
        private const uint MaximumRewindTicks = 9;
        private const uint ServerTick = 1000;
        private const uint ViewTick = 995;
        private const ushort AimYaw = 16384;

        // Windup 8, active 3, recovery 11: idle again 22 ticks after the start, on cooldown until 30.
        private static readonly AttackTimings _timings = new(8, 3, 11, 30);

        // Invulnerable for 11 ticks, on cooldown for 30.
        private static readonly CombatActionRules _rules = new(_timings, new DodgeDefinition(30, 11, 4f));
        private static readonly CharacterId _attacker = new(42);

        private CombatTimelineRegistry _combatants;
        private FakeHitValidator _validator;
        private HitResolver _hitResolver;
        private FakeRejectionLogger _rejectionLogger;
        private AttackHandler _handler;
        private CombatTimeline _timelineBefore;
        private int _pendingHitsBefore;
        private int _rejectionsBefore;

        [SetUp]
        public void SetUp()
        {
            _combatants = new CombatTimelineRegistry(Capacity);
            _validator = new FakeHitValidator();
            _rejectionLogger = new FakeRejectionLogger();
            var respawner = new CharacterRespawner(
                new ArenaCharacters(Capacity),
                new SpawnPointRotation(new[] { Pose.identity }),
                90,
                Capacity
            );
            var attack = new AttackDefinition(_timings, 2f, 1f, 2f, 10, 5);
            _hitResolver = new HitResolver(_combatants, _validator, respawner, attack, _rules, Capacity);
            _handler = new AttackHandler(
                _rules,
                _combatants,
                new RequestRateLimiter(MaximumRequestsPerWindow, RateWindowTicks, Capacity),
                _hitResolver,
                MaximumRewindTicks,
                _rejectionLogger
            );
        }

        [Test]
        public void Handle_LegalRequest_RecordsWindupAndQueuesOneHit()
        {
            // GIVEN
            _handler.Add(_attacker, new FakeDamageable(100));

            // WHEN
            AttackRejectionReason rejection = _handler.Handle(Receipt(ServerTick), Request(ViewTick));

            // THEN
            Assert.That(
                (rejection, _combatants.GetTimeline(_attacker).State, _hitResolver.PendingHitCount),
                Is.EqualTo((AttackRejectionReason.None, CombatActionState.Windup, 1)),
                "An accepted attack must enter Windup on the server and queue exactly one hit."
            );
        }

        [Test]
        public void Handle_LegalRequest_ResolvesAtTheWindupEndAgainstTheViewPlusTheWindup()
        {
            // GIVEN
            _handler.Add(_attacker, new FakeDamageable(100));
            _handler.Handle(Receipt(ServerTick), Request(ViewTick));

            // WHEN
            _hitResolver.ResolveDueHits(ServerTick + _timings.WindupTicks);

            // THEN
            Assert.That(
                _validator.Queries.Select(hit => (hit.HitTick, hit.RewindTick.Tick, hit.AimYaw)),
                Is.EqualTo(new[] { (ServerTick + 8, ViewTick + 8, AimYaw) }),
                "The hit resolves once, 8 ticks after the server accepted it, against what the attacker saw 8 ticks "
                    + "after its view, in the aim it sent."
            );
        }

        [Test]
        public void Handle_ViewTickAtTheEdgeOfTheRewindWindow_IsAccepted()
        {
            // GIVEN
            _handler.Add(_attacker, new FakeDamageable(100));

            // WHEN
            AttackRejectionReason rejection = _handler.Handle(
                Receipt(ServerTick),
                Request(ServerTick - MaximumRewindTicks)
            );

            // THEN
            Assert.That(
                rejection,
                Is.EqualTo(AttackRejectionReason.None),
                "A view exactly the maximum rewind behind the server is still inside the window."
            );
        }

        [Test]
        public void Handle_SenderDoesNotOwnTheCharacter_IsRejectedAsNotOwnerWithoutChange()
        {
            // GIVEN
            _handler.Add(_attacker, new FakeDamageable(100));
            TakeSnapshot();

            // WHEN
            AttackRejectionReason rejection = _handler.Handle(
                new AttackReceipt(_attacker, isSenderOwner: false, ServerTick),
                Request(ViewTick)
            );

            // THEN
            AssertRejectedWithoutChange(rejection, AttackRejectionReason.NotOwner, ServerTick);
        }

        [Test]
        public void Handle_DeadCharacter_IsRejectedAsDeadWithoutChange()
        {
            // GIVEN
            _handler.Add(_attacker, new FakeDamageable(0));
            TakeSnapshot();

            // WHEN
            AttackRejectionReason rejection = _handler.Handle(Receipt(ServerTick), Request(ViewTick));

            // THEN
            AssertRejectedWithoutChange(rejection, AttackRejectionReason.Dead, ServerTick);
        }

        [Test]
        public void Handle_DuringWindup_IsRejectedAsWrongStateWithoutChange()
        {
            // GIVEN
            _handler.Add(_attacker, new FakeDamageable(100));
            _handler.Handle(Receipt(ServerTick), Request(ViewTick));
            TakeSnapshot();

            // WHEN
            AttackRejectionReason rejection = _handler.Handle(Receipt(ServerTick + 1), Request(ViewTick + 1));

            // THEN
            AssertRejectedWithoutChange(rejection, AttackRejectionReason.WrongState, ServerTick + 1);
        }

        [Test]
        public void Handle_IdleOnCooldown_IsRejectedAsOnCooldownWithoutChange()
        {
            // GIVEN
            _handler.Add(_attacker, new FakeDamageable(100));
            _handler.Handle(Receipt(ServerTick), Request(ViewTick));
            TakeSnapshot();
            const uint idleOnCooldownTick = ServerTick + 25;

            // WHEN
            AttackRejectionReason rejection = _handler.Handle(
                Receipt(idleOnCooldownTick),
                Request(idleOnCooldownTick - 5)
            );

            // THEN
            AssertRejectedWithoutChange(rejection, AttackRejectionReason.OnCooldown, idleOnCooldownTick);
        }

        [Test]
        public void Handle_OverTheRate_IsRejectedAsOverRateWithoutChange()
        {
            // GIVEN
            _handler.Add(_attacker, new FakeDamageable(100));
            for (uint i = 0; i < MaximumRequestsPerWindow; i++)
            {
                _handler.Handle(Receipt(ServerTick + i), Request(ViewTick + i));
            }

            TakeSnapshot();
            const uint spamTick = ServerTick + MaximumRequestsPerWindow;

            // WHEN
            AttackRejectionReason rejection = _handler.Handle(Receipt(spamTick), Request(spamTick - 5));

            // THEN
            AssertRejectedWithoutChange(rejection, AttackRejectionReason.OverRate, spamTick);
        }

        [Test]
        public void Handle_ViewTickAheadOfTheServer_IsRejectedAsTickInFutureWithoutChange()
        {
            // GIVEN
            _handler.Add(_attacker, new FakeDamageable(100));
            TakeSnapshot();

            // WHEN
            AttackRejectionReason rejection = _handler.Handle(Receipt(ServerTick), Request(ServerTick + 1));

            // THEN
            AssertRejectedWithoutChange(rejection, AttackRejectionReason.TickInFuture, ServerTick);
        }

        [Test]
        public void Handle_ViewTickOlderThanTheRewindWindow_IsRejectedAsStaleTickWithoutChange()
        {
            // GIVEN
            _handler.Add(_attacker, new FakeDamageable(100));
            TakeSnapshot();

            // WHEN
            AttackRejectionReason rejection = _handler.Handle(
                Receipt(ServerTick),
                Request(ServerTick - MaximumRewindTicks - 1)
            );

            // THEN
            AssertRejectedWithoutChange(rejection, AttackRejectionReason.StaleTick, ServerTick);
        }

        [Test]
        public void Handle_AfterADodgeEnded_IsAccepted()
        {
            // GIVEN
            _handler.Add(_attacker, new FakeDamageable(100));
            CombatTimeline dodging = _rules.StartDodge(default, ServerTick, MovementPhase.Grounded).Timeline;
            _combatants.SetTimeline(_attacker, dodging);
            const uint afterDodgeTick = ServerTick + 11;

            // WHEN
            AttackRejectionReason rejection = _handler.Handle(Receipt(afterDodgeTick), Request(afterDodgeTick - 5));

            // THEN
            Assert.That(
                rejection,
                Is.EqualTo(AttackRejectionReason.None),
                "Once the 11-tick dodge has ended the character is idle again and may attack."
            );
        }

        private static AttackReceipt Receipt(uint tick)
        {
            return new AttackReceipt(_attacker, isSenderOwner: true, tick);
        }

        private static AttackRequest Request(uint viewTick)
        {
            return new AttackRequest(new PreciseTick(viewTick, 40), AimYaw);
        }

        private void TakeSnapshot()
        {
            _timelineBefore = _combatants.GetTimeline(_attacker);
            _pendingHitsBefore = _hitResolver.PendingHitCount;
            _rejectionsBefore = _rejectionLogger.Rejections.Count;
        }

        private void AssertRejectedWithoutChange(
            AttackRejectionReason rejection,
            AttackRejectionReason expected,
            uint tick
        )
        {
            Assert.That(rejection, Is.EqualTo(expected), $"The request must be refused as {expected}.");
            Assert.That(
                _rejectionLogger.Rejections.Skip(_rejectionsBefore),
                Is.EqualTo(new[] { new RequestRejection(_attacker, nameof(AttackRequest), expected.ToString(), tick) }),
                "The server log must name the character by ID, the tick and the reason, once."
            );
            Assert.That(
                (_combatants.GetTimeline(_attacker), _hitResolver.PendingHitCount),
                Is.EqualTo((_timelineBefore, _pendingHitsBefore)),
                "A refused request must leave the character's combat timeline and the hit queue as they were."
            );
        }
    }
}
