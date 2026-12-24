using System.Collections.Generic;
using NUnit.Framework;
using ProjectS.Server.Configuration;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Characters
{
    /// <summary>What a jump does when it meets another character: it is a wall in the air, and never ground.</summary>
    public class CharacterMotorContactTests
    {
        private static readonly MoveRequest _still = new(0, 0, 0);
        private static readonly MoveRequest _forward = new(0, sbyte.MaxValue, 0);

        private MotorArena _arena;

        [SetUp]
        public void SetUp()
        {
            _arena = new MotorArena();
        }

        [TearDown]
        public void TearDown()
        {
            _arena.Dispose();
        }

        // Every way a player could come at another one, jumping again as soon as the motor allows it.
        [Test]
        public void Move_JumpingAtAnotherCharacter_NeverStandsOnIt(
            [Values(0.8f, 1.2f, 1.6f, 2f, 2.6f, 3.2f)] float distance,
            [Values(0f, 0.2f, 0.45f)] float sideways
        )
        {
            // GIVEN
            _arena.AddCharacter(new Vector3(0f, MotorArena.RestingHeightMeters, distance));
            _arena.PlaceAt(new Vector3(sideways, MotorArena.RestingHeightMeters, 0f));

            // WHEN
            (float highestMeters, int longestAirTime) = JumpAgainAndAgain(ticks: 150);

            // THEN
            Assert.That(
                highestMeters,
                Is.LessThan(MotorArena.HeightMeters + 0.05f),
                "A character that jumps again from another one's head climbs out of reach of every attack."
            );
            Assert.That(
                longestAirTime,
                Is.LessThan(MotorArena.AirTimeTicks + 3),
                "A character must not hang in the air on another one's shoulders."
            );
        }

        [Test]
        public void Move_HeldUpByAHead_IsNotOnTheGround()
        {
            // GIVEN
            _arena.AddCharacter(new Vector3(0f, MotorArena.RestingHeightMeters, 0f));
            _arena.PlaceAt(new Vector3(0f, 2.5f, 0f));

            // WHEN
            _arena.Run(_still, 45);

            // THEN
            Assert.That(
                _arena.Motor.Phase,
                Is.EqualTo(MovementPhase.Airborne),
                "A head must never count as ground, or a character could jump from it out of reach of every attack."
            );
        }

        [Test]
        public void Move_JumpPastAnotherCharacter_KeepsTheSidewaysPartOfTheStep()
        {
            // GIVEN
            _arena.AddCharacter(new Vector3(0f, MotorArena.RestingHeightMeters, 0.85f));
            var diagonal = new MoveRequest(89, 89, 0);

            // WHEN
            _arena.Run(diagonal.WithJump(), 1);
            _arena.Run(diagonal, 5);

            // THEN
            Assert.That(
                _arena.Position.x,
                Is.GreaterThan(0.5f),
                "A character in the way must turn a jump along its side, as a wall does, and not stop it in the air."
            );
        }

        // Physics queries see a character where the last physics step left it, and only the controller sees where it is.
        [Test]
        public void Move_OtherCharacterMovedInTheSameTick_IsMetWhereItIsNow()
        {
            // GIVEN
            CharacterController other = _arena.AddCharacter(new Vector3(0f, MotorArena.RestingHeightMeters, 5f));
            other.Move(Vector3.back * 4f);

            // WHEN
            _arena.Run(_forward.WithJump(), 1);
            _arena.Run(_forward, 9);

            // THEN
            Assert.That(
                _arena.Position.z,
                Is.LessThan(0.4f),
                "A jump must stop at an opponent that has just moved into its way, or the client and the server disagree."
            );
        }

        [Test]
        public void CommittedJump_Height_StaysBelowTheShouldersOfACharacter()
        {
            // GIVEN
            ServerConfigFile.TryLoad(ServerConfigFile.DefaultPath, out ServerConfig config, new List<string>());
            float shoulderMeters = _arena.Controller.height - _arena.Controller.radius;

            // WHEN
            float jumpMeters = config.Movement.Jump.HeightMeters;

            // THEN
            Assert.That(
                jumpMeters,
                Is.LessThan(shoulderMeters),
                "A jump over shoulder height comes down on heads, and CharacterMotor has nothing that slides a character "
                    + "off one. Add that before raising Movement.Jump.HeightMeters this far."
            );
        }

        private (float HighestMeters, int LongestAirTime) JumpAgainAndAgain(int ticks)
        {
            float highest = 0f;
            int airTime = 0;
            int longest = 0;
            for (int tick = 0; tick < ticks; tick++)
            {
                _arena.Run(_forward.WithJump(), 1);
                highest = Mathf.Max(highest, _arena.Position.y - MotorArena.RestingHeightMeters);
                airTime = _arena.Motor.Phase == MovementPhase.Airborne ? airTime + 1 : 0;
                longest = Mathf.Max(longest, airTime);
            }

            return (highest, longest);
        }
    }
}
