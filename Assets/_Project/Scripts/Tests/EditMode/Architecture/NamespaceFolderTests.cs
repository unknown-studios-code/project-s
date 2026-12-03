using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class NamespaceFolderTests
    {
        private const string RootNamespace = "ProjectS";

        private static readonly Regex _comments = new(@"//[^\n]*|/\*.*?\*/", RegexOptions.Singleline);

        private static readonly Regex _namespaceDeclaration = new(@"^\s*namespace\s+([\w.]+)", RegexOptions.Multiline);

        private static readonly Regex _typeDeclaration = new(
            @"\b(class|struct|interface|enum|record|delegate)\s+[A-Za-z_]",
            RegexOptions.Multiline
        );

        [Test]
        public void SourceFiles_NamespaceDeclaration_MatchesFolder()
        {
            // GIVEN
            string scriptsRoot = Path.Combine(Application.dataPath, "_Project", "Scripts");
            var mismatches = new List<string>();

            // WHEN
            foreach (string file in Directory.EnumerateFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories))
            {
                string code = _comments.Replace(File.ReadAllText(file), string.Empty);
                string relativeFile = Path.GetRelativePath(scriptsRoot, file).Replace('\\', '/');
                string folder = Path.GetRelativePath(scriptsRoot, Path.GetDirectoryName(file));
                string expected =
                    RootNamespace + "." + folder.Replace(Path.DirectorySeparatorChar, '.').Replace('/', '.');
                string[] declared = _namespaceDeclaration
                    .Matches(code)
                    .Cast<Match>()
                    .Select(match => match.Groups[1].Value)
                    .ToArray();

                if (declared.Length == 0 && _typeDeclaration.IsMatch(code))
                {
                    mismatches.Add($"{relativeFile}: declares a type in the global namespace, expected {expected}");
                }

                mismatches.AddRange(
                    declared
                        .Where(name => name != expected)
                        .Select(name => $"{relativeFile}: declares {name}, expected {expected}")
                );
            }

            // THEN
            Assert.That(
                mismatches,
                Is.Empty,
                "Rename the namespace to match the folder, or move the file to the folder that matches it."
            );
        }
    }
}
