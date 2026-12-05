using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Characters;
using Unity.Profiling;
using UnityEngine;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// Moves a character from its owner's input with client prediction. Every tick the owner builds a
    /// <see cref="MoveRequest"/> and moves at once; the server runs the same <see cref="MovementRules"/> on the input
    /// it receives, validates the tick, and sends back the state the owner corrects to. Each tick moves the root by
    /// the rules' displacement and turns it to the requested yaw; the <see cref="Graphic"/> child is smoothed toward
    /// the root between ticks, so corrections blend in.
    /// </summary>
    /// <remarks>
    /// The server binds the character with <see cref="BindServer"/> before it spawns. On a client the character
    /// moves once <see cref="SetMovementRules"/> has given it the server's settings, and its owner sends input once
    /// <see cref="SetInputProvider"/> has given it a source; until then the owner sends a request that holds still.
    /// A dead character holds still: its owner sends no input and the server ignores what arrives, without logging it.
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

        private MovementRules? _rules;
        private ICharacterInputProvider _inputProvider;
        private IMovementValidator _validator;
        private CharacterId _characterId;

        /// <summary>
        /// Gets the child that shows the character, smoothed between ticks. A camera follows it rather than the
        /// root, which moves in one step per tick.
        /// </summary>
        public Transform Graphic => _graphic;

        /// <inheritdoc/>
        public override void OnStartNetwork()
        {
            TimeManager.OnTick += OnTimeManagerTick;
        }

        /// <inheritdoc/>
        public override void OnStopNetwork()
        {
            TimeManager.OnTick -= OnTimeManagerTick;
        }

        /// <inheritdoc/>
        public override void OnStopServer()
        {
            // The pool hands this object to the next player, who must not inherit this character's server binding.
            _rules = null;
            _validator = null;
            _characterId = default;
        }

        /// <inheritdoc/>
        public override void OnStopClient()
        {
            // The pool hands this object to the next character, which the client binds again when it spawns.
            _rules = null;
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
            _rules = rules;
        }

        /// <summary>Gives the character the rules a client predicts with, built from the settings the server sent.</summary>
        /// <param name="rules">The rules, with the server's running speed.</param>
        [Client(UseIsStarted = true)]
        public void SetMovementRules(MovementRules rules)
        {
            _rules = rules;
        }

        /// <summary>Gives the character the source of its owner's input. Only the owned character asks it.</summary>
        /// <param name="inputProvider">The source of each tick's movement request.</param>
        [Client(UseIsStarted = true)]
        public void SetInputProvider(ICharacterInputProvider inputProvider)
        {
            _inputProvider = inputProvider;
        }

        /// <summary>
        /// Moves the character to a pose at once, as a respawn does. The reconcile of the next tick carries the new
        /// pose to the owner, which corrects to it.
        /// </summary>
        /// <param name="pose">The position and rotation to take.</param>
        [Server]
        public void Teleport(Pose pose)
        {
            SetPose(pose.position, pose.rotation);
        }

        /// <summary>
        /// Sends the character's state at the end of the tick: from the server, the state owners correct to; on a
        /// client, the local copy FishNet uses when a server state is lost.
        /// </summary>
        public override void CreateReconcile()
        {
            ReconcileMove(new MovementReconcileState(transform.position, GetCurrentYaw()));
        }

        private void OnTimeManagerTick()
        {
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

            bool canMove = _inputProvider != null && _rules.HasValue && !_health.IsDead;
            return canMove ? _inputProvider.GetMoveRequest() : new MoveRequest(0, 0, GetCurrentYaw());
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
                if (state.ContainsCreated() && _rules.HasValue)
                {
                    Move(request, state);
                }
            }
        }

        private void Move(MoveRequest request, ReplicateState state)
        {
            if (!IsServerInitialized)
            {
                Apply(request);
                return;
            }

            // Dead is a state the server knows, not a forged request, so the input is dropped without a log line.
            if (_health.IsDead)
            {
                return;
            }

            var tick = new MovementTick(_characterId, TimeManager.Tick, state);
            if (!_validator.ValidateInput(tick, request).IsAllowed)
            {
                return;
            }

            transform.GetPositionAndRotation(out Vector3 startPosition, out Quaternion startRotation);
            Apply(request);

            if (!_validator.ValidateDisplacement(tick, transform.position - startPosition).IsAllowed)
            {
                SetPose(startPosition, startRotation);
            }
        }

        private void Apply(MoveRequest request)
        {
            float tickDeltaSeconds = (float)TimeManager.TickDelta;
            System.Numerics.Vector2 displacement = _rules.Value.GetDisplacement(
                request.DirectionX,
                request.DirectionZ,
                tickDeltaSeconds
            );

            transform.rotation = ToRotation(request.AimYaw);
            _characterController.Move(new Vector3(displacement.X, 0f, displacement.Y));
        }

        [Reconcile]
        private void ReconcileMove(MovementReconcileState state, Channel channel = Channel.Unreliable)
        {
            // FishNet requires the channel in the signature; a correction applies the same on every channel.
            _ = channel;
            SetPose(state.Position, ToRotation(state.Yaw));
        }

        private void SetPose(Vector3 position, Quaternion rotation)
        {
            // An enabled CharacterController keeps its own copy of the position and would move back to it.
            _characterController.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            _characterController.enabled = true;
        }

        private ushort GetCurrentYaw()
        {
            return MoveInputQuantization.QuantizeYaw(transform.eulerAngles.y);
        }

        private static Quaternion ToRotation(ushort yaw)
        {
            return Quaternion.Euler(0f, MoveInputQuantization.ToYawDegrees(yaw), 0f);
        }
    }
}
