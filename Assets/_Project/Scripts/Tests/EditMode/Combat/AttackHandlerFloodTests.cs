using System.Collections.Generic;
using System.Linq;
using FishNet.Managing.Timing;
using NUnit.Framework;
using ProjectS.Server.Characters;
using ProjectS.Server.Combat;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Combat;
using ProjectS.Tests.EditMode.Fakes;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Combat
{
    /// <summary>What a client that sends attack requests without a pause gets: one log line and one answer a second.</summary>
    public class AttackHandlerFloodTests
    {
        private const int Capacity = 4;
        private const int MaximumRequestsPerWindow = 5;
        private const uint RateWindowTicks = 30;
        private const uint ServerTick = 1000;
        private const int RequestsPerTick = 100;

        private static readonly CharacterId _attacker = new(42);

        private FakeRejectionLogger _rejectionLogger;
        private AttackHandler _handler;

        [SetUp]
        public void SetUp()
        {
            var timings = new AttackTimings(8, 3, 11, 30);
            var dodgeRules = new DodgeRules(new DodgeDefinition(30, 11, 4f));
            var combatants = new CombatTimelineRegistry(Capacity);
            var respawner = new CharacterRespawner(
                new ArenaCharacters(Capacity),
                new SpawnPointRotation(new[] { Pose.identity }),
                90,
                Capacity
            );
            var attack = new AttackDefinition(timings, 2f, 1f, 2f, 10, 5);
            _rejectionLogger = new FakeRejectionLogger();
            _handler = new AttackHandler(
                new AttackRules(timings),
                dodgeRules,
                combatants,
                new RequestRateLimiter(MaximumRequestsPerWindow, RateWindowTicks, Capacity),
                new HitResolver(combatants, new FakeHitValidator(), respawner, attack, dodgeRules, Capacity),
                9,
                _rejectionLogger
            );
            _handler.Add(_attacker, new FakeDamageable(100));
        }

        [Test]
        public void Handle_FloodInOneTick_AnswersOnlyTheFirstOverTheRate()
        {
            // GIVEN

            // WHEN
            IEnumerable<AttackRejectionReason> answers = Flood(ServerTick).Skip(MaximumRequestsPerWindow);

            // THEN
            Assert.That(
                (answers.First(), answers.Skip(1).Distinct().Single()),
                Is.EqualTo((AttackRejectionReason.OverRate, AttackRejectionReason.OverRateAgain)),
                "The server must not send a flooding client an answer for every request."
            );
        }

        [Test]
        public void Handle_FloodInOneTick_LogsTheFirstOverTheRateAndCountsTheRest()
        {
            // GIVEN

            // WHEN
            Flood(ServerTick);

            // THEN
            IEnumerable<RequestRejection> overRate = _rejectionLogger.Rejections.Where(IsOverRate);
            Assert.That(
                (overRate.Count(rejection => !rejection.IsRepeat), overRate.Count(rejection => rejection.IsRepeat)),
                Is.EqualTo((1, RequestsPerTick - MaximumRequestsPerWindow - 1)),
                "A flood must leave one line in the log, and the metric must still count every request of it."
            );
        }

        [Test]
        public void Handle_FloodThatGoesOn_IsLoggedOnceASecond()
        {
            // GIVEN
            const int seconds = 3;

            // WHEN
            for (uint tick = 0; tick < seconds * RateWindowTicks; tick++)
            {
                Flood(ServerTick + tick);
            }

            // THEN
            Assert.That(
                _rejectionLogger.Rejections.Count(rejection => IsOverRate(rejection) && !rejection.IsRepeat),
                Is.EqualTo(seconds),
                "A flood that goes on must show in the log every second, or it looks as if it had stopped."
            );
        }

        private List<AttackRejectionReason> Flood(uint tick)
        {
            var receipt = new AttackReceipt(_attacker, isSenderOwner: true, tick);
            var request = new AttackRequest(new PreciseTick(tick - 5, 40), 0);
            return Enumerable.Range(0, RequestsPerTick).Select(_ => _handler.Handle(receipt, request)).ToList();
        }

        private static bool IsOverRate(RequestRejection rejection)
        {
            return rejection.Reason == nameof(AttackRejectionReason.OverRate);
        }
    }
}
