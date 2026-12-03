using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;

namespace ProjectS.Editor.Tools
{
    /// <summary>
    /// Fills the namespace of scripts created from the project's templates in Assets/ScriptTemplates. Unity's own
    /// #ROOTNAMESPACEBEGIN# token only writes the assembly's root namespace, while the project requires the namespace
    /// of the script's folder (see NamespaceFolderTests), so the templates carry a token this postprocessor replaces
    /// as soon as the new script is imported.
    /// </summary>
    internal sealed class ScriptTemplateNamespace : AssetPostprocessor
    {
        internal const string Token = "#PROJECTNAMESPACE#";

        private const string NamespaceLine = "namespace " + Token;

        private const string ScriptsFolder = "Assets/_Project/Scripts/";
        private const string RootNamespace = "ProjectS";

        private static readonly List<string> _pendingReimports = new();

        internal static string NamespaceFor(string assetPath)
        {
            string normalized = assetPath.Replace('\\', '/');

            if (!normalized.StartsWith(ScriptsFolder, StringComparison.Ordinal))
            {
                return RootNamespace;
            }

            string folder = Path.GetDirectoryName(normalized[ScriptsFolder.Length..])?.Replace('\\', '/');
            return string.IsNullOrEmpty(folder) ? RootNamespace : $"{RootNamespace}.{folder.Replace('/', '.')}";
        }

        internal static bool TryFillNamespace(string assetPath)
        {
            if (!assetPath.EndsWith(".cs", StringComparison.Ordinal) || !File.Exists(assetPath))
            {
                return false;
            }

            string code = File.ReadAllText(assetPath);

            if (!code.Contains(NamespaceLine, StringComparison.Ordinal))
            {
                return false;
            }

            string filled = code.Replace(
                NamespaceLine,
                "namespace " + NamespaceFor(assetPath),
                StringComparison.Ordinal
            );
            File.WriteAllText(assetPath, filled);
            return true;
        }

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths
        )
        {
            foreach (string assetPath in importedAssets)
            {
                if (TryFillNamespace(assetPath))
                {
                    _pendingReimports.Add(assetPath);
                }
            }

            if (_pendingReimports.Count > 0)
            {
                EditorApplication.delayCall -= ReimportPending;
                EditorApplication.delayCall += ReimportPending;
            }
        }

        private static void ReimportPending()
        {
            string[] assetPaths = _pendingReimports.ToArray();
            _pendingReimports.Clear();

            foreach (string assetPath in assetPaths)
            {
                AssetDatabase.ImportAsset(assetPath);
            }
        }
    }
}
