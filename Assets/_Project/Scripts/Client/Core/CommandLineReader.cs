using System;
using System.Collections.Generic;
using System.Globalization;
using ProjectS.Shared.Core;

namespace ProjectS.Client.Core
{
    /// <summary>
    /// Reads typed values from a client's command line. Each read returns the default when the argument is absent or
    /// refused, and the reader keeps why it refused the first one.
    /// </summary>
    internal sealed class CommandLineReader
    {
        private const int MinimumPort = 1;

        private readonly IReadOnlyList<string> _arguments;

        public CommandLineReader(IReadOnlyList<string> arguments)
        {
            _arguments = arguments;
        }

        /// <summary>Gets why the first refused value was refused, or null while every value was accepted.</summary>
        public string Error { get; private set; }

        public bool HasSwitch(string name)
        {
            return CommandLineArguments.Contains(_arguments, name);
        }

        public string ReadText(string name, string defaultValue)
        {
            return CommandLineArguments.GetValueAfter(_arguments, name) ?? defaultValue;
        }

        public ushort ReadPort(string name, ushort defaultValue)
        {
            string text = CommandLineArguments.GetValueAfter(_arguments, name);
            if (text == null)
            {
                return defaultValue;
            }

            bool isPort =
                int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int port)
                && port >= MinimumPort
                && port <= ushort.MaxValue;
            return isPort ? (ushort)port : Refuse(defaultValue, $"{name} {text} is not a port: use 1 to 65535.");
        }

        /// <summary>Reads a whole number written without a sign, at least <paramref name="minimum"/>.</summary>
        public int ReadWholeNumber(string name, int defaultValue, int minimum)
        {
            string text = CommandLineArguments.GetValueAfter(_arguments, name);
            if (text == null)
            {
                return defaultValue;
            }

            bool isValid =
                int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) && value >= minimum;
            return isValid
                ? value
                : Refuse(
                    defaultValue,
                    FormattableString.Invariant($"{name} {text} is not a whole number of at least {minimum}.")
                );
        }

        public float ReadPositive(string name, float defaultValue)
        {
            string text = CommandLineArguments.GetValueAfter(_arguments, name);
            if (text == null)
            {
                return defaultValue;
            }

            bool isValid = TryParseNumber(text, out float value) && float.IsFinite(value) && value > 0f;
            return isValid ? value : Refuse(defaultValue, $"{name} {text} is not a positive number.");
        }

        /// <summary>Reads a chance, from 0 (never) to 1 (always).</summary>
        public float ReadChance(string name, float defaultValue)
        {
            string text = CommandLineArguments.GetValueAfter(_arguments, name);
            if (text == null)
            {
                return defaultValue;
            }

            bool isValid = TryParseNumber(text, out float value) && value >= 0f && value <= 1f;
            return isValid ? value : Refuse(defaultValue, $"{name} {text} is not a chance: use 0 to 1.");
        }

        private static bool TryParseNumber(string text, out float value)
        {
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private T Refuse<T>(T defaultValue, string error)
        {
            Error ??= error;
            return defaultValue;
        }
    }
}
