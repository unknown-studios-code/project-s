// cspell:words hitbox
using FishNet.Managing.Timing;
using ProjectS.Shared.Characters;

namespace ProjectS.Server.Combat
{
    /// <summary>
    /// An accepted attack waiting for its hitbox to open: who swings, on which server tick the hit resolves, the view
    /// the other characters are rewound to, and the aim.
    /// </summary>
    internal readonly struct PendingHit
    {
        public PendingHit(CharacterId attacker, uint hitTick, PreciseTick rewindTick, ushort aimYaw)
        {
            Attacker = attacker;
            HitTick = hitTick;
            RewindTick = rewindTick;
            AimYaw = aimYaw;
        }

        public CharacterId Attacker { get; }

        /// <summary>Gets the server tick the hit resolves on: the accepting tick plus the windup.</summary>
        public uint HitTick { get; }

        /// <summary>
        /// Gets the view the other characters are rewound to: the attacker's view tick advanced by the windup, which is
        /// what the attacker saw when its own hitbox opened.
        /// </summary>
        public PreciseTick RewindTick { get; }

        /// <summary>Gets the yaw the attack aims at, as the request carried it.</summary>
        public ushort AimYaw { get; }
    }
}
