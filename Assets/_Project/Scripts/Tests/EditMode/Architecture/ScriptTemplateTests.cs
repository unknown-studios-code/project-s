using System.IO;
using System.Linq;
using NUnit.Framework;
using ProjectS.Editor.Tools;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class ScriptTemplateTests
    {
        private static readonly string[] _requiredTemplates =
        {
            "1-Scripting__MonoBehaviour Script-NewMonoBehaviourScript.cs.txt",
            "2-Scripting__ScriptableObject Script-NewScriptableObjectScript.cs.txt",
            "3-Scripting__Empty C# Script-NewEmptyCSharpScript.cs.txt",
            "NewNetworkBehaviourTemplate.txt",
        };

        private static readonly string[] _emptyMessages = { "void Start()", "void Update()", "void Awake()" };

        [TestCase("Assets/_Project/Scripts/Client/Combat/Dodge.cs", "ProjectS.Client.Combat")]
        [TestCase("Assets/_Project/Scripts/Simulation/Dodge.cs", "ProjectS.Simulation")]
        [TestCase("Assets/Plugins/Tool.cs", "ProjectS")]
        public void NamespaceFor_ScriptPath_MatchesFolder(string assetPath, string expected)
        {
            // GIVEN

            // WHEN
            string actual = ScriptTemplateNamespace.NamespaceFor(assetPath);

            // THEN
            Assert.That(actual, Is.EqualTo(expected), "The template namespace must match NamespaceFolderTests.");
        }

        [Test]
        public void ProjectTemplates_CSharpScripts_UseFolderNamespaceAndNoEmptyMessages()
        {
            // GIVEN
            string templatesFolder = Path.Combine(Application.dataPath, "ScriptTemplates");

            // WHEN
            string[] problems = _requiredTemplates
                .Select(name => Path.Combine(templatesFolder, name))
                .SelectMany(path =>
                    !File.Exists(path) ? new[] { $"{Path.GetFileName(path)} is missing" } : ProblemsIn(path)
                )
                .ToArray();

            // THEN
            Assert.That(
                problems,
                Is.Empty,
                "Keep the C# templates in Assets/ScriptTemplates: they override Unity's, write the folder namespace "
                    + $"through {ScriptTemplateNamespace.Token} and leave out empty Unity messages (UNT0001)."
            );
        }

        private static string[] ProblemsIn(string path)
        {
            string template = File.ReadAllText(path);
            string name = Path.GetFileName(path);

            return _emptyMessages
                .Where(message => template.Contains(message))
                .Select(message => $"{name} declares an empty {message}")
                .Concat(
                    template.Contains(ScriptTemplateNamespace.Token)
                        ? System.Array.Empty<string>()
                        : new[] { $"{name} has no namespace token" }
                )
                .ToArray();
        }
    }
}
