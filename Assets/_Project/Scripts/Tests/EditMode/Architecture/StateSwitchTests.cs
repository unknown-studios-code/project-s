using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class StateSwitchTests
    {
        private const int MaximumSwitchesPerEnum = 1;

        private static readonly string[] _runtimeFolders = { "Simulation", "Shared", "Client", "Server" };

        private static readonly Regex _comments = new(@"//[^\n]*|/\*.*?\*/", RegexOptions.Singleline);

        private static readonly Regex _switchKeyword = new(@"\bswitch\b");

        // A case label (case DoorState.Open:) or a switch expression arm (DoorState.Open =>) names the enum.
        private static readonly Regex _enumLabel = new(
            @"\bcase\s+([A-Z]\w*)\.\w+|\b([A-Z]\w*)\.\w+\s*(?:=>|when\b|or\b)"
        );

        [Test]
        public void SourceFiles_SameEnum_SwitchedInOnePlaceOnly()
        {
            // GIVEN
            var stateEnums = ProjectAssemblies
                .RuntimeTypes.Where(type => type.IsEnum && !type.IsDefined(typeof(FlagsAttribute), false))
                .Select(type => type.Name)
                .ToHashSet();
            string scriptsRoot = Path.Combine(Application.dataPath, "_Project", "Scripts");

            // WHEN
            string[] offenders = _runtimeFolders
                .Select(folder => Path.Combine(scriptsRoot, folder))
                .Where(Directory.Exists)
                .SelectMany(folder => Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
                .SelectMany(file => RepeatedSwitches(file, stateEnums, scriptsRoot))
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "The same enum is switched on in more than one place: convert it to State (Enter, Execute, Exit), "
                    + "so a new state does not edit every switch (unity-architecture Rule 6)."
            );
        }

        private static IEnumerable<string> RepeatedSwitches(string file, HashSet<string> stateEnums, string root)
        {
            string code = _comments.Replace(File.ReadAllText(file), string.Empty);
            string[] switches = _switchKeyword.Split(code).Skip(1).ToArray();

            return switches
                .SelectMany(body => EnumsLabeledIn(body, stateEnums))
                .GroupBy(enumName => enumName)
                .Where(group => group.Count() > MaximumSwitchesPerEnum)
                .Select(group =>
                    $"{Path.GetRelativePath(root, file).Replace('\\', '/')}: {group.Key} in {group.Count()} switches"
                );
        }

        private static IEnumerable<string> EnumsLabeledIn(string switchBody, HashSet<string> stateEnums)
        {
            return _enumLabel
                .Matches(switchBody)
                .Cast<Match>()
                .Select(match => match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value)
                .Where(stateEnums.Contains)
                .Distinct();
        }
    }
}
