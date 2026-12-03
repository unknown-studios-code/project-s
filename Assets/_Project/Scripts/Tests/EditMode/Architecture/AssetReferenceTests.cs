using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class AssetReferenceTests
    {
        private static readonly string[] _serializedExtensions =
        {
            ".unity",
            ".prefab",
            ".asset",
            ".controller",
            ".playable",
            ".signal",
        };

        private static readonly Regex _scriptReference = new(@"m_Script: \{fileID: -?\d+, guid: (?<guid>[0-9a-f]{32})");

        [Test]
        public void SerializedAssets_ScriptReferences_ResolveToAScript()
        {
            // GIVEN
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            IEnumerable<string> assets = Directory
                .EnumerateFiles(Path.Combine(Application.dataPath, "_Project"), "*.*", SearchOption.AllDirectories)
                .Where(path => _serializedExtensions.Contains(Path.GetExtension(path)));
            var missing = new List<string>();

            // WHEN
            foreach (string asset in assets)
            {
                foreach (Match reference in _scriptReference.Matches(File.ReadAllText(asset)))
                {
                    string guid = reference.Groups["guid"].Value;

                    if (string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(guid)))
                    {
                        string relativePath = Path.GetRelativePath(projectRoot, asset).Replace('\\', '/');
                        missing.Add($"{relativePath}: missing script {guid}");
                    }
                }
            }

            // THEN
            Assert.That(
                missing,
                Is.Empty,
                "Restore the deleted script, or remove the component from the asset in the Editor. Rename or move "
                    + "scripts together with their .meta, so the GUID survives."
            );
        }
    }
}
