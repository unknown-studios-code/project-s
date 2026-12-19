using System;
using ProjectS.Simulation.Characters;
using UnityEngine;

namespace ProjectS.Server.Configuration
{
    /// <summary>The Movement section: how fast characters run and how far one tick may move them.</summary>
    [Serializable]
    internal struct MovementConfig
    {
        [Tooltip("Running speed at full input, in meters per second. Positive; 5 is the starting point to tune.")]
        public float SpeedMetersPerSecond;

        [Tooltip(
            "How far above speed times tick delta one tick may move before the server rejects it, as a ratio. "
                + "At least 1; 1.1 allows 10% above."
        )]
        public float DisplacementToleranceRatio;

        /// <summary>Converts the section into the settings the movement rules take.</summary>
        public readonly MovementSettings ToSettings()
        {
            return new MovementSettings(SpeedMetersPerSecond, DisplacementToleranceRatio);
        }
    }
}
