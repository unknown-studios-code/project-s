using System.Numerics;
using ProjectS.Simulation.Combat;

namespace ProjectS.Simulation.Characters
{
    /// <summary>
    /// The one rule that turns a character's movement input into a displacement, and the limits the server checks
    /// every movement tick against, running or dashing. Client prediction and the server run the same rule on the
    /// same input.
    /// </summary>
    /// <remarks>
    /// Input arrives quantized: each world axis (X east, Z north) is a signed byte where
    /// <see cref="FullSpeedInput"/> is full deflection. Displacements are on the ground plane, X then Z, in meters.
    /// </remarks>
    public readonly struct MovementRules
    {
        /// <summary>The input value of one axis at full deflection: a direction this long moves at full speed.</summary>
        public const int FullSpeedInput = sbyte.MaxValue;

        private const int FullSpeedInputSquared = FullSpeedInput * FullSpeedInput;

        private readonly MovementSettings _settings;
        private readonly DodgeDefinition _dodge;

        /// <summary>Initializes a new instance of the <see cref="MovementRules"/> struct.</summary>
        /// <param name="settings">The speed, the displacement tolerance and the jump the rules apply.</param>
        /// <param name="dodge">The dodge whose dash replaces running while it lasts.</param>
        public MovementRules(MovementSettings settings, DodgeDefinition dodge)
        {
            _settings = settings;
            _dodge = dodge;
        }

        /// <summary>Gets the rules of the jump, which moves a character up and down while these move it over the ground.</summary>
        public JumpRules Jump => new(_settings.Jump);

        /// <summary>Gets the rules of a dodge's dash, which moves a character over the ground instead of running.</summary>
        public DashRules Dash => new(_dodge);

        /// <summary>Gets the distance one tick moves a character with the given input.</summary>
        /// <param name="directionX">Input along world X, in input units. Run <see cref="CheckInput"/> first.</param>
        /// <param name="directionZ">Input along world Z, in input units.</param>
        /// <param name="tickDeltaSeconds">Length of one network tick, in seconds. Positive.</param>
        /// <returns>
        /// The displacement on the ground plane in meters: zero for no input, speed times tick delta at full input,
        /// proportionally less for a shorter input.
        /// </returns>
        public Vector2 GetDisplacement(sbyte directionX, sbyte directionZ, float tickDeltaSeconds)
        {
            float metersPerInputUnit = _settings.SpeedMetersPerSecond * tickDeltaSeconds / FullSpeedInput;
            return new Vector2(directionX * metersPerInputUnit, directionZ * metersPerInputUnit);
        }

        /// <summary>Checks that an input asks for no more than full speed.</summary>
        /// <param name="directionX">Input along world X, in input units.</param>
        /// <param name="directionZ">Input along world Z, in input units.</param>
        /// <returns>
        /// Allowed when the input is at most <see cref="FullSpeedInput"/> long; otherwise rejected with
        /// <see cref="MoveRejectionReason.InputAboveFullSpeed"/>. The test is exact integer arithmetic.
        /// </returns>
        public MoveCheck CheckInput(sbyte directionX, sbyte directionZ)
        {
            int lengthSquared = (directionX * directionX) + (directionZ * directionZ);
            return lengthSquared <= FullSpeedInputSquared
                ? MoveCheck.Allowed
                : MoveCheck.Rejected(MoveRejectionReason.InputAboveFullSpeed);
        }

        /// <summary>Checks that the distance a character moved in one tick stays within the limit.</summary>
        /// <param name="displacement">How far the tick moved the character on the ground plane, in meters.</param>
        /// <param name="tickDeltaSeconds">Length of one network tick, in seconds. Positive.</param>
        /// <returns>
        /// Allowed when the displacement is at most speed times tick delta times the tolerance ratio; otherwise
        /// rejected with <see cref="MoveRejectionReason.DisplacementAboveLimit"/>.
        /// </returns>
        public MoveCheck CheckDisplacement(Vector2 displacement, float tickDeltaSeconds)
        {
            float limitMeters =
                _settings.SpeedMetersPerSecond * tickDeltaSeconds * _settings.DisplacementToleranceRatio;
            return displacement.LengthSquared() <= limitMeters * limitMeters
                ? MoveCheck.Allowed
                : MoveCheck.Rejected(MoveRejectionReason.DisplacementAboveLimit);
        }

        /// <summary>
        /// Checks that the distance a character moved in one tick of a dodge's dash stays within the limit. A running
        /// dash replaces running, so the dash's step is the limit instead of the running speed.
        /// </summary>
        /// <param name="displacement">How far the tick moved the character on the ground plane, in meters.</param>
        /// <returns>
        /// Allowed when the displacement is at most the dash step times the tolerance ratio; otherwise rejected with
        /// <see cref="MoveRejectionReason.DisplacementAboveLimit"/>.
        /// </returns>
        public MoveCheck CheckDashDisplacement(Vector2 displacement)
        {
            float limitMeters = Dash.MetersPerTick * _settings.DisplacementToleranceRatio;
            return displacement.LengthSquared() <= limitMeters * limitMeters
                ? MoveCheck.Allowed
                : MoveCheck.Rejected(MoveRejectionReason.DisplacementAboveLimit);
        }
    }
}
