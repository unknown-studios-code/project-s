using NUnit.Framework;
using ProjectS.Server.Characters;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using ProjectS.Tests.EditMode.Combat;
using UnityEngine;
using AllocationConstraints = UnityEngine.TestTools.Constraints.ConstraintExtensions;

namespace ProjectS.Tests.EditMode.Characters
{
    public class MovementResolverAllocationTests
    {
        private const uint FirstTick = 1000;
        private const uint TicksPerRound = 100;

        private static readonly CharacterId _character = new(42);
        private static readonly MoveRequest _run = new(0, sbyte.MaxValue, 0);

        private MotorArena _arena;
        private ArenaFight _fight;
        private MovementResolver _resolver;

        [SetUp]
        public void SetUp()
        {
            _arena = new MotorArena();
            _fight = new ArenaFight();
            _fight.Join(_character);
            _resolver = new MovementResolver(_fight.Combat, MotorArena.TickDeltaSeconds, _fight.RejectionLogger);
            PlayRound(0);
        }

        [TearDown]
        public void TearDown()
        {
            _fight.Dispose();
            _arena.Dispose();
        }

        [Test]
        public void Resolve_RunDodgeAndJump_AllocatesNothing()
        {
            // GIVEN

            // WHEN
            void playRound() => PlayRound(1);

            // THEN
            Assert.That(
                playRound,
                AllocationConstraints.AllocatingGCMemory(Is.Not),
                "The server runs this for every character on every tick and must leave no garbage."
            );
            Assert.That(
                (_arena.Motor.Phase, _fight.RejectionLogger.Rejections.Count),
                Is.EqualTo((MovementPhase.Airborne, 0)),
                "The round must have ended in the jump it asked for, with nothing refused on the way."
            );
        }

        // A dodge with its whole dash, one running step, and the start of a jump.
        private void PlayRound(uint round)
        {
            uint first = FirstTick + (round * TicksPerRound);
            _arena.PlaceAt(new Vector3(0f, MotorArena.RestingHeightMeters, 0f));
            _arena.Motor.Stop();
            Resolve(_run.WithDodge(), first);
            for (uint tick = 1; tick <= ArenaFight.DodgeTicks; tick++)
            {
                Resolve(_run, first + tick);
            }

            Resolve(_run.WithJump(), first + ArenaFight.DodgeTicks + 1);
        }

        private void Resolve(MoveRequest request, uint tick)
        {
            _resolver.Resolve(new MovementTick(_character, tick, isDead: false), request, _arena.Motor);
        }
    }
}
