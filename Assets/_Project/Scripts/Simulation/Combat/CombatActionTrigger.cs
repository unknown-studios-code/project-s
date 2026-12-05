namespace ProjectS.Simulation.Combat
{
    /// <summary>What can move a character from one <see cref="CombatActionState"/> to another.</summary>
    public enum CombatActionTrigger
    {
        /// <summary>The character's owner asked for an attack.</summary>
        AttackInput = 0,

        /// <summary>The attack's windup has lasted its full duration.</summary>
        WindupEnd = 1,

        /// <summary>The attack's active window has lasted its full duration.</summary>
        ActiveEnd = 2,

        /// <summary>The attack's recovery has lasted its full duration.</summary>
        RecoveryEnd = 3,
    }
}
