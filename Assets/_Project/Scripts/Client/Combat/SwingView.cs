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
        [Tooltip("The smoothed body on screen (Graphic): the slash rises and falls with it in a jump.")]
        private Transform _graphic;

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
                    ShowAtBodyHeight();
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

        // The slash stands on the ground where the movement is, and the body on screen trails that. Over the ground the
        // difference is a step; in a jump it would be the height of a knee or more.
        private void ShowAtBodyHeight()
        {
            Vector3 position = _pivot.position;
            position.y = _graphic.position.y;
            _pivot.position = position;
        }

        /// <summary>Gets the ground a swing of this character hits, read from the slash and the body it shows.</summary>
        internal SwingFootprint GetFootprint()
        {
            return new SwingFootprint(_slashRenderer.localBounds, _hitCapsule.radius);
        }
    }
}
