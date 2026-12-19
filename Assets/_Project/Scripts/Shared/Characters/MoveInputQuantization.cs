using System;
using ProjectS.Simulation.Characters;
using UnityEngine;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// Converts a movement direction and an aim yaw to the integers a <see cref="MoveRequest"/> carries, and the yaw
    /// back. Integers cannot be NaN, and they turn the server's full-speed check into an exact integer test.
    /// </summary>
    public static class MoveInputQuantization
    {
        private const float FullTurnDegrees = 360f;
        private const int YawStepsPerTurn = ushort.MaxValue + 1;
        private const float YawStepsPerDegree = YawStepsPerTurn / FullTurnDegrees;

        /// <summary>Builds the request a character sends for a direction and an aim yaw.</summary>
        /// <param name="direction">
        /// The wanted direction on the ground plane (x along world X, y along world Z), 1 long at full speed. A longer
        /// vector is clamped to full speed, so a request built here never asks for more than the server allows.
        /// </param>
        /// <param name="aimYawDegrees">The yaw to face, in degrees clockwise from world Z. Any value; it wraps.</param>
        /// <returns>The quantized request.</returns>
        public static MoveRequest ToRequest(Vector2 direction, float aimYawDegrees)
        {
            var clamped = Vector2.ClampMagnitude(direction, 1f);
            return new MoveRequest(QuantizeAxis(clamped.x), QuantizeAxis(clamped.y), QuantizeYaw(aimYawDegrees));
        }

        /// <summary>Encodes a yaw as a fraction of a full turn, about 0.0055 degrees per step.</summary>
        /// <param name="yawDegrees">The yaw in degrees clockwise from world Z. Any value; it wraps.</param>
        /// <returns>The yaw in steps of 1/65536 of a turn, rounded to the nearest step.</returns>
        public static ushort QuantizeYaw(float yawDegrees)
        {
            float wrappedDegrees = yawDegrees % FullTurnDegrees;
            if (wrappedDegrees < 0f)
            {
                wrappedDegrees += FullTurnDegrees;
            }

            // A yaw a hair under a full turn rounds to 65536 steps, which is the same direction as 0.
            return (ushort)((int)MathF.Round(wrappedDegrees * YawStepsPerDegree) & ushort.MaxValue);
        }

        /// <summary>Decodes a yaw that <see cref="QuantizeYaw"/> encoded.</summary>
        /// <param name="yaw">The yaw in steps of 1/65536 of a turn.</param>
        /// <returns>The yaw in degrees clockwise from world Z, from 0 up to but not including 360.</returns>
        public static float ToYawDegrees(ushort yaw)
        {
            return yaw / YawStepsPerDegree;
        }

        private static sbyte QuantizeAxis(float value)
        {
            // Truncating toward zero never lengthens the vector, so a clamped direction stays within full speed.
            // Rounding could push a full diagonal (89.8, 89.8) to (90, 90), one step past it.
            return (sbyte)(value * MovementRules.FullSpeedInput);
        }
    }
}
