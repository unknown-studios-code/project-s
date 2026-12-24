using ProjectS.Simulation.Combat;

namespace ProjectS.Server.Combat
{
    /// <summary>What <see cref="ArenaCombat"/> knows of one combatant while it is in the arena.</summary>
    internal sealed class CombatantState
    {
        public CombatantState(ICombatant combatant)
        {
            Combatant = combatant;
        }

        public ICombatant Combatant { get; }

        /// <summary>Gets or sets its actions as last recorded; the rules work out where they stand on a later tick.</summary>
        public CombatTimeline Timeline { get; set; }

        /// <summary>
        /// Gets or sets the tick it comes back on after its last death, or came back on; null while it has never died here.
        /// </summary>
        public uint? RespawnTick { get; set; }
    }
}
