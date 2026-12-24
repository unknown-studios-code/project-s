using ProjectS.Shared.Characters;
using UnityEngine;

namespace ProjectS.Server.Combat
{
    /// <summary>
    /// Finds which characters an attack's hitbox touches on the view its attacker saw. The implementation owns the
    /// collider rollback, so tests of the hit resolution fake this without a running NetworkManager.
    /// </summary>
    internal interface IHitValidator
    {
        /// <summary>Writes the characters inside the hit's hitbox into a buffer the caller owns.</summary>
        /// <param name="hit">The hit being resolved.</param>
        /// <param name="origin">Where the attacker stands now, in meters.</param>
        /// <param name="targets">Receives the IDs found, the closest to the attacker first; may include the attacker.</param>
        /// <returns>How many IDs were written, at most the buffer's length.</returns>
        public int FindTargets(PendingHit hit, Vector3 origin, CharacterId[] targets);
    }
}
