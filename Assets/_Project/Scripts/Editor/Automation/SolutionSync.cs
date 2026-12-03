using System;
using System.IO;
using System.Reflection;
using Unity.CodeEditor;
using UnityEditor;
using UnityEngine;

namespace ProjectS.Editor.Automation
{
    /// <summary>
    /// Writes the C# solution and SDK-style project files that dotnet format and the analyzers read. The CI
    /// EditorConfig Check runs <see cref="Sync"/> through <c>-executeMethod</c> in a batch-mode Editor, which exits
    /// with code 0 once the files exist and with code 1 when no solution was written.
    /// </summary>
    public static class SolutionSync
    {
        private const string GeneratorFactoryTypeName =
            "Microsoft.Unity.VisualStudio.Editor.GeneratorFactory, Unity.VisualStudio.Editor";

        private const string GeneratorStyleTypeName =
            "Microsoft.Unity.VisualStudio.Editor.GeneratorStyle, Unity.VisualStudio.Editor";

        private const int SdkGeneratorStyle = 1;

        // game-ci's CLI (unity-builder v6+) validates a build by scraping the Editor's output for this exact
        // text, which its own build reporter prints on success. A method that replaces the build never prints
        // it, so without it an exit code of zero is still reported as "There was an error building the
        // project". See game-ci/cli src/model/unity/build-validation/unity-build-validation.ts.
        private const string BuildSucceededMarker = "Build succeeded!";

        /// <remarks>
        /// <c>CodeEditor.CurrentEditor.SyncAll()</c> cannot carry this alone. The Visual Studio package
        /// resolves an IDE installation from the stored editor preference and returns without writing
        /// anything when that lookup fails, which is every run on a fresh CI container — silently, and
        /// with a success exit code. Driving the package's own generator skips the lookup entirely.
        /// </remarks>
        public static void Sync()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            if (!TrySyncThroughPackageGenerator())
            {
                Debug.LogWarning(
                    "SolutionSync: the Visual Studio generator was unreachable, falling back to the configured code editor."
                );
                CodeEditor.CurrentEditor.SyncAll();
            }

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string[] solutions = Directory.GetFiles(projectRoot, "*.slnx");

            if (solutions.Length == 0)
            {
                solutions = Directory.GetFiles(projectRoot, "*.sln");
            }

            if (solutions.Length == 0)
            {
                Debug.LogError(
                    $"SolutionSync: no solution was written to '{projectRoot}', so dotnet format would have nothing to read."
                );
                EditorApplication.Exit(1);
                return;
            }

            int projectCount = Directory.GetFiles(projectRoot, "*.csproj").Length;
            Debug.Log(
                $"SolutionSync: wrote '{Path.GetFileName(solutions[0])}' and {projectCount} project files to '{projectRoot}'."
            );
            Debug.Log(BuildSucceededMarker);
            EditorApplication.Exit(0);
        }

        private static bool TrySyncThroughPackageGenerator()
        {
            var styleType = Type.GetType(GeneratorStyleTypeName);
            MethodInfo getInstance = Type.GetType(GeneratorFactoryTypeName)
                ?.GetMethod("GetInstance", BindingFlags.Public | BindingFlags.Static);

            if (styleType == null || getInstance == null)
            {
                return false;
            }

            object generator = getInstance.Invoke(null, new[] { Enum.ToObject(styleType, SdkGeneratorStyle) });
            MethodInfo sync = generator
                ?.GetType()
                .GetMethod("Sync", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);

            if (sync == null)
            {
                return false;
            }

            sync.Invoke(generator, Array.Empty<object>());
            return true;
        }
    }
}
