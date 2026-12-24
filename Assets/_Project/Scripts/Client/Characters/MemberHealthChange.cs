using ProjectS.Shared.Combat;

namespace ProjectS.Client.Characters
{
    /// <summary>A change of the health of a character in the <see cref="CharacterRoster"/>.</summary>
    internal readonly struct MemberHealthChange
    {
        public MemberHealthChange(RosterMember member, HealthChange change)
        {
            Member = member;
            Change = change;
        }

        public RosterMember Member { get; }

        public HealthChange Change { get; }
    }
}
