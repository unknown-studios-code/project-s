using NUnit.Framework;
using ProjectS.Client.UI.Debug;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;

namespace ProjectS.Tests.EditMode.UI
{
    public class ForgedMoveInputProviderTests
    {
        private static readonly MoveRequest _realRequest = new(10, -20, 1234);
        private static readonly MovementRules _rules = new(new MovementSettings(5f, 1.1f));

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
