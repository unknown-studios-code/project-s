// UnityEngine spells its math helpers Mathf.
// cspell:words Mathf
using NUnit.Framework;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Characters
{
    public class MoveInputQuantizationTests
    {
        private const float YawToleranceDegrees = 0.01f;

        private static readonly MovementRules _rules = new(new MovementSettings(5f, 1.1f, default), default);

        [TestCase(0f, 1f, 0, 127)]
        [TestCase(1f, 0f, 127, 0)]
        [TestCase(-0.70710677f, 0.70710677f, -89, 89)]
        [TestCase(0.5f, -0.25f, 63, -31)]
        [TestCase(0f, 0f, 0, 0)]
        public void ToRequest_KeyboardAndStickDirections_MapIntoInputUnits(
            float x,
            float z,
            int expectedX,
            int expectedZ
        )
        {
            // GIVEN

            // WHEN
            MoveRequest request = MoveInputQuantization.ToRequest(new Vector2(x, z), 0f);

            // THEN
            Assert.That(
                (request.DirectionX, request.DirectionZ),
                Is.EqualTo(((sbyte)expectedX, (sbyte)expectedZ)),
                $"Direction ({x}, {z}) must quantize to ({expectedX}, {expectedZ}) input units."
            );
        }

        [TestCase(1f, 1f)]
        [TestCase(3f, 0f)]
        [TestCase(-2f, 2f)]
        [TestCase(0.9f, -0.9f)]
        public void ToRequest_VectorLongerThanOne_IsAllowedByTheServer(float x, float z)
        {
            // GIVEN

            // WHEN
            MoveRequest request = MoveInputQuantization.ToRequest(new Vector2(x, z), 0f);

            // THEN
            Assert.That(
                _rules.CheckInput(request.DirectionX, request.DirectionZ).IsAllowed,
                Is.True,
                $"A normal client sending ({x}, {z}) must be clamped to full speed, never rejected."
            );
        }

        [TestCase(0f)]
        [TestCase(45.5f)]
        [TestCase(179.99f)]
        [TestCase(359.999f)]
        [TestCase(-90f)]
        [TestCase(725f)]
        public void QuantizeYaw_RoundTrip_StaysWithinAHundredthOfADegree(float yawDegrees)
        {
            // GIVEN

            // WHEN
            float roundTrip = MoveInputQuantization.ToYawDegrees(MoveInputQuantization.QuantizeYaw(yawDegrees));

            // THEN
            Assert.That(
                Mathf.Abs(Mathf.DeltaAngle(yawDegrees, roundTrip)),
                Is.LessThanOrEqualTo(YawToleranceDegrees),
                $"Yaw {yawDegrees} must come back within 0.01 degrees, so the character faces where the player aims."
            );
        }
    }
}
