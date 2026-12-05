using System;
using FishNet.Managing.Timing;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Combat;
using Unity.Profiling;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// Turns the local player's attack presses into attacks of the character the player owns. Each tick it takes the
    /// press the input provider kept, checks it with the same attack rules the server uses, then plays the swing at
    /// once and sends the request. The outcome is not predicted; a refusal from the server gives back the attack it
    /// counted locally, so the next press is not held back by a cooldown the server never started.
    /// </summary>
    internal sealed class LocalAttackController : IDisposable
    {
        private static readonly ProfilerMarker _tickMarker = new("LocalAttackController.Tick");

        private readonly PlayerCharacter _character;
        private readonly ICharacterInputProvider _inputProvider;
        private readonly AttackRules _rules;
        private readonly TimeManager _timeManager;
        private CombatTimeline _timeline;
        private CombatTimeline _timelineBeforeAttack;

        public LocalAttackController(
            PlayerCharacter character,
            ICharacterInputProvider inputProvider,
            AttackRules rules,
            TimeManager timeManager
        )
        {
            _character = character;
            _inputProvider = inputProvider;
            _rules = rules;
            _timeManager = timeManager;

            _timeManager.OnTick += OnTimeManagerTick;
            _character.Combat.AttackRejected += OnCombatAttackRejected;
        }

        public void Dispose()
        {
            _timeManager.OnTick -= OnTimeManagerTick;
            _character.Combat.AttackRejected -= OnCombatAttackRejected;
        }

        private void OnTimeManagerTick()
        {
            using (_tickMarker.Auto())
            {
                if (!_inputProvider.TryConsumeAttackPress())
                {
                    return;
                }

                // A press the server would refuse (dead, mid-swing, on cooldown) is dropped here instead of sent.
                uint tick = _timeManager.LocalTick;
                if (_character.Health.IsDead || _rules.CheckAttack(_timeline, tick) != AttackCheck.Allowed)
                {
                    return;
                }

                _timelineBeforeAttack = _timeline;
                _timeline = _rules.StartAttack(_timeline, tick);
                CharacterCombat combat = _character.Combat;
                combat.StartAttack(combat.CreateAttackRequest());
            }
        }

        private void OnCombatAttackRejected(AttackRejectionReason reason)
        {
            // Every reason means the same here: the server did not start the attack this client counted.
            _ = reason;
            _timeline = _timelineBeforeAttack;
        }
    }
}
