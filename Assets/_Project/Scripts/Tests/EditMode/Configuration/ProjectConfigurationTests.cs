using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectS.Tests.EditMode.Configuration
{
    public class ProjectConfigurationTests
    {
        private const string BootstrapScenePath = "Assets/_Project/Scenes/Bootstrap/Main.unity";

        [Test]
        public void CurrentRenderPipeline_ActiveQualityLevel_IsAssigned()
        {
            // THEN
            Assert.That(
                GraphicsSettings.currentRenderPipeline,
                Is.Not.Null,
                "No render pipeline asset is active; URP materials would render pink."
            );
        }

        [Test]
        public void RenderPipelineAssets_EveryQualityLevel_IsAssigned()
        {
            // GIVEN
            string[] levelNames = QualitySettings.names;
            var levelsWithoutPipeline = new List<string>();

            // WHEN
            for (int level = 0; level < levelNames.Length; level++)
            {
                if (QualitySettings.GetRenderPipelineAssetAt(level) == null)
                {
                    levelsWithoutPipeline.Add(levelNames[level]);
                }
            }

            // THEN
            Assert.That(
                levelsWithoutPipeline,
                Is.Empty,
                "Assign a pipeline asset from Settings/Rendering/Pipeline to each quality level in Project Settings > "
                    + "Quality. Unity would fall back to the default pipeline, but the project keeps one asset per level on purpose."
            );
        }

        [Test]
        public void EditorBuildSettingsScenes_FirstEnabledScene_IsBootstrapMain()
        {
            // GIVEN
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;

            // WHEN
            string firstScenePath = Array.Find(scenes, scene => scene.enabled)?.path;

            // THEN
            Assert.That(
                firstScenePath,
                Is.EqualTo(BootstrapScenePath),
                "The first enabled scene in Build Settings must be the bootstrap scene, which wires the game together."
            );
        }

        [Test]
        public void EditorBuildSettingsScenes_EveryEnabledScene_Exists()
        {
            // GIVEN
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;

            // WHEN
            string[] missing = Array
                .FindAll(scenes, scene => scene.enabled && !System.IO.File.Exists(scene.path))
                .Select(scene => scene.path)
                .ToArray();

            // THEN
            Assert.That(
                missing,
                Is.Empty,
                "Remove the scene from File > Build Profiles > Scene List, or restore it; a build would fail on it."
            );
        }
    }
}
