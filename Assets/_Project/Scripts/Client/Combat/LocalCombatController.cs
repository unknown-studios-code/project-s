using System;
using FishNet.Managing.Timing;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using Unity.Profiling;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// Turns the local player's attack and dodge presses into actions of the character the player owns, checked with
    /// the same rules the server uses against a local timeline of the character's combat states. Each tick it takes
    /// the attack press the input provider kept, then plays the swing at once and sends the request; the outcome is
    /// not predicted, and a refusal from the server gives back the attack it counted locally, so the next press is not
    /// held back by a cooldown the server never started; a dodge predicted since that attack stays counted. A refused
    /// dodge is given back the same way.
    /// </summary>
    /// <remarks>
    /// It is also the owned character's movement input: it passes the provider's requests through and keeps a dodge
    /// press only when the local timeline allows one (alive, on the ground, not Active, off cooldown) and a jump press
    /// only on the ground, so the movement predicts only what the server would accept. A dodge from Windup cancels the
    /// local swing, as it does on the server; a jump leaves it alone.
    /// </remarks>
    internal sealed class LocalCombatController : ICharacterInputProvider, IDisposable
    {
        private static readonly ProfilerMarker _tickMarker = new("LocalCombatController.Tick");

        private readonly PlayerCharacter _character;
        private readonly ICharacterInputProvider _inputProvider;
        private readonly TimeManager _timeManager;
        private readonly PredictedCombatTimeline _timeline;

        public LocalCombatController(
            PlayerCharacter character,
            ICharacterInputProvider inputProvider,
            AttackRules attackRules,
            DodgeRules dodgeRules,
            TimeManager timeManager
        )
        {
            _character = character;
            _inputProvider = inputProvider;
            _timeManager = timeManager;
            _timeline = new PredictedCombatTimeline(attackRules, dodgeRules);

            _timeManager.OnTick += OnTimeManagerTick;
            _character.Combat.AttackRejected += OnCombatAttackRejected;
            _character.Combat.DodgeRejected += OnCombatDodgeRejected;
        }

        public void Dispose()
        {
            _timeManager.OnTick -= OnTimeManagerTick;
            _character.Combat.AttackRejected -= OnCombatAttackRejected;
            _character.Combat.DodgeRejected -= OnCombatDodgeRejected;
        }

        /// <summary>
        /// Gets the provider's request, keeping its dodge and jump presses only when they may start on this tick. When
        /// both may, the dodge wins: it is the one pressed to survive.
        /// </summary>
        public MoveRequest GetMoveRequest()
        {
            // A press the server would refuse is not predicted: it is dropped.
            MoveRequest request = _inputProvider.GetMoveRequest();
            MovementPhase phase = _character.Movement.Phase;
            if (request.IsDodgePressed && !TryStartDodge(phase))
            {
                request = request.WithoutDodge();
            }

            bool canJump = !request.IsDodgePressed && JumpRules.CheckJump(phase).IsAllowed;
            return canJump ? request : request.WithoutJump();
        }

        /// <summary>
        /// Passes the provider's attack press through unchanged. This controller takes the presses it turns into
        /// attacks from the provider itself, so a caller of this method would take them first.
        /// </summary>
        public bool TryConsumeAttackPress()
        {
            return _inputProvider.TryConsumeAttackPress();
        }

        private bool TryStartDodge(MovementPhase phase)
        {
            return !_character.Health.IsDead && _timeline.TryStartDodge(_timeManager.LocalTick, phase);
        }

        private void OnTimeManagerTick()
        {
            using (_tickMarker.Auto())
            {
                if (!_inputProvider.TryConsumeAttackPress())
                {
                    return;
                }

                // A press the server would refuse (dead, mid-swing, dodging, on cooldown) is dropped here instead of sent.
                if (_character.Health.IsDead || !_timeline.TryStartAttack(_timeManager.LocalTick))
                {
                    return;
                }

                CharacterCombat combat = _character.Combat;
                combat.StartAttack(combat.CreateAttackRequest());
            }
        }

        private void OnCombatAttackRejected(AttackRejectionReason reason)
        {
            // Every reason means the same here: the server did not start the attack this client counted.
            _ = reason;
            _timeline.UndoAttack();
        }

        private void OnCombatDodgeRejected(uint requestTick)
        {
            _timeline.UndoDodge(requestTick);
        }
    }
}
