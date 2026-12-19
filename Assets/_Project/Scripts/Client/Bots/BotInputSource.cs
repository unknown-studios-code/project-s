using ProjectS.Shared.Characters;
using UnityEngine;

namespace ProjectS.Client.Bots
{
    /// <summary>
    /// A bot's input, in place of the player's devices: the owned character reads it through the same
    /// <see cref="ICharacterInputProvider"/> path, so a bot's movement, attack and dodge requests go out exactly as a
    /// player's do. It keeps the direction and aim of the last <see cref="BotIntent"/> until the next one, and turns
    /// each attack or dodge an intent asks for into one press, used up by the first tick that takes it.
    /// </summary>
    internal sealed class BotInputSource : ICharacterInputProvider
    {
        private Vector2 _direction;
        private float _aimYawDegrees;
        private bool _isAttackPressPending;
        private bool _isDodgePressPending;

        /// <summary>
        /// Takes a new intent: its direction and aim from now on, and its attack or dodge as one press.
        /// </summary>
        public void Apply(BotIntent intent)
        {
            _direction = intent.Direction;
            _aimYawDegrees = intent.AimYawDegrees;
            _isAttackPressPending |= intent.ShouldAttack;
            _isDodgePressPending |= intent.ShouldDodge;
        }

        public MoveRequest GetMoveRequest()
        {
            MoveRequest request = MoveInputQuantization.ToRequest(_direction, _aimYawDegrees);
            bool wasDodgePressed = _isDodgePressPending;
            _isDodgePressPending = false;
            return wasDodgePressed ? request.WithDodge() : request;
        }

        public bool TryConsumeAttackPress()
        {
            bool wasPressed = _isAttackPressPending;
            _isAttackPressPending = false;
            return wasPressed;
        }
    }
}
