using System;

namespace ProjectS.Shared.Characters
{
    /// <summary>The actions a <see cref="MoveRequest"/> asks for besides moving, one bit each.</summary>
    [Flags]
    public enum MoveActions : byte
    {
        /// <summary>No action: the tick only moves.</summary>
        None = 0,

        /// <summary>
        /// The owner pressed Dodge for this tick. It marks one press, never a held key; the server checks each one.
        /// </summary>
        Dodge = 1 << 0,

        /// <summary>
        /// The owner pressed Jump for this tick. It marks one press, never a held key; the server checks each one.
        /// </summary>
        Jump = 1 << 1,
    }
}
