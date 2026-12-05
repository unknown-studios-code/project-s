using System.Collections.Generic;
using System.Globalization;
using ProjectS.Shared.Core;

namespace ProjectS.Client.Core
{
    /// <summary>The server a client connects to, read from <c>-address</c> and <c>-port</c> on its command line.</summary>
    internal readonly struct ClientCommandLine
    {
        public const string DefaultAddress = "127.0.0.1";
        public const ushort DefaultPort = 7770;

        private const string AddressArgument = "-address";
        private const string PortArgument = "-port";
        private const int MinimumPort = 1;

        private ClientCommandLine(string address, ushort port, string error)
        {
            Address = address;
            Port = port;
            Error = error;
        }

        public string Address { get; }

        public ushort Port { get; }

        /// <summary>Gets why the command line was rejected, or null when it was accepted.</summary>
        public string Error { get; }

        public bool IsValid => Error == null;

        public static ClientCommandLine Parse(IReadOnlyList<string> arguments)
        {
            string address = CommandLineArguments.GetValueAfter(arguments, AddressArgument) ?? DefaultAddress;
            string portText = CommandLineArguments.GetValueAfter(arguments, PortArgument);

            if (portText == null)
            {
                return new ClientCommandLine(address, DefaultPort, null);
            }

            bool isPort =
                int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out int port)
                && port >= MinimumPort
                && port <= ushort.MaxValue;

            return isPort
                ? new ClientCommandLine(address, (ushort)port, null)
                : new ClientCommandLine(address, DefaultPort, $"-port {portText} is not a port: use 1 to 65535.");
        }
    }
}
