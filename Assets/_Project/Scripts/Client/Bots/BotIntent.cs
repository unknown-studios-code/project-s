using UnityEngine;

namespace ProjectS.Client.Bots
{
    /// <summary>
    /// What a bot wants until its next decision: where to go and face, and the one action it starts, if any.
    /// </summary>
    internal readonly struct BotIntent
    {
        public BotIntent(Vector2 direction, float aimYawDegrees, BotAction action)
        {
            Direction = direction;
            AimYawDegrees = aimYawDegrees;
            Action = action;
        }

        /// <summary>
        /// Gets the direction to move on the ground plane (x along world X, y along world Z): 1 long at full speed,
        /// zero to stand.
        /// </summary>
        public Vector2 Direction { get; }

        /// <summary>Gets the yaw to face, in degrees clockwise from world Z.</summary>
        public float AimYawDegrees { get; }

        /// <summary>Gets the action whose button the bot presses once.</summary>
        public BotAction Action { get; }

        /// <summary>Gets whether the bot presses Attack once.</summary>
        public bool ShouldAttack => Action == BotAction.Attack;

        /// <summary>Gets whether the bot presses Dodge once.</summary>
        public bool ShouldDodge => Action == BotAction.Dodge;

        /// <summary>Gets whether the bot presses Jump once.</summary>
        public bool ShouldJump => Action == BotAction.Jump;
    }
}
