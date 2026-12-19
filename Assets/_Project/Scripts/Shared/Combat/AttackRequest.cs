using FishNet.Managing.Timing;
using ProjectS.Shared.Characters;

namespace ProjectS.Shared.Combat
{
    /// <summary>
    /// An owner's request to start an attack: when it saw the world and where it aims. It carries intent only; the
    /// server decides whether the attack starts and what it hits.
    /// </summary>
    public struct AttackRequest
    {
        /// <summary>
        /// The server tick of the world the owner was looking at when it pressed attack, with the fraction of the tick
        /// (TimeManager.GetPreciseTick of LastPacketTick.RemoteTick, the newest tick received, never an estimate). The
        /// server rejects a tick ahead of its own or older
        /// than its rewind window, and rewinds the other characters to this view advanced by the windup.
        /// </summary>
        public PreciseTick ViewTick;

        /// <summary>
        /// The yaw the attack aims at, as a fraction of a full turn clockwise from world Z, encoded by
        /// <see cref="MoveInputQuantization.QuantizeYaw"/>. Every value is a valid direction.
        /// </summary>
        public ushort AimYaw;

        /// <summary>Initializes a new instance of the <see cref="AttackRequest"/> struct.</summary>
        /// <param name="viewTick">The server tick, with its fraction, of the world the owner saw.</param>
        /// <param name="aimYaw">The yaw the attack aims at, as <see cref="MoveInputQuantization.QuantizeYaw"/> encodes it.</param>
        public AttackRequest(PreciseTick viewTick, ushort aimYaw)
        {
            ViewTick = viewTick;
            AimYaw = aimYaw;
        }
    }
}
