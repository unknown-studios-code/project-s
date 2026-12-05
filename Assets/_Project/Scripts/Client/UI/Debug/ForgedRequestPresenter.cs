using System.Globalization;

namespace ProjectS.Client.UI.Debug
{
    /// <summary>Decides what the forged request panel says after each forged request the developer sends.</summary>
    internal sealed class ForgedRequestPresenter
    {
        private const string NoOwnedCharacterText = "No owned character yet: connect and wait for the spawn.";
        private const string ForgedMoveQueuedText = "Forged move queued at tick ";
        private const string ForgedMoveHintText = "; the server log should show its rejection.";

        private readonly IForgedRequestView _view;

        public ForgedRequestPresenter(IForgedRequestView view)
        {
            _view = view;
        }

        public void ShowNoOwnedCharacter()
        {
            _view.ShowStatus(NoOwnedCharacterText);
        }

        public void ShowForgedMoveQueued(uint tick)
        {
            _view.ShowStatus(ForgedMoveQueuedText + tick.ToString(CultureInfo.InvariantCulture) + ForgedMoveHintText);
        }
    }
}
