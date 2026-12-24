using FishNet.Object.Prediction;
using ProjectS.Simulation.Characters;

namespace ProjectS.Shared.Characters
{
    /// <summary>Which character a movement tick moves, on which tick, how FishNet runs it and how the body moves before it.</summary>
    public readonly struct MovementTick
    {
        /// <summary>Initializes a new instance of the <see cref="MovementTick"/> struct.</summary>
        /// <param name="character">The character the tick moves; rejections are logged by this ID.</param>
        /// <param name="tick">The tick the server runs the movement on (TimeManager.Tick).</param>
        /// <param name="state">How FishNet runs the tick: from received input, from default data, or as a replay.</param>
        /// <param name="phase">How the character's body moves before the tick, which decides what it may start.</param>
        public MovementTick(CharacterId character, uint tick, ReplicateState state, MovementPhase phase)
        {
            Character = character;
            Tick = tick;
            State = state;
            Phase = phase;
        }

        /// <summary>Gets the character the tick moves.</summary>
        public CharacterId Character { get; }

        /// <summary>Gets the tick the server runs the movement on.</summary>
        public uint Tick { get; }

        /// <summary>Gets how FishNet runs the tick.</summary>
        public ReplicateState State { get; }

        /// <summary>Gets how the character's body moves before the tick.</summary>
        public MovementPhase Phase { get; }
    }
}
