using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ProjectS.Editor.Build
{
    /// <summary>
    /// Copies the server config next to the executable of a dedicated server build, where the server looks for it.
    /// Client builds never get it: server-only data stays out of the client (unity-architecture Rule 4).
    /// </summary>
    internal sealed class ServerConfigBuildStep : IPostprocessBuildWithReport
    {
        private const string ConfigPath = "Assets/_Project/Data/Server/ServerConfig.json";

        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            BuildSummary summary = report.summary;

            // Unity's API names the dedicated server variant of a platform its subtarget.
            // cspell:words Subtarget
            bool isServerBuild =
                summary.platformGroup == BuildTargetGroup.Standalone
                && summary.GetSubtarget<StandaloneBuildSubtarget>() == StandaloneBuildSubtarget.Server;

            if (!isServerBuild)
            {
                return;
            }

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            // A macOS server build is a folder, which Unity reports as the output; elsewhere the output is the executable.
            string buildFolder = Directory.Exists(summary.outputPath)
                ? summary.outputPath
                : Path.GetDirectoryName(summary.outputPath);
            string destination = Path.Combine(buildFolder, Path.GetFileName(ConfigPath));
            File.Copy(Path.Combine(projectRoot, ConfigPath), destination, overwrite: true);
        }
    }
}
