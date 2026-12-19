// cspell:words hitbox
using System;
using ProjectS.Simulation.Combat;
using ProjectS.Simulation.Core;
using UnityEngine;

namespace ProjectS.Server.Configuration
{
    /// <summary>
    /// The Combat.BasicAttack section: the attack every character has. The GDD gives no numbers yet, so the committed
    /// values are starting points to tune. Clients receive only the four timings, in ticks.
    /// </summary>
    [Serializable]
    internal struct BasicAttackConfig
    {
        [Tooltip("Time from the request to the hitbox opening, in milliseconds. Positive; 250 is the starting point.")]
        public int WindupMilliseconds;

        [Tooltip("Time the hitbox stays open, in milliseconds. Positive; 100 is the starting point.")]
        public int ActiveMilliseconds;

        [Tooltip("Time from the hitbox closing to the character being idle, in milliseconds. Positive; 350 to start.")]
        public int RecoveryMilliseconds;

        [Tooltip("Minimum time between two attack starts, in milliseconds. Not below windup, active and recovery.")]
        public int CooldownMilliseconds;

        [Tooltip("Health each target loses, in hit points. At least 1; 10 is the starting point.")]
        public int Damage;

        [Tooltip(
            "Distance from the attacker to the axis of the hitbox, in meters. Not negative; 2 is the starting point."
        )]
        public float ReachMeters;

        [Tooltip("Radius of the vertical capsule (the GDD's cylinder hitbox), in meters. Positive; 1 to start.")]
        public float RadiusMeters;

        [Tooltip("Height of the hitbox from the attacker's feet, in meters. Positive; 2 is the starting point.")]
        public float HeightMeters;

        [Tooltip("Characters one swing can hit; the closest are hit first. At least 1; 5 is the starting point.")]
        public int MaximumTargets;

        /// <summary>Converts the four durations to ticks at the server's tick rate, rounding each one up.</summary>
        /// <param name="ticksPerSecond">The network tick rate (TimeManager.TickRate).</param>
        public readonly AttackTimings ToTimings(int ticksPerSecond)
        {
            return new AttackTimings(
                TickDuration.FromMilliseconds(WindupMilliseconds, ticksPerSecond),
                TickDuration.FromMilliseconds(ActiveMilliseconds, ticksPerSecond),
                TickDuration.FromMilliseconds(RecoveryMilliseconds, ticksPerSecond),
                TickDuration.FromMilliseconds(CooldownMilliseconds, ticksPerSecond)
            );
        }

        /// <summary>Converts the section into the attack definition the server resolves hits with.</summary>
        /// <param name="ticksPerSecond">The network tick rate (TimeManager.TickRate).</param>
        public readonly AttackDefinition ToDefinition(int ticksPerSecond)
        {
            return new AttackDefinition(
                ToTimings(ticksPerSecond),
                ReachMeters,
                RadiusMeters,
                HeightMeters,
                Damage,
                MaximumTargets
            );
        }
    }
}
