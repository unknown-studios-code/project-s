using System;
using FishNet.Managing.Client;
using FishNet.Managing.Timing;
using FishNet.Object;
using ProjectS.Client.Combat;
using ProjectS.Shared.Characters;

namespace ProjectS.Client.Characters
{
    /// <summary>
    /// Gives the character the local player owns its combat controller, which is also its movement input, and the camera.
    /// </summary>
    internal sealed class LocalCharacterBinder : IDisposable
    {
        private readonly ClientManager _clientManager;
        private readonly TimeManager _timeManager;
        private readonly ICharacterInputProvider _inputProvider;
        private readonly CharacterCameraRig _cameraRig;
        private PlayerCharacter _ownedCharacter;
        private LocalCombatController _combatController;

        public LocalCharacterBinder(
            ClientManager clientManager,
            ICharacterInputProvider inputProvider,
            CharacterCameraRig cameraRig
        )
        {
            _clientManager = clientManager;
            _timeManager = clientManager.NetworkManager.TimeManager;
            _inputProvider = inputProvider;
            _cameraRig = cameraRig;

            _clientManager.Objects.OnSpawnedAdd += OnClientObjectsSpawnedAdd;
            _clientManager.Objects.OnSpawnedRemove += OnClientObjectsSpawnedRemove;
            _clientManager.Objects.OnSpawnedClear += OnClientObjectsSpawnedClear;
        }

        public void Dispose()
        {
            _clientManager.Objects.OnSpawnedAdd -= OnClientObjectsSpawnedAdd;
            _clientManager.Objects.OnSpawnedRemove -= OnClientObjectsSpawnedRemove;
            _clientManager.Objects.OnSpawnedClear -= OnClientObjectsSpawnedClear;
            StopCombatController();
        }

        // FishNet sets the owner before it raises this, but marks the object as client-initialized only afterwards,
        // so ownership is read from Owner.IsLocalClient rather than IsOwner.
        private void OnClientObjectsSpawnedAdd(int objectId, NetworkObject spawned)
        {
            if (!spawned.Owner.IsLocalClient || !spawned.TryGetComponent(out PlayerCharacter character))
            {
                return;
            }

            StopCombatController();
            _ownedCharacter = character;
            _cameraRig.Follow(character.Movement.Graphic);
            _combatController = new LocalCombatController(
                character,
                _inputProvider,
                character.Combat.Rules,
                _timeManager
            );

            // The movement reads the player's input through the controller, which drops the dodges it refuses.
            character.Movement.SetInputProvider(_combatController);
        }

        private void OnClientObjectsSpawnedRemove(int objectId, NetworkObject removed)
        {
            if (_ownedCharacter != null && removed.gameObject == _ownedCharacter.gameObject)
            {
                ForgetOwnedCharacter();
            }
        }

        // FishNet clears every spawned object at once when the connection stops.
        private void OnClientObjectsSpawnedClear()
        {
            ForgetOwnedCharacter();
        }

        private void ForgetOwnedCharacter()
        {
            _ownedCharacter = null;
            StopCombatController();
            _cameraRig.StopFollowing();
        }

        private void StopCombatController()
        {
            _combatController?.Dispose();
            _combatController = null;
        }
    }
}
