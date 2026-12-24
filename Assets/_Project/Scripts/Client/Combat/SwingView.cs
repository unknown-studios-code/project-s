using ProjectS.Simulation.Combat;
using Unity.Profiling;
using UnityEngine;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// Shows the slash of a swing where its hitbox is, turned to the attack's aim, for as long as the hitbox is open. The
    /// Windup before it is the body's to show (<c>CharacterAnimationView</c>), so the slash means "this is hitting now".
    /// </summary>
    public sealed class SwingView : MonoBehaviour
    {
        private static readonly ProfilerMarker _updateMarker = new("SwingView.Update");

        [SerializeField]
        [Tooltip("The tracker of the character whose swings this view shows.")]
        private CombatActionTracker _actions;

        [SerializeField]
        [Tooltip("The pivot at the character's feet that holds the slash mesh; it turns to the attack's aim.")]
        private Transform _pivot;

        [SerializeField]
        [Tooltip("The slash, a mesh as wide and as far as the server's hitbox, shown during Active.")]
        private Renderer _slashRenderer;

        [SerializeField]
        [Tooltip("The trigger capsule the server checks hits against. Every character has the same one.")]
        private CapsuleCollider _hitCapsule;

        private void OnEnable()
        {
            _slashRenderer.enabled = false;
        }

        private void Update()
        {
            using (_updateMarker.Auto())
            {
                bool isHitboxOpen = _actions.GetTimeline().State == CombatActionState.Active;
                if (isHitboxOpen)
                {
                    // The character can turn during the swing; the hitbox keeps the aim the attack was sent with.
                    _pivot.rotation = _actions.AttackAim;
                }

                if (_slashRenderer.enabled != isHitboxOpen)
                {
                    _slashRenderer.enabled = isHitboxOpen;
                }
            }
        }

        private void OnDisable()
        {
            _slashRenderer.enabled = false;
        }

        /// <summary>Gets the ground a swing of this character hits, read from the slash and the body it shows.</summary>
        internal SwingFootprint GetFootprint()
        {
            return new SwingFootprint(_slashRenderer.localBounds, _hitCapsule.radius);
        }
    }
}
