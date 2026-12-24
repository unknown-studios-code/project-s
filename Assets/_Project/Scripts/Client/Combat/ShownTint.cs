namespace ProjectS.Client.Combat
{
    /// <summary>
    /// Decides which tint a character shows while a hit flash and a dodge overlap. The flash is short and tells what has
    /// just happened, so it covers the dodge's tint, which comes back for the rest of the dodge.
    /// </summary>
    internal struct ShownTint
    {
        private float _flashEndTime;
        private uint _invulnerabilityEndTick;
        private bool _isFlashing;
        private bool _isInvulnerable;

        public void StartFlash(float endTime)
        {
            _flashEndTime = endTime;
            _isFlashing = true;
        }

        public void StartInvulnerability(uint endTick)
        {
            _invulnerabilityEndTick = endTick;
            _isInvulnerable = true;
        }

        public void EndInvulnerability()
        {
            _isInvulnerable = false;
        }

        /// <param name="time">Now, on the clock of the flash's end time.</param>
        /// <param name="tick">Now, on the clock of the invulnerability's end tick.</param>
        public CharacterTint AdvanceTo(float time, uint tick)
        {
            _isFlashing &= time < _flashEndTime;
            _isInvulnerable &= tick < _invulnerabilityEndTick;
            if (_isFlashing)
            {
                return CharacterTint.HitFlash;
            }

            return _isInvulnerable ? CharacterTint.Invulnerable : CharacterTint.None;
        }
    }
}
