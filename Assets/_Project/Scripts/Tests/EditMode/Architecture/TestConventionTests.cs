using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class TestConventionTests
    {
        private const string TestsFolder = "Assets/_Project/Scripts/Tests";
        private const string FixtureSuffix = "Tests";

        private static readonly Regex _testName = new("^[A-Z][A-Za-z0-9]*_[A-Z][A-Za-z0-9]*_[A-Z][A-Za-z0-9]*$");
        private static readonly Regex _testAttribute = new(@"^\s*\[(Test|TestCase|TestCaseSource|UnityTest)\b");
        private static readonly Regex _methodName = new(@"\b(?:void|IEnumerator)\s+(?<name>\w+)\s*\(");
        private static readonly Regex _marker = new(@"^\s*// (?<marker>GIVEN|WHEN|THEN)\s*$");

        [Test]
        public void TestMethods_Name_FollowsMethodScenarioOutcome()
        {
            // GIVEN
            IEnumerable<MethodInfo> testMethods = ProjectAssemblies
                .TestTypes.SelectMany(type => type.GetMethods())
                .Where(IsTest);

            // WHEN
            string[] offenders = testMethods
                .Where(method => !_testName.IsMatch(method.Name))
                .Select(ProjectAssemblies.Describe)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Name tests MemberUnderTest_Scenario_ExpectedOutcome, for example Dodge_InsideWindow_GrantsInvulnerability."
            );
        }

        [Test]
        public void UnityTestMethods_Timeout_IsDeclared()
        {
            // GIVEN
            IEnumerable<MethodInfo> unityTests = ProjectAssemblies
                .TestTypes.SelectMany(type => type.GetMethods())
                .Where(method => method.IsDefined(typeof(UnityTestAttribute), false));

            // WHEN
            string[] offenders = unityTests
                .Where(method =>
                    !method.IsDefined(typeof(TimeoutAttribute), false)
                    && !method.DeclaringType.IsDefined(typeof(TimeoutAttribute), false)
                )
                .Select(ProjectAssemblies.Describe)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Add [Timeout(milliseconds)] to every [UnityTest], so a coroutine that never ends fails instead of hanging the run."
            );
        }

        [Test]
        public void TestMethods_Body_HasGivenWhenThenMarkers()
        {
            // GIVEN
            IEnumerable<string> testFiles = TestSourceFiles();

            // WHEN
            string[] offenders = testFiles
                .SelectMany(path => TestMarkerSequences(path).Select(test => (path, test.name, test.markers)))
                .Where(test => test.markers is not "GIVEN WHEN THEN" and not "THEN")
                .Select(test => $"{test.path}: {test.name} has markers [{test.markers}]")
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Structure each test body with // GIVEN, // WHEN and // THEN lines, in that order. Keep an empty "
                    + "// GIVEN rather than dropping it; use // THEN alone for a test that only checks a fact."
            );
        }

        [Test]
        public void TestFixtures_Name_EndsWithTests()
        {
            // GIVEN
            IEnumerable<System.Type> fixtures = ProjectAssemblies.TestTypes.Where(type =>
                type.GetMethods().Any(IsTest)
            );

            // WHEN
            string[] offenders = fixtures
                .Where(type => !type.Name.EndsWith(FixtureSuffix, System.StringComparison.Ordinal))
                .Select(type => type.FullName)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Name a test fixture after the type it tests, plus Tests (CombatActionRulesTests)."
            );
        }

        private static IEnumerable<string> TestSourceFiles()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            return Directory
                .EnumerateFiles(Path.Combine(projectRoot, TestsFolder), "*.cs", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(projectRoot, path).Replace('\\', '/'));
        }

        private static IEnumerable<(string name, string markers)> TestMarkerSequences(string path)
        {
            string[] lines = File.ReadAllLines(path);

            for (int i = 0; i < lines.Length; i++)
            {
                if (!_testAttribute.IsMatch(lines[i]))
                {
                    continue;
                }

                int signature = i;
                while (signature < lines.Length && !_methodName.IsMatch(lines[signature]))
                {
                    signature++;
                }

                if (signature == lines.Length)
                {
                    yield break;
                }

                string name = _methodName.Match(lines[signature]).Groups["name"].Value;
                var markers = new List<string>();
                int depth = 0;
                bool hasOpened = false;
                int line = signature;

                for (; line < lines.Length && !(hasOpened && depth == 0); line++)
                {
                    Match marker = _marker.Match(lines[line]);
                    if (marker.Success)
                    {
                        markers.Add(marker.Groups["marker"].Value);
                    }

                    depth += lines[line].Count(character => character == '{');
                    depth -= lines[line].Count(character => character == '}');
                    hasOpened |= lines[line].Contains('{');
                }

                yield return (name, string.Join(" ", markers));
                i = line - 1;
            }
        }

        private static bool IsTest(MethodInfo method)
        {
            return method.IsDefined(typeof(TestAttribute), false)
                || method.IsDefined(typeof(TestCaseAttribute), false)
                || method.IsDefined(typeof(TestCaseSourceAttribute), false)
                || method.IsDefined(typeof(UnityTestAttribute), false);
        }
    }
}
