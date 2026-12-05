using System;
using System.Collections.Generic;

namespace ProjectS.Shared.Core
{
    /// <summary>
    /// Reads named values from a process command line, such as <c>-port 7770</c>, and switches, such as <c>-bot</c>.
    /// </summary>
    public static class CommandLineArguments
    {
        /// <summary>Gets whether a switch, an argument that takes no value, is on the command line.</summary>
        /// <param name="arguments">The command line, as <c>Environment.GetCommandLineArgs</c> returns it.</param>
        /// <param name="name">The switch's name with its dash, such as <c>-bot</c>, matched exactly.</param>
        /// <returns>True when any argument is exactly <paramref name="name"/>.</returns>
        public static bool Contains(IReadOnlyList<string> arguments, string name)
        {
            for (int i = 0; i < arguments.Count; i++)
            {
                if (string.Equals(arguments[i], name, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Gets the value that follows a named argument.</summary>
        /// <param name="arguments">The command line, as <c>Environment.GetCommandLineArgs</c> returns it.</param>
        /// <param name="name">The argument's name with its dash, such as <c>-port</c>, matched exactly.</param>
        /// <returns>
        /// The argument after the first occurrence of <paramref name="name"/>, or null when the name is absent or is
        /// the last argument.
        /// </returns>
        public static string GetValueAfter(IReadOnlyList<string> arguments, string name)
        {
            for (int i = 0; i < arguments.Count - 1; i++)
            {
                if (string.Equals(arguments[i], name, StringComparison.Ordinal))
                {
                    return arguments[i + 1];
                }
            }

            return null;
        }
    }
}
