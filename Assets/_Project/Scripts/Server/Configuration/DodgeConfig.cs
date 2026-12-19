using System;
using ProjectS.Simulation.Combat;
using ProjectS.Simulation.Core;
using UnityEngine;

namespace ProjectS.Server.Configuration
{
    /// <summary>
    /// The Combat.Dodge section: the dodge every character has. The GDD gives about 300 to 400 ms of invulnerability
    /// and no cooldown or distance, so those are starting points to tune; stamina limits dodges from M1. Clients
    /// receive the whole section, in ticks.
    /// </summary>
    [Serializable]
    internal struct DodgeConfig
    {
        [Tooltip(
            "Time a dodge protects from server hits, which its dash lasts, in milliseconds. Positive and not above "
                + "the cooldown; the GDD's 300 to 400, 350 to start."
        )]
        public int InvulnerabilityMilliseconds;

        [Tooltip(
            "Minimum time between two dodge starts, in milliseconds. Not below the invulnerability; 1000 to start."
        )]
        public int CooldownMilliseconds;

        [Tooltip("Distance the dash covers over the invulnerability, in meters. Positive; 4 is the starting point.")]
        public float DistanceMeters;

        /// <summary>Converts the section into the dodge the server decides with, rounding each duration up to ticks.</summary>
        /// <param name="ticksPerSecond">The network tick rate (TimeManager.TickRate).</param>
        public readonly DodgeDefinition ToDefinition(int ticksPerSecond)
        {
            return new DodgeDefinition(
                TickDuration.FromMilliseconds(CooldownMilliseconds, ticksPerSecond),
                TickDuration.FromMilliseconds(InvulnerabilityMilliseconds, ticksPerSecond),
                DistanceMeters
            );
        }
    }
}
