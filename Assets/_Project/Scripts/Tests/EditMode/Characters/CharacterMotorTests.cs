using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using UnityEngine;
using AllocationConstraints = UnityEngine.TestTools.Constraints.ConstraintExtensions;

namespace ProjectS.Tests.EditMode.Characters
{
    public class CharacterMotorTests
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

        [Test]
        public void Move_JumpFromTheGround_RisesToTheJumpHeightAndLandsOnTime()
        {
            // GIVEN

            // WHEN
            List<float> heights = _arena.Run(_still.WithJump(), 1);
            heights.AddRange(_arena.Run(_still, MotorArena.AirTimeTicks - 1));

            // THEN
            Assert.That(
                heights.Max() - MotorArena.RestingHeightMeters,
                Is.EqualTo(MotorArena.HeightMeters).Within(0.02f),
                "The jump must peak at the configured height."
            );
            Assert.That(
                _arena.Motor.Phase,
                Is.EqualTo(MovementPhase.Grounded),
                "The jump must land when its air time ends."
            );
            Assert.That(
                _arena.Position.y,
                Is.EqualTo(MotorArena.RestingHeightMeters).Within(0.005f),
                "The character must land at the height it stood at."
            );
        }

        [Test]
        public void Move_JumpWhileRunning_CoversTheGroundARunCovers()
        {
            // GIVEN

            // WHEN
            _arena.Run(_forward.WithJump(), 1);
            _arena.Run(_forward, MotorArena.AirTimeTicks - 1);

            // THEN
            float run = MotorArena.SpeedMetersPerSecond * MotorArena.TickDeltaSeconds * MotorArena.AirTimeTicks;
            Assert.That(
                _arena.Position.z,
                Is.EqualTo(run).Within(0.01f),
                "A jump keeps full running control: it neither speeds the character up nor slows it down."
            );
        }

        [Test]
        public void Move_JumpAskedAgainInTheAir_DoesNotRestartTheJump()
        {
            // GIVEN

            // WHEN
            List<float> heights = _arena.Run(_still.WithJump(), MotorArena.AirTimeTicks);

            // THEN
            Assert.That(
                heights.Max() - MotorArena.RestingHeightMeters,
                Is.EqualTo(MotorArena.HeightMeters).Within(0.02f),
                "Asking for a jump on every tick must not lift a character that is already in the air."
            );
        }

        [Test]
        public void Move_StandingStill_StaysOnTheGround()
        {
            // GIVEN

            // WHEN
            _arena.Run(_still, 60);

            // THEN
            Assert.That(
                _arena.Motor.Phase,
                Is.EqualTo(MovementPhase.Grounded),
                "A character on the floor can always jump."
            );
            Assert.That(
                _arena.Position.y,
                Is.EqualTo(MotorArena.RestingHeightMeters).Within(0.005f),
                "Standing must not sink or climb."
            );
        }

        [Test]
        public void Move_NoGroundBelow_Falls()
        {
            // GIVEN
            _arena.PlaceAt(new Vector3(0f, 3f, 0f));

            // WHEN
            _arena.Run(_still, 60);

            // THEN
            Assert.That(
                _arena.Position.y,
                Is.EqualTo(MotorArena.RestingHeightMeters).Within(0.005f),
                "A character with no ground under it must fall until it lands."
            );
        }

        [Test]
        public void Move_JumpDuringADash_IsIgnored()
        {
            // GIVEN
            _arena.Motor.StartDash(_forward);

            // WHEN
            _arena.Run(_forward.WithJump(), 2);

            // THEN
            Assert.That(
                _arena.Motor.Phase,
                Is.EqualTo(MovementPhase.Dashing),
                "A dash stays on the ground until it ends."
            );
        }

        [Test]
        public void EndDash_DuringADash_LeavesNothingForAReplayToMove()
        {
            // GIVEN
            _arena.Motor.StartDash(_forward);
            _arena.Run(_still, 3);

            // WHEN
            _arena.Motor.EndDash();

            // THEN
            Assert.That(
                (_arena.Motor.Phase, _arena.Motor.GetState().DashTicksRemaining),
                Is.EqualTo((MovementPhase.Grounded, 0u)),
                "A character that died in its dash stays where it fell: a state that still dashes makes every client slide it."
            );
        }

        [Test]
        public void EndDash_InTheAir_KeepsTheJump()
        {
            // GIVEN
            _arena.Run(_still.WithJump(), 1);
            _arena.Run(_still, 5);

            // WHEN
            _arena.Motor.EndDash();

            // THEN
            Assert.That(
                _arena.Motor.Phase,
                Is.EqualTo(MovementPhase.Airborne),
                "A character that dies in the air still has to fall to the ground."
            );
        }

        [Test]
        public void Restore_StateTakenInTheAir_ContinuesTheSameJump()
        {
            // GIVEN
            _arena.Run(_forward.WithJump(), 1);
            _arena.Run(_forward, 5);
            MovementReconcileState state = _arena.Motor.GetState();
            _arena.Run(_forward, 6);
            Vector3 expected = _arena.Position;
            _arena.Run(_forward, 3);

            // WHEN
            _arena.Motor.Restore(state);
            _arena.Run(_forward, 6);

            // THEN
            Assert.That(
                Vector3.Distance(_arena.Position, expected),
                Is.LessThan(0.001f),
                "A correction in the air must replay to the same place, or the character jitters on every jump."
            );
        }

        [Test]
        public void Move_AWholeJump_AllocatesNothing()
        {
            // GIVEN
            CharacterMotor motor = _arena.Motor;
            MoveRequest jump = _forward.WithJump();
            _arena.Run(jump, MotorArena.AirTimeTicks + 2);

            // WHEN
            void move()
            {
                for (int tick = 0; tick < MotorArena.AirTimeTicks + 2; tick++)
                {
                    motor.Move(jump, MotorArena.TickDeltaSeconds);
                }
            }

            // THEN
            Assert.That(
                move,
                AllocationConstraints.AllocatingGCMemory(Is.Not),
                "The server moves every character on every tick, so a jump must leave no garbage."
            );
        }
    }
}
