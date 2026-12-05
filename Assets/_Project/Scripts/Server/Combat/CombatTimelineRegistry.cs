using System.Collections.Generic;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Combat;

namespace ProjectS.Server.Combat
{
    /// <summary>
    /// The server's authoritative combat state of every character in the arena: its <see cref="CombatTimeline"/>, and
    /// the health its hits land on. A character is in the registry from its spawn to its removal.
    /// </summary>
    internal sealed class CombatTimelineRegistry
    {
        private readonly Dictionary<CharacterId, CombatTimeline> _timelineByCharacter;
        private readonly Dictionary<CharacterId, IDamageable> _damageableByCharacter;

        /// <param name="capacity">Most characters in the arena at once (Network.MaximumClients).</param>
        public CombatTimelineRegistry(int capacity)
        {
            _timelineByCharacter = new Dictionary<CharacterId, CombatTimeline>(capacity);
            _damageableByCharacter = new Dictionary<CharacterId, IDamageable>(capacity);
        }

        /// <summary>Adds a character that just spawned: idle, never attacked.</summary>
        public void Add(CharacterId character, IDamageable damageable)
        {
            _timelineByCharacter.Add(character, default);
            _damageableByCharacter.Add(character, damageable);
        }

        public void Remove(CharacterId character)
        {
            _timelineByCharacter.Remove(character);
            _damageableByCharacter.Remove(character);
        }

        /// <returns>True when the character is in the arena.</returns>
        public bool TryGetDamageable(CharacterId character, out IDamageable damageable)
        {
            return _damageableByCharacter.TryGetValue(character, out damageable);
        }

        /// <returns>The character's timeline as last recorded; the default (idle) for a character not in the arena.</returns>
        public CombatTimeline GetTimeline(CharacterId character)
        {
            return _timelineByCharacter.TryGetValue(character, out CombatTimeline timeline) ? timeline : default;
        }

        /// <summary>Records a character's new timeline. A character not in the arena is ignored.</summary>
        public void SetTimeline(CharacterId character, CombatTimeline timeline)
        {
            if (_timelineByCharacter.ContainsKey(character))
            {
                _timelineByCharacter[character] = timeline;
            }
        }
    }
}
