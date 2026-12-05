using FishNet.Managing;
using FishNet.Object;
using ProjectS.Client.Input;
using ProjectS.Shared.Characters;
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectS.Client.UI.Debug
{
    /// <summary>
    /// Lets the developer send, in development builds, a request a modified client could send, to watch the server
    /// reject it in Multiplayer Play Mode. The forged request goes through the owned character's own input path, so
    /// it reaches the server exactly as a real one would. It sits on a client-only object of the bootstrap scene; no
    /// client code references it.
    /// </summary>
    public sealed class ForgedRequestDebugPanel : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("The UIDocument that shows the forged request panel's layout.")]
        private UIDocument _document;

        [SerializeField]
        [Tooltip("The NetworkManager of the bootstrap scene.")]
        private NetworkManager _networkManager;

        [SerializeField]
        [Tooltip("The local player's input, which passes through between forged requests.")]
        private PlayerInputSource _playerInput;

        private ForgedMoveInputProvider _forgedInput;
        private ForgedRequestView _view;
        private ForgedRequestPresenter _presenter;

        private void OnEnable()
        {
            _forgedInput = new ForgedMoveInputProvider(_playerInput);
            _view = new ForgedRequestView(_document.rootVisualElement);
            _presenter = new ForgedRequestPresenter(_view);
            _view.ForgeMoveClicked += OnViewForgeMoveClicked;
        }

        private void OnDisable()
        {
            _view.ForgeMoveClicked -= OnViewForgeMoveClicked;
            _view.Dispose();
        }

        private void OnViewForgeMoveClicked()
        {
            CharacterMovement ownedCharacter = FindOwnedCharacter();
            if (ownedCharacter == null)
            {
                _presenter.ShowNoOwnedCharacter();
                return;
            }

            // When the character spawns again, the binder gives it the player's input and removes the forger until
            // the next click installs it again.
            ownedCharacter.SetInputProvider(_forgedInput);
            _forgedInput.QueueForgedMove();
            _presenter.ShowForgedMoveQueued(_networkManager.TimeManager.Tick);
        }

        private CharacterMovement FindOwnedCharacter()
        {
            foreach (NetworkObject spawned in _networkManager.ClientManager.Objects.Spawned.Values)
            {
                if (spawned.IsOwner && spawned.TryGetComponent(out CharacterMovement character))
                {
                    return character;
                }
            }

            return null;
        }
    }
}
