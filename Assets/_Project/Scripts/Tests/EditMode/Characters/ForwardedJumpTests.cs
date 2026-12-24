using FishNet.Object.Prediction;
using NUnit.Framework;
using ProjectS.Shared.Characters;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Characters
{
    public class ForwardedJumpTests
    {
        private const uint PressTick = 100;
        private const ReplicateState Received = ReplicateState.Ticked | ReplicateState.Created;
        private const ReplicateState Replay = ReplicateState.Replayed | ReplicateState.Ticked | ReplicateState.Created;

        private ForwardedJump _jump;

        [SetUp]
        public void SetUp()
        {
            _jump = new ForwardedJump();
            _jump.WithAwaitedJump(Input(PressTick).WithJump(), Received);
        }

        [TestCase(PressTick - 2, true)]
        [TestCase(PressTick, true)]
        [TestCase(PressTick + ForwardedJump.MaximumDelayTicks - 1, true)]
        [TestCase(PressTick + ForwardedJump.MaximumDelayTicks, false)]
        public void WithAwaitedJump_PressLostAfterAStateOnTheGround_ComesBackWhileTheServerCanBeLate(
            uint stateTick,
            bool expected
        )
        {
            // GIVEN
            _jump.Reconcile(State(stateTick, ticksInAir: 0));

            // WHEN
            MoveRequest replayed = _jump.WithAwaitedJump(Input(PressTick + 10), Replay);

            // THEN
            Assert.That(
                replayed.IsJumpPressed,
                Is.EqualTo(expected),
                "An opponent's jump must go on while the server is late to run it, and end when the server refused it."
            );
        }

        [Test]
        public void WithAwaitedJump_ReplayOfTheTicksBeforeThePress_WaitsForThePressTick()
        {
            // GIVEN
            _jump.Reconcile(State(PressTick - 3, ticksInAir: 0));

            // WHEN
            bool isEarly = _jump.WithAwaitedJump(Input(PressTick - 1), Replay).IsJumpPressed;
            bool isOnTime = _jump.WithAwaitedJump(Input(PressTick), Replay).IsJumpPressed;

            // THEN
            Assert.That(
                (isEarly, isOnTime),
                Is.EqualTo((false, true)),
                "The jump must start on the tick of its press."
            );
        }

        [Test]
        public void WithAwaitedJump_LaterTicksOfOneReplay_PressOnlyOnce()
        {
            // GIVEN
            _jump.Reconcile(State(PressTick, ticksInAir: 0));
            _jump.WithAwaitedJump(Input(PressTick + 1), Replay);

            // WHEN
            MoveRequest next = _jump.WithAwaitedJump(Input(PressTick + 2), Replay);

            // THEN
            Assert.That(next.IsJumpPressed, Is.False, "One press is one jump.");
        }

        [Test]
        public void WithAwaitedJump_AfterTheServerShowedTheJump_NeverPressesAgain()
        {
            // GIVEN
            _jump.Reconcile(State(PressTick + 2, ticksInAir: 1));
            _jump.Reconcile(State(PressTick + 3, ticksInAir: 0));

            // WHEN
            MoveRequest next = _jump.WithAwaitedJump(Input(PressTick + 4), Replay);

            // THEN
            Assert.That(next.IsJumpPressed, Is.False, "A jump the server ran must not start a second time.");
        }

        private static MoveRequest Input(uint tick)
        {
            var request = new MoveRequest(0, 0, 0);
            request.SetTick(tick);
            return request;
        }

        private static MovementReconcileState State(uint tick, uint ticksInAir)
        {
            var state = new MovementReconcileState(Vector3.zero, 0, default, ticksInAir);
            state.SetTick(tick);
            return state;
        }
    }
}
