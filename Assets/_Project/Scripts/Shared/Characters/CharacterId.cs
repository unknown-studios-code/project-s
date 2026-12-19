using System;
using System.Globalization;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// Identifies a character. Logs and telemetry name characters by this ID, never by name
    /// (unity-architecture Rule 14).
    /// </summary>
    public readonly struct CharacterId : IEquatable<CharacterId>
    {
        /// <summary>Initializes a new instance of the <see cref="CharacterId"/> struct.</summary>
        /// <param name="value">The identifier. Positive for an allocated character; 0 is the unassigned default.</param>
        public CharacterId(long value)
        {
            Value = value;
        }

        /// <summary>Gets the identifier's number.</summary>
        public long Value { get; }

        /// <summary>Gets whether two IDs name the same character.</summary>
        /// <param name="other">The ID to compare with.</param>
        /// <returns>True when both hold the same value.</returns>
        public bool Equals(CharacterId other)
        {
            return Value == other.Value;
        }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            return obj is CharacterId other && Equals(other);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            return Value.GetHashCode();
        }

        /// <inheritdoc/>
        public override string ToString()
        {
            return Value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
