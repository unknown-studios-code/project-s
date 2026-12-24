using FishNet.Serializing;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;

namespace ProjectS.Shared.Characters
{
    /// <summary>
    /// How one character moves and fights: its running, jump and dash, and the ticks of its attack and dodge. The server
    /// makes it from its config and binds each character with it, and every client receives it with the character's spawn,
    /// so both sides run the character by the same rules from its first tick.
    /// </summary>
    /// <remarks>
    /// It holds only what a client predicts and shows. An attack's damage, reach and maximum targets are not in it, because a
    /// client must not learn them. Health reaches the clients on its own, through <see cref="Combat.CharacterHealth"/>.
    /// </remarks>
    public readonly struct CharacterRules
    {
        private readonly MovementSettings _movement;

        /// <summary>Initializes a new instance of the <see cref="CharacterRules"/> struct.</summary>
        /// <param name="movement">How the character runs and jumps.</param>
        /// <param name="attack">The phases and the cooldown of its attack, in ticks.</param>
        /// <param name="dodge">Its dodge, whose dash its movement runs.</param>
        public CharacterRules(MovementSettings movement, AttackTimings attack, DodgeDefinition dodge)
        {
            _movement = movement;
            Combat = new CombatActionRules(attack, dodge);
        }

        /// <summary>Gets the rules the character moves by.</summary>
        public MovementRules Movement => new(_movement, Combat.Dodge);

        /// <summary>Gets the rules of the character's attack and dodge over time.</summary>
        public CombatActionRules Combat { get; }

        /// <summary>Writes the rules into a character's spawn, for <see cref="Read"/> to read on each client.</summary>
        /// <param name="writer">The spawn's writer.</param>
        public void Write(Writer writer)
        {
            writer.WriteSingle(_movement.SpeedMetersPerSecond);
            writer.WriteSingle(_movement.Jump.HeightMeters);
            writer.WriteUInt32(_movement.Jump.AirTimeTicks);
            writer.WriteUInt32(Combat.Attack.WindupTicks);
            writer.WriteUInt32(Combat.Attack.ActiveTicks);
            writer.WriteUInt32(Combat.Attack.RecoveryTicks);
            writer.WriteUInt32(Combat.Attack.CooldownTicks);
            writer.WriteUInt32(Combat.Dodge.CooldownTicks);
            writer.WriteUInt32(Combat.Dodge.InvulnerabilityTicks);
            writer.WriteSingle(Combat.Dodge.DistanceMeters);
        }

        /// <summary>Reads the rules <see cref="Write"/> wrote.</summary>
        /// <param name="reader">The spawn's reader.</param>
        /// <returns>
        /// The same rules but for the displacement tolerance, which is the minimum: only the server checks displacements.
        /// </returns>
        public static CharacterRules Read(Reader reader)
        {
            // The arguments are read in the order Write wrote them.
            var movement = new MovementSettings(
                reader.ReadSingle(),
                MovementSettings.MinimumDisplacementToleranceRatio,
                new JumpDefinition(reader.ReadSingle(), reader.ReadUInt32())
            );
            var attack = new AttackTimings(
                reader.ReadUInt32(),
                reader.ReadUInt32(),
                reader.ReadUInt32(),
                reader.ReadUInt32()
            );
            var dodge = new DodgeDefinition(reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadSingle());
            return new CharacterRules(movement, attack, dodge);
        }
    }
}
