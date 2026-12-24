using System;
using ProjectS.Server.Combat;
using ProjectS.Server.Core;
using ProjectS.Simulation.Core;
using UnityEngine;

namespace ProjectS.Server.Configuration
{
    /// <summary>
    /// The Combat section: the basic attack, the dodge, health, how far back the server rewinds a hit, how often a
    /// character may ask to attack and how long death lasts. Everything here stays on the server except the attack
    /// timings and the dodge.
    /// </summary>
    [Serializable]
    internal struct CombatConfig
    {
        public BasicAttackConfig BasicAttack;

        public DodgeConfig Dodge;

        [Tooltip("Health at spawn and respawn, in hit points. At least 1; 100 is the starting point.")]
        public int MaximumHealth;

        [Tooltip(
            "Oldest view the server rewinds a hit to, in milliseconds. 1 to 1000, under the RollbackManager's "
                + "maximum rollback time; 300 covers the GDD's 150 ms round trip."
        )]
        public int MaximumRewindMilliseconds;

        [Tooltip("Attack requests one character may send per second; the next one is refused. At least 1; 5 to start.")]
        public int MaximumAttackRequestsPerSecond;

        [Tooltip("Delay between death and respawn, in milliseconds. Positive; 3000 is the starting point.")]
        public int RespawnMilliseconds;

        /// <summary>Gets what the fight in the arena is decided with, in the ticks the server counts.</summary>
        /// <param name="ticksPerSecond">The tick rate set on the TimeManager.</param>
        /// <param name="capacity">Most characters in the arena at once (Network.MaximumClients).</param>
        public readonly ArenaCombatSettings ToArenaSettings(int ticksPerSecond, int capacity)
        {
            return new ArenaCombatSettings(
                BasicAttack.ToDefinition(ticksPerSecond),
                Dodge.ToDefinition(ticksPerSecond),
                new RequestRate(MaximumAttackRequestsPerSecond, (uint)ticksPerSecond),
                TickDuration.FromMilliseconds(MaximumRewindMilliseconds, ticksPerSecond),
                TickDuration.FromMilliseconds(RespawnMilliseconds, ticksPerSecond),
                capacity
            );
        }
    }
}
