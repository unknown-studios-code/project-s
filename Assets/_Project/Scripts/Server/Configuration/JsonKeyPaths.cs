using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ProjectS.Server.Configuration
{
    /// <summary>
    /// Lists the dotted path of every key in a JSON text (Network.LatencySimulation.IsEnabled), one entry per
    /// occurrence. JsonUtility ignores keys it does not know and leaves missing ones at their default, so comparing
    /// these paths is how the parser finds misspelled and missing keys.
    /// </summary>
    internal static class JsonKeyPaths
    {
        private const char Separator = '.';

        // A key with the object or array that opens after it, or a bracket on its own. Config values are numbers,
        // booleans and identifiers, so no string value holds a bracket or a quoted key.
        private static readonly Regex _token = new(
            @"""(?<key>\w+)""\s*:\s*(?<container>[\{\[])?|(?<open>[\{\[])|(?<close>[\}\]])"
        );

        public static List<string> Of(string json)
        {
            var paths = new List<string>();
            var containers = new Stack<string>();

            foreach (Match token in _token.Matches(json))
            {
                string parent = containers.Count > 0 ? containers.Peek() : string.Empty;

                if (token.Groups["close"].Success)
                {
                    if (containers.Count > 0)
                    {
                        containers.Pop();
                    }
                }
                else if (token.Groups["open"].Success)
                {
                    containers.Push(parent);
                }
                else
                {
                    string key = token.Groups["key"].Value;
                    string path = parent.Length == 0 ? key : parent + Separator + key;
                    paths.Add(path);

                    if (token.Groups["container"].Success)
                    {
                        containers.Push(path);
                    }
                }
            }

            return paths;
        }
    }
}
