using System.Linq;
using FishNet.Managing.Timing;
using NUnit.Framework;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;

namespace ProjectS.Tests.EditMode.Combat
{
    public class ArenaCombatAttackTests
    {
        private const uint ServerTick = 1000;

        private static readonly CharacterId _attacker = new(42);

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
        public void Handle_LegalRequest_LandsOneHitAWindupAfterTheViewTheAttackerHad()
        {
            // GIVEN
            _fight.Join(_attacker);

            // WHEN
            AttackRejectionReason rejection = _fight.Attack(_attacker, ServerTick);

            // THEN
            RunTicksFrom(ServerTick);
            Assert.That(rejection, Is.EqualTo(AttackRejectionReason.None), "A legal attack must start.");
            Assert.That(
                _fight.HitValidator.Queries.Select(hit => (hit.HitTick, hit.RewindTick.Tick, hit.AimYaw)),
                Is.EqualTo(new[] { (ServerTick + 8, ServerTick - 5 + 8, ArenaFight.AimYaw) }),
                "The hit lands once, 8 ticks after the server accepted it, against what the attacker saw 8 ticks after "
                    + "its view, in the aim it sent."
            );
        }

        [Test]
        public void Handle_ViewTickAtTheEdgeOfTheRewindWindow_IsAccepted()
        {
            // GIVEN
            _fight.Join(_attacker);
            var oldestView = new PreciseTick(ServerTick - ArenaFight.MaximumRewindTicks);

            // WHEN
            AttackRejectionReason rejection = _fight.Attack(_attacker, ServerTick, oldestView);

            // THEN
            Assert.That(
                rejection,
                Is.EqualTo(AttackRejectionReason.None),
                "A view exactly the maximum rewind behind the server is still inside the window."
            );
        }

        [Test]
        public void Handle_SenderDoesNotOwnTheCharacter_IsRefusedAsNotOwnerAndChangesNothing()
        {
            // GIVEN
            _fight.Join(_attacker);
            var receipt = new AttackReceipt(_attacker, isSenderOwner: false, ServerTick);

            // WHEN
            AttackRejectionReason rejection = _fight.Combat.Handle(receipt, new AttackRequest(View(5), 0));

            // THEN
            AssertRefused(rejection, AttackRejectionReason.NotOwner, ServerTick);
            AssertAttackStartsOn(ServerTick);
        }

        [TestCase(-1, AttackRejectionReason.TickInFuture)]
        [TestCase((int)ArenaFight.MaximumRewindTicks + 1, AttackRejectionReason.StaleTick)]
        public void Handle_ViewOutsideTheRewindWindow_IsRefusedAndChangesNothing(
            int ticksBehindTheServer,
            object expected
        )
        {
            // GIVEN
            _fight.Join(_attacker);

            // WHEN
            AttackRejectionReason rejection = _fight.Attack(_attacker, ServerTick, View(ticksBehindTheServer));

            // THEN
            AssertRefused(rejection, (AttackRejectionReason)expected, ServerTick);
            AssertAttackStartsOn(ServerTick);
        }

        [Test]
        public void Handle_DeadCharacter_IsRefusedAsDeadAndLandsNoHit()
        {
            // GIVEN
            _fight.Join(_attacker, health: 0);

            // WHEN
            AttackRejectionReason rejection = _fight.Attack(_attacker, ServerTick);

            // THEN
            RunTicksFrom(ServerTick);
            AssertRefused(rejection, AttackRejectionReason.Dead, ServerTick);
            Assert.That(_fight.HitValidator.Queries, Is.Empty, "The attack of a dead character must never swing.");
        }

        // During the Windup, and idle again but still on cooldown.
        [TestCase(1u, AttackRejectionReason.WrongState)]
        [TestCase(25u, AttackRejectionReason.OnCooldown)]
        public void Handle_SoonAfterAnAttack_IsRefusedAndLeavesThatAttackAsItWas(uint ticksAfter, object expected)
        {
            // GIVEN
            _fight.Join(_attacker);
            _fight.Attack(_attacker, ServerTick);

            // WHEN
            AttackRejectionReason rejection = _fight.Attack(_attacker, ServerTick + ticksAfter);

            // THEN
            RunTicksFrom(ServerTick);
            AssertRefused(rejection, (AttackRejectionReason)expected, ServerTick + ticksAfter);
            Assert.That(
                _fight.HitValidator.Queries.Select(hit => hit.HitTick),
                Is.EqualTo(new[] { ServerTick + 8 }),
                "Only the attack the server accepted may land a hit, on its own tick."
            );
            AssertAttackStartsOn(ServerTick + ArenaFight.AttackCooldownTicks);
        }

        [Test]
        public void Handle_OverTheRate_IsRefusedAsOverRateWhateverElseIsWrong()
        {
            // GIVEN
            _fight.Join(_attacker);
            for (uint i = 0; i < ArenaFight.MaximumAttacksPerWindow; i++)
            {
                _fight.Attack(_attacker, ServerTick + i);
            }

            const uint spamTick = ServerTick + ArenaFight.MaximumAttacksPerWindow;

            // WHEN
            AttackRejectionReason rejection = _fight.Attack(_attacker, spamTick);

            // THEN
            AssertRefused(rejection, AttackRejectionReason.OverRate, spamTick);
        }

        [TestCase(10u, AttackRejectionReason.WrongState)]
        [TestCase(ArenaFight.DodgeTicks, AttackRejectionReason.None)]
        public void Handle_AfterADodge_IsAcceptedOnceTheDodgeHasEnded(uint ticksAfterTheDodge, object expected)
        {
            // GIVEN
            _fight.Join(_attacker);
            _fight.Dodge(_attacker, ServerTick);

            // WHEN
            AttackRejectionReason rejection = _fight.Attack(_attacker, ServerTick + ticksAfterTheDodge);

            // THEN
            Assert.That(
                rejection,
                Is.EqualTo(expected),
                "Once the 11-tick dodge has ended the character is idle again and may attack."
            );
        }

        private static PreciseTick View(int ticksBehindTheServer)
        {
            return new PreciseTick((uint)(ServerTick - ticksBehindTheServer));
        }

        private void RunTicksFrom(uint first)
        {
            for (uint tick = first; tick <= first + ArenaFight.AttackCooldownTicks; tick++)
            {
                _fight.Combat.StartTick(tick);
                _fight.Combat.EndTick(tick);
            }
        }

        private void AssertRefused(AttackRejectionReason rejection, AttackRejectionReason expected, uint tick)
        {
            Assert.That(rejection, Is.EqualTo(expected), $"The request must be refused as {expected}.");
            Assert.That(
                _fight.RejectionLogger.Rejections.Where(logged => logged.Tick == tick),
                Is.EqualTo(new[] { new RequestRejection(_attacker, nameof(AttackRequest), expected.ToString(), tick) }),
                "The server log must name the character by ID, the tick and the reason, once."
            );
        }

        private void AssertAttackStartsOn(uint tick)
        {
            Assert.That(
                _fight.Attack(_attacker, tick),
                Is.EqualTo(AttackRejectionReason.None),
                "A refused request must start no action and no cooldown."
            );
        }
    }
}
