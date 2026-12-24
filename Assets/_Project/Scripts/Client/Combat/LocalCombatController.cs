using System;
using FishNet.Managing.Timing;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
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
    /// press only when the local timeline allows one (alive, not Active, off cooldown), so the movement predicts only
    /// dodges the server would accept. A dodge from Windup cancels the local swing, as it does on the server.
    /// </remarks>
    internal sealed class LocalCombatController : ICharacterInputProvider, IDisposable
    {
        private static readonly ProfilerMarker _tickMarker = new("LocalCombatController.Tick");

        private readonly PlayerCharacter _character;
        private readonly ICharacterInputProvider _inputProvider;
        private readonly AttackRules _attackRules;
        private readonly DodgeRules _dodgeRules;
        private readonly TimeManager _timeManager;
        private CombatTimeline _timeline;
        private CombatTimeline _timelineBeforeAttack;
        private CombatTimeline _timelineBeforeDodge;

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
            _attackRules = attackRules;
            _dodgeRules = dodgeRules;
            _timeManager = timeManager;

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

        /// <summary>Gets the provider's request, keeping its dodge press only when a dodge may start on this tick.</summary>
        public MoveRequest GetMoveRequest()
        {
            MoveRequest request = _inputProvider.GetMoveRequest();
            if (!request.IsDodgePressed)
            {
                return request;
            }

            // A dodge the server would refuse (dead, during Active, on cooldown) is not predicted: the press is dropped.
            uint tick = _timeManager.LocalTick;
            CombatTimeline current = AdvanceTo(tick);
            if (_character.Health.IsDead || _dodgeRules.CheckDodge(current, tick) != DodgeCheck.Allowed)
            {
                return request.WithoutDodge();
            }

            _timelineBeforeDodge = _timeline;
            _timeline = _dodgeRules.StartDodge(current, tick);
            return request;
        }

        /// <summary>
        /// Passes the provider's attack press through unchanged. This controller takes the presses it turns into
        /// attacks from the provider itself, so a caller of this method would take them first.
        /// </summary>
        public bool TryConsumeAttackPress()
        {
            return _inputProvider.TryConsumeAttackPress();
        }

        /// <summary>
        /// Gets the timeline without the attack the server refused: the state and the last attack start from before
        /// it, and the last dodge from now, in Dodge when the dodge was predicted after the attack. The movement has
        /// already predicted that dodge, so dropping it would let the next press dodge inside its cooldown.
        /// </summary>
        /// <param name="current">The timeline since the refused attack started.</param>
        /// <param name="beforeAttack">The timeline just before the refused attack started.</param>
        /// <returns>The timeline the client would have without that attack.</returns>
        internal static CombatTimeline UndoAttack(CombatTimeline current, CombatTimeline beforeAttack)
        {
            bool hasDodgedSinceAttack =
                current.HasDodged
                && (!beforeAttack.HasDodged || current.LastDodgeStartTick != beforeAttack.LastDodgeStartTick);
            return hasDodgedSinceAttack
                ? beforeAttack.WithDodgeStart(current.State, current.LastDodgeStartTick)
                : beforeAttack;
        }

        /// <summary>
        /// Gets the timeline without the dodge the server refused: the one from before it, plus an attack started
        /// since, so dropping the dodge does not let the next press attack inside that attack's cooldown.
        /// </summary>
        /// <param name="current">The timeline as it stands.</param>
        /// <param name="beforeDodge">The timeline just before the last dodge started.</param>
        /// <param name="refusedTick">The local tick of the refused dodge.</param>
        /// <returns>
        /// The timeline the client would have without that dodge; <paramref name="current"/> when its last dodge is
        /// another one.
        /// </returns>
        internal static CombatTimeline UndoDodge(CombatTimeline current, CombatTimeline beforeDodge, uint refusedTick)
        {
            if (!current.HasDodged || current.LastDodgeStartTick != refusedTick)
            {
                return current;
            }

            bool hasAttackedSinceDodge =
                current.HasAttacked
                && (!beforeDodge.HasAttacked || current.LastAttackStartTick != beforeDodge.LastAttackStartTick);

            // The attack restarts from its Windup, the phase its start tick counts from; the next advance moves it on.
            return hasAttackedSinceDodge
                ? beforeDodge.WithAttackStart(CombatActionState.Windup, current.LastAttackStartTick)
                : beforeDodge;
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
                uint tick = _timeManager.LocalTick;
                CombatTimeline current = AdvanceTo(tick);
                if (_character.Health.IsDead || _attackRules.CheckAttack(current, tick) != AttackCheck.Allowed)
                {
                    return;
                }

                _timelineBeforeAttack = _timeline;
                _timeline = _attackRules.StartAttack(current, tick);
                CharacterCombat combat = _character.Combat;
                combat.StartAttack(combat.CreateAttackRequest());
            }
        }

        private void OnCombatAttackRejected(AttackRejectionReason reason)
        {
            // Every reason means the same here: the server did not start the attack this client counted.
            _ = reason;
            _timeline = UndoAttack(_timeline, _timelineBeforeAttack);
        }

        private void OnCombatDodgeRejected(uint requestTick)
        {
            _timeline = UndoDodge(_timeline, _timelineBeforeDodge, requestTick);
        }

        // The attack rules end the attack's phases and the dodge rules end a dodge, as the server's checks do.
        private CombatTimeline AdvanceTo(uint tick)
        {
            return _dodgeRules.AdvanceTo(_attackRules.AdvanceTo(_timeline, tick), tick);
        }
    }
}
