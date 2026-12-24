using UnityEngine;

namespace ProjectS.Client.Characters
{
    /// <summary>
    /// How fast a character moves over the ground on this screen, measured from where it is shown each frame and damped,
    /// so the small corrections that arrive each tick do not shake its legs. A teleport, such as a respawn, stands still.
    /// </summary>
    internal struct GroundVelocity
    {
        // Several times the speed of a dodge, which is the fastest a character moves by itself.
        private const float TeleportMetersPerSecond = 40f;
        private const float DampingSeconds = 0.04f;

        private Vector3 _position;
        private Vector2 _metersPerSecond;

        /// <summary>Starts from a character standing at a position.</summary>
        public GroundVelocity(Vector3 position)
        {
            _position = position;
            _metersPerSecond = Vector2.zero;
        }

        /// <summary>Takes in where the character is shown now.</summary>
        /// <param name="position">The position on screen, in world space.</param>
        /// <param name="deltaSeconds">Seconds since the last call. Nothing changes when no time has passed.</param>
        public void MoveTo(Vector3 position, float deltaSeconds)
        {
            if (deltaSeconds <= 0f)
            {
                return;
            }

            Vector3 step = (position - _position) / deltaSeconds;
            _position = position;
            var shown = new Vector2(step.x, step.z);
            _metersPerSecond =
                shown.sqrMagnitude > TeleportMetersPerSecond * TeleportMetersPerSecond
                    ? Vector2.zero
                    : Vector2.Lerp(shown, _metersPerSecond, Mathf.Exp(-deltaSeconds / DampingSeconds));
        }

        /// <summary>
        /// Takes in where the character is while its pose is paused: it keeps the velocity it had, and the ground it
        /// covered meanwhile does not count as speed once the pose goes on.
        /// </summary>
        /// <param name="position">The position on screen, in world space.</param>
        public void HoldAt(Vector3 position)
        {
            _position = position;
        }

        /// <summary>Gets the velocity as seen by a character facing a yaw.</summary>
        /// <param name="yawDegrees">The way the character faces, in degrees clockwise from world Z.</param>
        /// <returns>Meters per second to the character's right in x, and to its front in y.</returns>
        public readonly Vector2 GetRelativeTo(float yawDegrees)
        {
            float radians = yawDegrees * Mathf.Deg2Rad;
            float sine = Mathf.Sin(radians);
            float cosine = Mathf.Cos(radians);
            return new Vector2(
                (_metersPerSecond.x * cosine) - (_metersPerSecond.y * sine),
                (_metersPerSecond.x * sine) + (_metersPerSecond.y * cosine)
            );
        }
    }
}
