using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class DependencyAllowlistTests
    {
        private const string EngineModulePrefix = "com.unity.modules.";

        private const string FishNetProRepository = "https://github.com/unknown-studios-code/fishnet-pro.git#";

        private static readonly Regex _dependenciesBlock = new(@"""dependencies""\s*:\s*\{(?<body>[^}]*)\}");

        private static readonly Regex _dependencyName = new(@"""(?<name>[^""]+)""\s*:");

        private static readonly Regex _fishNetSource = new(
            @"""com\.firstgeargames\.fishnet""\s*:\s*""(?<source>[^""]*)"""
        );

        // Each package and its reason. Engine modules (com.unity.modules.*) are part of Unity and need no entry.
        private static readonly Dictionary<string, string> _packages = new()
        {
            ["com.firstgeargames.fishnet"] =
                "FishNet Pro, networking for the authoritative dedicated server (GDD Technical Constraints)",
            ["com.unity.addressables"] = "Content loaded on demand, such as boss rooms sent only when a player arrives",
            ["com.unity.ai.navigation"] = "NavMesh pathfinding for creatures",
            ["com.unity.cinemachine"] = "Player camera",
            ["com.unity.dedicated-server"] = "Headless server build target and client-only content stripping",
            ["com.unity.ide.rider"] = "IDE integration",
            ["com.unity.ide.visualstudio"] = "IDE integration",
            ["com.unity.inputsystem"] = "Player input",
            ["com.unity.localization"] = "Player-facing text in pt-BR and en",
            ["com.unity.memoryprofiler"] = "Memory profiling for performance work",
            ["com.unity.multiplayer.playmode"] = "Dedicated server and clients in one Editor for multiplayer checks",
            ["com.unity.pipeline"] = "The unity CLI commands the scripts and agents drive the Editor with",
            ["com.unity.render-pipelines.universal"] = "Rendering pipeline",
            ["com.unity.sdk.linux-arm64"] = "Linux sysroot for building the Linux server on another OS",
            ["com.unity.sdk.linux-x86_64"] = "Linux sysroot for building the Linux server on another OS",
            ["com.unity.test-framework"] = "EditMode and PlayMode suites",
            ["com.unity.timeline"] = "Sequenced presentation",
            ["com.unity.toolchain.linux-x86_64-linux"] = "Builds the Linux server on CI's Linux runner, which adds it",
            ["com.unity.toolchain.macos-arm64-linux"] = "Builds the Linux server from an Apple silicon Mac",
            ["com.unity.ugui"] = "Kept only because TextMeshPro ships inside it; runtime UI is UI Toolkit",
        };

        // Each precompiled plugin under Assets and its reason.
        private static readonly Dictionary<string, string> _plugins = new();

        [Test]
        public void PackageManifest_Dependencies_AreOnAllowlist()
        {
            // GIVEN
            string dependencies = _dependenciesBlock.Match(ReadManifest()).Groups["body"].Value;

            // WHEN
            string[] offenders = _dependencyName
                .Matches(dependencies)
                .Cast<Match>()
                .Select(match => match.Groups["name"].Value)
                .Where(name => !name.StartsWith(EngineModulePrefix, System.StringComparison.Ordinal))
                .Where(name => !_packages.ContainsKey(name))
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Ask the user before adding a package (a DI or mocking framework included), then add it to "
                    + "DependencyAllowlistTests._packages with the reason (unity-architecture Rule 7)."
            );
        }

        [Test]
        public void PackageManifest_FishNet_ComesFromProRepository()
        {
            // GIVEN
            string manifest = ReadManifest();

            // WHEN
            string source = _fishNetSource.Match(manifest).Groups["source"].Value;

            // THEN
            Assert.That(
                source,
                Does.StartWith(FishNetProRepository),
                "Install FishNet from "
                    + FishNetProRepository
                    + "<version tag>. The public FishNet package compiles "
                    + "the Pro features (collider rollback, network level of detail, code stripping) with empty "
                    + "bodies, so combat and large fights would break without an error (unity-netcode.md)."
            );
        }

        [Test]
        public void Assets_PrecompiledPlugins_AreOnAllowlist()
        {
            // GIVEN
            IEnumerable<string> plugins = Directory.EnumerateFiles(
                Application.dataPath,
                "*.dll",
                SearchOption.AllDirectories
            );

            // WHEN
            string[] offenders = plugins.Select(Path.GetFileName).Where(name => !_plugins.ContainsKey(name)).ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Ask the user before adding a precompiled plugin, then add it to DependencyAllowlistTests._plugins "
                    + "with the reason (unity-architecture Rule 7)."
            );
        }

        private static string ReadManifest()
        {
            return File.ReadAllText(Path.Combine(Application.dataPath, "..", "Packages", "manifest.json"));
        }
    }
}
