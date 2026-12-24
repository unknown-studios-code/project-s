using NUnit.Framework;
using ProjectS.Client.Bots;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Bots
{
    public class BotInputSourceTests
    {
        private static readonly MovementRules _rules = new(new MovementSettings(5f, 1.1f, default), default);

        [Test]
        public void TryConsumeAttackPress_AfterAnAttackIntent_IsTrueOnTheFirstTickOnly()
        {
            // GIVEN
            var input = new BotInputSource();
            input.Apply(new BotIntent(Vector2.zero, 0f, BotAction.Attack));

            // WHEN
            bool[] presses = { input.TryConsumeAttackPress(), input.TryConsumeAttackPress() };

            // THEN
            Assert.That(
                presses,
                Is.EqualTo(new[] { true, false }),
                "An attack intent is one press of the Attack key, not a key held until the next decision."
            );
        }

        [Test]
        public void GetMoveRequest_AfterAJumpIntent_JumpsOnTheFirstTickOnly()
        {
            // GIVEN
            var input = new BotInputSource();
            input.Apply(new BotIntent(Vector2.right, 90f, BotAction.Jump));

            // WHEN
            bool[] jumps = { input.GetMoveRequest().IsJumpPressed, input.GetMoveRequest().IsJumpPressed };

            // THEN
            Assert.That(
                jumps,
                Is.EqualTo(new[] { true, false }),
                "A jump intent is one press of the Jump key, not a key held until the next decision."
            );
        }

        [Test]
        public void GetMoveRequest_AfterADodgeIntent_DodgesOnTheFirstTickOnly()
        {
            // GIVEN
            var input = new BotInputSource();
            input.Apply(new BotIntent(Vector2.right, 90f, BotAction.Dodge));

            // WHEN
            bool[] dodges = { input.GetMoveRequest().IsDodgePressed, input.GetMoveRequest().IsDodgePressed };

            // THEN
            Assert.That(
                dodges,
                Is.EqualTo(new[] { true, false }),
                "A dodge intent is one press of the Dodge key, not a key held until the next decision."
            );
        }

        [TestCase(1f, 0f)]
        [TestCase(0.70710677f, 0.70710677f)]
        [TestCase(-0.6f, -0.8f)]
        [TestCase(3f, 4f)]
        public void GetMoveRequest_IntentDirection_StaysWithinFullSpeed(float x, float z)
        {
            // GIVEN
            var input = new BotInputSource();
            input.Apply(new BotIntent(new Vector2(x, z), 0f, BotAction.None));

            // WHEN
            MoveRequest request = input.GetMoveRequest();

            // THEN
            Assert.That(
                _rules.CheckInput(request.DirectionX, request.DirectionZ).IsAllowed,
                Is.True,
                $"The bot's move ({x}, {z}) must stay within full speed, so the server never rejects its input."
            );
        }
    }
}
