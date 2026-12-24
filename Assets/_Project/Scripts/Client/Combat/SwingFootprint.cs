using UnityEngine;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// The ground a swing hits, in front of the character that swings: a circle as far and as wide as its slash, which is
    /// built from the server's hitbox, and wider by the body it has to touch.
    /// </summary>
    internal readonly struct SwingFootprint
    {
        private readonly float _reachMeters;
        private readonly float _radiusMeters;

        /// <param name="slash">The bounds of the slash mesh, whose origin is at the character's feet and faces world Z.</param>
        /// <param name="bodyRadiusMeters">The radius of the capsule hits are checked against.</param>
        public SwingFootprint(Bounds slash, float bodyRadiusMeters)
        {
            // The slash is a tilted disc, so only its depth is the full diameter of the hitbox.
            _reachMeters = slash.center.z;
            _radiusMeters = slash.extents.z + bodyRadiusMeters;
        }

        /// <param name="swing">Where the swing is and which way it goes.</param>
        /// <param name="position">Where the body stands, in world space. Its height does not matter: the arena is flat.</param>
        /// <param name="marginMeters">How far outside the hitbox still counts. Zero is exactly what the server hits.</param>
        /// <returns>True when the swing reaches the body, or misses it by no more than the margin.</returns>
        public bool Contains(ShownSwing swing, Vector3 position, float marginMeters = 0f)
        {
            Vector3 center = swing.Position + (swing.Aim * Vector3.forward * _reachMeters);
            var offset = Vector3.ProjectOnPlane(position - center, Vector3.up);
            float limitMeters = _radiusMeters + marginMeters;
            return offset.sqrMagnitude <= limitMeters * limitMeters;
        }
    }
}
