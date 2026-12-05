using System;
using ProjectS.Shared.Characters;

namespace ProjectS.Client.Bots
{
    /// <summary>
    /// A character other than its own that a bot watches: it tells the bot's controller each time the character starts
    /// an attack, so the brain can dodge it.
    /// </summary>
    internal sealed class ObservedCharacter : IDisposable
    {
        private readonly BotController _controller;

        public ObservedCharacter(PlayerCharacter character, BotController controller)
        {
            Character = character;
            _controller = controller;
            Character.Combat.AttackStarted += OnCombatAttackStarted;
        }

        public PlayerCharacter Character { get; }

        public void Dispose()
        {
            Character.Combat.AttackStarted -= OnCombatAttackStarted;
        }

        private void OnCombatAttackStarted(ushort aimYaw)
        {
            // Who attacks and from where matters to the bot; the aim of the swing does not.
            _ = aimYaw;
            _controller.ReportAttackStart(Character);
        }
    }
}
