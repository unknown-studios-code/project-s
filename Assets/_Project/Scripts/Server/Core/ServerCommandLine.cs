using System.Collections.Generic;
using ProjectS.Shared.Core;

namespace ProjectS.Server.Core
{
    /// <summary>Reads the dedicated server's command line.</summary>
    internal static class ServerCommandLine
    {
        private const string ConfigArgument = "-serverConfig";

        /// <returns>The path after <c>-serverConfig</c>, or <paramref name="defaultPath"/> without it.</returns>
        public static string GetConfigPath(IReadOnlyList<string> arguments, string defaultPath)
        {
            return CommandLineArguments.GetValueAfter(arguments, ConfigArgument) ?? defaultPath;
        }
    }
}
