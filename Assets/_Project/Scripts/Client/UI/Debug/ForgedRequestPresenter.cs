using System.Globalization;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Combat;

namespace ProjectS.Client.UI.Debug
{
    /// <summary>Decides what the forged request panel says after each forged request the developer sends.</summary>
    internal sealed class ForgedRequestPresenter
    {
        private const string NoOwnedCharacterText = "No owned character yet: connect and wait for the spawn.";
        private const string ForgedMoveQueuedText = "Forged move queued at tick ";
        private const string ForgedMoveHintText = "; the server log should show its rejection.";
        private const string AttackSentText = "Attack sent at tick ";
        private const string CooldownAttackQueuedText = "; a forged one follows once it ends, inside its cooldown.";
        private const string ForgedAttackSentText = "Forged attack sent at tick ";
        private const string ExpectedRejectionText = "; the server log should show ";
        private const string NoCooldownWindowText =
            "The cooldown ends with the recovery: no tick is both idle and on cooldown to forge an attack in.";
        private const string DodgeQueuedText = "Dodge queued at tick ";
        private const string CooldownDodgeQueuedText =
            "; a forged one follows inside its cooldown, which the server log should show as ";
        private const string NoDodgeCooldownWindowText =
            "The dodge cooldown ends with its window: no tick is both out of the dodge and on cooldown to forge one in.";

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

        public void ShowCooldownAttackQueued(uint attackTick)
        {
            _view.ShowStatus(
                AttackSentText + attackTick.ToString(CultureInfo.InvariantCulture) + CooldownAttackQueuedText
            );
        }

        public void ShowForgedAttackSent(uint tick, AttackRejectionReason expectedRejection)
        {
            _view.ShowStatus(
                ForgedAttackSentText
                    + tick.ToString(CultureInfo.InvariantCulture)
                    + ExpectedRejectionText
                    + expectedRejection.ToString()
                    + "."
            );
        }

        public void ShowNoCooldownWindow()
        {
            _view.ShowStatus(NoCooldownWindowText);
        }

        public void ShowDodgeOnCooldownQueued(uint tick)
        {
            _view.ShowStatus(
                DodgeQueuedText
                    + tick.ToString(CultureInfo.InvariantCulture)
                    + CooldownDodgeQueuedText
                    + nameof(CombatActionCheck.OnCooldown)
                    + "."
            );
        }

        public void ShowNoDodgeCooldownWindow()
        {
            _view.ShowStatus(NoDodgeCooldownWindowText);
        }
    }
}
