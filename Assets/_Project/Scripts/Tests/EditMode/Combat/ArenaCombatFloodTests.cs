using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;

namespace ProjectS.Tests.EditMode.Combat
{
    public class ArenaCombatFloodTests
    {
        private const uint ServerTick = 1000;
        private const int RequestsPerTick = 200;

        private static readonly CharacterId _attacker = new(42);

        private ArenaFight _fight;

        [SetUp]
        public void SetUp()
        {
            _fight = new ArenaFight();
            _fight.Join(_attacker);
        }

        [TearDown]
        public void TearDown()
        {
            _fight.Dispose();
        }

        [Test]
        public void Handle_FloodInOneTick_AnswersOnlyTheFirstOverTheRate()
        {
            // GIVEN

            // WHEN
            IEnumerable<AttackRejectionReason> answers = Flood(ServerTick).Skip(ArenaFight.MaximumAttacksPerWindow);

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
            IEnumerable<RequestRejection> overRate = _fight.RejectionLogger.Rejections.Where(IsOverRate);
            Assert.That(
                (overRate.Count(rejection => !rejection.IsRepeat), overRate.Count(rejection => rejection.IsRepeat)),
                Is.EqualTo((1, RequestsPerTick - ArenaFight.MaximumAttacksPerWindow - 1)),
                "A flood must leave one line in the log, and the metric must still count every request of it."
            );
        }

        [Test]
        public void Handle_FloodThatGoesOn_IsLoggedOnceASecond()
        {
            // GIVEN
            const int seconds = 3;

            // WHEN
            for (uint tick = 0; tick < seconds * ArenaFight.RateWindowTicks; tick++)
            {
                Flood(ServerTick + tick);
            }

            // THEN
            Assert.That(
                _fight.RejectionLogger.Rejections.Count(rejection => IsOverRate(rejection) && !rejection.IsRepeat),
                Is.EqualTo(seconds),
                "A flood that goes on must show in the log every second, or it looks as if it had stopped."
            );
        }

        private List<AttackRejectionReason> Flood(uint tick)
        {
            return Enumerable.Range(0, RequestsPerTick).Select(_ => _fight.Attack(_attacker, tick)).ToList();
        }

        private static bool IsOverRate(RequestRejection rejection)
        {
            return rejection.Reason == nameof(AttackRejectionReason.OverRate);
        }
    }
}
