using System;

namespace ProjectS.Simulation.Core
{
    /// <summary>
    /// Converts a duration the server config states in milliseconds to whole network ticks. Rules count durations in
    /// ticks, so client and server agree on the exact tick a window opens or closes.
    /// </summary>
    public static class TickDuration
    {
        private const long MillisecondsPerSecond = 1000;

        /// <summary>Converts milliseconds to ticks, rounding a partial tick up.</summary>
        /// <param name="milliseconds">The duration in milliseconds. Not negative.</param>
        /// <param name="ticksPerSecond">The network tick rate (TimeManager.TickRate). Positive.</param>
        /// <returns>
        /// The fewest whole ticks that last at least the duration: 300 ms is 9 ticks and 350 ms is 11 ticks at 30 ticks
        /// per second. Zero stays zero.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// The duration is negative, or the tick rate is not positive.
        /// </exception>
        public static uint FromMilliseconds(int milliseconds, int ticksPerSecond)
        {
            if (milliseconds < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(milliseconds),
                    milliseconds,
                    "A duration is never negative."
                );
            }

            if (ticksPerSecond <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(ticksPerSecond),
                    ticksPerSecond,
                    "The tick rate is positive."
                );
            }

            // Rounding up keeps a window at least as long as configured: a 350 ms recovery never ends after 10 ticks.
            long tickMilliseconds = milliseconds * (long)ticksPerSecond;
            return (uint)((tickMilliseconds + MillisecondsPerSecond - 1) / MillisecondsPerSecond);
        }
    }
}
