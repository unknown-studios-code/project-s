using System.Collections.Generic;
using NUnit.Framework;
using ProjectS.Server.Core;
using ProjectS.Server.Metrics;
using ProjectS.Shared.Characters;
using ProjectS.Tests.EditMode.Fakes;

namespace ProjectS.Tests.EditMode.Metrics
{
    public class MetricsRejectionLoggerTests
    {
        private const string AttackRequest = "AttackRequest";
        private const string MoveRequest = "MoveRequest";

        private FakeRejectionLogger _inner;
        private MetricsRejectionLogger _logger;

        [SetUp]
        public void SetUp()
        {
            _inner = new FakeRejectionLogger();
            _logger = new MetricsRejectionLogger(_inner);
        }

        [Test]
        public void LogRejection_SameRequestAndReasonTwice_CountsTwoInOneSeries()
        {
            // GIVEN
            _logger.LogRejection(Rejection(1, AttackRequest, "OnCooldown"));

            // WHEN
            _logger.LogRejection(Rejection(2, AttackRequest, "OnCooldown"));

            // THEN
            Assert.That(
                Series(),
                Is.EqualTo(new[] { new RejectionSeries(AttackRequest, "OnCooldown", 2) }),
                "Two characters refused for the same request and reason add to one series: no character is a label."
            );
        }

        [Test]
        public void LogRejection_DifferentRequestsAndReasons_CountsEachPairApart()
        {
            // GIVEN
            _logger.LogRejection(Rejection(1, AttackRequest, "OnCooldown"));
            _logger.LogRejection(Rejection(1, AttackRequest, "OverRate"));

            // WHEN
            _logger.LogRejection(Rejection(1, MoveRequest, "InputAboveFullSpeed"));

            // THEN
            Assert.That(
                Series(),
                Is.EqualTo(
                    new[]
                    {
                        new RejectionSeries(AttackRequest, "OnCooldown", 1),
                        new RejectionSeries(AttackRequest, "OverRate", 1),
                        new RejectionSeries(MoveRequest, "InputAboveFullSpeed", 1),
                    }
                ),
                "Each request and reason pair is its own series, listed in the order it first appeared."
            );
        }

        [Test]
        public void LogRejection_AnyRejection_ForwardsItToTheInnerLogger()
        {
            // GIVEN
            RequestRejection rejection = Rejection(3, MoveRequest, "InputAboveFullSpeed");

            // WHEN
            _logger.LogRejection(rejection);

            // THEN
            Assert.That(
                _inner.Rejections,
                Is.EqualTo(new[] { rejection }),
                "Counting must not swallow the rejection: the server log still names the character and the tick."
            );
        }

        private static RequestRejection Rejection(int character, string requestType, string reason)
        {
            return new RequestRejection(new CharacterId(character), requestType, reason, tick: 500);
        }

        private List<RejectionSeries> Series()
        {
            var series = new List<RejectionSeries>();
            _logger.CopySeriesTo(series);
            return series;
        }
    }
}
