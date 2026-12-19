using UnityEngine;

namespace ProjectS.Client.Bots
{
    /// <summary>
    /// What a bot wants until its next decision: where to go and face, and whether to attack or dodge once.
    /// </summary>
    internal readonly struct BotIntent
    {
        public BotIntent(Vector2 direction, float aimYawDegrees, bool shouldAttack, bool shouldDodge)
        {
            Direction = direction;
            AimYawDegrees = aimYawDegrees;
            ShouldAttack = shouldAttack;
            ShouldDodge = shouldDodge;
        }

        /// <summary>
        /// Gets the direction to move on the ground plane (x along world X, y along world Z): 1 long at full speed,
        /// zero to stand.
        /// </summary>
        public Vector2 Direction { get; }

        /// <summary>Gets the yaw to face, in degrees clockwise from world Z.</summary>
        public float AimYawDegrees { get; }

        /// <summary>Gets whether the bot presses Attack once.</summary>
        public bool ShouldAttack { get; }

        /// <summary>Gets whether the bot presses Dodge once.</summary>
        public bool ShouldDodge { get; }
    }
}
