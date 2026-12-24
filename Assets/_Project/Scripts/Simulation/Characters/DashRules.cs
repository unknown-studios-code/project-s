using System;
using System.Numerics;
using ProjectS.Simulation.Combat;

namespace ProjectS.Simulation.Characters
{
    /// <summary>
    /// How the dash of a dodge moves a character: which way it goes and how far on each tick. The movement of every side
    /// runs it, so they count the same steps.
    /// </summary>
    /// <remarks>
    /// Yaws are in degrees clockwise from world Z, and displacements are on the ground plane, X then Z, in meters, as in
    /// <see cref="MovementRules"/>.
    /// </remarks>
    public readonly struct DashRules
    {
        private const float HalfTurnDegrees = 180f;
        private const float RadiansPerDegree = MathF.PI / HalfTurnDegrees;

        private readonly DodgeDefinition _dodge;

        /// <summary>Initializes a new instance of the <see cref="DashRules"/> struct.</summary>
        /// <param name="dodge">The dodge the dash belongs to.</param>
        public DashRules(DodgeDefinition dodge)
        {
            _dodge = dodge;
        }

        /// <summary>Gets how long the dash lasts: as long as the dodge protects.</summary>
        public uint DurationTicks => _dodge.InvulnerabilityTicks;

        /// <summary>Gets how far one tick of the dash moves a character: its distance spread evenly over its ticks, in meters.</summary>
        public float MetersPerTick => _dodge.DistanceMeters / _dodge.InvulnerabilityTicks;

        /// <summary>Gets the yaw a dodge dashes toward, from the input of the tick that asked for it.</summary>
        /// <param name="directionX">The move input along world X, in input units.</param>
        /// <param name="directionZ">The move input along world Z, in input units.</param>
        /// <param name="aimYawDegrees">The yaw the character aims at, in degrees.</param>
        /// <returns>
        /// The direction of the move input when there is one; backward from the aim (the aim plus half a turn, not
        /// wrapped) when the character stands still. In degrees.
        /// </returns>
        public static float GetYawDegrees(sbyte directionX, sbyte directionZ, float aimYawDegrees)
        {
            if (directionX == 0 && directionZ == 0)
            {
                return aimYawDegrees + HalfTurnDegrees;
            }

            return MathF.Atan2(directionX, directionZ) / RadiansPerDegree;
        }

        /// <summary>Gets how far one tick of the dash moves a character.</summary>
        /// <param name="yawDegrees">The yaw the dash goes toward, in degrees.</param>
        /// <returns>A displacement <see cref="MetersPerTick"/> long toward the yaw.</returns>
        public Vector2 GetDisplacement(float yawDegrees)
        {
            float radians = yawDegrees * RadiansPerDegree;
            float stepMeters = MetersPerTick;
            return new Vector2(MathF.Sin(radians) * stepMeters, MathF.Cos(radians) * stepMeters);
        }
    }
}
