using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using Unity.Profiling;
using UnityEngine;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// Moves a character from its owner's input with client prediction. Every tick the owner builds a
    /// <see cref="MoveRequest"/> and moves at once; the server runs the same <see cref="MovementRules"/> on the input
    /// it receives, validates the tick, and sends back the state the owner corrects to. Each tick moves the root by
    /// the rules and turns it to the requested yaw (<see cref="CharacterMotor"/>); the <see cref="Graphic"/> child is
    /// smoothed toward the root between ticks, so corrections blend in. A dodge the server's
    /// <see cref="IDodgeValidator"/> accepts starts a <see cref="DodgeDash"/>, which moves the character instead of
    /// running until the dodge's window ends. A jump the <see cref="IMovementValidator"/> accepts lifts it off the ground.
    /// </summary>
    /// <remarks>
    /// The server binds the character with <see cref="BindServer"/> and <see cref="BindDodge"/> before it spawns. On a
    /// client the character moves once <see cref="SetMovementRules"/> has given it the server's settings, and its owner
    /// sends input once <see cref="SetInputProvider"/> has given it a source; until then the owner sends a request
    /// that holds still. A dead character holds still: its owner sends no input and the server ignores what arrives
    /// without logging it, except a dodge, which the dodge validator refuses and logs. One that dies in the air still
    /// falls to the ground.
    /// </remarks>
    public class CharacterMovement : NetworkBehaviour
    {
        private static readonly ProfilerMarker _moveMarker = new("CharacterMovement.Move");

        [SerializeField]
        [Tooltip("The CharacterController on the character's root, which each movement tick moves.")]
        private CharacterController _characterController;

        [SerializeField]
        [Tooltip("The child that shows the character; its NetworkTickSmoother smooths it between ticks.")]
        private Transform _graphic;

        [SerializeField]
        [Tooltip("The CharacterHealth on this character; a dead character does not move.")]
        private CharacterHealth _health;

        [SerializeField]
        [Tooltip("The CharacterCombat on this character, which shows the dodges this movement starts.")]
        private CharacterCombat _combat;

        private CharacterMotor _motor;
        private ICharacterInputProvider _inputProvider;
        private IMovementValidator _validator;
        private IDodgeValidator _dodgeValidator;
        private CharacterId _characterId;
        private ForwardedJump _forwardedJump;

        /// <summary>
        /// Gets the child that shows the character, smoothed between ticks. A camera follows it rather than the
        /// root, which moves in one step per tick.
        /// </summary>
        public Transform Graphic => _graphic;

        /// <summary>
        /// Gets how the character's body moves as the last tick left it, on every side that runs the character. It
        /// decides whether a jump or a dodge may start on the next tick.
        /// </summary>
        public MovementPhase Phase => Motor.Phase;

        /// <summary>Gets the rules the character moves by; null until <see cref="SetMovementRules"/> or the server's binding.</summary>
        public MovementRules? Rules => Motor.Rules;

        // The server binds a character before it spawns, so the first use creates it rather than a network callback.
        private CharacterMotor Motor => _motor ??= new CharacterMotor(_characterController);

        /// <inheritdoc/>
        public override void OnStartNetwork()
        {
            TimeManager.OnTick += OnTimeManagerTick;
        }

        /// <inheritdoc/>
        public override void OnStopNetwork()
        {
            TimeManager.OnTick -= OnTimeManagerTick;
            Motor.Stop();
            _forwardedJump = default;
        }

        /// <inheritdoc/>
        public override void OnStopServer()
        {
            // The pool hands this object to the next player, who must not inherit this character's server binding.
            Motor.SetMovementRules(null);
            _validator = null;
            _dodgeValidator = null;
            _characterId = default;
        }

        /// <inheritdoc/>
        public override void OnStopClient()
        {
            // The pool hands this object to the next character, which the client binds again when it spawns.
            Motor.SetMovementRules(null);
            _inputProvider = null;
        }

        /// <summary>Gives the character, before the server spawns it, what the server moves and checks it with.</summary>
        /// <param name="id">The character's ID, named in every rejection the validator logs.</param>
        /// <param name="validator">The server's check of every movement tick.</param>
        /// <param name="rules">The rules built from the server config's movement section.</param>
        [Server(UseIsStarted = true)]
        public void BindServer(CharacterId id, IMovementValidator validator, MovementRules rules)
        {
            _characterId = id;
            _validator = validator;
            Motor.SetMovementRules(rules);
        }

        /// <summary>Gives the character, after <see cref="BindServer"/> and before the spawn, what decides its dodges.</summary>
        /// <param name="validator">The server's decision on each dodge the owner asks for.</param>
        /// <param name="rules">The dodge rules built from the server config, which the dash follows.</param>
        [Server(UseIsStarted = true)]
        public void BindDodge(IDodgeValidator validator, DodgeRules rules)
        {
            _dodgeValidator = validator;
            Motor.SetDodgeRules(rules);
        }

        /// <summary>Gives the character the rules a client predicts with, built from the settings the server sent.</summary>
        /// <param name="rules">The rules, with the server's running speed and jump.</param>
        /// <param name="dodgeRules">The dodge rules, with the server's invulnerability and dash distance.</param>
        public void SetMovementRules(MovementRules rules, DodgeRules dodgeRules)
        {
            Motor.SetMovementRules(rules);
            Motor.SetDodgeRules(dodgeRules);
        }

        /// <summary>
        /// Gives the character the source of its owner's input, asked once per tick. Every dodge and jump its requests carry is
        /// predicted, so the source keeps only the presses the server would accept.
        /// </summary>
        /// <param name="inputProvider">The source of each tick's movement request.</param>
        public void SetInputProvider(ICharacterInputProvider inputProvider)
        {
            _inputProvider = inputProvider;
        }

        /// <summary>
        /// Moves the character to a pose at once, as a respawn does, ending any dash or jump. The reconcile of the next tick
        /// carries the new pose to the owner, which corrects to it.
        /// </summary>
        /// <param name="pose">The position and rotation to take.</param>
        [Server]
        public void Teleport(Pose pose)
        {
            Motor.Stop();
            Motor.SetPose(pose);
        }

        /// <summary>
        /// Sends the character's state at the end of the tick: from the server, the state owners correct to; on a
        /// client, the local copy FishNet uses when a server state is lost.
        /// </summary>
        public override void CreateReconcile()
        {
            ReconcileMove(Motor.GetState());
        }

        private void OnTimeManagerTick()
        {
            // Lost inputs hold a dash back while its invulnerability runs out, so a character can die with some of it left.
            // The body no longer moves then, and the reconcile must not tell the clients that it still dashes.
            if (_health.IsDead)
            {
                Motor.EndDash();
            }

            ReplicateMove(BuildRequest());
            CreateReconcile();
        }

        private MoveRequest BuildRequest()
        {
            // Only the owner's request is used: FishNet runs received input on the server and the other clients.
            if (!IsOwner)
            {
                return default;
            }

            // The source is asked while dead too, so a press made then is used up instead of dodging after respawn.
            bool hasInput = _inputProvider != null && Rules.HasValue;
            MoveRequest request = hasInput ? _inputProvider.GetMoveRequest() : default;
            return hasInput && !_health.IsDead ? request : new MoveRequest(0, 0, Motor.Yaw);
        }

        [Replicate]
        private void ReplicateMove(
            MoveRequest request,
            ReplicateState state = ReplicateState.Invalid,
            Channel channel = Channel.Unreliable
        )
        {
            // FishNet requires the channel in the signature; movement runs the same on every channel.
            _ = channel;

            using (_moveMarker.Auto())
            {
                // A tick whose input is unknown (lost, late, or not received yet) holds the character where it is.
                if (state.ContainsCreated() && Rules.HasValue)
                {
                    Move(request, state);
                }
            }
        }

        private void Move(MoveRequest request, ReplicateState state)
        {
            if (!IsServerInitialized)
            {
                Predict(request, state);
                return;
            }

            // Dead is a state the server knows, not a forged request, so the movement is dropped without a log line; a
            // dodge asked for while dead is still refused and logged, like an attack.
            var tick = new MovementTick(_characterId, TimeManager.Tick, state, Phase);
            MoveRequest received = _health.IsDead ? request.WithoutMovement() : request;
            var checker = new MoveRequestChecker(_validator, _dodgeValidator);
            MoveRequest accepted = checker.GetAcceptedRequest(tick, received, Motor.Yaw);
            if (accepted.IsDodgePressed)
            {
                Motor.StartDash(accepted);
                _combat.NotifyDodgeStarted();
            }
            else if (request.IsDodgePressed && !state.ContainsReplayed())
            {
                _combat.NotifyDodgeRejected(Owner, request.GetTick());
            }

            if (!_health.IsDead || Phase == MovementPhase.Airborne)
            {
                MoveWithinLimits(tick, accepted);
            }
        }

        private void MoveWithinLimits(MovementTick tick, MoveRequest accepted)
        {
            bool isDashing = Phase == MovementPhase.Dashing;
            var start = new Pose(transform.position, transform.rotation);
            Vector3 displacement = Motor.Move(accepted, (float)TimeManager.TickDelta);
            MoveCheck check = isDashing
                ? _validator.ValidateDashDisplacement(tick, displacement)
                : _validator.ValidateDisplacement(tick, displacement);
            if (!check.IsAllowed)
            {
                Motor.SetPose(start);
            }
        }

        // The owner predicts the dodges and jumps its input source let through; the other observers follow the input the
        // server forwards. The reconcile takes back any the server refused.
        private void Predict(MoveRequest request, ReplicateState state)
        {
            if (request.IsDodgePressed)
            {
                Motor.StartDash(request);
                if (IsOwner && !state.ContainsReplayed())
                {
                    _combat.PlayDodge();
                }
            }

            request = IsOwner ? request : _forwardedJump.WithAwaitedJump(request, state);
            Motor.Move(request, (float)TimeManager.TickDelta);
        }

        [Reconcile]
        private void ReconcileMove(MovementReconcileState state, Channel channel = Channel.Unreliable)
        {
            // FishNet requires the channel in the signature; a correction applies the same on every channel.
            _ = channel;
            Motor.Restore(state);
            _forwardedJump.Reconcile(state);
        }
    }
}
