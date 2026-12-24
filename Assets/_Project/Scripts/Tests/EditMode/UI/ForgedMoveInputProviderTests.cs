using System.Linq;
using NUnit.Framework;
using ProjectS.Client.UI.Debug;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;

namespace ProjectS.Tests.EditMode.UI
{
    public class ForgedMoveInputProviderTests
    {
        private static readonly MoveRequest _realRequest = new(10, -20, 1234);
        private static readonly MovementRules _rules = new(new MovementSettings(5f, 1.1f, default), default);

        [Test]
        public void GetMoveRequest_ForgedMoveQueued_IsRejectedByTheServerRules()
        {
            // GIVEN
            var provider = new ForgedMoveInputProvider(new FixedInputProvider());
            provider.QueueForgedMove();

            // WHEN
            MoveRequest forged = provider.GetMoveRequest();

            // THEN
            Assert.That(
                _rules.CheckInput(forged.DirectionX, forged.DirectionZ).Reason,
                Is.EqualTo(MoveRejectionReason.InputAboveFullSpeed),
                "The forged move must ask for more than full speed, so the server rejects it."
            );
        }

        [Test]
        public void GetMoveRequest_TickAfterTheForgedMove_PassesTheRealInputThrough()
        {
            // GIVEN
            var provider = new ForgedMoveInputProvider(new FixedInputProvider());
            provider.QueueForgedMove();
            provider.GetMoveRequest();

            // WHEN
            MoveRequest next = provider.GetMoveRequest();

            // THEN
            Assert.That(
                (next.DirectionX, next.DirectionZ, next.AimYaw),
                Is.EqualTo((_realRequest.DirectionX, _realRequest.DirectionZ, _realRequest.AimYaw)),
                "Only one tick is forged; the player's own input must come back on the next tick."
            );
        }

        [Test]
        public void GetMoveRequest_DodgeThenOneOnCooldownQueued_AsksForADodgeOnTheNextTickAndAgainAfterTheDelay()
        {
            // GIVEN
            var provider = new ForgedMoveInputProvider(new FixedInputProvider());
            provider.QueueDodgeThenOneOnCooldown(ticksBetween: 3);

            // WHEN
            bool[] dodges = Enumerable.Range(0, 6).Select(_ => provider.GetMoveRequest().IsDodgePressed).ToArray();

            // THEN
            Assert.That(
                dodges,
                Is.EqualTo(new[] { true, false, false, true, false, false }),
                "The first dodge goes on the next tick and the forged one 3 ticks later, each on one tick only."
            );
        }

        private sealed class FixedInputProvider : ICharacterInputProvider
        {
            public MoveRequest GetMoveRequest()
            {
                return _realRequest;
            }

            public bool TryConsumeAttackPress()
            {
                return false;
            }
        }
    }
}
