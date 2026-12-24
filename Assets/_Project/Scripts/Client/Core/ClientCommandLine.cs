using System.Collections.Generic;
using ProjectS.Client.Bots;

namespace ProjectS.Client.Core
{
    /// <summary>
    /// What a client's command line asks for: the server to connect to (<c>-address</c>, <c>-port</c>) and, with
    /// <c>-bot</c>, a bot instead of a player, with its <c>-bot...</c> settings.
    /// </summary>
    internal readonly struct ClientCommandLine
    {
        public const string DefaultAddress = "127.0.0.1";
        public const ushort DefaultPort = 7770;

        private const string AddressArgument = "-address";
        private const string PortArgument = "-port";
        private const string BotArgument = "-bot";
        private const string BotSeedArgument = "-botSeed";
        private const string BotDecisionTicksArgument = "-botDecisionTicks";
        private const string BotEngageMetersArgument = "-botEngageMeters";
        private const string BotReachMetersArgument = "-botReachMeters";
        private const string BotDodgeChanceArgument = "-botDodgeChance";
        private const string BotJumpChanceArgument = "-botJumpChance";
        private const string BotWanderMetersArgument = "-botWanderMeters";

        private ClientCommandLine(string address, ushort port, BotSettings bot, string error)
        {
            Address = address;
            Port = port;
            Bot = bot;
            Error = error;
        }

        public string Address { get; }

        public ushort Port { get; }

        /// <summary>
        /// Gets how the client plays as a bot. <c>-bot</c> alone enables it, so a bot whose other settings are refused
        /// still knows it is one.
        /// </summary>
        public BotSettings Bot { get; }

        /// <summary>Gets why the command line was rejected, or null when it was accepted.</summary>
        public string Error { get; }

        public bool IsValid => Error == null;

        public static ClientCommandLine Parse(IReadOnlyList<string> arguments)
        {
            var reader = new CommandLineReader(arguments);
            string address = reader.ReadText(AddressArgument, DefaultAddress);
            ushort port = reader.ReadPort(PortArgument, DefaultPort);
            var bot = new BotSettings(
                reader.HasSwitch(BotArgument),
                reader.ReadWholeNumber(BotSeedArgument, BotSettings.DefaultSeed, minimum: 0),
                reader.ReadWholeNumber(BotDecisionTicksArgument, BotSettings.DefaultDecisionTicks, minimum: 1),
                reader.ReadPositive(BotEngageMetersArgument, BotSettings.DefaultEngageMeters),
                reader.ReadPositive(BotReachMetersArgument, BotSettings.DefaultReachMeters),
                reader.ReadChance(BotDodgeChanceArgument, BotSettings.DefaultDodgeChance),
                reader.ReadChance(BotJumpChanceArgument, BotSettings.DefaultJumpChance),
                reader.ReadPositive(BotWanderMetersArgument, BotSettings.DefaultWanderMeters)
            );

            return new ClientCommandLine(address, port, bot, reader.Error);
        }
    }
}
