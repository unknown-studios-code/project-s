using FishNet.Object.Prediction;

namespace ProjectS.Shared.Characters
{
    /// <summary>Which character a movement tick moves, on which tick, and how FishNet runs it.</summary>
    public readonly struct MovementTick
    {
        /// <summary>Initializes a new instance of the <see cref="MovementTick"/> struct.</summary>
        /// <param name="character">The character the tick moves; rejections are logged by this ID.</param>
        /// <param name="tick">The tick the server runs the movement on (TimeManager.Tick).</param>
        /// <param name="state">How FishNet runs the tick: from received input, from default data, or as a replay.</param>
        public MovementTick(CharacterId character, uint tick, ReplicateState state)
        {
            Character = character;
            Tick = tick;
            State = state;
        }

        /// <summary>Gets the character the tick moves.</summary>
        public CharacterId Character { get; }

        /// <summary>Gets the tick the server runs the movement on.</summary>
        public uint Tick { get; }

        /// <summary>Gets how FishNet runs the tick.</summary>
        public ReplicateState State { get; }
    }
}
