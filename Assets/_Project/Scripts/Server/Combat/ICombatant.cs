using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using UnityEngine;

namespace ProjectS.Server.Combat
{
    /// <summary>
    /// Anyone who can attack or be attacked in a fight (GDD, Glossary): it has health and a place. <see cref="ArenaCombat"/>
    /// decides when it is hurt and when it comes back; the combatant itself decides where it comes back and with what health.
    /// </summary>
    internal interface ICombatant : IDamageable
    {
        public CharacterId Id { get; }

        /// <summary>Gets where it stands now, in meters.</summary>
        public Vector3 Position { get; }

        /// <summary>Comes back to life after a death.</summary>
        public void Respawn();
    }
}
