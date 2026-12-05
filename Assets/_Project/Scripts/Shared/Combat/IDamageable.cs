namespace ProjectS.Shared.Combat
{
    /// <summary>Something the server's hit resolution can damage: it has health and dies when the health reaches zero.</summary>
    public interface IDamageable
    {
        /// <summary>Gets whether the health has reached zero.</summary>
        public bool IsDead { get; }

        /// <summary>Removes health for one hit, never below zero. Runs on the server only.</summary>
        /// <param name="damage">The hit's damage, in hit points. Zero changes nothing.</param>
        public void ApplyDamage(int damage);
    }
}
