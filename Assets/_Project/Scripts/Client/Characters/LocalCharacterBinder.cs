using System;
using FishNet.Managing.Client;
using FishNet.Object;
using FishNet.Transporting;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Networking;
using ProjectS.Simulation.Characters;

namespace ProjectS.Client.Characters
{
    /// <summary>
    /// Gives every character this client sees the movement rules the server sent, and gives the character the local
    /// player owns its input and the camera. A character spawned before the settings arrive waits for them, and the
    /// owned one sends no input until it has both.
    /// </summary>
    internal sealed class LocalCharacterBinder : IDisposable
    {
        private readonly ClientManager _clientManager;
        private readonly ICharacterInputProvider _inputProvider;
        private readonly CharacterCameraRig _cameraRig;
        private MovementRules? _movementRules;
        private CharacterMovement _ownedCharacter;

        public LocalCharacterBinder(
            ClientManager clientManager,
            ICharacterInputProvider inputProvider,
            CharacterCameraRig cameraRig
        )
        {
            _clientManager = clientManager;
            _inputProvider = inputProvider;
            _cameraRig = cameraRig;

            _clientManager.RegisterBroadcast<PredictionSettingsBroadcast>(OnPredictionSettingsBroadcastReceived);
            _clientManager.Objects.OnSpawnedAdd += OnClientObjectsSpawnedAdd;
            _clientManager.Objects.OnSpawnedRemove += OnClientObjectsSpawnedRemove;
            _clientManager.Objects.OnSpawnedClear += OnClientObjectsSpawnedClear;
        }

        public void Dispose()
        {
            _clientManager.UnregisterBroadcast<PredictionSettingsBroadcast>(OnPredictionSettingsBroadcastReceived);
            _clientManager.Objects.OnSpawnedAdd -= OnClientObjectsSpawnedAdd;
            _clientManager.Objects.OnSpawnedRemove -= OnClientObjectsSpawnedRemove;
            _clientManager.Objects.OnSpawnedClear -= OnClientObjectsSpawnedClear;
        }

        private void OnPredictionSettingsBroadcastReceived(PredictionSettingsBroadcast settings, Channel channel)
        {
            _movementRules = new MovementRules(settings.ToMovementSettings());

            // Characters already spawned (other players, or this player's own) were waiting for the settings.
            foreach (NetworkObject spawned in _clientManager.Objects.Spawned.Values)
            {
                if (spawned.TryGetComponent(out CharacterMovement character))
                {
                    Bind(character);
                }
            }
        }

        // FishNet sets the owner before it raises this, but marks the object as client-initialized only afterwards,
        // so ownership is read from Owner.IsLocalClient rather than IsOwner.
        private void OnClientObjectsSpawnedAdd(int objectId, NetworkObject spawned)
        {
            if (!spawned.TryGetComponent(out CharacterMovement character))
            {
                return;
            }

            if (spawned.Owner.IsLocalClient)
            {
                _ownedCharacter = character;
                _cameraRig.Follow(character.Graphic);
            }

            Bind(character);
        }

        private void Bind(CharacterMovement character)
        {
            if (!_movementRules.HasValue)
            {
                return;
            }

            character.SetMovementRules(_movementRules.Value);
            if (character == _ownedCharacter)
            {
                character.SetInputProvider(_inputProvider);
            }
        }

        private void OnClientObjectsSpawnedRemove(int objectId, NetworkObject removed)
        {
            if (_ownedCharacter != null && removed.gameObject == _ownedCharacter.gameObject)
            {
                ForgetOwnedCharacter();
            }
        }

        // FishNet clears every spawned object at once when the connection stops, and the next connection sends the
        // settings again.
        private void OnClientObjectsSpawnedClear()
        {
            ForgetOwnedCharacter();
            _movementRules = null;
        }

        private void ForgetOwnedCharacter()
        {
            _ownedCharacter = null;
            _cameraRig.StopFollowing();
        }
    }
}
