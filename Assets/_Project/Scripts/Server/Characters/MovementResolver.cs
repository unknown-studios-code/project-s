using ProjectS.Server.Combat;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using UnityEngine;

namespace ProjectS.Server.Characters
{
    /// <summary>
    /// Runs every tick of every character on the server. It checks the direction first, then the jump, and the dodge last,
    /// because an accepted dodge starts at once; then it moves the body, and puts it back if it went farther than the rules
    /// allow. Every refusal costs the character only what was refused, and is logged once.
    /// </summary>
    /// <remarks>
    /// Dead is a state the server knows and not a forged request, so the movement a dead character asks for is dropped
    /// without a log line. Its dodge is refused and logged, like an attack, and a body that died in the air still falls.
    /// </remarks>
    internal sealed class MovementResolver : IMovementResolver
    {
        private const string RequestType = nameof(MoveRequest);

        private readonly ArenaCombat _combat;
        private readonly float _tickDeltaSeconds;
        private readonly IRejectionLogger _rejectionLogger;

        /// <param name="combat">The fight, which decides every dodge.</param>
        public MovementResolver(ArenaCombat combat, float tickDeltaSeconds, IRejectionLogger rejectionLogger)
        {
            _combat = combat;
            _tickDeltaSeconds = tickDeltaSeconds;
            _rejectionLogger = rejectionLogger;
        }

        public DodgeOutcome Resolve(MovementTick tick, MoveRequest request, CharacterMotor body)
        {
            MoveRequest accepted = Accept(tick, tick.IsDead ? request.WithoutMovement() : request, body);
            bool hasDodged = accepted.IsDodgePressed && _combat.TryStartDodge(tick.Character, tick.Tick, body.Phase);
            if (hasDodged)
            {
                body.StartDash(accepted);
            }

            if (!tick.IsDead || body.Phase == MovementPhase.Airborne)
            {
                MoveWithinLimits(tick, accepted, body);
            }

            if (hasDodged)
            {
                return DodgeOutcome.Started;
            }

            return request.IsDodgePressed ? DodgeOutcome.Refused : DodgeOutcome.None;
        }

        // A request with a forged direction changes nothing at all: the character holds still, facing the same way.
        private MoveRequest Accept(MovementTick tick, MoveRequest request, CharacterMotor body)
        {
            if (!IsAllowed(tick, body.Rules.CheckInput(request.DirectionX, request.DirectionZ)))
            {
                return new MoveRequest(0, 0, body.Yaw);
            }

            bool isJumpRefused = request.IsJumpPressed && !IsAllowed(tick, JumpRules.CheckJump(body.Phase));
            return isJumpRefused ? request.WithoutJump() : request;
        }

        private void MoveWithinLimits(MovementTick tick, MoveRequest accepted, CharacterMotor body)
        {
            bool isDashing = body.Phase == MovementPhase.Dashing;
            Pose start = body.Pose;
            Vector3 moved = body.Move(accepted, _tickDeltaSeconds);

            // Only distance on the ground plane counts against the limits: the server works out every height itself.
            var displacement = new System.Numerics.Vector2(moved.x, moved.z);
            MoveCheck check = isDashing
                ? body.Rules.CheckDashDisplacement(displacement)
                : body.Rules.CheckDisplacement(displacement, _tickDeltaSeconds);
            if (!IsAllowed(tick, check))
            {
                body.SetPose(start);
            }
        }

        private bool IsAllowed(MovementTick tick, MoveCheck check)
        {
            if (!check.IsAllowed)
            {
                _rejectionLogger.LogRejection(
                    new RequestRejection(tick.Character, RequestType, check.Reason.ToString(), tick.Tick)
                );
            }

            return check.IsAllowed;
        }
    }
}
