using System;
using FishNet.Managing.Client;
using FishNet.Managing.Timing;
using FishNet.Object;
using FishNet.Transporting;
using ProjectS.Client.Combat;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Networking;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;

namespace ProjectS.Client.Characters
{
    /// <summary>
    /// Gives every character this client sees the movement, attack and dodge rules the server sent, and gives the
    /// character the local player owns its combat controller, which is also its movement input, and the camera. A
    /// character spawned before the settings arrive waits for them, and the owned one sends no input until it has both.
    /// </summary>
    internal sealed class LocalCharacterBinder : IDisposable
    {
        private readonly ClientManager _clientManager;
        private readonly TimeManager _timeManager;
        private readonly ICharacterInputProvider _inputProvider;
        private readonly CharacterCameraRig _cameraRig;
        private MovementRules? _movementRules;
        private AttackRules? _attackRules;
        private DodgeRules? _dodgeRules;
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
            StopCombatController();
        }

        private void OnPredictionSettingsBroadcastReceived(PredictionSettingsBroadcast settings, Channel channel)
        {
            _movementRules = new MovementRules(settings.ToMovementSettings());
            _attackRules = new AttackRules(settings.ToAttackTimings());
            _dodgeRules = new DodgeRules(settings.ToDodgeDefinition());

            // Characters already spawned (other players, or this player's own) were waiting for the settings.
            foreach (NetworkObject spawned in _clientManager.Objects.Spawned.Values)
            {
                if (spawned.TryGetComponent(out PlayerCharacter character))
                {
                    Bind(character);
                }
            }
        }

        // FishNet sets the owner before it raises this, but marks the object as client-initialized only afterwards,
        // so ownership is read from Owner.IsLocalClient rather than IsOwner.
        private void OnClientObjectsSpawnedAdd(int objectId, NetworkObject spawned)
        {
            if (!spawned.TryGetComponent(out PlayerCharacter character))
            {
                return;
            }

            if (spawned.Owner.IsLocalClient)
            {
                _ownedCharacter = character;
                _cameraRig.Follow(character.Movement.Graphic);
            }

            Bind(character);
        }

        private void Bind(PlayerCharacter character)
        {
            if (!_movementRules.HasValue)
            {
                return;
            }

            character.Movement.SetMovementRules(_movementRules.Value, _dodgeRules.Value);
            character.Combat.SetAttackRules(_attackRules.Value);
            character.Combat.SetDodgeRules(_dodgeRules.Value);
            if (character == _ownedCharacter)
            {
                StopCombatController();
                _combatController = new LocalCombatController(
                    character,
                    _inputProvider,
                    _attackRules.Value,
                    _dodgeRules.Value,
                    _timeManager
                );

                // The movement reads the player's input through the controller, which drops the dodges it refuses.
                character.Movement.SetInputProvider(_combatController);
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
            _attackRules = null;
            _dodgeRules = null;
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
