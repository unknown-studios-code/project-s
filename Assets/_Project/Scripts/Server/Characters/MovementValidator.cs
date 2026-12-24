using FishNet.Object.Prediction;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using UnityEngine;

namespace ProjectS.Server.Characters
{
    /// <summary>
    /// Checks every movement tick the server runs against the movement rules, running, jumping or dashing, and logs each
    /// rejection with the character's ID, the tick and the reason.
    /// </summary>
    internal sealed class MovementValidator : IMovementValidator
    {
        private const string RequestType = nameof(MoveRequest);

        private readonly MovementRules _rules;
        private readonly float _tickDeltaSeconds;
        private readonly float _dashMetersPerTick;
        private readonly IRejectionLogger _rejectionLogger;

        /// <param name="dodgeRules">The dodge whose dash step limits a dashing tick.</param>
        public MovementValidator(
            MovementRules rules,
            float tickDeltaSeconds,
            DodgeRules dodgeRules,
            IRejectionLogger rejectionLogger
        )
        {
            _rules = rules;
            _tickDeltaSeconds = tickDeltaSeconds;
            _dashMetersPerTick = dodgeRules.DashMetersPerTick;
            _rejectionLogger = rejectionLogger;
        }

        public MoveCheck ValidateInput(MovementTick tick, MoveRequest request)
        {
            if (IsReplay(tick))
            {
                return MoveCheck.Allowed;
            }

            MoveCheck check = _rules.CheckInput(request.DirectionX, request.DirectionZ);
            LogIfRejected(tick, check);
            return check;
        }

        public MoveCheck ValidateJump(MovementTick tick)
        {
            if (IsReplay(tick))
            {
                return MoveCheck.Allowed;
            }

            MoveCheck check = JumpRules.CheckJump(tick.Phase);
            LogIfRejected(tick, check);
            return check;
        }

        public MoveCheck ValidateDisplacement(MovementTick tick, Vector3 displacement)
        {
            if (IsReplay(tick))
            {
                return MoveCheck.Allowed;
            }

            MoveCheck check = _rules.CheckDisplacement(ToHorizontal(displacement), _tickDeltaSeconds);
            LogIfRejected(tick, check);
            return check;
        }

        public MoveCheck ValidateDashDisplacement(MovementTick tick, Vector3 displacement)
        {
            if (IsReplay(tick))
            {
                return MoveCheck.Allowed;
            }

            MoveCheck check = _rules.CheckDashDisplacement(ToHorizontal(displacement), _dashMetersPerTick);
            LogIfRejected(tick, check);
            return check;
        }

        // Only distance on the ground plane counts against the limits: the server works out every height itself.
        private static System.Numerics.Vector2 ToHorizontal(Vector3 displacement)
        {
            return new System.Numerics.Vector2(displacement.x, displacement.z);
        }

        // A replayed tick already ran once, when it was validated; checking it again would log it twice.
        private static bool IsReplay(MovementTick tick)
        {
            return tick.State.ContainsReplayed();
        }

        private void LogIfRejected(MovementTick tick, MoveCheck check)
        {
            if (!check.IsAllowed)
            {
                _rejectionLogger.LogRejection(
                    new RequestRejection(tick.Character, RequestType, check.Reason.ToString(), tick.Tick)
                );
            }
        }
    }
}
