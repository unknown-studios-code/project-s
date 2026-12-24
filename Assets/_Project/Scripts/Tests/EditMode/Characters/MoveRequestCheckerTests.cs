using FishNet.Object.Prediction;
using NUnit.Framework;
using ProjectS.Server.Characters;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using ProjectS.Tests.EditMode.Fakes;

namespace ProjectS.Tests.EditMode.Characters
{
    public class MoveRequestCheckerTests
    {
        private const ushort RequestedYaw = 1000;
        private const ushort CurrentYaw = 2000;

        private static readonly MovementTick _tick = new(
            new CharacterId(42),
            900,
            ReplicateState.Ticked | ReplicateState.Created,
            MovementPhase.Grounded
        );

        private static readonly MoveRequest _legalDodge = new MoveRequest(0, sbyte.MaxValue, RequestedYaw).WithDodge();
        private static readonly MoveRequest _forgedDodge = new MoveRequest(
            sbyte.MaxValue,
            sbyte.MaxValue,
            RequestedYaw
        ).WithDodge();

        private MovementValidator _movementValidator;

        [SetUp]
        public void SetUp()
        {
            var rules = new MovementRules(new MovementSettings(5f, 1.1f, default));
            var dodgeRules = new DodgeRules(new DodgeDefinition(30, 11, 4f));
            _movementValidator = new MovementValidator(rules, 1f / 30f, dodgeRules, new FakeRejectionLogger());
        }

        [Test]
        public void GetAcceptedRequest_ForgedDirectionWithDodge_StartsNoDodge()
        {
            // GIVEN
            var dodgeValidator = new FakeDodgeValidator(isAccepting: true);
            var checker = new MoveRequestChecker(_movementValidator, dodgeValidator);

            // WHEN
            checker.GetAcceptedRequest(_tick, _forgedDodge, CurrentYaw);

            // THEN
            Assert.That(
                dodgeValidator.AskedCount,
                Is.Zero,
                "A request rejected for its direction must change nothing, so its dodge must never reach the validator."
            );
        }

        [Test]
        public void GetAcceptedRequest_ForgedDirectionWithDodge_HoldsStillFacingTheSameWay()
        {
            // GIVEN
            var checker = new MoveRequestChecker(_movementValidator, new FakeDodgeValidator(isAccepting: true));

            // WHEN
            MoveRequest accepted = checker.GetAcceptedRequest(_tick, _forgedDodge, CurrentYaw);

            // THEN
            Assert.That(
                (accepted.DirectionX, accepted.DirectionZ, accepted.AimYaw, accepted.IsDodgePressed),
                Is.EqualTo(((sbyte)0, (sbyte)0, CurrentYaw, false)),
                "The tick of a rejected request must neither move, turn nor dash the character."
            );
        }

        [TestCase(true)]
        [TestCase(false)]
        public void GetAcceptedRequest_LegalDodge_KeepsTheDodgeOnlyWhenItStarted(bool isDodgeAccepted)
        {
            // GIVEN
            var checker = new MoveRequestChecker(_movementValidator, new FakeDodgeValidator(isDodgeAccepted));

            // WHEN
            MoveRequest accepted = checker.GetAcceptedRequest(_tick, _legalDodge, CurrentYaw);

            // THEN
            Assert.That(
                (accepted.DirectionZ, accepted.AimYaw, accepted.IsDodgePressed),
                Is.EqualTo((sbyte.MaxValue, RequestedYaw, isDodgeAccepted)),
                "A legal move must run whatever happens to its dodge, and dash only when the server started the dodge."
            );
        }

        [TestCase(MovementPhase.Grounded, true)]
        [TestCase(MovementPhase.Airborne, false)]
        [TestCase(MovementPhase.Dashing, false)]
        public void GetAcceptedRequest_JumpWhileRunning_KeepsTheRunAndJumpsOnlyFromTheGround(
            MovementPhase phase,
            bool isExpectedToJump
        )
        {
            // GIVEN
            var tick = new MovementTick(new CharacterId(42), 900, _tick.State, phase);
            MoveRequest jump = new MoveRequest(0, sbyte.MaxValue, RequestedYaw).WithJump();
            var checker = new MoveRequestChecker(_movementValidator, new FakeDodgeValidator(isAccepting: true));

            // WHEN
            MoveRequest accepted = checker.GetAcceptedRequest(tick, jump, CurrentYaw);

            // THEN
            Assert.That(
                (accepted.DirectionZ, accepted.IsJumpPressed),
                Is.EqualTo((sbyte.MaxValue, isExpectedToJump)),
                "A refused jump must cost the character nothing but the jump."
            );
        }

        [Test]
        public void WithoutMovement_JumpingRun_KeepsNeither()
        {
            // GIVEN
            MoveRequest jump = new MoveRequest(0, sbyte.MaxValue, RequestedYaw).WithJump();

            // WHEN
            MoveRequest held = jump.WithoutMovement();

            // THEN
            Assert.That(
                (held.DirectionZ, held.IsJumpPressed),
                Is.EqualTo(((sbyte)0, false)),
                "A dead character must neither run nor jump."
            );
        }

        [Test]
        public void WithoutMovement_MovingDodge_KeepsOnlyTheYawAndTheDodge()
        {
            // GIVEN

            // WHEN
            MoveRequest held = _forgedDodge.WithoutMovement();

            // THEN
            Assert.That(
                (held.DirectionX, held.DirectionZ, held.AimYaw, held.IsDodgePressed),
                Is.EqualTo(((sbyte)0, (sbyte)0, RequestedYaw, true)),
                "A dead character's dodge must still reach the check that refuses and logs it, without its direction."
            );
        }
    }
}
