using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectS.Client.Characters;
using ProjectS.Client.Combat;
using ProjectS.Shared.Combat;
using Unity.Cinemachine;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectS.Tests.EditMode.Combat
{
    /// <summary>Shakes the character camera of the bootstrap scene, set up as the player gets it, over simulated frames.</summary>
    public class HitCameraShakeTests
    {
        private const string BootstrapScenePath = "Assets/_Project/Scenes/Bootstrap/Main.unity";
        private const float FrameSeconds = 1f / 120f;
        private const float StartTime = 10f;

        private static readonly HealthChange _basicHit = new(previous: 100, current: 90);
        private static readonly HealthChange _heavyHit = new(previous: 100, current: 80);
        private static readonly HealthChange _hugeHit = new(previous: 1000, current: 0);

        private Scene _scene;
        private GameObject _target;
        private CinemachineCamera _camera;
        private HitCameraShake _shake;
        private float _now;

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.OpenPreviewScene(BootstrapScenePath);
            GameObject rig = _scene.GetRootGameObjects().Single(root => root.GetComponent<CharacterCameraRig>());
            _camera = rig.GetComponent<CinemachineCamera>();
            _shake = rig.GetComponent<HitCameraShake>();
            _target = new GameObject("Target");
            _target.transform.rotation = Quaternion.Euler(0f, 37f, 0f);
            rig.GetComponent<CharacterCameraRig>().Follow(_target.transform);

            CinemachineImpulseManager.Instance.Clear();
            _now = StartTime;
            ShowFrame();
            ShowFrame();
        }

        [TearDown]
        public void TearDown()
        {
            CinemachineCore.CurrentTimeOverride = -1f;
            CinemachineImpulseManager.Instance.Clear();
            Object.DestroyImmediate(_target);
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        [Test]
        public void ShakeHitDealt_TenDamage_NudgesTheCameraAndEnds()
        {
            // GIVEN

            // WHEN
            _shake.ShakeHitDealt(_basicHit);

            // THEN
            AssertShake(GetOffsets(), 0.03f, 0.06f);
        }

        [Test]
        public void ShakeHitTaken_TenDamage_ShakesHarderAndEnds()
        {
            // GIVEN

            // WHEN
            _shake.ShakeHitTaken(_basicHit);

            // THEN
            AssertShake(GetOffsets(), 0.1f, 0.15f);
        }

        [Test]
        public void ShakeHitDealt_TwiceTheDamage_ShakesTwiceAsFar()
        {
            // GIVEN
            _shake.ShakeHitDealt(_basicHit);
            float basic = GetOffsets().Max();

            // WHEN
            _shake.ShakeHitDealt(_heavyHit);

            // THEN
            Assert.That(GetOffsets().Max(), Is.EqualTo(2f * basic).Within(0.01f), "A heavier hit must shake harder.");
        }

        [Test]
        public void ShakeHitTaken_HugeHitsAtOnce_StayUnderTheCap()
        {
            // GIVEN
            const float lowestCameraMeters = 0.7f;

            // WHEN
            _shake.ShakeHitTaken(_hugeHit);
            _shake.ShakeHitTaken(_hugeHit);
            _shake.ShakeHitDealt(_hugeHit);

            // THEN
            Assert.That(
                GetOffsets().Max(),
                Is.LessThan(lowestCameraMeters / 2f),
                "The camera orbits as low as 0.7 m, and a shake must never take it into the ground."
            );
        }

        [Test]
        public void ShakeHitTaken_HugeHit_NeverTurnsTheCamera()
        {
            // GIVEN
            float aimYaw = _camera.State.GetFinalOrientation().eulerAngles.y;

            // WHEN
            _shake.ShakeHitTaken(_hugeHit);

            // THEN
            IEnumerable<float> turns = PlayFrames()
                .Select(state => Mathf.Abs(Mathf.DeltaAngle(aimYaw, state.GetFinalOrientation().eulerAngles.y)));
            Assert.That(
                turns.Max(),
                Is.LessThan(0.01f),
                "The camera's yaw is the yaw the player aims with, so a shake that turns it moves the player's aim."
            );
        }

        private static void AssertShake(float[] offsets, float leastMeters, float mostMeters)
        {
            Assert.That(offsets.Max(), Is.InRange(leastMeters, mostMeters), "The shake is too weak or too strong.");
            Assert.That(offsets.Last(), Is.Zero, "The camera must come back to where it was.");
            float seconds = offsets.Count(offset => offset > 0f) * FrameSeconds;
            Assert.That(seconds, Is.InRange(0.15f, 0.25f), "A shake is short and sharp.");
        }

        // How far each frame shows the camera from where it would be without a shake, in meters.
        private float[] GetOffsets()
        {
            return PlayFrames()
                .Select(state => Vector3.Distance(state.GetFinalPosition(), state.RawPosition))
                .ToArray();
        }

        private CameraState[] PlayFrames()
        {
            return Enumerable.Range(0, 48).Select(_ => ShowFrame()).ToArray();
        }

        private CameraState ShowFrame()
        {
            _now += FrameSeconds;
            CinemachineCore.CurrentTimeOverride = _now;
            _camera.InternalUpdateCameraState(Vector3.up, FrameSeconds);
            return _camera.State;
        }
    }
}
