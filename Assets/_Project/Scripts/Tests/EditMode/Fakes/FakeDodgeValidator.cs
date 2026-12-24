using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;

namespace ProjectS.Tests.EditMode.Fakes
{
    /// <summary>Accepts or refuses every dodge as told, and counts the dodges it was asked to start.</summary>
    internal sealed class FakeDodgeValidator : IDodgeValidator
    {
        private readonly bool _isAccepting;

        public FakeDodgeValidator(bool isAccepting)
        {
            _isAccepting = isAccepting;
        }

        public int AskedCount { get; private set; }

        public bool TryStartDodge(MovementTick tick)
        {
            AskedCount++;
            return _isAccepting;
        }
    }
}
