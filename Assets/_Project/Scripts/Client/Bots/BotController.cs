using System;
using System.Collections.Generic;
using FishNet.Managing.Timing;
using ProjectS.Client.Characters;
using ProjectS.Shared.Characters;
using Unity.Profiling;
using UnityEngine;

namespace ProjectS.Client.Bots
{
    /// <summary>
    /// Runs a bot on a client started with <c>-bot</c>. On each of the brain's decision ticks it gathers where the
    /// owned character and the other living characters stand, asks the <see cref="BotBrain"/> what to do and hands
    /// the intent to the <see cref="BotInputSource"/>, which the owned character reads like a player's input. It also
    /// tells the brain each time another character starts an attack. The brain starts with the bot's first character, whose
    /// combat rules it keeps.
    /// </summary>
    internal sealed class BotController : IDisposable
    {
        // The arena's client limit (Network.MaximumClients, 250) with room to spare; the list grows past it.
        private const int CharacterCapacity = 256;

        private static readonly ProfilerMarker _decideMarker = new("BotController.Decide");

        private readonly CharacterRoster _roster;
        private readonly TimeManager _timeManager;
        private readonly BotSettings _settings;
        private readonly BotInputSource _input;
        private readonly List<Vector2> _otherPositions = new(CharacterCapacity);
        private BotBrain _brain;

        public BotController(
            CharacterRoster roster,
            TimeManager timeManager,
            BotSettings settings,
            BotInputSource input
        )
        {
            _roster = roster;
            _timeManager = timeManager;
            _settings = settings;
            _input = input;

            _timeManager.OnTick += OnTimeManagerTick;
            _roster.CharacterJoined += OnRosterCharacterJoined;
            _roster.CharacterAttacked += OnRosterCharacterAttacked;
        }

        public void Dispose()
        {
            _timeManager.OnTick -= OnTimeManagerTick;
            _roster.CharacterJoined -= OnRosterCharacterJoined;
            _roster.CharacterAttacked -= OnRosterCharacterAttacked;
        }

        // Subscribed before any character spawns, so on each tick the intent is in place before the owned character's
        // movement and combat controller read it.
        private void OnTimeManagerTick()
        {
            uint tick = _timeManager.LocalTick;
            PlayerCharacter mine = _roster.Mine;
            if (mine == null || !_brain.IsDecisionTick(tick))
            {
                return;
            }

            using (_decideMarker.Auto())
            {
                GatherOtherPositions();
                var situation = new BotSituation(
                    tick,
                    ToGround(mine),
                    mine.Movement.Phase,
                    mine.Health.Current,
                    _otherPositions
                );
                _input.Apply(_brain.Decide(situation));
            }
        }

        private void OnRosterCharacterJoined(RosterMember member)
        {
            if (member.IsMine)
            {
                _brain ??= new BotBrain(_settings, member.Character.Combat.Rules);
            }
        }

        private void OnRosterCharacterAttacked(RosterMember attacker)
        {
            if (!attacker.IsMine && _roster.Mine != null)
            {
                _brain.ObserveAttackStart(_timeManager.LocalTick, ToGround(_roster.Mine), ToGround(attacker.Character));
            }
        }

        private void GatherOtherPositions()
        {
            _otherPositions.Clear();
            IReadOnlyList<RosterMember> others = _roster.Others;
            for (int i = 0; i < others.Count; i++)
            {
                if (!others[i].Character.Health.IsDead)
                {
                    _otherPositions.Add(ToGround(others[i].Character));
                }
            }
        }

        private static Vector2 ToGround(PlayerCharacter character)
        {
            Vector3 position = character.transform.position;
            return new Vector2(position.x, position.z);
        }
    }
}
