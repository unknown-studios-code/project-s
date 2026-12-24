namespace ProjectS.Shared.Characters
{
    /// <summary>Which character a server tick moves, on which tick, and whether that character is dead.</summary>
    public readonly struct MovementTick
    {
        /// <summary>Initializes a new instance of the <see cref="MovementTick"/> struct.</summary>
        /// <param name="character">The character the tick moves; rejections are logged by this ID.</param>
        /// <param name="tick">The tick the server runs the movement on (TimeManager.Tick).</param>
        /// <param name="isDead">Whether the character is dead: it then only falls, if it died in the air.</param>
        public MovementTick(CharacterId character, uint tick, bool isDead)
        {
            Character = character;
            Tick = tick;
            IsDead = isDead;
        }

        /// <summary>Gets the character the tick moves.</summary>
        public CharacterId Character { get; }

        /// <summary>Gets the tick the server runs the movement on.</summary>
        public uint Tick { get; }

        /// <summary>Gets whether the character is dead.</summary>
        public bool IsDead { get; }
    }
}
