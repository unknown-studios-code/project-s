using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.Compilation;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class AssemblyReferenceTests
    {
        private static readonly System.Text.RegularExpressions.Regex _frameworkReference = new(
            @"^(System(\..+)?|Microsoft\.Win32\..+|mscorlib|netstandard)\.dll$"
        );

        // The Editor adds the build-support modules' extension DLLs (PlaybackEngines/<Platform>Support/
        // UnityEditor.*.Extensions*.dll) to every assembly's compile references, ignoring overrideReferences, and
        // only once it has loaded that module. They come from the Unity install, not from the project.
        private static readonly System.Text.RegularExpressions.Regex _editorPlatformExtension = new(
            @"[\\/]PlaybackEngines[\\/][^\\/]+[\\/]UnityEditor\.[^\\/]*Extensions[^\\/]*\.dll$"
        );

        private static readonly string[] _presentationPrefixes =
        {
            "Unity.InputSystem",
            "Unity.Cinemachine",
            "Unity.RenderPipelines",
            "Unity.TextMeshPro",
            "UnityEngine.UI",
        };

        private static readonly Dictionary<string, string[]> _allowedProjectLayers = new()
        {
            [ProjectAssemblies.Simulation] = new[] { ProjectAssemblies.Simulation },
            [ProjectAssemblies.Shared] = new[] { ProjectAssemblies.Simulation, ProjectAssemblies.Shared },
            [ProjectAssemblies.Client] = new[]
            {
                ProjectAssemblies.Simulation,
                ProjectAssemblies.Shared,
                ProjectAssemblies.Client,
            },
            [ProjectAssemblies.Server] = new[]
            {
                ProjectAssemblies.Simulation,
                ProjectAssemblies.Shared,
                ProjectAssemblies.Server,
            },
        };

        [Test]
        public void RuntimeAssemblies_ProjectReferences_PointInward()
        {
            // GIVEN
            var violations = new List<string>();

            // WHEN
            foreach (KeyValuePair<string, string[]> layer in _allowedProjectLayers)
            {
                foreach (Assembly assembly in AssembliesInLayer(layer.Key))
                {
                    IEnumerable<string> forbidden = assembly
                        .assemblyReferences.Select(reference => reference.name)
                        .Where(name => name.StartsWith("ProjectS.", StringComparison.Ordinal))
                        .Where(name => !layer.Value.Any(allowed => ProjectAssemblies.IsInLayer(name, allowed)));

                    violations.AddRange(forbidden.Select(name => $"{assembly.name} -> {name}"));
                }
            }

            // THEN
            Assert.That(
                violations,
                Is.Empty,
                "Dependencies point inward: Shared may use Simulation; Client and Server may use Shared and Simulation; "
                    + "nothing at runtime uses Client, Server, Editor or tests. Move the code to the layer that may "
                    + "depend on it, or send a Shared message instead of calling across."
            );
        }

        [Test]
        public void SimulationAssemblies_References_ExcludeEveryOtherAssembly()
        {
            // GIVEN

            // WHEN
            string[] references = AssembliesInLayer(ProjectAssemblies.Simulation)
                .SelectMany(assembly =>
                    assembly
                        .assemblyReferences.Select(reference => reference.name)
                        .Where(name => !ProjectAssemblies.IsInLayer(name, ProjectAssemblies.Simulation))
                        .Select(name => $"{assembly.name} -> {name}")
                )
                .ToArray();

            // THEN
            Assert.That(
                references,
                Is.Empty,
                "ProjectS.Simulation holds pure rules shared by client and server. Move the code that needs these "
                    + "assemblies to Shared, Client or Server, or pass the data in as plain values."
            );
        }

        [Test]
        public void SimulationAssemblies_CompiledReferences_AreFrameworkOnly()
        {
            // GIVEN
            IEnumerable<Assembly> simulation = AssembliesInLayer(ProjectAssemblies.Simulation);

            // WHEN
            string[] otherReferences = simulation
                .SelectMany(assembly => assembly.compiledAssemblyReferences)
                .Where(path => !_editorPlatformExtension.IsMatch(path))
                .Select(System.IO.Path.GetFileName)
                .Where(file =>
                    !_frameworkReference.IsMatch(file) && !file.StartsWith("ProjectS.", StringComparison.Ordinal)
                )
                .Distinct()
                .ToArray();

            // THEN
            Assert.That(
                otherReferences,
                Is.Empty,
                "Every Simulation .asmdef keeps noEngineReferences and overrideReferences on with no precompiled "
                    + "references: the simulation runs on the .NET framework alone, without the engine or plugin DLLs."
            );
        }

        [TestCase(ProjectAssemblies.Shared)]
        [TestCase(ProjectAssemblies.Server)]
        public void LayerAssemblies_DeclaredReferences_ExcludePresentationPackages(string layer)
        {
            // GIVEN

            // WHEN
            string[] presentationReferences = AssembliesInLayer(layer)
                .Select(assembly => AssemblyDefinitionFile.ForAssembly(assembly.name))
                .Where(file => file != null)
                .SelectMany(file =>
                    file.References.Concat(file.PrecompiledReferences)
                        .Where(IsPresentation)
                        .Select(name => $"{file.Name} -> {name}")
                )
                .ToArray();

            // THEN
            Assert.That(
                presentationReferences,
                Is.Empty,
                "The dedicated server loads Shared and Server, and it has no screen or player input. Move input, "
                    + "camera, rendering and UI code to ProjectS.Client."
            );
        }

        private static IEnumerable<Assembly> AssembliesInLayer(string layer)
        {
            return CompilationPipeline
                .GetAssemblies(AssembliesType.Editor)
                .Where(assembly => ProjectAssemblies.IsInLayer(assembly.name, layer));
        }

        private static bool IsPresentation(string name)
        {
            return _presentationPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));
        }
    }
}
