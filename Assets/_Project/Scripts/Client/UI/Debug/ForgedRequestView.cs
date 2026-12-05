using System;
using UnityEngine.UIElements;

namespace ProjectS.Client.UI.Debug
{
    /// <summary>
    /// The button and the status line of the forged request panel's layout, queried once when the panel is built.
    /// </summary>
    internal sealed class ForgedRequestView : IForgedRequestView, IDisposable
    {
        private const string ForgeMoveButtonName = "forge-move";
        private const string StatusName = "forged-request-status";

        private readonly Button _forgeMoveButton;
        private readonly Label _statusLabel;

        public ForgedRequestView(VisualElement root)
        {
            _forgeMoveButton = root.Q<Button>(ForgeMoveButtonName);
            _statusLabel = root.Q<Label>(StatusName);
            _forgeMoveButton.RegisterCallback<ClickEvent>(OnForgeMoveButtonClick);
        }

        public event Action ForgeMoveClicked;

        public void Dispose()
        {
            _forgeMoveButton.UnregisterCallback<ClickEvent>(OnForgeMoveButtonClick);
        }

        public void ShowStatus(string text)
        {
            _statusLabel.text = text;
        }

        private void OnForgeMoveButtonClick(ClickEvent click)
        {
            RaiseForgeMoveClicked();
        }

        private void RaiseForgeMoveClicked()
        {
            ForgeMoveClicked?.Invoke();
        }
    }
}
