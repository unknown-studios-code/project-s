using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ProjectS.Server.Configuration
{
    /// <summary>The one place that reads the server config from the disk.</summary>
    internal static class ServerConfigFile
    {
        private const string FileName = "ServerConfig.json";
        private const string EditorFolder = "Assets/_Project/Data/Server";

        /// <summary>
        /// Gets the file next to the server executable in a build, where the build step copies it, and the
        /// committed file in the Editor.
        /// </summary>
        public static string DefaultPath
        {
            get
            {
                // Application.dataPath is <project>/Assets in the Editor and <executable folder>/<name>_Data in a build.
                string parentFolder = Path.GetDirectoryName(Application.dataPath);
                string folder = Application.isEditor ? Path.Combine(parentFolder, EditorFolder) : parentFolder;
                return Path.GetFullPath(Path.Combine(folder, FileName));
            }
        }

        /// <summary>Reads, parses and validates the config at <paramref name="path"/>.</summary>
        /// <returns>True when the config is valid; otherwise each error, prefixed with the full path, is added.</returns>
        public static bool TryLoad(string path, out ServerConfig config, ICollection<string> errors)
        {
            config = default;

            if (!TryRead(path, out string text, errors))
            {
                return false;
            }

            string fullPath = Path.GetFullPath(path);
            var parseErrors = new List<string>();
            bool isValid = ServerConfigParser.TryParse(text, out config, parseErrors);

            foreach (string error in parseErrors)
            {
                errors.Add($"{fullPath}: {error}");
            }

            return isValid;
        }

        private static bool TryRead(string path, out string text, ICollection<string> errors)
        {
            text = null;
            string fullPath = path;

            try
            {
                fullPath = Path.GetFullPath(path);
                text = File.ReadAllText(fullPath);
                return true;
            }
            catch (IOException exception)
            {
                errors.Add(CannotRead(fullPath, exception));
            }
            catch (UnauthorizedAccessException exception)
            {
                errors.Add(CannotRead(fullPath, exception));
            }
            catch (ArgumentException exception)
            {
                errors.Add(CannotRead(fullPath, exception));
            }
            catch (NotSupportedException exception)
            {
                errors.Add(CannotRead(fullPath, exception));
            }

            return false;
        }

        private static string CannotRead(string fullPath, Exception exception)
        {
            return $"{fullPath}: the server config cannot be read. {exception.Message}";
        }
    }
}
