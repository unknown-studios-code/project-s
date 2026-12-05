using Unity.Cinemachine;
using UnityEngine;

namespace ProjectS.Client.Characters
{
    /// <summary>Points the player's Cinemachine camera at the character the player owns.</summary>
    public sealed class CharacterCameraRig : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("The Cinemachine camera that orbits the owned character.")]
        private CinemachineCamera _camera;

        [SerializeField]
        [Tooltip("The orbital follow of that camera, whose horizontal axis the Look action turns.")]
        private CinemachineOrbitalFollow _orbit;

        /// <summary>Starts following a character, from behind it.</summary>
        /// <param name="target">The character's smoothed graphic, so the camera moves every frame, not every tick.</param>
        public void Follow(Transform target)
        {
            _orbit.HorizontalAxis.Value = target.eulerAngles.y;
            _camera.Follow = target;

            // Cut to the new target instead of sweeping from wherever the camera was.
            _camera.PreviousStateIsValid = false;
        }

        public void StopFollowing()
        {
            _camera.Follow = null;
        }
    }
}
