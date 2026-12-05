using ProjectS.Shared.Characters;

namespace ProjectS.Server.Combat
{
    /// <summary>One hit the server resolved: who swung, which target it reached and whether it landed.</summary>
    internal readonly struct HitResolution
    {
        public HitResolution(CharacterId attacker, CharacterId target, HitOutcome outcome)
        {
            Attacker = attacker;
            Target = target;
            Outcome = outcome;
        }

        public CharacterId Attacker { get; }

        public CharacterId Target { get; }

        public HitOutcome Outcome { get; }
    }
}
