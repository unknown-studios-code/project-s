using NUnit.Framework;
using ProjectS.Server.Core;

namespace ProjectS.Tests.EditMode.Core
{
    public class ServerCommandLineTests
    {
        private const string DefaultPath = "/opt/project-s/ServerConfig.json";

        [Test]
        public void GetConfigPath_ServerConfigArgument_ReturnsItsValue()
        {
            // GIVEN
            string[] arguments =
            {
                "ProjectS.x86_64",
                "-logFile",
                "server.log",
                "-serverConfig",
                "/srv/ServerConfig.json",
            };

            // WHEN
            string path = ServerCommandLine.GetConfigPath(arguments, DefaultPath);

            // THEN
            Assert.That(path, Is.EqualTo("/srv/ServerConfig.json"), "-serverConfig must override the path.");
        }

        [Test]
        public void GetConfigPath_NoServerConfigArgument_ReturnsDefaultPath()
        {
            // GIVEN
            string[] arguments = { "ProjectS.x86_64", "-logFile", "server.log" };

            // WHEN
            string path = ServerCommandLine.GetConfigPath(arguments, DefaultPath);

            // THEN
            Assert.That(path, Is.EqualTo(DefaultPath), "Without -serverConfig the server must read the default file.");
        }
    }
}
