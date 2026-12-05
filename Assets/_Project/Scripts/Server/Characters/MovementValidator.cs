using FishNet.Object.Prediction;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using UnityEngine;

namespace ProjectS.Server.Characters
{
    /// <summary>
    /// Checks every movement tick the server runs against the movement rules, and logs each rejection with the
    /// character's ID, the tick and the reason.
    /// </summary>
    internal sealed class MovementValidator : IMovementValidator
    {
        private const string RequestType = nameof(MoveRequest);

        private readonly MovementRules _rules;
        private readonly float _tickDeltaSeconds;
        private readonly IRejectionLogger _rejectionLogger;

        public MovementValidator(MovementRules rules, float tickDeltaSeconds, IRejectionLogger rejectionLogger)
        {
            _rules = rules;
            _tickDeltaSeconds = tickDeltaSeconds;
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

        public MoveCheck ValidateDisplacement(MovementTick tick, Vector3 displacement)
        {
            if (IsReplay(tick))
            {
                return MoveCheck.Allowed;
            }

            var horizontal = new System.Numerics.Vector2(displacement.x, displacement.z);
            MoveCheck check = _rules.CheckDisplacement(horizontal, _tickDeltaSeconds);
            LogIfRejected(tick, check);
            return check;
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
