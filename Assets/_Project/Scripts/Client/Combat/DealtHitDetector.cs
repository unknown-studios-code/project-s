using System.Collections.Generic;
using UnityEngine;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// Works out which lost health the local player caused, which the server does not say: a character that stood in or
    /// just beside the player's open hitbox on this screen and loses health by the time the server's answer needs was hit
    /// by that swing.
    /// </summary>
    /// <remarks>
    /// In a crowd another player's hit can land in the same moment and be taken for this one. That is accepted: only the
    /// feedback on this screen depends on it.
    /// </remarks>
    internal sealed class DealtHitDetector
    {
        // More characters than fit in front of one swing; the dictionary grows past it.
        private const int TargetCapacity = 32;

        // The server swings from where its copy of the player stands, and a running player's moves can reach it a couple of
        // ticks off from the attack, so it lands hits this screen shows as near misses. Two ticks of running at the
        // arena's 5 m/s are about this far. A miss costs nothing: the character must also lose health in time.
        private const float EdgeMarginMeters = 0.3f;

        private readonly Dictionary<int, Touch> _touches = new(TargetCapacity);
        private readonly SwingFootprint _footprint;

        public DealtHitDetector(SwingFootprint footprint)
        {
            _footprint = footprint;
        }

        /// <summary>Remembers a character in or just beside the player's open hitbox. Call it on each open tick.</summary>
        /// <param name="swing">The player's swing as shown on this tick.</param>
        /// <param name="targetId">The network object ID of the other character.</param>
        /// <param name="position">Where this screen shows the other character, in world space.</param>
        public void SeeTarget(ShownSwing swing, int targetId, Vector3 position)
        {
            bool isTouched = _touches.TryGetValue(targetId, out Touch touch) && touch.SwingStartTick == swing.StartTick;
            if (!isTouched && _footprint.Contains(swing, position, EdgeMarginMeters))
            {
                _touches[targetId] = new Touch(swing.StartTick, swing.Tick, isAnswered: false);
            }
        }

        /// <summary>Takes a loss of health as the answer to the player's swing. A swing hits each character once.</summary>
        /// <param name="targetId">The network object ID of the character that lost health.</param>
        /// <param name="tick">The local tick the loss arrived on.</param>
        /// <param name="answerTicks">The most ticks the server's answer takes from the moment the hitbox opens here.</param>
        /// <returns>True when the player's swing caused the loss.</returns>
        public bool TryClaimHit(int targetId, uint tick, uint answerTicks)
        {
            if (!_touches.TryGetValue(targetId, out Touch touch) || touch.IsAnswered || tick - touch.Tick > answerTicks)
            {
                return false;
            }

            _touches[targetId] = new Touch(touch.SwingStartTick, touch.Tick, isAnswered: true);
            return true;
        }

        /// <summary>Forgets a character that left, whose ID FishNet gives to the next one.</summary>
        public void Forget(int targetId)
        {
            _touches.Remove(targetId);
        }

        private readonly struct Touch
        {
            public Touch(uint swingStartTick, uint tick, bool isAnswered)
            {
                SwingStartTick = swingStartTick;
                Tick = tick;
                IsAnswered = isAnswered;
            }

            public uint SwingStartTick { get; }

            public uint Tick { get; }

            public bool IsAnswered { get; }
        }
    }
}
