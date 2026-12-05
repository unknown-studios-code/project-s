using System;
using UnityEngine.UIElements;

namespace ProjectS.Client.UI.Debug
{
    /// <summary>
    /// The buttons and the status line of the forged request panel's layout, queried once when the panel is built.
    /// </summary>
    internal sealed class ForgedRequestView : IForgedRequestView, IDisposable
    {
        private const string ForgeMoveButtonName = "forge-move";
        private const string ForgeAttackOnCooldownButtonName = "forge-attack-on-cooldown";
        private const string ForgeAttackFromFutureButtonName = "forge-attack-from-future";
        private const string ForgeDodgeOnCooldownButtonName = "forge-dodge-on-cooldown";
        private const string StatusName = "forged-request-status";

        private readonly Button _forgeMoveButton;
        private readonly Button _forgeAttackOnCooldownButton;
        private readonly Button _forgeAttackFromFutureButton;
        private readonly Button _forgeDodgeOnCooldownButton;
        private readonly Label _statusLabel;

        public ForgedRequestView(VisualElement root)
        {
            _forgeMoveButton = root.Q<Button>(ForgeMoveButtonName);
            _forgeAttackOnCooldownButton = root.Q<Button>(ForgeAttackOnCooldownButtonName);
            _forgeAttackFromFutureButton = root.Q<Button>(ForgeAttackFromFutureButtonName);
            _forgeDodgeOnCooldownButton = root.Q<Button>(ForgeDodgeOnCooldownButtonName);
            _statusLabel = root.Q<Label>(StatusName);
            _forgeMoveButton.RegisterCallback<ClickEvent>(OnForgeMoveButtonClick);
            _forgeAttackOnCooldownButton.RegisterCallback<ClickEvent>(OnForgeAttackOnCooldownButtonClick);
            _forgeAttackFromFutureButton.RegisterCallback<ClickEvent>(OnForgeAttackFromFutureButtonClick);
            _forgeDodgeOnCooldownButton.RegisterCallback<ClickEvent>(OnForgeDodgeOnCooldownButtonClick);
        }

        public event Action ForgeMoveClicked;

        public event Action ForgeAttackOnCooldownClicked;

        public event Action ForgeAttackFromFutureClicked;

        public event Action ForgeDodgeOnCooldownClicked;

        public void Dispose()
        {
            _forgeMoveButton.UnregisterCallback<ClickEvent>(OnForgeMoveButtonClick);
            _forgeAttackOnCooldownButton.UnregisterCallback<ClickEvent>(OnForgeAttackOnCooldownButtonClick);
            _forgeAttackFromFutureButton.UnregisterCallback<ClickEvent>(OnForgeAttackFromFutureButtonClick);
            _forgeDodgeOnCooldownButton.UnregisterCallback<ClickEvent>(OnForgeDodgeOnCooldownButtonClick);
        }

        public void ShowStatus(string text)
        {
            _statusLabel.text = text;
        }

        private void OnForgeMoveButtonClick(ClickEvent click)
        {
            RaiseForgeMoveClicked();
        }

        private void OnForgeAttackOnCooldownButtonClick(ClickEvent click)
        {
            RaiseForgeAttackOnCooldownClicked();
        }

        private void OnForgeAttackFromFutureButtonClick(ClickEvent click)
        {
            RaiseForgeAttackFromFutureClicked();
        }

        private void OnForgeDodgeOnCooldownButtonClick(ClickEvent click)
        {
            RaiseForgeDodgeOnCooldownClicked();
        }

        private void RaiseForgeMoveClicked()
        {
            ForgeMoveClicked?.Invoke();
        }

        private void RaiseForgeAttackOnCooldownClicked()
        {
            ForgeAttackOnCooldownClicked?.Invoke();
        }

        private void RaiseForgeAttackFromFutureClicked()
        {
            ForgeAttackFromFutureClicked?.Invoke();
        }

        private void RaiseForgeDodgeOnCooldownClicked()
        {
            ForgeDodgeOnCooldownClicked?.Invoke();
        }
    }
}
