using ProjectS.Server.Combat;
using ProjectS.Shared.Characters;
using UnityEngine;

namespace ProjectS.Server.Characters
{
    /// <summary>A player's character as the fight in the arena sees it. It comes back at the next spawn point.</summary>
    internal sealed class CharacterCombatant : ICombatant
    {
        private readonly PlayerCharacter _character;
        private readonly SpawnPointRotation _spawnPoints;

        public CharacterCombatant(PlayerCharacter character, SpawnPointRotation spawnPoints)
        {
            _character = character;
            _spawnPoints = spawnPoints;
        }

        public CharacterId Id => _character.Id;

        public Vector3 Position => _character.transform.position;

        public bool IsDead => _character.Health.IsDead;

        public void ApplyDamage(int damage)
        {
            _character.Health.ApplyDamage(damage);
        }

        public void Respawn()
        {
            _character.Respawn(_spawnPoints.TakeNext());
        }
    }
}
