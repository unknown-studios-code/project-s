using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectS.Server.Configuration
{
    /// <summary>Turns the text of ServerConfig.json into a config, or into the list of what is wrong with it.</summary>
    internal static class ServerConfigParser
    {
        private const char Separator = '.';

        /// <summary>Reads the config, checks that its keys match the config's fields, then checks every value.</summary>
        /// <returns>True when the text produced a config with no errors.</returns>
        public static bool TryParse(string text, out ServerConfig config, ICollection<string> errors)
        {
            config = default;
            int errorCountBefore = errors.Count;

            if (string.IsNullOrWhiteSpace(text))
            {
                errors.Add("The file is empty.");
                return false;
            }

            try
            {
                config = JsonUtility.FromJson<ServerConfig>(text);
            }
            catch (ArgumentException exception)
            {
                errors.Add("The file is not valid JSON: " + exception.Message);
                return false;
            }

            AddKeyMismatches(text, config, errors);

            // A missing key leaves its field at the default, so its range errors would only repeat the key error.
            if (errors.Count == errorCountBefore)
            {
                ServerConfigValidator.Validate(config, errors);
            }

            return errors.Count == errorCountBefore;
        }

        private static void AddKeyMismatches(string text, ServerConfig config, ICollection<string> errors)
        {
            List<string> unmatched = JsonKeyPaths.Of(text);
            var missing = new List<string>();

            foreach (string expected in JsonKeyPaths.Of(JsonUtility.ToJson(config)))
            {
                if (!unmatched.Remove(expected) && !IsInsideAny(expected, missing))
                {
                    missing.Add(expected);
                    errors.Add(expected + " is missing.");
                }
            }

            foreach (string unknown in unmatched)
            {
                errors.Add(unknown + " is not a setting the server reads; fix its spelling or remove it.");
            }
        }

        private static bool IsInsideAny(string path, List<string> sections)
        {
            return sections.Exists(section => path.StartsWith(section + Separator, StringComparison.Ordinal));
        }
    }
}
