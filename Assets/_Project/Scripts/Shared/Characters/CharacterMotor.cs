using ProjectS.Simulation.Characters;
using UnityEngine;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// Moves a character's body through the world, one tick at a time: it runs, dashes, jumps and falls by the Simulation
    /// rules, against what its <see cref="CharacterController"/> bumps into. The owner, the server and the other observers
    /// run the same ticks on the same requests, and a <see cref="MovementReconcileState"/> carries everything the next
    /// tick depends on.
    /// </summary>
    /// <remarks>
    /// Another character is a wall in the air and never ground. The controller would ride up its shoulders, stand on its
    /// head and jump again from there, out of reach of every attack. The motor learns about other characters only from
    /// the controller's own collision: physics queries see them where the last physics step left them, which during a
    /// replay is ticks away, and the client and the server would then disagree on every jump at an opponent.
    /// </remarks>
    public sealed class CharacterMotor
    {
        // The controller rests its skin (0.08 m) above what it stands on; the probe reaches just past that.
        private const float GroundProbeMeters = 0.1f;

        // The floor, and the characters around the body, which the probe finds too and passes over.
        private const int ProbeCapacity = 16;

        // More than the controller's own rounding, and less than one tick rides up a shoulder.
        private const float RideUpMeters = 0.005f;

        private readonly CharacterController _controller;
        private readonly Transform _body;
        private readonly float _stepOffsetMeters;
        private readonly RaycastHit[] _below = new RaycastHit[ProbeCapacity];

        private DodgeDash _dash;
        private uint _ticksInAir;

        internal CharacterMotor(CharacterController controller)
        {
            _controller = controller;
            _body = controller.transform;
            _stepOffsetMeters = controller.stepOffset;
        }

        /// <summary>Gets the rules the body moves by.</summary>
        public MovementRules Rules { get; internal set; }

        /// <summary>Gets where the body stands and which way it faces.</summary>
        public Pose Pose => new(_body.position, _body.rotation);

        /// <summary>Gets how the body moves as its last tick left it.</summary>
        public MovementPhase Phase
        {
            get
            {
                if (_ticksInAir > 0)
                {
                    return MovementPhase.Airborne;
                }

                return _dash.IsRunning ? MovementPhase.Dashing : MovementPhase.Grounded;
            }
        }

        /// <summary>Gets the yaw the body faces, as <see cref="MoveInputQuantization.QuantizeYaw"/> encodes it.</summary>
        public ushort Yaw => MoveInputQuantization.QuantizeYaw(_body.eulerAngles.y);

        /// <summary>Starts the dash of a dodge, which moves the body instead of running until it ends.</summary>
        /// <param name="request">The request that asked for the dodge; its input and aim choose the direction.</param>
        public void StartDash(MoveRequest request)
        {
            _dash = DodgeDash.Start(Rules.Dash, request);
        }

        /// <summary>
        /// Runs one tick. A jump the request asks for starts only from the ground, so a tick replayed after a correction
        /// that left the body in the air does not jump again.
        /// </summary>
        /// <param name="request">What the owner asked for on this tick. Its dodge is ignored: <see cref="StartDash"/> starts one.</param>
        /// <param name="tickDeltaSeconds">Length of one network tick, in seconds. Positive.</param>
        /// <returns>How far the tick moved the body, in world space, in meters.</returns>
        public Vector3 Move(MoveRequest request, float tickDeltaSeconds)
        {
            JumpRules jump = Rules.Jump;
            bool isJumping = request.IsJumpPressed && JumpRules.CheckJump(Phase).IsAllowed;
            bool isInAir = isJumping || Phase == MovementPhase.Airborne;

            // On the ground the body is pressed down as if it began to fall, which finds out whether the ground is there.
            uint airTick = isInAir ? _ticksInAir : jump.FirstFallingTick;
            Vector3 step = GetGroundStep(request, tickDeltaSeconds);
            step.y = jump.GetRiseMeters(airTick);

            Vector3 start = _body.position;
            _body.rotation = ToRotation(request.AimYaw);
            CollisionFlags touched = isInAir ? MoveInAir(step) : MoveOnGround(step);
            bool isHeldUp = step.y < 0f && (touched & CollisionFlags.Below) != 0;
            bool hasLanded = isHeldUp && (!isInAir || IsGroundBelow());
            _ticksInAir = hasLanded ? 0 : airTick + 1;
            return _body.position - start;
        }

        /// <summary>Puts the body back where it was before a refused tick, keeping what it was doing.</summary>
        /// <param name="pose">The position and rotation to take.</param>
        public void SetPose(Pose pose)
        {
            // An enabled CharacterController keeps its own copy of the position and would move back to it.
            _controller.enabled = false;
            _body.SetPositionAndRotation(pose.position, pose.rotation);
            _controller.enabled = true;
        }

        /// <summary>Ends the dash, as a death does. A jump goes on, so a body in the air still falls.</summary>
        internal void EndDash()
        {
            _dash = default;
        }

        /// <summary>Ends any dash or jump, as a respawn does.</summary>
        internal void Stop()
        {
            _dash = default;
            _ticksInAir = 0;
        }

        internal MovementReconcileState GetState()
        {
            return new MovementReconcileState(_body.position, Yaw, _dash, _ticksInAir);
        }

        internal void Restore(MovementReconcileState state)
        {
            SetPose(new Pose(state.Position, ToRotation(state.Yaw)));
            _dash = state.Dash;
            _ticksInAir = state.TicksInAir;
        }

        private Vector3 GetGroundStep(MoveRequest request, float tickDeltaSeconds)
        {
            System.Numerics.Vector2 displacement;
            if (_dash.IsRunning)
            {
                displacement = _dash.GetStep(Rules.Dash);
                _dash = _dash.Advance();
            }
            else
            {
                displacement = Rules.GetDisplacement(request.DirectionX, request.DirectionZ, tickDeltaSeconds);
            }

            return new Vector3(displacement.X, 0f, displacement.Y);
        }

        private CollisionFlags MoveOnGround(Vector3 step)
        {
            _controller.stepOffset = _stepOffsetMeters;
            return _controller.Move(step);
        }

        private CollisionFlags MoveInAir(Vector3 step)
        {
            // Only feet on the ground climb steps: here the controller would lift the body onto what it flies at.
            _controller.stepOffset = 0f;
            Vector3 start = _body.position;
            CollisionFlags touched = _controller.Move(step);
            float risen = _body.position.y - start.y;
            if (risen <= Mathf.Max(step.y, 0f) + RideUpMeters)
            {
                return touched;
            }

            // The round bottom of the body rode up something round, a shoulder: the tick runs again without the push.
            SetPose(new Pose(start, _body.rotation));
            return _controller.Move(Vector3.up * step.y);
        }

        private bool IsGroundBelow()
        {
            int count = _body
                .gameObject.scene.GetPhysicsScene()
                .SphereCast(
                    _body.position + (Vector3.up * _controller.radius),
                    _controller.radius,
                    Vector3.down,
                    _below,
                    GroundProbeMeters,
                    Physics.AllLayers,
                    QueryTriggerInteraction.Ignore
                );
            for (int i = 0; i < count; i++)
            {
                if (_below[i].collider is not CharacterController)
                {
                    return true;
                }
            }

            return false;
        }

        private static Quaternion ToRotation(ushort yaw)
        {
            return Quaternion.Euler(0f, MoveInputQuantization.ToYawDegrees(yaw), 0f);
        }
    }
}
