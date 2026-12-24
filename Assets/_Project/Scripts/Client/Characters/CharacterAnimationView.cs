using ProjectS.Client.Combat;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using Unity.Profiling;
using UnityEngine;

namespace ProjectS.Client.Characters
{
    /// <summary>
    /// Shows what a character is doing with its body, and is the only thing that drives its Animator: the legs follow the
    /// movement on screen, a jump follows the body off the ground and back, a swing and a dodge follow the server's timings
    /// tick by tick, a hit adds a flinch on top, and a dead character falls and stays down until its respawn. The Animator decides nothing; its controller has no
    /// transitions, and this view names each state it plays.
    /// </summary>
    /// <remarks>
    /// A hit pauses the pose for a moment (<see cref="PoseHold"/>). Only the pose: the character moves on, and the network
    /// simulation does not know.
    /// The Animator is off in the prefab and on only while this view is enabled, so where the view does not run (the
    /// dedicated server, bots) nothing animates.
    /// </remarks>
    public sealed class CharacterAnimationView : MonoBehaviour
    {
        // The layers of AC_PlayerBase, in the order scripts/player-animations/import-clips.cs builds them.
        private const int BodyLayer = 0;
        private const int StandingSwingLayer = 1;
        private const int UpperBodySwingLayer = 2;
        private const int HitLayer = 3;

        private const float DodgeBlendSeconds = 0.05f;
        private const float JumpBlendSeconds = 0.06f;
        private const float LocomotionBlendSeconds = 0.12f;
        private const float DeathBlendSeconds = 0.08f;
        private const float SwingStartBlendSeconds = 0.06f;
        private const float SwingEndBlendSeconds = 0.12f;
        private const float HitBlendSeconds = 0.02f;

        // How long the legs take to leave a standing swing for a jump, and to return to it on landing.
        private const float StandingSwingBlendSeconds = 0.1f;

        // From here up the legs run and only the upper body swings; below it the whole body takes part.
        private const float RunningMetersPerSecond = 2f;

        private static readonly ProfilerMarker _updateMarker = new("CharacterAnimationView.Update");
        private static readonly int _locomotionState = Animator.StringToHash("Locomotion");
        private static readonly int _dodgeState = Animator.StringToHash("Dodge");
        private static readonly int _jumpState = Animator.StringToHash("Jump");
        private static readonly int _deathState = Animator.StringToHash("Death");
        private static readonly int _swingState = Animator.StringToHash("Swing");
        private static readonly int _hitState = Animator.StringToHash("Hit");
        private static readonly int _emptyState = Animator.StringToHash("Empty");
        private static readonly int _velocityRightId = Animator.StringToHash("VelocityRight");
        private static readonly int _velocityForwardId = Animator.StringToHash("VelocityForward");
        private static readonly int _swingTimeId = Animator.StringToHash("SwingTime");
        private static readonly int _dodgeTimeId = Animator.StringToHash("DodgeTime");
        private static readonly int _jumpTimeId = Animator.StringToHash("JumpTime");

        [SerializeField]
        [Tooltip("The Animator on the character's smoothed graphic. It is off in the prefab; this view turns it on.")]
        private Animator _animator;

        [SerializeField]
        [Tooltip("The tracker of this character's attacks and dodges.")]
        private CombatActionTracker _actions;

        [SerializeField]
        [Tooltip("The CharacterCombat of this character, for the timings the server sent.")]
        private CharacterCombat _combat;

        [SerializeField]
        [Tooltip("The CharacterMovement of this character, for its jumps.")]
        private CharacterMovement _movement;

        [SerializeField]
        [Tooltip("The CharacterHealth of this character, for its flinches and its death.")]
        private CharacterHealth _health;

        [SerializeField]
        [Tooltip(
            "How long a hit pauses the pose, in seconds. 0.05 to 0.12 for 10 damage; 0.2 is the most it can fall behind."
        )]
        private DamageScale _hitHoldSeconds = new(0.08f, 0.15f);

        private Transform _graphic;
        private GroundVelocity _velocity;
        private ShownJump _jump;
        private PoseHold _hold;
        private int _bodyState;
        private bool _isSwinging;
        private float _standingSwingWeight;

        private void Awake()
        {
            _graphic = _animator.transform;
        }

        private void OnEnable()
        {
            _health.HealthChanged += OnCharacterHealthChanged;
            _velocity = new GroundVelocity(_graphic.position);
            _jump = new ShownJump(_graphic.position.y);
            _hold = new PoseHold(Time.time);
            _bodyState = _locomotionState;
            _isSwinging = false;
            _standingSwingWeight = 1f;
            _animator.enabled = true;
        }

        private void Update()
        {
            using (_updateMarker.Auto())
            {
                _hold.AdvanceTo(Time.time);
                _animator.speed = _hold.IsHeld ? 0f : 1f;
                if (_hold.IsHeld)
                {
                    _velocity.HoldAt(_graphic.position);
                    return;
                }

                CombatTimeline action = _actions.GetTimeline();
                ShowMovement();
                ShowBody(action);
                ShowSwing(action);
            }
        }

