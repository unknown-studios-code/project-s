using ProjectS.Simulation.Combat;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// The dash of a dodge as a character's movement runs it: the yaw it moves toward and the ticks it still moves.
    /// The movement replicate starts it on the tick that asked for the dodge and takes one step on each tick it runs,
    /// so the owner, the server and the other observers count the same steps whatever their tick numbers; the
    /// reconcile state carries it. The default value is no dash.
    /// </summary>
    public readonly struct DodgeDash
    {
        /// <summary>Initializes a new instance of the <see cref="DodgeDash"/> struct.</summary>
        /// <param name="yaw">The yaw the dash moves toward, as <see cref="MoveInputQuantization.QuantizeYaw"/> encodes it.</param>
        /// <param name="ticksRemaining">The ticks the dash still moves; zero for no dash.</param>
        public DodgeDash(ushort yaw, uint ticksRemaining)
        {
            Yaw = yaw;
            TicksRemaining = ticksRemaining;
        }

        /// <summary>Gets the yaw the dash moves toward, encoded as <see cref="MoveInputQuantization.QuantizeYaw"/> does.</summary>
        public ushort Yaw { get; }

        /// <summary>Gets the ticks the dash still moves.</summary>
        public uint TicksRemaining { get; }

        /// <summary>Gets whether the dash still moves the character; while it does, it replaces running.</summary>
        public bool IsRunning => TicksRemaining > 0;

        /// <summary>Starts the dash a request asks for, which lasts the dodge's invulnerability window.</summary>
        /// <param name="rules">The dodge rules the dash follows.</param>
        /// <param name="request">The request that asked for the dodge; its input and aim choose the direction.</param>
        /// <returns>
        /// A dash toward the request's direction, or backward from its aim when it holds still, quantized so every
        /// machine that starts it from the same request moves the same way.
        /// </returns>
        public static DodgeDash Start(DodgeRules rules, MoveRequest request)
        {
            float aimYawDegrees = MoveInputQuantization.ToYawDegrees(request.AimYaw);
            float yawDegrees = rules.GetDashYawDegrees(request.DirectionX, request.DirectionZ, aimYawDegrees);
            return new DodgeDash(MoveInputQuantization.QuantizeYaw(yawDegrees), rules.Definition.InvulnerabilityTicks);
        }

        /// <summary>Gets how far the dash's next tick moves the character. Call it only while <see cref="IsRunning"/>.</summary>
        /// <param name="rules">The dodge rules the dash was started with.</param>
        /// <returns>The displacement on the ground plane, X then Z, in meters.</returns>
        public System.Numerics.Vector2 GetStep(DodgeRules rules)
        {
            return rules.GetDashDisplacement(MoveInputQuantization.ToYawDegrees(Yaw));
        }

        /// <summary>Gets the dash after one more tick has moved by its step. Call it only while <see cref="IsRunning"/>.</summary>
        /// <returns>The same dash with one tick fewer remaining.</returns>
        public DodgeDash Advance()
        {
            return new DodgeDash(Yaw, TicksRemaining - 1);
        }
    }
}
