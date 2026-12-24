using System;

namespace ProjectS.Client.Audio
{
    /// <summary>
    /// When the sound of a swing starts and how fast it plays, so its loudest moment falls on the end of the Windup, when
    /// the blade comes through, whatever timings the server sends.
    /// </summary>
    internal readonly struct SwingSoundTiming
    {
        /// <param name="windupSeconds">Seconds from the start of the attack to the blade coming through. Positive.</param>
        /// <param name="peakSeconds">Seconds into the clip at which it is loudest, at its normal pitch. Positive.</param>
        public SwingSoundTiming(float windupSeconds, float peakSeconds)
        {
            // A Windup too short for the clip's rise plays it faster, which moves its peak forward.
            Pitch = Math.Max(1f, peakSeconds / windupSeconds);
            StartSeconds = windupSeconds - (peakSeconds / Pitch);
        }

        /// <summary>Gets the pitch to play the clip at: 1, or higher when the Windup is too short for it.</summary>
        public float Pitch { get; }

        /// <summary>Gets the seconds after the start of the attack to play the clip.</summary>
        public float StartSeconds { get; }
    }
}