        private void OnDisable()
        {
            _health.HealthChanged -= OnCharacterHealthChanged;
            _animator.enabled = false;
        }

        /// <summary>Pauses the pose for the hit it just dealt or took, the longer the more damage it did.</summary>
        public void HoldPose(HealthChange change)
        {
            _hold.Start(Time.time, _hitHoldSeconds.GetStrength(change));
        }

        private void ShowMovement()
        {
            _velocity.MoveTo(_graphic.position, Time.deltaTime);
            Vector2 velocity = _velocity.GetRelativeTo(_graphic.eulerAngles.y);
            _animator.SetFloat(_velocityRightId, velocity.x);
            _animator.SetFloat(_velocityForwardId, velocity.y);
            ShowJump();

            // In the air the legs belong to the jump, so a swing keeps to the upper body there as it does over a run.
            float target = _jump.IsInAir ? 0f : 1f;
            float maximumChange = Time.deltaTime / StandingSwingBlendSeconds;
            _standingSwingWeight = Mathf.MoveTowards(_standingSwingWeight, target, maximumChange);
            float standing = 1f - Mathf.Clamp01(velocity.magnitude / RunningMetersPerSecond);
            _animator.SetLayerWeight(StandingSwingLayer, standing * _standingSwingWeight);
        }

        private void ShowJump()
        {
            bool isInAir = _movement.Phase == MovementPhase.Airborne;
            _jump.MoveTo(_graphic.position.y, isInAir ? null : _movement.transform.position.y, Time.time);
            if (_jump.IsInAir && _movement.Rules.HasValue)
            {
                double airTimeSeconds =
                    _movement.Rules.Value.Jump.Definition.AirTimeTicks * _combat.TimeManager.TickDelta;
                float shownSeconds = _jump.GetSecondsInAir(Time.time - _hold.LagSeconds);
                _animator.SetFloat(_jumpTimeId, Mathf.Clamp01(shownSeconds / (float)airTimeSeconds));
            }
        }

        private void ShowBody(CombatTimeline action)
        {
            if (_health.IsDead)
            {
                PlayBody(_deathState, DeathBlendSeconds);
            }
            else if (action.State == CombatActionState.Dodge)
            {
                float dodgeTicks = _combat.DodgeRules.Value.Definition.InvulnerabilityTicks;
                _animator.SetFloat(_dodgeTimeId, GetShownTicksSince(action.LastDodgeStartTick) / dodgeTicks);
                PlayBody(_dodgeState, DodgeBlendSeconds);
            }
            else if (_jump.IsInAir)
            {
                PlayBody(_jumpState, JumpBlendSeconds);
            }
            else
            {
                // After a respawn it stands at its new place at once, instead of getting up from where it fell.
                PlayBody(_locomotionState, _bodyState == _deathState ? 0f : LocomotionBlendSeconds);
            }
        }

        private void PlayBody(int state, float blendSeconds)
        {
            if (_bodyState == state)
            {
                return;
            }

            _bodyState = state;
            _animator.CrossFadeInFixedTime(state, blendSeconds, BodyLayer, 0f);
        }

        private void ShowSwing(CombatTimeline action)
        {
            bool isSwinging =
                action.State is CombatActionState.Windup or CombatActionState.Active or CombatActionState.Recovery;
            if (isSwinging)
            {
                float elapsedTicks = GetShownTicksSince(action.LastAttackStartTick);
                float clipTime = SwingClipTime.GetNormalizedTime(_combat.Rules.Value.Timings, elapsedTicks);
                _animator.SetFloat(_swingTimeId, clipTime);
            }

            if (isSwinging == _isSwinging)
            {
                return;
            }

            _isSwinging = isSwinging;
            int state = isSwinging ? _swingState : _emptyState;
            float blendSeconds = isSwinging ? SwingStartBlendSeconds : SwingEndBlendSeconds;
            _animator.CrossFadeInFixedTime(state, blendSeconds, StandingSwingLayer);
            _animator.CrossFadeInFixedTime(state, blendSeconds, UpperBodySwingLayer);
        }

        // The pose of an action trails the server's timeline by what a hit held it back.
        private float GetShownTicksSince(uint startTick)
        {
            float lagTicks = _hold.LagSeconds / (float)_combat.TimeManager.TickDelta;
            return Mathf.Max(0f, _actions.GetTicksSince(startTick) - lagTicks);
        }

        private void OnCharacterHealthChanged(HealthChange change)
        {
            if (!change.IsDamage)
            {
                // A respawn: what the body did before belongs to where it fell.
                _hold = new PoseHold(Time.time);
                return;
            }

            HoldPose(change);
            if (change.Current > 0)
            {
                _animator.CrossFadeInFixedTime(_hitState, HitBlendSeconds, HitLayer, 0f);
            }
        }
    }
}
