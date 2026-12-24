using UnityEngine;

namespace ProjectS.Server.Core
{
    /// <summary>
    /// Writes the server's own errors to its log. A player's log carries no severity, so the text says it: the log
    /// pipeline labels a line as an error by its words (ops/grafana/alloy/config.alloy), and the alert counts those.
    /// </summary>
    internal static class ServerErrorLogger
    {
        private const string Prefix = "Error: ";

        public static void LogError(string message)
        {
            Debug.LogError(Prefix + message);
        }
    }
}
