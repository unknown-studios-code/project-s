using System;
using System.Collections.Generic;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;

namespace ProjectS.Client.Characters
{
    /// <summary>
    /// The characters this client sees: which one is the local player's, who the others are, and what each of them does.
    /// Everything on the client that needs to know reads it here.
    /// </summary>
    internal sealed class CharacterRoster : IDisposable
    {
        // The arena's client limit (Network.MaximumClients, 250) with room to spare; the collections grow past it.
        private const int CharacterCapacity = 256;

        private readonly ICharacterSpawns _spawns;
        private readonly Dictionary<int, RosterMember> _members = new(CharacterCapacity);
        private readonly List<RosterMember> _others = new(CharacterCapacity);

        public CharacterRoster(ICharacterSpawns spawns)
        {
            _spawns = spawns;
            _spawns.CharacterSpawned += OnSpawnsCharacterSpawned;
            _spawns.ObjectRemoved += OnSpawnsObjectRemoved;
            _spawns.ObjectsCleared += OnSpawnsObjectsCleared;
        }

        /// <summary>Raised when a character appears, once it is in the roster and before it runs its first tick.</summary>
        public event Action<RosterMember> CharacterJoined;

        /// <summary>
        /// Raised when a character disappears, once it is out of the roster. When the connection stops, it is raised for
        /// each of them.
        /// </summary>
        public event Action<RosterMember> CharacterLeft;

        /// <summary>
        /// Raised when a character starts a swing on this screen: the local player's as it is pressed, another's as the
        /// server tells of it.
        /// </summary>
        public event Action<RosterMember> CharacterAttacked;

        /// <summary>Raised each time a character's health changes, the value it spawned with included.</summary>
        public event Action<MemberHealthChange> CharacterHealthChanged;

        /// <summary>Gets the character the local player owns; null while there is none.</summary>
        public PlayerCharacter Mine { get; private set; }

        /// <summary>Gets everyone else, dead ones included. Loop over it by index on a tick, which allocates nothing.</summary>
        public IReadOnlyList<RosterMember> Others => _others;

        public void Dispose()
        {
            _spawns.CharacterSpawned -= OnSpawnsCharacterSpawned;
            _spawns.ObjectRemoved -= OnSpawnsObjectRemoved;
            _spawns.ObjectsCleared -= OnSpawnsObjectsCleared;
            RemoveEveryone();
        }

        /// <summary>A member tells here that it started a swing.</summary>
        internal void ReportAttack(RosterMember member)
        {
            RaiseCharacterAttacked(member);
        }

        /// <summary>A member tells here that its health changed.</summary>
        internal void ReportHealthChange(RosterMember member, HealthChange change)
        {
            RaiseCharacterHealthChanged(new MemberHealthChange(member, change));
        }

        private void OnSpawnsCharacterSpawned(CharacterSpawn spawn)
        {
            // The same ID twice means that the last removal was missed; the new character takes its place.
            Remove(spawn.Id);

            var member = new RosterMember(this, spawn);
            _members.Add(member.Id, member);
            if (member.IsMine)
            {
                Mine = member.Character;
            }
            else
            {
                _others.Add(member);
            }

            RaiseCharacterJoined(member);
        }

        private void OnSpawnsObjectRemoved(int objectId)
        {
            Remove(objectId);
        }

        private void OnSpawnsObjectsCleared()
        {
            RemoveEveryone();
        }

        private void Remove(int id)
        {
            if (_members.Remove(id, out RosterMember member))
            {
                _others.Remove(member);
                Forget(member);
            }
        }

        private void RemoveEveryone()
        {
            var everyone = new List<RosterMember>(_members.Values);
            _members.Clear();
            _others.Clear();
            foreach (RosterMember member in everyone)
            {
                Forget(member);
            }
        }

        private void Forget(RosterMember member)
        {
            member.Dispose();
            if (member.Character == Mine)
            {
                Mine = null;
            }

            RaiseCharacterLeft(member);
        }

        private void RaiseCharacterJoined(RosterMember member)
        {
            CharacterJoined?.Invoke(member);
        }

        private void RaiseCharacterLeft(RosterMember member)
        {
            CharacterLeft?.Invoke(member);
        }

        private void RaiseCharacterAttacked(RosterMember member)
        {
            CharacterAttacked?.Invoke(member);
        }

        private void RaiseCharacterHealthChanged(MemberHealthChange change)
        {
            CharacterHealthChanged?.Invoke(change);
        }
    }
}
