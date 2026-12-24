using ProjectS.Simulation.Characters;
using UnityEngine;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// The server's check of every movement tick it runs, declared here so <see cref="CharacterMovement"/> can call
    /// it and implemented by the server. Each rejection is logged by the implementation with the character's ID, the
    /// tick and the reason. A replayed tick was validated when it first ran, so it is always allowed and never logged.
    /// </summary>
    public interface IMovementValidator
    {
        /// <summary>Validates the input of a tick before the tick runs it.</summary>
        /// <param name="tick">The character, tick and replicate state of the movement.</param>
        /// <param name="request">The input the owner sent for the tick.</param>
        /// <returns>Allowed, or why the tick must run with no input instead.</returns>
        public MoveCheck ValidateInput(MovementTick tick, MoveRequest request);

        /// <summary>Validates the jump a tick asks for before the tick runs it.</summary>
        /// <param name="tick">The character, the tick, its replicate state and the phase the jump would start from.</param>
        /// <returns>Allowed on the ground, or why the tick must run without the jump.</returns>
        public MoveCheck ValidateJump(MovementTick tick);

        /// <summary>Validates how far a tick moved the character, after the tick ran.</summary>
        /// <param name="tick">The character, tick and replicate state of the movement.</param>
        /// <param name="displacement">The world-space change of position over the tick, in meters.</param>
        /// <returns>Allowed, or why the character must go back to where the tick started.</returns>
        public MoveCheck ValidateDisplacement(MovementTick tick, Vector3 displacement);

        /// <summary>
        /// Validates how far a tick of a dodge's dash moved the character, after the tick ran. A dash replaces running,
        /// so the limit is the dash's step instead of the running speed.
        /// </summary>
        /// <param name="tick">The character, tick and replicate state of the movement.</param>
        /// <param name="displacement">The world-space change of position over the tick, in meters.</param>
        /// <returns>Allowed, or why the character must go back to where the tick started.</returns>
        public MoveCheck ValidateDashDisplacement(MovementTick tick, Vector3 displacement);
    }
}
