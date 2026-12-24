using ProjectS.Shared.Combat;
using Unity.Cinemachine;
using UnityEngine;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// Shakes the player's camera for a hit, the harder the more damage it did. It sends a Cinemachine impulse that the
    /// camera's impulse listener turns into a short movement of the camera and never into a turn, because the way the
    /// camera looks is the way the player aims.
    /// </summary>
    public sealed class HitCameraShake : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("The impulse source on the character camera; it holds the shape and the length of a shake.")]
        private CinemachineImpulseSource _source;

        [SerializeField]
        [Tooltip("How far the camera moves when the player hits someone, in meters. 0.03 to 0.06 for 10 damage.")]
        private DamageScale _hitDealtMeters = new(0.045f, 0.1f);

        [SerializeField]
        [Tooltip("How far the camera moves when the player is hit, in meters. 0.1 to 0.15 for 10 damage.")]
        private DamageScale _hitTakenMeters = new(0.12f, 0.25f);

        public void ShakeHitDealt(HealthChange change)
        {
            Shake(_hitDealtMeters.GetStrength(change));
        }

        public void ShakeHitTaken(HealthChange change)
        {
            Shake(_hitTakenMeters.GetStrength(change));
        }

        private void Shake(float meters)
        {
            // Across the screen, where a small movement shows, and another way each time.
            float angle = Random.Range(0f, 2f * Mathf.PI);
            _source.GenerateImpulseWithVelocity(new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * meters);
        }
    }
}
