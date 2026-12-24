using FishNet.Object.Prediction;
using NUnit.Framework;
using ProjectS.Server.Characters;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using ProjectS.Tests.EditMode.Fakes;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Characters
{
    public class MovementValidatorTests
    {
        private const float SpeedMetersPerSecond = 5f;
        private const float ToleranceRatio = 1.1f;
        private const float TickDeltaSeconds = 1f / 30f;
        private const uint ServerTick = 900;
        private const ReplicateState ReceivedInput = ReplicateState.Ticked | ReplicateState.Created;
        private const ReplicateState Replay = ReplicateState.Replayed | ReplicateState.Ticked | ReplicateState.Created;

        private static readonly CharacterId _character = new(42);
        private static readonly MoveRequest _legalInput = new(0, sbyte.MaxValue, 0);
        private static readonly MoveRequest _forgedInput = new(sbyte.MaxValue, sbyte.MaxValue, 0);

        // A 4 m dash over 11 ticks: about 0.36 m per tick, against 0.18 m running at 5 m/s with 10% tolerance.
        private static readonly DodgeRules _dodgeRules = new(new DodgeDefinition(30, 11, 4f));

        private FakeRejectionLogger _rejectionLogger;
        private MovementValidator _validator;

        [SetUp]
        public void SetUp()
        {
            _rejectionLogger = new FakeRejectionLogger();
            var rules = new MovementRules(new MovementSettings(SpeedMetersPerSecond, ToleranceRatio, default));
            _validator = new MovementValidator(rules, TickDeltaSeconds, _dodgeRules, _rejectionLogger);
        }

        [Test]
        public void ValidateInput_LegalInput_IsAllowed()
        {
            // GIVEN

            // WHEN
            MoveCheck check = _validator.ValidateInput(Tick(ReceivedInput), _legalInput);

            // THEN
            Assert.That(check.IsAllowed, Is.True, "Full forward input from the owner must run.");
        }

        [Test]
        public void ValidateInput_ForgedMagnitude_IsRejectedAsInputAboveFullSpeed()
        {
            // GIVEN

            // WHEN
            MoveCheck check = _validator.ValidateInput(Tick(ReceivedInput), _forgedInput);

            // THEN
            Assert.That(
                check.Reason,
                Is.EqualTo(MoveRejectionReason.InputAboveFullSpeed),
                "An input longer than full speed must not run."
            );
        }

        [Test]
        public void ValidateInput_ForgedMagnitude_LogsOneRejectionByCharacterTickAndReason()
        {
            // GIVEN

            // WHEN
            _validator.ValidateInput(Tick(ReceivedInput), _forgedInput);

            // THEN
            var expected = new RequestRejection(
                _character,
                nameof(MoveRequest),
                nameof(MoveRejectionReason.InputAboveFullSpeed),
                ServerTick
            );
            Assert.That(
                _rejectionLogger.Rejections,
                Is.EqualTo(new[] { expected }),
                "The server log must name the character by ID, the tick and the reason, once."
            );
        }

        [Test]
        public void ValidateDisplacement_AboveTheLimit_IsRejectedAsDisplacementAboveLimit()
        {
            // GIVEN
            var teleport = new Vector3(0f, 0f, 1f);

            // WHEN
            MoveCheck check = _validator.ValidateDisplacement(Tick(ReceivedInput), teleport);

            // THEN
            Assert.That(
                check.Reason,
                Is.EqualTo(MoveRejectionReason.DisplacementAboveLimit),
                "A tick that moved the character a meter at 5 m/s must be rejected, so the character goes back."
            );
        }

        [Test]
        public void ValidateDisplacement_AboveTheLimit_LogsOneRejection()
        {
            // GIVEN
            var teleport = new Vector3(1f, 0f, 0f);

            // WHEN
            _validator.ValidateDisplacement(Tick(ReceivedInput), teleport);

            // THEN
            Assert.That(
                _rejectionLogger.Rejections,
                Has.Exactly(1)
                    .Matches<RequestRejection>(rejection =>
                        rejection.Reason == nameof(MoveRejectionReason.DisplacementAboveLimit)
                    ),
                "A displacement above the limit must be logged once, with its reason."
            );
        }

        [Test]
        public void ValidateDisplacement_VerticalDistance_IsNotCounted()
        {
            // GIVEN
            var stepUp = new Vector3(0f, 0.3f, 0.1f);

            // WHEN
            MoveCheck check = _validator.ValidateDisplacement(Tick(ReceivedInput), stepUp);

            // THEN
            Assert.That(check.IsAllowed, Is.True, "Only distance on the ground plane counts against the limit.");
        }

        [Test]
        public void ValidateInput_ReplayedTick_IsNotValidatedAgain()
        {
            // GIVEN

            // WHEN
            MoveCheck check = _validator.ValidateInput(Tick(Replay), _forgedInput);

            // THEN
            Assert.That(
                (check.IsAllowed, _rejectionLogger.Rejections.Count),
                Is.EqualTo((true, 0)),
                "A replayed tick was validated when it first ran; it must be neither refused nor logged again."
            );
        }

        [Test]
        public void ValidateJump_FromTheGround_IsAllowed()
        {
            // GIVEN

            // WHEN
            MoveCheck check = _validator.ValidateJump(Tick(ReceivedInput));

            // THEN
            Assert.That(check.IsAllowed, Is.True, "A character on the ground may jump.");
            Assert.That(_rejectionLogger.Rejections, Is.Empty, "An allowed jump must leave no rejection in the log.");
        }

        [TestCase(MovementPhase.Airborne)]
        [TestCase(MovementPhase.Dashing)]
        public void ValidateJump_ForgedOffTheGround_IsRejectedAndLoggedOnce(MovementPhase phase)
        {
            // GIVEN
            var tick = new MovementTick(_character, ServerTick, ReceivedInput, phase);

            // WHEN
            MoveCheck check = _validator.ValidateJump(tick);

            // THEN
            Assert.That(check.IsAllowed, Is.False, "A client that asks to jump in the air must not fly.");
            Assert.That(
                _rejectionLogger.Rejections,
                Is.EqualTo(
                    new[]
                    {
                        new RequestRejection(
                            _character,
                            nameof(MoveRequest),
                            nameof(MoveRejectionReason.JumpFromWrongPhase),
                            ServerTick
                        ),
                    }
                ),
                "The refused jump must be logged once, by character ID, with its tick and reason."
            );
        }

        [Test]
        public void ValidateJump_ReplayedTick_IsNotLoggedAgain()
        {
            // GIVEN
            var tick = new MovementTick(_character, ServerTick, Replay, MovementPhase.Airborne);

            // WHEN
            _validator.ValidateJump(tick);

            // THEN
            Assert.That(_rejectionLogger.Rejections, Is.Empty, "A replayed tick was judged when it first ran.");
        }

        [Test]
        public void ValidateDashDisplacement_OneDashStep_IsAllowed()
        {
            // GIVEN
            var dashStep = new Vector3(_dodgeRules.DashMetersPerTick, 0f, 0f);

            // WHEN
            MoveCheck check = _validator.ValidateDashDisplacement(Tick(ReceivedInput), dashStep);

            // THEN
            Assert.That(check.IsAllowed, Is.True, "A tick of a dodge's dash may move as far as the dash's step.");
        }

        [Test]
        public void ValidateDashDisplacement_AboveTheDashLimit_IsRejectedAndLoggedOnce()
        {
            // GIVEN
            var teleport = new Vector3(0f, 0f, 1f);

            // WHEN
            MoveCheck check = _validator.ValidateDashDisplacement(Tick(ReceivedInput), teleport);

            // THEN
            Assert.That(
                (check.Reason, _rejectionLogger.Rejections.Count),
                Is.EqualTo((MoveRejectionReason.DisplacementAboveLimit, 1)),
                "A dash tick that moved a meter, almost three dash steps, must be rejected and logged once."
            );
        }

        private static MovementTick Tick(ReplicateState state)
        {
            return new MovementTick(_character, ServerTick, state, MovementPhase.Grounded);
        }
    }
}
