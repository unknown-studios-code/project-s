using NUnit.Framework;
using ProjectS.Server.Core;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectS.Tests.EditMode.Core
{
    public class ServerErrorLoggerTests
    {
        [Test]
        public void LogError_AnyMessage_StartsWithTheWordTheLogPipelineLooksFor()
        {
            // GIVEN

            // WHEN
            ServerErrorLogger.LogError("The port is in use.");

            // THEN
            // A player's log has no severity: without the word the line ships as info and no alert counts it.
            LogAssert.Expect(LogType.Error, "Error: The port is in use.");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
