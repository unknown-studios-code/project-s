using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class TypeSizeTests
    {
        private const int MaximumLines = 300;

        [Test]
        public void SourceTypes_LinesAcrossPartialFiles_AreAtMostThreeHundred()
        {
            // GIVEN
            string scriptsRoot = Path.Combine(Application.dataPath, "_Project", "Scripts");
            IEnumerable<string> files = Directory.EnumerateFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories);

            // WHEN
            string[] offenders = files
                .GroupBy(file => TypeKey(scriptsRoot, file))
                .Select(group => (type: group.Key, lines: group.Sum(file => File.ReadAllLines(file).Length)))
                .Where(type => type.lines > MaximumLines)
                .Select(type => $"{type.type}: {type.lines} lines")
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Split the type into components that one type composes: each type has one concern and at most "
                    + "300 lines across all its partial files (unity-code-style Rule 5)."
            );
        }

        // One type per file, named after it (SA1402, SA1649); a partial part adds a suffix (Player.Movement.cs).
        private static string TypeKey(string root, string file)
        {
            string folder = Path.GetRelativePath(root, Path.GetDirectoryName(file)).Replace('\\', '/');
            string typeName = Path.GetFileName(file).Split('.')[0];
            return $"{folder}/{typeName}";
        }
    }
}
