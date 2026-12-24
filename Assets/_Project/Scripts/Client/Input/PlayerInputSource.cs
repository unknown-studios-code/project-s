using ProjectS.Shared.Characters;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectS.Client.Input
{
    /// <summary>
    /// The local player's input: the Move action, read relative to where the camera looks, the camera's yaw as the
    /// aim yaw, and the presses of the Attack, Dodge and Jump actions. The Look action turns the camera (its Cinemachine
    /// input controller reads it), so the mouse turns the character through the aim yaw.
    /// </summary>
    public sealed class PlayerInputSource : MonoBehaviour, ICharacterInputProvider
    {
        [SerializeField]
        [Tooltip("The Player/Move action of InputSystemActions: the W, A, S and D keys, the arrows or the left stick.")]
        private InputActionReference _moveAction;

        [SerializeField]
        [Tooltip("The Player/Attack action of InputSystemActions: the left mouse button or the gamepad's west button.")]
        private InputActionReference _attackAction;

        [SerializeField]
        [Tooltip("The Player/Dodge action of InputSystemActions: either Shift key.")]
        private InputActionReference _dodgeAction;

        [SerializeField]
        [Tooltip("The Player/Jump action of InputSystemActions: the space bar or the gamepad's south button.")]
        private InputActionReference _jumpAction;

        [SerializeField]
        [Tooltip("The camera the player looks through (Main Camera); its yaw is the aim yaw.")]
        private Transform _camera;

        private bool _isAttackPressPending;
        private bool _isDodgePressPending;
        private bool _isJumpPressPending;

        private void OnEnable()
        {
            _moveAction.action.Enable();
            _attackAction.action.Enable();
            _dodgeAction.action.Enable();
            _jumpAction.action.Enable();
        }

        // Frames outnumber network ticks, so a press is kept until the next tick takes it instead of being missed.
        private void Update()
        {
            if (_attackAction.action.WasPressedThisFrame())
            {
                _isAttackPressPending = true;
            }

            // A held key is one press: only the frame it goes down counts, so holding it repeats neither dodge nor jump.
            if (_dodgeAction.action.WasPressedThisFrame())
            {
                _isDodgePressPending = true;
            }

            if (_jumpAction.action.WasPressedThisFrame())
            {
                _isJumpPressPending = true;
            }
        }

        private void OnDisable()
        {
            _moveAction.action.Disable();
            _attackAction.action.Disable();
            _dodgeAction.action.Disable();
            _jumpAction.action.Disable();
            _isAttackPressPending = false;
            _isDodgePressPending = false;
            _isJumpPressPending = false;
        }

        public MoveRequest GetMoveRequest()
        {
            float aimYawDegrees = _camera.eulerAngles.y;
            Vector2 input = _moveAction.action.ReadValue<Vector2>();
            Vector3 worldDirection = Quaternion.Euler(0f, aimYawDegrees, 0f) * new Vector3(input.x, 0f, input.y);
            MoveRequest request = MoveInputQuantization.ToRequest(
                new Vector2(worldDirection.x, worldDirection.z),
                aimYawDegrees
            );

            request = _isDodgePressPending ? request.WithDodge() : request;
            request = _isJumpPressPending ? request.WithJump() : request;
            _isDodgePressPending = false;
            _isJumpPressPending = false;
            return request;
        }

        public bool TryConsumeAttackPress()
        {
            bool wasPressed = _isAttackPressPending;
            _isAttackPressPending = false;
            return wasPressed;
        }
    }
}
