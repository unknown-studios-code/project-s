using UnityEngine;

namespace ProjectS.Client.Characters
{
    /// <summary>
    /// The pause of a character's pose when a hit lands. While it lasts the pose stands still and falls behind what the
    /// server has the character doing; then it plays at double speed until it has caught up, so it never jumps ahead.
    /// </summary>
    /// <remarks>
    /// Only the pose waits. The lag has a maximum, so however many hits land on a character in a crowd, it keeps moving
    /// and never shows more than that much of the past.
    /// </remarks>
    internal struct PoseHold
    {
        /// <summary>The most the pose falls behind, in seconds.</summary>
        public const float MaximumLagSeconds = 0.2f;

        private float _now;
        private float _endTime;

        /// <summary>Starts with the pose where the server has the character.</summary>
        /// <param name="now">The time of the frame, in seconds.</param>
        public PoseHold(float now)
        {
            _now = now;
            _endTime = now;
            LagSeconds = 0f;
        }

        /// <summary>Gets how far the pose is behind the server's timeline, in seconds.</summary>
        public float LagSeconds { get; private set; }

        /// <summary>Gets whether the pose stands still on this frame.</summary>
        public readonly bool IsHeld => _now < _endTime;

        /// <summary>Holds the pose from now on. A hold already running is made longer, not added to.</summary>
        /// <param name="now">The time of the frame, in seconds.</param>
        /// <param name="seconds">How long the hit holds the pose.</param>
        public void Start(float now, float seconds)
        {
            _endTime = Mathf.Max(_endTime, now + seconds);
        }

        /// <summary>Moves to a frame: the lag grows while the pose is held and shrinks as fast afterwards.</summary>
        /// <param name="now">The time of the frame, in seconds.</param>
        public void AdvanceTo(float now)
        {
            float elapsed = now - _now;
            _now = now;
            LagSeconds = Mathf.Clamp(IsHeld ? LagSeconds + elapsed : LagSeconds - elapsed, 0f, MaximumLagSeconds);
            if (LagSeconds >= MaximumLagSeconds)
            {
                _endTime = now;
            }
        }
    }
}
