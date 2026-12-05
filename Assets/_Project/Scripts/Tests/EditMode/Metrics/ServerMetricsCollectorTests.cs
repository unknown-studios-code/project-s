using System.Collections.Generic;
using FishNet.Transporting;
using NUnit.Framework;
using ProjectS.Server.Combat;
using ProjectS.Server.Core;
using ProjectS.Server.Metrics;
using ProjectS.Shared.Characters;
using ProjectS.Tests.EditMode.Fakes;

namespace ProjectS.Tests.EditMode.Metrics
{
    public class ServerMetricsCollectorTests
    {
        private const int TickRateHertz = 30;
        private const int WindowTicks = 3;
        private const double Tolerance = 1e-9;

        private FakeTimestampProvider _clock;
        private FakeTrafficCounter _traffic;
        private MetricsRejectionLogger _rejections;
        private ServerMetricsCollector _collector;

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeTimestampProvider();
            _traffic = new FakeTrafficCounter();
            _rejections = new MetricsRejectionLogger(new FakeRejectionLogger());
            _collector = new ServerMetricsCollector(_rejections, _traffic, _clock, TickRateHertz, WindowTicks);
        }

        [Test]
        public void EndTick_ThreeTimedTicks_AddsUpTheirCountAndDurations()
        {
            // GIVEN
            RunTick(10);
            RunTick(20);

            // WHEN
            RunTick(30);

            // THEN
            ServerMetricsSnapshot snapshot = CopyLatest();
            Assert.That(snapshot.Ticks, Is.EqualTo(3), "Each tick that ended counts once.");
            Assert.That(
                snapshot.TickDurationSecondsSum,
                Is.EqualTo(0.06).Within(Tolerance),
                "Ticks of 10, 20 and 30 ms spend 60 ms in all."
            );
        }

        // Windows of three ticks: the maximum is 0 until the first window ends, keeps the last completed window's
        // longest tick while the next fills, and starts again from the next window's own ticks.
        [TestCase(new long[] { 10, 50 }, 0d)]
        [TestCase(new long[] { 10, 50, 20 }, 0.05)]
        [TestCase(new long[] { 10, 50, 20, 30, 10 }, 0.05)]
        [TestCase(new long[] { 10, 50, 20, 30, 10, 10 }, 0.03)]
        public void EndTick_TickDurations_MaximumIsTheLongestOfTheLastCompletedWindow(
            long[] milliseconds,
            double expectedSeconds
        )
        {
            // GIVEN
            int lastTick = milliseconds.Length - 1;
            for (int i = 0; i < lastTick; i++)
            {
                RunTick(milliseconds[i]);
            }

            // WHEN
            RunTick(milliseconds[lastTick]);

            // THEN
            Assert.That(
                CopyLatest().TickDurationSecondsMax,
                Is.EqualTo(expectedSeconds).Within(Tolerance),
                "The longest tick reported must be the one of the last window of three ticks that ended."
            );
        }

        [Test]
        public void CopyLatest_ChangeAfterTheLastTick_HoldsTheValuesThatTickPublished()
        {
            // GIVEN
            _collector.CountConnectionChange(RemoteConnectionState.Started);
            RunTick(10);
            _collector.CountConnectionChange(RemoteConnectionState.Started);

            // WHEN
            ServerMetricsSnapshot snapshot = CopyLatest();

            // THEN
            Assert.That(
                (snapshot.Ticks, snapshot.Players),
                Is.EqualTo((1L, 1)),
                "A scrape must see what the last tick published, not a player who connected after it."
            );
        }

        [Test]
        public void CopyLatest_ReadBetweenTicks_LeavesTheCountsRunning()
        {
            // GIVEN
            RunTick(10);
            RunTick(10);
            CopyLatest();

            // WHEN
            RunTick(10);

            // THEN
            Assert.That(
                CopyLatest().Ticks,
                Is.EqualTo(3),
                "Reading the snapshot must not reset or change the collector's counts."
            );
        }

        [Test]
        public void EndTick_TwoClientsConnectedAndOneLeft_PublishesOnePlayer()
        {
            // GIVEN
            _collector.CountConnectionChange(RemoteConnectionState.Started);
            _collector.CountConnectionChange(RemoteConnectionState.Started);
            _collector.CountConnectionChange(RemoteConnectionState.Stopped);

            // WHEN
            RunTick(10);

            // THEN
            Assert.That(CopyLatest().Players, Is.EqualTo(1), "The player gauge follows connections and departures.");
        }

        [Test]
        public void EndTick_TrafficTotalsGrew_PublishesTheLatestTotals()
        {
            // GIVEN
            _traffic.SentBytes = 100;
            _traffic.ReceivedBytes = 40;
            RunTick(10);
            _traffic.SentBytes = 250;
            _traffic.ReceivedBytes = 90;

            // WHEN
            RunTick(10);

            // THEN
            ServerMetricsSnapshot snapshot = CopyLatest();
            Assert.That(
                (snapshot.SentBytes, snapshot.ReceivedBytes),
                Is.EqualTo((250L, 90L)),
                "The byte counters must carry the transport's running totals as of the last tick."
            );
        }

        [Test]
        public void EndTick_TwoHitsLandedAndOneAbsorbed_PublishesEachOutcome()
        {
            // GIVEN
            _collector.CountHit(HitOutcome.Landed);
            _collector.CountHit(HitOutcome.Landed);
            _collector.CountHit(HitOutcome.AbsorbedByDodge);

            // WHEN
            RunTick(10);

            // THEN
            ServerMetricsSnapshot snapshot = CopyLatest();
            Assert.That(
                (snapshot.HitsLanded, snapshot.HitsAbsorbed),
                Is.EqualTo((2L, 1L)),
                "Hits that landed and hits a dodge absorbed are counted apart."
            );
        }

        [Test]
        public void CopyLatest_RejectionLoggedBeforeTheTick_ListsItsSeries()
        {
            // GIVEN
            _rejections.LogRejection(new RequestRejection(new CharacterId(7), "AttackRequest", "OnCooldown", 100));
            RunTick(10);
            var rejections = new List<RejectionSeries>();

            // WHEN
            _collector.CopyLatest(rejections);

            // THEN
            Assert.That(
                rejections,
                Is.EqualTo(new[] { new RejectionSeries("AttackRequest", "OnCooldown", 1) }),
                "The tick must publish every rejection series with its count."
            );
        }

        private void RunTick(long milliseconds)
        {
            _collector.BeginTick();
            _clock.Advance(milliseconds);
            _collector.EndTick();
        }

        private ServerMetricsSnapshot CopyLatest()
        {
            return _collector.CopyLatest(new List<RejectionSeries>());
        }
    }
}
