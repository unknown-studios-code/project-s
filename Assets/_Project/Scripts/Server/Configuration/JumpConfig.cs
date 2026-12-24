using System;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Core;
using UnityEngine;

namespace ProjectS.Server.Configuration
{
    /// <summary>
    /// The Movement.Jump section: the jump every character has. The height and the air time are starting points to tune;
    /// the takeoff speed and the gravity follow from them. Clients receive the whole section, in ticks.
    /// </summary>
    [Serializable]
    internal struct JumpConfig
    {
        [Tooltip("How far above the ground a jump peaks, in meters. Positive; 1.2 to start.")]
        public float HeightMeters;

        [Tooltip(
            "Time from the takeoff to the landing at the same height, in milliseconds. Positive; 700 to start. Shorter "
                + "is snappier, and falls get faster with it."
        )]
        public int AirTimeMilliseconds;

        /// <summary>Converts the section into the jump both sides run, rounding the air time up to ticks.</summary>
        /// <param name="ticksPerSecond">The network tick rate (TimeManager.TickRate).</param>
        public readonly JumpDefinition ToDefinition(int ticksPerSecond)
        {
            return new JumpDefinition(HeightMeters, TickDuration.FromMilliseconds(AirTimeMilliseconds, ticksPerSecond));
        }
    }
}
