using NUnit.Framework;
using ProjectS.Client.Core;

namespace ProjectS.Tests.EditMode.Core
{
    public class ClientCommandLineTests
    {
        [Test]
        public void Parse_NoArguments_ConnectsToLoopbackOnPort7770()
        {
            // GIVEN
            string[] arguments = { "ProjectS.exe" };

            // WHEN
            var commandLine = ClientCommandLine.Parse(arguments);

            // THEN
            Assert.That(commandLine.Address, Is.EqualTo("127.0.0.1"), "The client must default to this machine.");
            Assert.That(commandLine.Port, Is.EqualTo(7770), "The client must default to the server's port 7770.");
        }

        [Test]
        public void Parse_AddressAndPortArguments_OverrideTheDefaults()
        {
            // GIVEN
            string[] arguments = { "ProjectS.exe", "-address", "172.20.0.2", "-port", "7771" };

            // WHEN
            var commandLine = ClientCommandLine.Parse(arguments);

            // THEN
            Assert.That(commandLine.Address, Is.EqualTo("172.20.0.2"), "-address must choose the server.");
            Assert.That(commandLine.Port, Is.EqualTo(7771), "-port must choose the server's port.");
        }

        [TestCase("0")]
        [TestCase("65536")]
        [TestCase("-1")]
        [TestCase("port")]
        public void Parse_PortOutsideOneTo65535_IsRejected(string port)
        {
            // GIVEN
            string[] arguments = { "ProjectS.exe", "-port", port };

            // WHEN
            var commandLine = ClientCommandLine.Parse(arguments);

            // THEN
            Assert.That(commandLine.IsValid, Is.False, $"-port {port} is not a UDP port and must be rejected.");
        }
    }
}
