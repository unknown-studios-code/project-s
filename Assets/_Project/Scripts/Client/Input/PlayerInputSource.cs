using ProjectS.Shared.Characters;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectS.Client.Input
{
    /// <summary>
    /// The local player's movement input: the Move action, read relative to where the camera looks, and the camera's
    /// yaw as the aim yaw. The Look action turns the camera (its Cinemachine input controller reads it), so the mouse
    /// turns the character through the aim yaw.
    /// </summary>
    public sealed class PlayerInputSource : MonoBehaviour, ICharacterInputProvider
    {
        [SerializeField]
        [Tooltip("The Player/Move action of InputSystemActions: the W, A, S and D keys, the arrows or the left stick.")]
        private InputActionReference _moveAction;

        [SerializeField]
        [Tooltip("The camera the player looks through (Main Camera); its yaw is the aim yaw.")]
        private Transform _camera;

        private void OnEnable()
        {
            _moveAction.action.Enable();
        }

        private void OnDisable()
        {
            _moveAction.action.Disable();
        }

        public MoveRequest GetMoveRequest()
        {
            float aimYawDegrees = _camera.eulerAngles.y;
            Vector2 input = _moveAction.action.ReadValue<Vector2>();
            Vector3 worldDirection = Quaternion.Euler(0f, aimYawDegrees, 0f) * new Vector3(input.x, 0f, input.y);
            return MoveInputQuantization.ToRequest(new Vector2(worldDirection.x, worldDirection.z), aimYawDegrees);
        }
    }
}
