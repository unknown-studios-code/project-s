// cspell:words hitbox
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Combat;
using Unity.Profiling;
using UnityEngine;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// Placeholder presentation of a swing: shows a mesh of the hitbox in front of the character, turned to the
    /// attack's aim, from the moment the attack starts on this client until its Active state ends. It follows the
    /// states the attack rules reach on this client's ticks, so it shows the same windows the server decides with.
    /// A refused attack hides it at once, and so does a dodge, which cancels a swing in its Windup.
    /// </summary>
    public sealed class SwingView : MonoBehaviour
    {
        private static readonly ProfilerMarker _updateMarker = new("SwingView.Update");

        [SerializeField]
        [Tooltip("The CharacterCombat whose swings this view shows.")]
        private CharacterCombat _combat;

        [SerializeField]
        [Tooltip("The pivot at the character's feet that holds the swing mesh; it turns to the attack's aim.")]
        private Transform _pivot;

        [SerializeField]
        [Tooltip("The placeholder mesh of the hitbox, shown during Windup and Active.")]
        private Renderer _swingRenderer;

        private CombatTimeline _timeline;
        private Quaternion _aim;
        private bool _isSwinging;

        private void OnEnable()
        {
            _combat.AttackStarted += OnCombatAttackStarted;
            _combat.AttackRejected += OnCombatAttackRejected;
            _combat.DodgeStarted += OnCombatDodgeStarted;
            Hide();
        }

        private void Update()
        {
            if (!_isSwinging)
            {
                return;
            }

            using (_updateMarker.Auto())
            {
                CombatActionState state = _combat.Rules.Value.AdvanceTo(_timeline, _combat.TimeManager.LocalTick).State;
                if (state is CombatActionState.Windup or CombatActionState.Active)
                {
                    // The character can turn during the swing; the hitbox keeps the aim the attack was sent with.
                    _pivot.rotation = _aim;
                    return;
                }

                Hide();
            }
        }

        private void OnDisable()
        {
            _combat.AttackStarted -= OnCombatAttackStarted;
            _combat.AttackRejected -= OnCombatAttackRejected;
            _combat.DodgeStarted -= OnCombatDodgeStarted;
            Hide();
        }

        private void OnCombatAttackStarted(ushort aimYaw)
        {
            // Until the server's settings arrive there are no timings to show a swing with.
            if (!_combat.Rules.HasValue)
            {
                return;
            }

            _timeline = _combat.Rules.Value.StartAttack(default, _combat.TimeManager.LocalTick);
            _aim = Quaternion.Euler(0f, MoveInputQuantization.ToYawDegrees(aimYaw), 0f);
            _pivot.rotation = _aim;
            _swingRenderer.enabled = true;
            _isSwinging = true;
        }

        private void OnCombatAttackRejected(AttackRejectionReason reason)
        {
            // Every reason means the same here: the server never started the swing this view shows.
            _ = reason;
            Hide();
        }

        private void OnCombatDodgeStarted()
        {
            // Dodge is refused during Active, so a swing still shown is in its Windup: the dodge cancelled it.
            Hide();
        }

        private void Hide()
        {
            _isSwinging = false;
            _swingRenderer.enabled = false;
        }
    }
}
