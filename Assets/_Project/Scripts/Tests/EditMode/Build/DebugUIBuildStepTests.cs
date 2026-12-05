using NUnit.Framework;
using ProjectS.Client.UI.Debug;
using ProjectS.Editor.Build;
using UnityEditor;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Build
{
    public class DebugUIBuildStepTests
    {
        private GameObject _root;
        private GameObject _overlay;
        private GameObject _unrelated;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Root");
            _overlay = new GameObject("NetworkDebugOverlay", typeof(NetworkDebugOverlay));
            _overlay.transform.SetParent(_root.transform);
            _unrelated = new GameObject("Unrelated");
            _unrelated.transform.SetParent(_root.transform);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
        }

        [Test]
        public void StripDebugObjects_ReleaseBuild_RemovesTheDebugOverlay()
        {
            // GIVEN
            GameObject[] sceneRoots = { _root };

            // WHEN
            DebugUIBuildStep.StripDebugObjects(sceneRoots, BuildOptions.None);

            // THEN
            Assert.That(_overlay == null, Is.True, "A release build must not ship the network debug overlay.");
        }

        [Test]
        public void StripDebugObjects_DevelopmentBuild_KeepsTheDebugOverlay()
        {
            // GIVEN
            GameObject[] sceneRoots = { _root };

            // WHEN
            DebugUIBuildStep.StripDebugObjects(sceneRoots, BuildOptions.Development);

            // THEN
            Assert.That(_overlay != null, Is.True, "A development build must keep the network debug overlay.");
        }

        [Test]
        public void StripDebugObjects_ReleaseBuild_KeepsObjectsWithoutDebugComponents()
        {
            // GIVEN
            GameObject[] sceneRoots = { _root };

            // WHEN
            DebugUIBuildStep.StripDebugObjects(sceneRoots, BuildOptions.None);

            // THEN
            Assert.That(_unrelated != null, Is.True, "Stripping the debug UI must leave the rest of the scene.");
        }
    }
}
