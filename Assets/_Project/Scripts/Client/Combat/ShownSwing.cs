using UnityEngine;

namespace ProjectS.Client.Combat
{
    /// <summary>A swing whose hitbox is open, as this client shows it on one tick.</summary>
    internal readonly struct ShownSwing
    {
        /// <param name="startTick">The local tick the attack started on, which tells one swing from the next.</param>
        /// <param name="tick">The local tick it is shown on.</param>
        /// <param name="pose">Where the attacker stands and the way the attack was aimed.</param>
        public ShownSwing(uint startTick, uint tick, Pose pose)
        {
            StartTick = startTick;
            Tick = tick;
            Position = pose.position;
            Aim = pose.rotation;
        }

        public uint StartTick { get; }

        public uint Tick { get; }

        public Vector3 Position { get; }

        public Quaternion Aim { get; }
    }
}
