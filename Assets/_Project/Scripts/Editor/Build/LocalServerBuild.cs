using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ProjectS.Editor.Build
{
    /// <summary>
    /// Builds the dedicated server for the operating system the Editor runs on, from that system's server build
    /// profile, without leaving the profile active: the Editor goes back to the profile it had, so Play Mode and Multiplayer
    /// Play Mode still work. Development runs this native server; load tests and production run the Linux server.
    /// npm run dev:server:build calls it, through the open Editor or a batch-mode one.
    /// </summary>
    public static class LocalServerBuild
    {
        private const string ProfileFolder = "Assets/_Project/Settings/Build Profiles";
        private const string BuildFolder = "Build";
        private const string ExecutableName = "project-s-server";

        /// <summary>Gets the server build profile for an Editor platform.</summary>
        /// <returns>The profile's name, or null for a platform without a server profile.</returns>
        internal static string GetProfileName(RuntimePlatform editorPlatform)
        {
            if (editorPlatform == RuntimePlatform.OSXEditor)
            {
                return "MacServer";
            }

            if (editorPlatform == RuntimePlatform.WindowsEditor)
            {
                return "WindowsServer";
            }

            return editorPlatform == RuntimePlatform.LinuxEditor ? "LinuxServer" : null;
        }

        /// <summary>Gets the standalone target of the system an Editor platform runs on.</summary>
        /// <returns>StandaloneOSX, StandaloneWindows64, or StandaloneLinux64 for any other platform.</returns>
        internal static BuildTarget GetBuildTarget(RuntimePlatform editorPlatform)
        {
            if (editorPlatform == RuntimePlatform.OSXEditor)
            {
                return BuildTarget.StandaloneOSX;
            }

            return editorPlatform == RuntimePlatform.WindowsEditor
                ? BuildTarget.StandaloneWindows64
                : BuildTarget.StandaloneLinux64;
        }

        /// <summary>Gets where a profile's server is built, relative to the project root.</summary>
        /// <returns>
        /// Build/&lt;profile&gt;/project-s-server.exe or .x86_64; on macOS the folder Build/&lt;profile&gt;, as a macOS
        /// server is a folder holding an executable named after the product, not an app bundle.
        /// </returns>
        internal static string GetOutputPath(string profileName, RuntimePlatform editorPlatform)
        {
            string folder = Path.Combine(BuildFolder, profileName);
            if (editorPlatform == RuntimePlatform.OSXEditor)
            {
                return folder;
            }

            string extension = editorPlatform == RuntimePlatform.WindowsEditor ? ".exe" : ".x86_64";
            return Path.Combine(folder, ExecutableName + extension);
        }

        /// <summary>
        /// Builds this machine's server as a development build, where FishNet's latency simulator applies the
        /// Network.LatencySimulation of the server config, as combat-feel testing at 150 ms needs.
        /// </summary>
        /// <returns>True when the build succeeded.</returns>
        public static bool TryBuildDevelopment()
        {
            return TryBuild(BuildOptions.Development);
        }

        /// <summary>Builds this machine's server as a release build, which simulates no latency.</summary>
        /// <returns>True when the build succeeded.</returns>
        public static bool TryBuildRelease()
        {
            return TryBuild(BuildOptions.None);
        }

        /// <summary>The -executeMethod entry point for a development build: exits 0 when it succeeded, 1 otherwise.</summary>
        public static void BuildDevelopmentFromCommandLine()
        {
            EditorApplication.Exit(TryBuildDevelopment() ? 0 : 1);
        }

        /// <summary>The -executeMethod entry point for a release build: exits 0 when it succeeded, 1 otherwise.</summary>
        public static void BuildReleaseFromCommandLine()
        {
            EditorApplication.Exit(TryBuildRelease() ? 0 : 1);
        }

        private static bool TryBuild(BuildOptions buildOptions)
        {
            string profileName = GetProfileName(Application.platform);
            if (profileName == null)
            {
                Debug.LogError($"No server build profile for {Application.platform}.");
                return false;
            }

            string profilePath = $"{ProfileFolder}/{profileName}.asset";
            BuildProfile profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(profilePath);
            if (profile == null)
            {
                Debug.LogError($"The server build profile {profilePath} is missing.");
                return false;
            }

            // Building with the profile itself would make it the active profile, so the build takes the profile's
            // scenes and names the Server subtarget directly instead.
            var options = new BuildPlayerOptions
            {
                scenes = Array.ConvertAll(profile.scenes, scene => scene.path),
                locationPathName = GetOutputPath(profileName, Application.platform),
                target = GetBuildTarget(Application.platform),
                targetGroup = BuildTargetGroup.Standalone,
                subtarget = (int)StandaloneBuildSubtarget.Server,
                options = buildOptions,
            };

            StandaloneBuildSubtarget editorSubtarget = EditorUserBuildSettings.standaloneBuildSubtarget;
            BuildSummary summary = BuildWithoutActiveProfile(options);
            // The build leaves the Editor on the Server subtarget, which would compile it as a server and break Play Mode.
            BuildSubtargetRestorer.RestoreLater(editorSubtarget);

            Debug.Log(
                $"Server build {profileName} ({buildOptions}): {summary.result}, {summary.totalErrors} errors, output {summary.outputPath}."
            );
            return summary.result == BuildResult.Succeeded;
        }

        // A build strips objects by the multiplayer role of the active profile, whatever subtarget the options name: with
        // a client profile active, the server would lose its ServerBootstrap and run without ever listening.
        private static BuildSummary BuildWithoutActiveProfile(BuildPlayerOptions options)
        {
            var activeProfile = BuildProfile.GetActiveBuildProfile();
            BuildProfile.SetActiveBuildProfile(null);

            try
            {
                return BuildPipeline.BuildPlayer(options).summary;
            }
            finally
            {
                BuildProfile.SetActiveBuildProfile(activeProfile);
            }
        }
    }
}
