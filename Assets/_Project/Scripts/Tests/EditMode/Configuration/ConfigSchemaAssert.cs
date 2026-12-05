using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectS.Server.Configuration;

namespace ProjectS.Tests.EditMode.Configuration
{
    /// <summary>
    /// Checks shared by the schema test of every server config section. JsonUtility reads no dictionaries, so a
    /// per-ID section is an array of objects with an Id field, and its schema test calls <see cref="IdsAreUnique"/>.
    /// A section's range checks go through <see cref="IsRejectedNamingTheKey"/>.
    /// </summary>
    internal static class ConfigSchemaAssert
    {
        /// <summary>
        /// Fails unless <see cref="ServerConfigParser.TryParse"/> rejected the config with an error that starts with
        /// the key.
        /// </summary>
        /// <param name="isValid">What the parser returned.</param>
        /// <param name="errors">The errors the parser added.</param>
        /// <param name="key">The dotted key of the value out of range, such as Combat.MaximumHealth.</param>
        public static void IsRejectedNamingTheKey(bool isValid, IEnumerable<string> errors, string key)
        {
            Assert.That(isValid, Is.False, $"{key} out of range must reject the config.");
            Assert.That(errors, Has.Some.StartsWith(key + " "), $"The error must name {key}.");
        }

        /// <summary>Fails when two entries of an array section share an Id.</summary>
        /// <param name="key">The section's dotted key, such as Creatures.Definitions, named in the failure.</param>
        public static void IdsAreUnique<TEntry, TId>(string key, IEnumerable<TEntry> entries, Func<TEntry, TId> idOf)
        {
            string[] duplicates = DuplicateIds(key, entries, idOf);

            Assert.That(
                duplicates,
                Is.Empty,
                "Give every entry of a per-ID section its own Id: the server looks entries up by it."
            );
        }

        /// <returns>One line per repeated Id, naming the section key and the repeated value.</returns>
        public static string[] DuplicateIds<TEntry, TId>(
            string key,
            IEnumerable<TEntry> entries,
            Func<TEntry, TId> idOf
        )
        {
            return entries
                .GroupBy(idOf)
                .Where(group => group.Count() > 1)
                .Select(group => $"{key}: Id {group.Key} appears {group.Count()} times")
                .ToArray();
        }
    }
}
