using System;
using FishNet.Managing.Timing;
using ProjectS.Client.Combat;
using ProjectS.Shared.Characters;

namespace ProjectS.Client.Characters
{
    /// <summary>
    /// Gives the character the local player owns its combat controller, which is also its movement input, and the camera.
    /// </summary>
    internal sealed class LocalCharacterBinder : IDisposable
    {
        private readonly CharacterRoster _roster;
        private readonly TimeManager _timeManager;
        private readonly ICharacterInputProvider _inputProvider;
        private readonly CharacterCameraRig _cameraRig;
        private LocalCombatController _combatController;

        public LocalCharacterBinder(
            CharacterRoster roster,
            TimeManager timeManager,
            ICharacterInputProvider inputProvider,
            CharacterCameraRig cameraRig
        )
        {
            _roster = roster;
            _timeManager = timeManager;
            _inputProvider = inputProvider;
            _cameraRig = cameraRig;
            _roster.CharacterJoined += OnRosterCharacterJoined;
            _roster.CharacterLeft += OnRosterCharacterLeft;
        }

        public void Dispose()
        {
            _roster.CharacterJoined -= OnRosterCharacterJoined;
            _roster.CharacterLeft -= OnRosterCharacterLeft;
            StopCombatController();
        }

        private void OnRosterCharacterJoined(RosterMember member)
        {
            if (!member.IsMine)
            {
                return;
            }

            StopCombatController();
            CharacterMovement movement = member.Character.Movement;
            _cameraRig.Follow(movement.Graphic);
            _combatController = new LocalCombatController(
                member.Character,
                _inputProvider,
                member.Character.Combat.Rules,
                _timeManager
            );

            // The movement reads the player's input through the controller, which drops the dodges it refuses.
            movement.SetInputProvider(_combatController);
        }

        private void OnRosterCharacterLeft(RosterMember member)
        {
            if (member.IsMine)
            {
                StopCombatController();
                _cameraRig.StopFollowing();
            }
        }

        private void StopCombatController()
        {
            _combatController?.Dispose();
            _combatController = null;
        }
    }
}
