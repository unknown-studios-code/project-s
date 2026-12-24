using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectS.Server.Characters;
using ProjectS.Shared.Characters;
using ProjectS.Simulation.Characters;
using ProjectS.Simulation.Combat;
using ProjectS.Tests.EditMode.Combat;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Characters
{
    public class MovementResolverTests
    {
        private const uint ServerTick = 900;
        private const float Tolerance = 1e-3f;
        private const float RunStepMeters = MotorArena.SpeedMetersPerSecond * MotorArena.TickDeltaSeconds;

        // The dash covers 4 m in 11 ticks, about twice the running step.
        private const float DashStepMeters = 4f / 11f;

        private static readonly CharacterId _character = new(42);
        private static readonly ushort _east = MoveInputQuantization.QuantizeYaw(90f);
        private static readonly MoveRequest _run = new(0, sbyte.MaxValue, _east);
        private static readonly MoveRequest _forgedRun = new(sbyte.MaxValue, sbyte.MaxValue, _east);

        private MotorArena _arena;
        private ArenaFight _fight;
        private MovementResolver _resolver;

        [SetUp]
        public void SetUp()
        {
            _arena = new MotorArena();
            _fight = new ArenaFight();
            _resolver = new MovementResolver(_fight.Combat, MotorArena.TickDeltaSeconds, _fight.RejectionLogger);
        }

        [TearDown]
        public void TearDown()
        {
            _fight.Dispose();
            _arena.Dispose();
        }

        [Test]
        public void Resolve_LegalRun_MovesOneStepAndTurnsWithoutALogLine()
        {
            // GIVEN
            _fight.Join(_character);

            // WHEN
            DodgeOutcome outcome = Resolve(_run, ServerTick);

            // THEN
            Assert.That(outcome, Is.EqualTo(DodgeOutcome.None), "A request without a dodge has none to tell about.");
            Assert.That(
                _arena.Position.z,
                Is.EqualTo(RunStepMeters).Within(Tolerance),
                "Full forward input must run the character one step."
            );
            Assert.That(_arena.Motor.Yaw, Is.EqualTo(_east), "The character must turn to where its owner aims.");
            AssertLogged();
        }

        [Test]
        public void Resolve_ForgedDirectionWithADodge_ChangesNothing()
        {
            // GIVEN
            _fight.Join(_character);
            ushort yawBefore = _arena.Motor.Yaw;

            // WHEN
            DodgeOutcome outcome = Resolve(_forgedRun.WithDodge(), ServerTick);

            // THEN
            Assert.That(
                (outcome, GetDistanceMoved(), _arena.Motor.Yaw),
                Is.EqualTo((DodgeOutcome.Refused, 0f, yawBefore)),
                "The tick of a request with a forged direction must neither move, turn nor dash the character."
            );
            AssertLogged(Refused(nameof(MoveRequest), nameof(MoveRejectionReason.InputAboveFullSpeed)));
            Assert.That(
                _fight.Dodge(_character, ServerTick),
                Is.True,
                "Its dodge must not have started, so it can start no cooldown either."
            );
        }

        [Test]
        public void Resolve_LegalDodge_DashesOneStep()
        {
            // GIVEN
            _fight.Join(_character);

            // WHEN
            DodgeOutcome outcome = Resolve(_run.WithDodge(), ServerTick);

            // THEN
            Assert.That(outcome, Is.EqualTo(DodgeOutcome.Started), "An idle character on the ground may dodge.");
            Assert.That(
                _arena.Position.z,
                Is.EqualTo(DashStepMeters).Within(Tolerance),
                "The dash replaces running, and its own longer step is the limit while it lasts."
            );
            AssertLogged();
        }

        [Test]
        public void Resolve_DodgeOnCooldown_StillRuns()
        {
            // GIVEN
            _fight.Join(_character);
            _fight.Dodge(_character, ServerTick - 20);

            // WHEN
            DodgeOutcome outcome = Resolve(_run.WithDodge(), ServerTick);

            // THEN
            Assert.That(outcome, Is.EqualTo(DodgeOutcome.Refused), "The owner predicted a dodge it must take back.");
            Assert.That(
                _arena.Position.z,
                Is.EqualTo(RunStepMeters).Within(Tolerance),
                "A refused dodge must cost the character nothing but the dodge."
            );
            AssertLogged(Refused("Dodge", nameof(CombatActionCheck.OnCooldown)));
        }

        [Test]
        public void Resolve_JumpFromTheGround_RisesWithoutALogLine()
        {
            // GIVEN
            _fight.Join(_character);

            // WHEN
            Resolve(_run.WithJump(), ServerTick);

            // THEN
            Assert.That(
                _arena.Motor.Phase,
                Is.EqualTo(MovementPhase.Airborne),
                "A character on the ground may jump while it runs."
            );
            Assert.That(
                _arena.Position.z,
                Is.EqualTo(RunStepMeters).Within(Tolerance),
                "How far the jump rises must not count against the running limit, which would undo the tick."
            );
            AssertLogged();
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Resolve_JumpInADashOrInTheAir_KeepsMovingWithoutTheJump(bool isDashing)
        {
            // GIVEN
            _fight.Join(_character);
            Resolve(isDashing ? _run.WithDodge() : _run.WithJump(), ServerTick);
            MovementPhase phaseBefore = _arena.Motor.Phase;
            float distanceBefore = _arena.Position.z;

            // WHEN
            Resolve(_run.WithJump(), ServerTick + 1);

            // THEN
            Assert.That(
                (_arena.Motor.Phase, _arena.Position.z > distanceBefore),
                Is.EqualTo((phaseBefore, true)),
                "A jump asked for off the ground must cost the character nothing but the jump."
            );
            AssertLogged(Refused(nameof(MoveRequest), nameof(MoveRejectionReason.JumpFromWrongPhase), ServerTick + 1));
        }

        // Rules that tolerate only half a step stand in for a body that something pushed too far.
        [TestCase(true)]
        [TestCase(false)]
        public void Resolve_BodyWentTooFar_GoesBackWhereItStarted(bool isDodging)
        {
            // GIVEN
            _fight.Join(_character);
            var jump = new JumpDefinition(MotorArena.HeightMeters, MotorArena.AirTimeTicks);
            var settings = new MovementSettings(MotorArena.SpeedMetersPerSecond, 0.5f, jump);
            _arena.Motor.Rules = new MovementRules(settings, new DodgeDefinition(30, 11, 4f));

            // WHEN
            Resolve(isDodging ? _run.WithDodge() : _run, ServerTick);

            // THEN
            Assert.That(GetDistanceMoved(), Is.Zero, "A tick that moved the character too far must be undone.");
            AssertLogged(Refused(nameof(MoveRequest), nameof(MoveRejectionReason.DisplacementAboveLimit)));
        }

        [Test]
        public void Resolve_DeadCharacterRunsAndJumps_LiesStillWithoutALogLine()
        {
            // GIVEN
            _fight.Join(_character, health: 0);
            ushort yawBefore = _arena.Motor.Yaw;

            // WHEN
            Resolve(_run.WithJump(), ServerTick, isDead: true);

            // THEN
            Assert.That(
                (GetDistanceMoved(), _arena.Motor.Yaw),
                Is.EqualTo((0f, yawBefore)),
                "A dead character must neither run, jump nor turn."
            );
            AssertLogged();
        }

        [Test]
        public void Resolve_DeadCharacterDodges_IsRefusedAndLogged()
        {
            // GIVEN
            _fight.Join(_character, health: 0);

            // WHEN
            DodgeOutcome outcome = Resolve(_run.WithDodge(), ServerTick, isDead: true);

            // THEN
            Assert.That(
                (outcome, GetDistanceMoved()),
                Is.EqualTo((DodgeOutcome.Refused, 0f)),
                "A dead character must not dash."
            );
            AssertLogged(Refused("Dodge", "Dead"));
        }

        [Test]
        public void Resolve_CharacterDiedInTheAir_StillFalls()
        {
            // GIVEN
            _fight.Join(_character, health: 0);
            _arena.Motor.Move(_run.WithJump(), MotorArena.TickDeltaSeconds);
            float distanceBefore = _arena.Position.z;

            // WHEN
            for (uint tick = 0; tick < MotorArena.AirTimeTicks * 2; tick++)
            {
                Resolve(_run, ServerTick + tick, isDead: true);
            }

            // THEN
            Assert.That(
                (_arena.Motor.Phase, _arena.Position.z),
                Is.EqualTo((MovementPhase.Grounded, distanceBefore)),
                "A body must land where it died instead of hanging in the air or running on."
            );
        }

        private DodgeOutcome Resolve(MoveRequest request, uint tick, bool isDead = false)
        {
            return _resolver.Resolve(new MovementTick(_character, tick, isDead), request, _arena.Motor);
        }

        private float GetDistanceMoved()
        {
            Vector3 position = _arena.Position;
            return new Vector2(position.x, position.z).magnitude;
        }

        // The metrics count refusals by the type of the request too, so it is as much part of the log as the reason.
        private void AssertLogged(params string[] refusals)
        {
            IEnumerable<string> logged = _fight.RejectionLogger.Rejections.Select(rejection =>
                $"{rejection.Character} {rejection.RequestType} {rejection.Reason} at {rejection.Tick}"
            );
            Assert.That(
                string.Join(", ", logged),
                Is.EqualTo(string.Join(", ", refusals)),
                "Each refusal must be in the server log once, by character ID, request, reason and tick, and nothing else."
            );
        }

        private static string Refused(string requestType, string reason, uint tick = ServerTick)
        {
            return $"{_character} {requestType} {reason} at {tick}";
        }
    }
}
