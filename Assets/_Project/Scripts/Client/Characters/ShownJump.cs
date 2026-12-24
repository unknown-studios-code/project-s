namespace ProjectS.Client.Characters
{
    /// <summary>
    /// When a character is in the air on this screen, and for how long. The body a player sees is smoothed and trails the
    /// movement by a few ticks, so a jump pose that followed the movement would tuck its legs before the body rises and
    /// straighten them before it is down.
    /// </summary>
    internal struct ShownJump
    {
        // Less than the first tick of a jump rises, and more than a body on the ground is moved by a correction.
        private const float OnGroundMeters = 0.05f;

        private float _groundHeight;
        private float _takeoffTime;

        /// <summary>Starts from a character that is shown standing at a height.</summary>
        public ShownJump(float shownHeight)
        {
            _groundHeight = shownHeight;
            _takeoffTime = 0f;
            IsInAir = false;
        }

        /// <summary>Gets whether the character is shown off the ground.</summary>
        public bool IsInAir { get; private set; }

        /// <summary>Takes in where the character is shown now.</summary>
        /// <param name="shownHeight">The height on screen, in meters.</param>
        /// <param name="landedHeight">The height the movement stands at, or null while it is in the air itself.</param>
        /// <param name="nowSeconds">The time of this frame, in seconds.</param>
        public void MoveTo(float shownHeight, float? landedHeight, float nowSeconds)
        {
            if (landedHeight.HasValue && shownHeight - landedHeight.Value < OnGroundMeters)
            {
                _groundHeight = shownHeight;
                IsInAir = false;
                return;
            }

            if (!IsInAir && shownHeight - _groundHeight > OnGroundMeters)
            {
                _takeoffTime = nowSeconds;
                IsInAir = true;
            }
        }

        /// <summary>Gets how long ago the character left the ground on screen. Call it only while <see cref="IsInAir"/>.</summary>
        /// <param name="nowSeconds">The time to measure to, in seconds.</param>
        public readonly float GetSecondsInAir(float nowSeconds)
        {
            return nowSeconds - _takeoffTime;
        }
    }
}
