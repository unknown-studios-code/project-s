namespace ProjectS.Client.Combat
{
    /// <summary>What the tint of a character's body says about it. Only one shows at a time.</summary>
    internal enum CharacterTint
    {
        /// <summary>The materials as they are.</summary>
        None = 0,

        /// <summary>A dodge protects the character.</summary>
        Invulnerable = 1,

        /// <summary>The character has just lost health.</summary>
        HitFlash = 2,
    }
}
