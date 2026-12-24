using System;
using System.Collections.Generic;
using FishNet.Managing.Client;
using FishNet.Managing.Timing;
using FishNet.Object;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Combat;
using Unity.Profiling;
using UnityEngine;

namespace ProjectS.Client.Bots
{
    /// <summary>
    /// Runs a bot on a client started with <c>-bot</c>. On each of the brain's decision ticks it gathers where the
    /// owned character and the other living characters stand, asks the <see cref="BotBrain"/> what to do and hands
    /// the intent to the <see cref="BotInputSource"/>, which the owned character reads like a player's input. It also
    /// tells the brain each time another character starts an attack. The brain starts once the owned character has
    /// the server's attack and dodge rules, which the client's character binder gives it.
    /// </summary>
    internal sealed class BotController : IDisposable
    {
        // The arena's client limit (Network.MaximumClients, 250) with room to spare; the collections grow past it.
        private const int CharacterCapacity = 256;

        private static readonly ProfilerMarker _decideMarker = new("BotController.Decide");

        private readonly ClientManager _clientManager;
        private readonly TimeManager _timeManager;
        private readonly BotSettings _settings;
        private readonly BotInputSource _input;
        private readonly Dictionary<int, ObservedCharacter> _others = new(CharacterCapacity);
        private readonly List<Vector2> _otherPositions = new(CharacterCapacity);
        private PlayerCharacter _ownedCharacter;
        private BotBrain _brain;

        public BotController(ClientManager clientManager, BotSettings settings, BotInputSource input)
        {
            _clientManager = clientManager;
            _timeManager = clientManager.NetworkManager.TimeManager;
            _settings = settings;
            _input = input;

            _timeManager.OnTick += OnTimeManagerTick;
            _clientManager.Objects.OnSpawnedAdd += OnClientObjectsSpawnedAdd;
            _clientManager.Objects.OnSpawnedRemove += OnClientObjectsSpawnedRemove;
            _clientManager.Objects.OnSpawnedClear += OnClientObjectsSpawnedClear;
        }

        public void Dispose()
        {
            _timeManager.OnTick -= OnTimeManagerTick;
            _clientManager.Objects.OnSpawnedAdd -= OnClientObjectsSpawnedAdd;
            _clientManager.Objects.OnSpawnedRemove -= OnClientObjectsSpawnedRemove;
            _clientManager.Objects.OnSpawnedClear -= OnClientObjectsSpawnedClear;
            ForgetCharacters();
        }

        /// <summary>Tells the brain that another character started an attack, so it may dodge it.</summary>
        public void ReportAttackStart(PlayerCharacter attacker)
        {
            if (_brain == null || _ownedCharacter == null)
            {
                return;
            }

            _brain.ObserveAttackStart(_timeManager.LocalTick, ToGround(_ownedCharacter), ToGround(attacker));
        }

        // Subscribed before any character spawns, so on each tick the intent is in place before the owned character's
        // movement and combat controller read it.
        private void OnTimeManagerTick()
        {
            uint tick = _timeManager.LocalTick;
            if (!TryGetBrain(out BotBrain brain) || !brain.IsDecisionTick(tick))
            {
                return;
            }

            using (_decideMarker.Auto())
            {
                GatherOtherPositions();
                var situation = new BotSituation(
                    tick,
                    ToGround(_ownedCharacter),
                    _ownedCharacter.Movement.Phase,
                    _ownedCharacter.Health.Current,
                    _otherPositions
                );
                _input.Apply(brain.Decide(situation));
            }
        }

        private bool TryGetBrain(out BotBrain brain)
        {
            if (_brain == null && _ownedCharacter != null)
            {
                AttackRules? attackRules = _ownedCharacter.Combat.Rules;
                DodgeRules? dodgeRules = _ownedCharacter.Combat.DodgeRules;
                if (attackRules.HasValue && dodgeRules.HasValue)
                {
                    _brain = new BotBrain(_settings, attackRules.Value, dodgeRules.Value);
                }
            }

            brain = _brain;
            return brain != null && _ownedCharacter != null;
        }

        private void GatherOtherPositions()
        {
            _otherPositions.Clear();
            foreach (ObservedCharacter other in _others.Values)
            {
                if (!other.Character.Health.IsDead)
                {
                    _otherPositions.Add(ToGround(other.Character));
                }
            }
        }

        // FishNet sets the owner before it raises this, but marks the object as client-initialized only afterwards,
        // so ownership is read from Owner.IsLocalClient rather than IsOwner.
        private void OnClientObjectsSpawnedAdd(int objectId, NetworkObject spawned)
        {
            if (!spawned.TryGetComponent(out PlayerCharacter character))
            {
                return;
            }

            if (spawned.Owner.IsLocalClient)
            {
                _ownedCharacter = character;
                return;
            }

            _others[objectId] = new ObservedCharacter(character, this);
        }

        private void OnClientObjectsSpawnedRemove(int objectId, NetworkObject removed)
        {
            if (_ownedCharacter != null && removed.gameObject == _ownedCharacter.gameObject)
            {
                _ownedCharacter = null;
            }

            if (_others.Remove(objectId, out ObservedCharacter other))
            {
                other.Dispose();
            }
        }

        private void OnClientObjectsSpawnedClear()
        {
            _ownedCharacter = null;
            ForgetCharacters();
        }

        private void ForgetCharacters()
        {
            foreach (ObservedCharacter other in _others.Values)
            {
                other.Dispose();
            }

            _others.Clear();
        }

        private static Vector2 ToGround(PlayerCharacter character)
        {
            Vector3 position = character.transform.position;
            return new Vector2(position.x, position.z);
        }
    }
}
