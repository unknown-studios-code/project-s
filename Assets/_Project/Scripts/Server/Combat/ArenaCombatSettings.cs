using ProjectS.Server.Core;
using ProjectS.Simulation.Combat;

namespace ProjectS.Server.Combat
{
    /// <summary>The server-config values <see cref="ArenaCombat"/> decides a fight with, in the ticks the server counts.</summary>
    internal readonly struct ArenaCombatSettings
    {
        /// <param name="attack">The basic attack everyone in the arena has.</param>
        /// <param name="dodge">The dodge everyone in the arena has.</param>
        /// <param name="attackRate">How many attack requests one combatant may send.</param>
        /// <param name="maximumRewindTicks">Oldest view, in ticks behind the server, that an attack may carry.</param>
        /// <param name="respawnTicks">Ticks from a death to the return.</param>
        /// <param name="capacity">Most combatants in the arena at once (Network.MaximumClients).</param>
        public ArenaCombatSettings(
            AttackDefinition attack,
            DodgeDefinition dodge,
            RequestRate attackRate,
            uint maximumRewindTicks,
            uint respawnTicks,
            int capacity
        )
        {
            Attack = attack;
            Rules = new CombatActionRules(attack.Timings, dodge);
            AttackRate = attackRate;
            MaximumRewindTicks = maximumRewindTicks;
            RespawnTicks = respawnTicks;
            Capacity = capacity;
        }

        public AttackDefinition Attack { get; }

        /// <summary>Gets the rules of the attack and the dodge over time, the same the clients predict with.</summary>
        public CombatActionRules Rules { get; }

        public RequestRate AttackRate { get; }

        public uint MaximumRewindTicks { get; }

        public uint RespawnTicks { get; }

        public int Capacity { get; }
    }
}
