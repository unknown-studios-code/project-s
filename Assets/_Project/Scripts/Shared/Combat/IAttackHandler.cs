namespace ProjectS.Shared.Combat
{
    /// <summary>
    /// The server's decision on each attack request, declared here so <see cref="CharacterCombat"/> can call it and
    /// implemented by the server. A refused request changes nothing in the character's combat state and is logged by
    /// the implementation with the character's ID, the tick and the reason, except
    /// <see cref="AttackRejectionReason.OverRateAgain"/>, which is only counted.
    /// </summary>
    public interface IAttackHandler
    {
        /// <summary>Checks an attack request and, when every check passes, starts the attack.</summary>
        /// <param name="receipt">The character the request acts for, whether its sender owns it, and the server tick.</param>
        /// <param name="request">The request as the owner sent it.</param>
        /// <returns>
        /// <see cref="AttackRejectionReason.None"/> when the attack started and its hit is scheduled; otherwise the
        /// first check that refused it.
        /// </returns>
        public AttackRejectionReason Handle(AttackReceipt receipt, AttackRequest request);
    }
}
