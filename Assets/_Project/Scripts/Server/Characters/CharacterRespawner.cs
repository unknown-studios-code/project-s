using System;
using FishNet.Managing.Timing;
using ProjectS.Shared.Characters;
using Unity.Profiling;

namespace ProjectS.Server.Characters
{
    /// <summary>
    /// Brings each dead character back after the configured delay, at the next spawn point with full health. The
    /// move goes through the character's movement state on the server, so the next reconcile carries it to the owner.
    /// </summary>
    internal sealed class CharacterRespawner : IDisposable
    {
        private static readonly ProfilerMarker _respawnMarker = new("CharacterRespawner.RespawnDue");

        private readonly ArenaCharacters _characters;
        private readonly SpawnPointRotation _spawnPoints;
        private readonly uint _respawnTicks;
        private readonly CharacterId[] _pendingCharacters;
        private readonly uint[] _dueTicks;
        private int _pendingCount;
        private TimeManager _timeManager;

        /// <param name="respawnTicks">Ticks from death to respawn.</param>
        /// <param name="capacity">Most characters in the arena at once (Network.MaximumClients).</param>
        public CharacterRespawner(
            ArenaCharacters characters,
            SpawnPointRotation spawnPoints,
            uint respawnTicks,
            int capacity
        )
        {
            _characters = characters;
            _spawnPoints = spawnPoints;
            _respawnTicks = respawnTicks;
            _pendingCharacters = new CharacterId[capacity];
            _dueTicks = new uint[capacity];
        }

        /// <summary>Runs <see cref="RespawnDue"/> on every server tick.</summary>
        public void Initialize(TimeManager timeManager)
        {
            _timeManager = timeManager;
            _timeManager.OnTick += OnTimeManagerTick;
        }

        public void Dispose()
        {
            _timeManager.OnTick -= OnTimeManagerTick;
        }

        /// <summary>Schedules the respawn of a character that died on <paramref name="deathTick"/>.</summary>
        /// <returns>The tick the character comes back on.</returns>
        public uint Schedule(CharacterId character, uint deathTick)
        {
            // A character dies once until its respawn, so only characters that left while dead can fill the buffer.
            if (_pendingCount == _pendingCharacters.Length)
            {
                DropDeparted();
            }

            _pendingCharacters[_pendingCount] = character;
            uint respawnTick = deathTick + _respawnTicks;
            _dueTicks[_pendingCount] = respawnTick;
            _pendingCount++;
            return respawnTick;
        }

        /// <returns>True while the character waits for its respawn.</returns>
        public bool IsRespawnPending(CharacterId character)
        {
            return Array.IndexOf(_pendingCharacters, character, 0, _pendingCount) >= 0;
        }

        /// <summary>Brings back every character whose delay has passed by <paramref name="tick"/>.</summary>
        public void RespawnDue(uint tick)
        {
            using (_respawnMarker.Auto())
            {
                int kept = 0;
                for (int i = 0; i < _pendingCount; i++)
                {
                    if (_dueTicks[i] <= tick)
                    {
                        Respawn(_pendingCharacters[i]);
                        continue;
                    }

                    _pendingCharacters[kept] = _pendingCharacters[i];
                    _dueTicks[kept] = _dueTicks[i];
                    kept++;
                }

                _pendingCount = kept;
            }
        }

        private void OnTimeManagerTick()
        {
            RespawnDue(_timeManager.Tick);
        }

        private void DropDeparted()
        {
            int kept = 0;
            for (int i = 0; i < _pendingCount; i++)
            {
                if (_characters.TryGet(_pendingCharacters[i], out _))
                {
                    _pendingCharacters[kept] = _pendingCharacters[i];
                    _dueTicks[kept] = _dueTicks[i];
                    kept++;
                }
            }

            _pendingCount = kept;
        }

        private void Respawn(CharacterId id)
        {
            // A character that left the arena while dead has nothing to respawn.
            if (_characters.TryGet(id, out PlayerCharacter character))
            {
                character.Respawn(_spawnPoints.TakeNext());
            }
        }
    }
}
