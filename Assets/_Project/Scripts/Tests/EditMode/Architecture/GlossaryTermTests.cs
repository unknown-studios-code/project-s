using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class GlossaryTermTests
    {
        private static readonly Regex _words = new("[A-Z]+(?![a-z])|[A-Z][a-z0-9]*|[a-z0-9]+");

        // A synonym the GDD Glossary replaces, and the Glossary term to use instead. This list names what it rejects:
        // cspell:words Gacha
        private static readonly Dictionary<string, string> _synonyms = new()
        {
            ["Faction"] = "Guild (an NPC faction)",
            ["Factions"] = "Guilds",
            ["Quest"] = "Contract or Mystery",
            ["Quests"] = "Contracts or Mysteries",
            ["Shard"] = "Channel",
            ["Shards"] = "Channels",
            ["Currency"] = "Gold",
            ["Coin"] = "Gold",
            ["Coins"] = "Gold",
            ["Group"] = "Party (up to 5 players) or Alliance",
            ["Groups"] = "Parties or Alliances",
            ["Gacha"] = "nothing: paid randomness is never sold (GDD Monetization)",
        };

        // Two-word synonyms: the words in order, and the Glossary term to use instead.
        private static readonly (string first, string second, string term)[] _pairedSynonyms =
        {
            ("Character", "Level", "AdventurerRank"),
            ("Player", "Level", "AdventurerRank"),
            ("Loot", "Box", "nothing: paid randomness is never sold (GDD Monetization)"),
        };

        [Test]
        public void ProjectIdentifiers_GameTerms_UseGlossarySpelling()
        {
            // GIVEN
            IEnumerable<string> identifiers = ProjectAssemblies
                .RuntimeAndEditorTypes.SelectMany(type =>
                    type.GetMembers(ProjectAssemblies.DeclaredMembers)
                        .Where(ProjectAssemblies.IsWrittenInSource)
                        .Select(member => (owner: type.FullName, name: member.Name))
                        .Prepend((owner: type.Namespace, name: type.Name))
                )
                .Select(identifier => $"{identifier.owner}.{identifier.name}")
                .Distinct();

            // WHEN
            string[] offenders = identifiers
                .Select(identifier =>
                    (identifier, term: ReplacementFor(identifier[(identifier.LastIndexOf('.') + 1)..]))
                )
                .Where(entry => entry.term != null)
                .Select(entry => $"{entry.identifier}: use {entry.term}")
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Name game concepts with the GDD Glossary's term, not a synonym, so code, design and tasks use one "
                    + "word for one thing (unity-code-style Rule 2)."
            );
        }

        private static string ReplacementFor(string identifier)
        {
            string[] words = _words
                .Matches(identifier.TrimStart('_'))
                .Select(match => Capitalize(match.Value))
                .ToArray();

            string single = words
                .Select(word => _synonyms.GetValueOrDefault(word))
                .FirstOrDefault(term => term != null);
            if (single != null)
            {
                return single;
            }

            for (int i = 0; i < words.Length - 1; i++)
            {
                (string first, string second, string term) = _pairedSynonyms.FirstOrDefault(candidate =>
                    candidate.first == words[i] && candidate.second == words[i + 1]
                );
                if (term != null)
                {
                    return term;
                }
            }

            bool isBareGuardian = words.Contains("Guardian") && !words.Contains("Aegis") && !words.Contains("Legal");
            return isBareGuardian ? "AegisGuardian (the boss) or LegalGuardian (a minor's guardian)" : null;
        }

        private static string Capitalize(string word)
        {
            return word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..];
        }
    }
}
