using System.IO;
using NUnit.Framework;
using ProjectS.Editor.Build;
using UnityEditor;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Build
{
    public class LocalServerBuildTests
    {
        [TestCase(RuntimePlatform.OSXEditor, "MacServer")]
        [TestCase(RuntimePlatform.WindowsEditor, "WindowsServer")]
        [TestCase(RuntimePlatform.LinuxEditor, "LinuxServer")]
        public void GetProfileName_EditorPlatform_ReturnsItsServerProfile(RuntimePlatform platform, string expected)
        {
            // GIVEN
            RuntimePlatform editorPlatform = platform;

            // WHEN
            string profileName = LocalServerBuild.GetProfileName(editorPlatform);

            // THEN
            Assert.That(profileName, Is.EqualTo(expected), "Each Editor platform must build its own server.");
        }

        [Test]
        public void GetProfileName_PlayerPlatform_ReturnsNull()
        {
            // GIVEN
            const RuntimePlatform playerPlatform = RuntimePlatform.Android;

            // WHEN
            string profileName = LocalServerBuild.GetProfileName(playerPlatform);

            // THEN
            Assert.That(profileName, Is.Null, "Only an Editor platform has a local server profile.");
        }

        [TestCase(RuntimePlatform.OSXEditor, "Build/MacServer")]
        [TestCase(RuntimePlatform.WindowsEditor, "Build/WindowsServer/project-s-server.exe")]
        [TestCase(RuntimePlatform.LinuxEditor, "Build/LinuxServer/project-s-server.x86_64")]
        public void GetOutputPath_EditorPlatform_ReturnsWhereRunServerLooks(RuntimePlatform platform, string expected)
        {
            // GIVEN
            string profileName = LocalServerBuild.GetProfileName(platform);

            // WHEN
            string outputPath = LocalServerBuild.GetOutputPath(profileName, platform);

            // THEN
            Assert.That(
                outputPath.Replace(Path.DirectorySeparatorChar, '/'),
                Is.EqualTo(expected),
                "The build must land where npm run dev:server looks for it."
            );
        }

        [TestCase(RuntimePlatform.OSXEditor, BuildTarget.StandaloneOSX)]
        [TestCase(RuntimePlatform.WindowsEditor, BuildTarget.StandaloneWindows64)]
        [TestCase(RuntimePlatform.LinuxEditor, BuildTarget.StandaloneLinux64)]
        public void GetBuildTarget_EditorPlatform_ReturnsItsStandaloneTarget(
            RuntimePlatform platform,
            BuildTarget expected
        )
        {
            // GIVEN
            RuntimePlatform editorPlatform = platform;

            // WHEN
            BuildTarget target = LocalServerBuild.GetBuildTarget(editorPlatform);

            // THEN
            Assert.That(target, Is.EqualTo(expected), "The server must be built for the system the Editor runs on.");
        }
    }
}
