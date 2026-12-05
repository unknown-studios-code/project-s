using ProjectS.Shared.Characters;

namespace ProjectS.Shared.Combat
{
    /// <summary>
    /// How an attack request reached the server: the character it acts for, whether its sender owns that character,
    /// and the server tick it arrived on. Plain values, so the handler is tested without a network connection.
    /// </summary>
    public readonly struct AttackReceipt
    {
        /// <summary>Initializes a new instance of the <see cref="AttackReceipt"/> struct.</summary>
        /// <param name="character">The character the request acts for; rejections are logged by this ID.</param>
        /// <param name="isSenderOwner">Whether the connection that sent the request owns the character.</param>
        /// <param name="tick">The server tick the request is handled on (TimeManager.Tick).</param>
        public AttackReceipt(CharacterId character, bool isSenderOwner, uint tick)
        {
            Character = character;
            IsSenderOwner = isSenderOwner;
            Tick = tick;
        }

        /// <summary>Gets the character the request acts for.</summary>
        public CharacterId Character { get; }

        /// <summary>Gets whether the connection that sent the request owns the character.</summary>
        public bool IsSenderOwner { get; }

        /// <summary>Gets the server tick the request is handled on.</summary>
        public uint Tick { get; }
    }
}
