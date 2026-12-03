using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Compilation;

namespace ProjectS.Tests.EditMode.Architecture
{
    /// <summary>
    /// Reads the settings declared in an .asmdef file. Unity also adds some package assemblies to every assembly
    /// implicitly (UnityEngine.UI in Unity 6), so tests about intent read the file rather than the compiled references.
    /// </summary>
    internal sealed class AssemblyDefinitionFile
    {
        private const string GuidPrefix = "GUID:";

        private static readonly Regex _quotedValue = new("\"(?<value>[^\"]*)\"");

        private readonly string _json;

        private AssemblyDefinitionFile(string path, string json)
        {
            Path = path;
            _json = json;
        }

        internal string Path { get; }

        internal string FileName => System.IO.Path.GetFileNameWithoutExtension(Path);

        internal string Name => ReadString("name");

        internal string RootNamespace => ReadString("rootNamespace");

        internal bool IsAutoReferenced => ReadBool("autoReferenced", defaultValue: true);

        internal bool HasOverrideReferences => ReadBool("overrideReferences", defaultValue: false);

        internal string[] References => ReadArray("references").Select(ResolveGuidReference).ToArray();

        internal string[] PrecompiledReferences =>
            ReadArray("precompiledReferences").Select(System.IO.Path.GetFileNameWithoutExtension).ToArray();

        internal string[] DefineConstraints => ReadArray("defineConstraints");

        internal string[] IncludePlatforms => ReadArray("includePlatforms");

        internal static AssemblyDefinitionFile ForAssembly(string assemblyName)
        {
            string path = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(assemblyName);
            return path == null ? null : FromPath(path);
        }

        internal static AssemblyDefinitionFile FromPath(string path)
        {
            return new AssemblyDefinitionFile(path, File.ReadAllText(path));
        }

        private static string ResolveGuidReference(string reference)
        {
            if (!reference.StartsWith(GuidPrefix, StringComparison.Ordinal))
            {
                return reference;
            }

            string path = AssetDatabase.GUIDToAssetPath(reference[GuidPrefix.Length..]);
            return System.IO.Path.GetFileNameWithoutExtension(path);
        }

        private string ReadString(string key)
        {
            Match match = Regex.Match(_json, $"\"{key}\"\\s*:\\s*\"(?<value>[^\"]*)\"");
            return match.Success ? match.Groups["value"].Value : string.Empty;
        }

        private bool ReadBool(string key, bool defaultValue)
        {
            Match match = Regex.Match(_json, $"\"{key}\"\\s*:\\s*(?<value>true|false)");
            return match.Success ? match.Groups["value"].Value == "true" : defaultValue;
        }

        private string[] ReadArray(string key)
        {
            Match list = Regex.Match(_json, $"\"{key}\"\\s*:\\s*\\[(?<list>[^\\]]*)\\]", RegexOptions.Singleline);

            if (!list.Success)
            {
                return Array.Empty<string>();
            }

            return _quotedValue
                .Matches(list.Groups["list"].Value)
                .Cast<Match>()
                .Select(match => match.Groups["value"].Value)
                .ToArray();
        }
    }
}
