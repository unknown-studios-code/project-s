using System;
using NUnit.Framework;
using ProjectS.Client.Bots;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Bots
{
    public class BotBrainJumpTests
    {
        private const uint StartTick = 60;
        private const int FullHealth = 100;

        private static readonly AttackRules _attackRules = new(new AttackTimings(8, 3, 11, 24));
        private static readonly DodgeRules _dodgeRules = new(new DodgeDefinition(30, 11, 4f));

        [TestCase(1f, MovementPhase.Grounded, true)]
        [TestCase(1f, MovementPhase.Airborne, false)]
        [TestCase(0f, MovementPhase.Grounded, false)]
        public void Decide_NothingElseToDo_JumpsByItsChanceAndOnlyFromTheGround(
            float jumpChance,
            MovementPhase phase,
            bool expected
        )
        {
            // GIVEN
            BotBrain brain = CreateBrain(jumpChance);

            // WHEN
            BotIntent intent = brain.Decide(Alone(phase));

            // THEN
            Assert.That(intent.ShouldJump, Is.EqualTo(expected), "A bot must only ask for jumps the server accepts.");
        }

        [TestCase(MovementPhase.Grounded, true)]
        [TestCase(MovementPhase.Airborne, false)]
        public void Decide_Threatened_DodgesOnlyFromTheGround(MovementPhase phase, bool expected)
        {
            // GIVEN
            BotBrain brain = CreateBrain(jumpChance: 0f);
            brain.ObserveAttackStart(StartTick, Vector2.zero, new Vector2(1f, 0f));

            // WHEN
            BotIntent intent = brain.Decide(Alone(phase));

            // THEN
            Assert.That(intent.ShouldDodge, Is.EqualTo(expected), "The server refuses a dodge in the air.");
        }

        private static BotBrain CreateBrain(float jumpChance)
        {
            var settings = new BotSettings(true, 1, 6, 15f, 2.5f, 0f, jumpChance, 20f);
            return new BotBrain(settings, _attackRules, _dodgeRules);
        }

        private static BotSituation Alone(MovementPhase phase)
        {
            return new BotSituation(StartTick, Vector2.zero, phase, FullHealth, Array.Empty<Vector2>());
        }
    }
}
