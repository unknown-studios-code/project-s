using NUnit.Framework;
using ProjectS.Server.Core;
using ProjectS.Shared.Characters;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectS.Tests.EditMode.Core
{
    public class ConsoleRejectionLoggerTests
    {
        [Test]
        public void LogRejection_AFirstOneAndARepeat_WritesOnlyTheFirst()
        {
            // GIVEN
            var logger = new ConsoleRejectionLogger();
            var character = new CharacterId(42);

            // WHEN
            logger.LogRejection(new RequestRejection(character, "AttackRequest", "OverRate", 1000));
            logger.LogRejection(new RequestRejection(character, "AttackRequest", "OverRate", 1001, isRepeat: true));

            // THEN
            LogAssert.Expect(LogType.Warning, "Rejected AttackRequest for character 42 at tick 1000: OverRate.");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
