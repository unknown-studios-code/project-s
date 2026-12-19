namespace ProjectS.Server.Combat
{
    /// <summary>What a resolved hit did to the target it reached.</summary>
    internal enum HitOutcome
    {
        /// <summary>The target lost the attack's damage.</summary>
        Landed,

        /// <summary>The target's dodge covered the hit tick, so it lost nothing.</summary>
        AbsorbedByDodge,
    }
}
