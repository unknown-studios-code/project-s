using NUnit.Framework;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;

namespace ProjectS.Tests.EditMode.Core
{
    public class RequestRateLimiterTests
    {
        private const int MaximumRequests = 5;
        private const uint WindowTicks = 30;
        private const uint FirstTick = 100;

        private static readonly CharacterId _character = new(7);
        private static readonly CharacterId _otherCharacter = new(8);

        [Test]
        public void TryAcquire_RequestAtTheLimit_Passes()
        {
            // GIVEN
            var limiter = new RequestRateLimiter(MaximumRequests, WindowTicks, capacity: 2);
            AcquireTimes(limiter, MaximumRequests - 1);

            // WHEN
            bool isAllowed = limiter.TryAcquire(_character, FirstTick + MaximumRequests - 1);

            // THEN
            Assert.That(isAllowed, Is.True, "The fifth request in a second is still within the limit of five.");
        }

        [Test]
        public void TryAcquire_NextRequestInTheWindow_IsRefused()
        {
            // GIVEN
            var limiter = new RequestRateLimiter(MaximumRequests, WindowTicks, capacity: 2);
            AcquireTimes(limiter, MaximumRequests);

            // WHEN
            bool isAllowed = limiter.TryAcquire(_character, FirstTick + WindowTicks - 1);

            // THEN
            Assert.That(
                isAllowed,
                Is.False,
                "A sixth request while the first is still in the window is over the rate."
            );
        }

        [Test]
        public void TryAcquire_WindowSlidPastTheOldestRequest_Passes()
        {
            // GIVEN
            var limiter = new RequestRateLimiter(MaximumRequests, WindowTicks, capacity: 2);
            AcquireTimes(limiter, MaximumRequests);

            // WHEN
            bool isAllowed = limiter.TryAcquire(_character, FirstTick + WindowTicks);

            // THEN
            Assert.That(
                isAllowed,
                Is.True,
                "Once the window slides past the first request, a new one fits: the limit counts the last window only."
            );
        }

        [Test]
        public void TryAcquire_OtherCharacter_HasItsOwnLimit()
        {
            // GIVEN
            var limiter = new RequestRateLimiter(MaximumRequests, WindowTicks, capacity: 2);
            AcquireTimes(limiter, MaximumRequests);

            // WHEN
            bool isAllowed = limiter.TryAcquire(_otherCharacter, FirstTick + MaximumRequests);

            // THEN
            Assert.That(isAllowed, Is.True, "One character's requests must not count against another's limit.");
        }

        [Test]
        public void Remove_CharacterThatLeft_FreesItsStorageForTheNext()
        {
            // GIVEN
            var limiter = new RequestRateLimiter(MaximumRequests, WindowTicks, capacity: 1);
            limiter.TryAcquire(_character, FirstTick);

            // WHEN
            limiter.Remove(_character);

            // THEN
            Assert.That(
                limiter.TryAcquire(_otherCharacter, FirstTick),
                Is.True,
                "A character that joins after another left must get the freed storage, at full capacity."
            );
        }

        [TestCase(1u, false)]
        [TestCase(WindowTicks - 1, false)]
        [TestCase(WindowTicks, true)]
        public void TryReportRefusal_TicksSinceTheLastReport_AllowsOnePerWindow(uint ticksSince, bool expected)
        {
            // GIVEN
            var limiter = new RequestRateLimiter(MaximumRequests, WindowTicks, capacity: 2);
            limiter.TryReportRefusal(_character, FirstTick);

            // WHEN
            bool isReported = limiter.TryReportRefusal(_character, FirstTick + ticksSince);

            // THEN
            Assert.That(isReported, Is.EqualTo(expected), "A flood gets one report per window, not one per request.");
        }

        [Test]
        public void TryReportRefusal_FirstOfEachCharacter_IsReported()
        {
            // GIVEN
            var limiter = new RequestRateLimiter(MaximumRequests, WindowTicks, capacity: 2);
            limiter.TryReportRefusal(_character, FirstTick);

            // WHEN
            bool isReported = limiter.TryReportRefusal(_otherCharacter, FirstTick);

            // THEN
            Assert.That(isReported, Is.True, "One character's flood must not hide another character's.");
        }

        [Test]
        public void TryReportRefusal_StorageOfACharacterThatLeft_ReportsTheNextOne()
        {
            // GIVEN
            var limiter = new RequestRateLimiter(MaximumRequests, WindowTicks, capacity: 1);
            limiter.TryReportRefusal(_character, FirstTick);
            limiter.Remove(_character);

            // WHEN
            bool isReported = limiter.TryReportRefusal(_otherCharacter, FirstTick + 1);

            // THEN
            Assert.That(
                isReported,
                Is.True,
                "A character that joins must not inherit the silence of the one that left."
            );
        }

        private static void AcquireTimes(RequestRateLimiter limiter, int count)
        {
            for (int i = 0; i < count; i++)
            {
                limiter.TryAcquire(_character, FirstTick + (uint)i);
            }
        }
    }
}
