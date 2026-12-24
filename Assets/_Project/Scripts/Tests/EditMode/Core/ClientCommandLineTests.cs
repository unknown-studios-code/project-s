// Unity's player arguments for a headless run.
// cspell:words batchmode nographics
using NUnit.Framework;
using ProjectS.Client.Bots;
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

        [Test]
        public void Parse_NoBotSwitch_IsAPlayer()
        {
            // GIVEN
            string[] arguments = { "ProjectS.exe", "-botSeed", "5" };

            // WHEN
            var commandLine = ClientCommandLine.Parse(arguments);

            // THEN
            Assert.That(commandLine.Bot.IsEnabled, Is.False, "Only -bot turns a client into a bot.");
        }

        [Test]
        public void Parse_BotSwitchAlone_PlaysWithTheDefaultBotSettings()
        {
            // GIVEN
            string[] arguments = { "project-s-bot.x86_64", "-batchmode", "-nographics", "-bot" };

            // WHEN
            BotSettings bot = ClientCommandLine.Parse(arguments).Bot;

            // THEN
            Assert.That(
                (bot.IsEnabled, bot.Seed, bot.DecisionTicks, bot.EngageMeters, bot.ReachMeters),
                Is.EqualTo((true, 1, 6, 15f, 2.5f)),
                "-bot alone must start a bot with seed 1, a decision every 6 ticks, 15 m engage and 2.5 m reach."
            );
            Assert.That(
                (bot.DodgeChance, bot.WanderMeters),
                Is.EqualTo((0.05f, 20f)),
                "-bot alone must dodge at random 5% of decisions and wander 20 m around the arena's center."
            );
        }

        [Test]
        public void Parse_EveryBotArgument_OverridesItsDefault()
        {
            // GIVEN
            string[] arguments =
            {
                "project-s-bot.x86_64",
                "-bot",
                "-botSeed",
                "42",
                "-botDecisionTicks",
                "3",
                "-botEngageMeters",
                "8.5",
                "-botReachMeters",
                "1.5",
                "-botDodgeChance",
                "0.25",
                "-botWanderMeters",
                "12",
                "-botJumpChance",
                "0.5",
            };

            // WHEN
            var commandLine = ClientCommandLine.Parse(arguments);
            BotSettings bot = commandLine.Bot;

            // THEN
            Assert.That(
                (commandLine.IsValid, bot.Seed, bot.DecisionTicks, bot.EngageMeters, bot.ReachMeters),
                Is.EqualTo((true, 42, 3, 8.5f, 1.5f)),
                "Each -bot argument must replace its default, read with a dot as the decimal separator."
            );
            Assert.That(
                (bot.DodgeChance, bot.WanderMeters, bot.JumpChance),
                Is.EqualTo((0.25f, 12f, 0.5f)),
                "-botDodgeChance, -botWanderMeters and -botJumpChance must replace their defaults."
            );
        }

        [TestCase("-1")]
        [TestCase("1.5")]
        [TestCase("seed")]
        public void Parse_SeedNotAWholeNumber_IsRejected(string seed)
        {
            // GIVEN
            string[] arguments = { "project-s-bot.x86_64", "-bot", "-botSeed", seed };

            // WHEN
            var commandLine = ClientCommandLine.Parse(arguments);

            // THEN
            Assert.That(commandLine.IsValid, Is.False, $"-botSeed {seed} is not a seed and must be rejected.");
        }

        [TestCase("-0.1")]
        [TestCase("1.1")]
        [TestCase("NaN")]
        [TestCase("often")]
        public void Parse_DodgeChanceOutsideZeroToOne_IsRejected(string chance)
        {
            // GIVEN
            string[] arguments = { "project-s-bot.x86_64", "-bot", "-botDodgeChance", chance };

            // WHEN
            var commandLine = ClientCommandLine.Parse(arguments);

            // THEN
            Assert.That(
                commandLine.IsValid,
                Is.False,
                $"-botDodgeChance {chance} is not a chance and must be rejected."
            );
        }

        [TestCase("-botDecisionTicks", "0")]
        [TestCase("-botEngageMeters", "0")]
        [TestCase("-botReachMeters", "-2")]
        [TestCase("-botWanderMeters", "Infinity")]
        public void Parse_BotDistanceOrIntervalNotPositive_IsRejected(string name, string value)
        {
            // GIVEN
            string[] arguments = { "project-s-bot.x86_64", "-bot", name, value };

            // WHEN
            var commandLine = ClientCommandLine.Parse(arguments);

            // THEN
            Assert.That(commandLine.IsValid, Is.False, $"{name} {value} must be a positive number and be rejected.");
        }
    }
}
