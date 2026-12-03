using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.Compilation;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class ScriptAssemblyTests
    {
        private const string ScriptsFolder = "Assets/_Project/Scripts";
        private const string WarningsAsErrors = "-warnaserror+";
        private const string DebugUiAssembly = "ProjectS.Client.UI.Debug";
        private const string DevelopmentOnly = "UNITY_EDITOR || DEVELOPMENT_BUILD";

        [Test]
        public void ProjectScripts_Assembly_IsAProjectAssembly()
        {
            // GIVEN
            IEnumerable<string> scripts = ProjectFiles("*.cs");

            // WHEN
            string[] offenders = scripts
                .Select(path => (path, assembly: CompilationPipeline.GetAssemblyNameFromScriptPath(path)))
                .Where(script =>
                    script.assembly == null || !script.assembly.StartsWith("ProjectS.", StringComparison.Ordinal)
                )
                .Select(script => $"{script.path} -> {script.assembly ?? "no assembly"}")
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Every script under Assets/_Project/Scripts belongs to a layer folder with a ProjectS .asmdef. "
                    + "Assembly-CSharp escapes the analyzers, the banned lists and the layer rules."
            );
        }

        [Test]
        public void AssemblyDefinitions_NameAndRootNamespace_MatchFileName()
        {
            // GIVEN
            IEnumerable<AssemblyDefinitionFile> files = AssemblyDefinitions();

            // WHEN
            string[] offenders = files
                .Where(file => file.Name != file.FileName || file.RootNamespace != file.Name)
                .Select(file => $"{file.Path}: name {file.Name}, rootNamespace {file.RootNamespace}")
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Name the .asmdef file, its name and its rootNamespace the same, for example ProjectS.Client."
            );
        }

        [Test]
        public void AssemblyDefinitions_CscRsp_TurnsWarningsIntoErrors()
        {
            // GIVEN
            IEnumerable<AssemblyDefinitionFile> files = AssemblyDefinitions();

            // WHEN
            string[] offenders = files
                .Where(file => !HasWarningsAsErrors(Path.GetDirectoryName(file.Path)))
                .Select(file => file.Path)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                $"Put a csc.rsp holding only {WarningsAsErrors} next to every ProjectS .asmdef, so compiler warnings "
                    + "fail the build. See .claude/rules/build-and-tooling.md Rule 9."
            );
        }

        [Test]
        public void RuntimeAssemblyDefinitions_AutoReferenced_IsOff()
        {
            // GIVEN
            IEnumerable<AssemblyDefinitionFile> files = AssemblyDefinitions();

            // WHEN
            string[] offenders = files
                .Where(file => ProjectAssemblies.IsRuntime(file.Name) && file.IsAutoReferenced)
                .Select(file => file.Path)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Set autoReferenced to false on runtime layers, so only assemblies that declare the reference can use them."
            );
        }

        [Test]
        public void TestAssemblyDefinitions_Settings_ExcludeTestsFromPlayers()
        {
            // GIVEN
            IEnumerable<AssemblyDefinitionFile> files = AssemblyDefinitions();

            // WHEN
            string[] offenders = files
                .Where(file => ProjectAssemblies.IsInLayer(file.Name, ProjectAssemblies.Tests))
                .Where(file => !file.DefineConstraints.Contains("UNITY_INCLUDE_TESTS") || !file.HasOverrideReferences)
                .Select(file => file.Path)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Test .asmdef files need the UNITY_INCLUDE_TESTS define constraint and overrideReferences with nunit.framework.dll."
            );
        }

        [Test]
        public void TestAssemblyDefinitions_PrecompiledReferences_AreNUnitOnly()
        {
            // GIVEN
            IEnumerable<AssemblyDefinitionFile> testFiles = AssemblyDefinitions()
                .Where(file => ProjectAssemblies.IsInLayer(file.Name, ProjectAssemblies.Tests));

            // WHEN
            string[] offenders = testFiles
                .SelectMany(file =>
                    file.PrecompiledReferences.Where(dll => dll != "nunit.framework")
                        .Select(dll => $"{file.Path}: {dll}")
                )
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Tests use hand-written fakes, not a mocking library. Ask the user before adding a test dependency. "
                    + "See .claude/rules/unity-testing.md Rule 8."
            );
        }

        [Test]
        public void DebugUiAssembly_DefineConstraints_ExcludeReleaseBuilds()
        {
            // GIVEN
            AssemblyDefinitionFile debugUi = AssemblyDefinitions()
                .SingleOrDefault(file => file.Name == DebugUiAssembly);

            // WHEN
            bool isDevelopmentOnly = debugUi != null && debugUi.DefineConstraints.Contains(DevelopmentOnly);

            // THEN
            Assert.That(
                isDevelopmentOnly,
                Is.True,
                $"{DebugUiAssembly} must exist with the define constraint \"{DevelopmentOnly}\", so test and debug UI "
                    + "never compiles into release builds. See .claude/rules/unity-ui-toolkit.md Rule 10."
            );
        }

        private static bool HasWarningsAsErrors(string folder)
        {
            string rsp = Path.Combine(folder, "csc.rsp");
            return File.Exists(rsp) && File.ReadAllText(rsp).Split().Contains(WarningsAsErrors);
        }

        private static IEnumerable<AssemblyDefinitionFile> AssemblyDefinitions()
        {
            return ProjectFiles("*.asmdef").Select(AssemblyDefinitionFile.FromPath);
        }

        private static IEnumerable<string> ProjectFiles(string pattern)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string scriptsRoot = Path.Combine(projectRoot, ScriptsFolder);

            return Directory
                .EnumerateFiles(scriptsRoot, pattern, SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(projectRoot, path).Replace('\\', '/'));
        }
    }
}
