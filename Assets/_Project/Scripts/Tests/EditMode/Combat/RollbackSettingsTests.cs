using System.Linq;
using FishNet.Component.ColliderRollback;
using FishNet.Component.Transforming.Beta;
using FishNet.Managing.Predicting;
using NUnit.Framework;
using ProjectS.Server.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectS.Tests.EditMode.Combat
{
    /// <summary>
    /// The server must check a swing against the opponent the attacker saw. An opponent is drawn late twice: the client
    /// holds its state for the PredictionManager's state interpolation, then its smoother trails by a fixed number of
    /// ticks. The RollbackManager's Interpolation rewinds by both.
    /// </summary>
    public class RollbackSettingsTests
    {
        private const string BootstrapScenePath = "Assets/_Project/Scenes/Bootstrap/Main.unity";
        private const string PrefabPath = "Assets/_Project/Content/Characters/PlayerBase/PF_PlayerBase.prefab";
        private const int AdaptiveInterpolationOff = 0;

        private Scene _scene;

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.OpenPreviewScene(BootstrapScenePath);
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        [Test]
        public void SpectatorSmoothing_AdaptiveInterpolation_IsOff()
        {
            // GIVEN

            // WHEN
            int adaptive = GetSpectatorSmoothing().FindPropertyRelative("AdaptiveInterpolationValue").intValue;

            // THEN
            Assert.That(
                adaptive,
                Is.EqualTo(AdaptiveInterpolationOff),
                "Adaptive smoothing draws opponents later the higher the ping, by an amount the server does not know, "
                    + "so swings that touch a running opponent on screen miss it."
            );
        }

        [Test]
        public void RollbackInterpolation_OpponentsDrawnLate_CoversTheStateAndSmoothingDelay()
        {
            // GIVEN
            int stateTicks = GetFromScene<PredictionManager>("_stateInterpolation");
            int smoothingTicks = GetSpectatorSmoothing().FindPropertyRelative("InterpolationValue").intValue;

            // WHEN
            int rollbackTicks = GetFromScene<RollbackManager>("Interpolation");

            // THEN
            Assert.That(
                rollbackTicks,
                Is.EqualTo(stateTicks + smoothingTicks),
                "Change the smoothing, the state interpolation and the rollback together, or hits stop matching the screen."
            );
        }

        [Test]
        public void HitResolver_RollbackInterpolationTicks_MatchTheScene()
        {
            // GIVEN

            // WHEN
            int rollbackTicks = GetFromScene<RollbackManager>("Interpolation");

            // THEN
            Assert.That(
                HitResolver.RollbackInterpolationTicks,
                Is.EqualTo((uint)rollbackTicks),
                "The resolver ignores swings at the body a character left by this many ticks; it must follow the scene."
            );
        }

        private int GetFromScene<T>(string field)
            where T : Component
        {
            T component = _scene
                .GetRootGameObjects()
                .Select(root => root.GetComponentInChildren<T>(true))
                .First(found => found);
            return new SerializedObject(component).FindProperty(field).intValue;
        }

        private static SerializedProperty GetSpectatorSmoothing()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var smoother = new SerializedObject(prefab.GetComponentInChildren<NetworkTickSmoother>(true));
            return smoother.FindProperty("_spectatorMovementSettings");
        }
    }
}
