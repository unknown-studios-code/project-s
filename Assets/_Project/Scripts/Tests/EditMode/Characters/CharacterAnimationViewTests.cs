using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectS.Client.Audio;
using ProjectS.Client.Characters;
using ProjectS.Client.Combat;
using ProjectS.Server.Configuration;
using UnityEditor;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Characters
{
    /// <summary>
    /// Checks the assets the view plays: the prefab's Animator, its controller and its clips, sampled as the game does.
    /// </summary>
    public class CharacterAnimationViewTests
    {
        private const string PrefabPath = "Assets/_Project/Content/Characters/PlayerBase/PF_PlayerBase.prefab";
        private const string RebuildHint =
            " Change scripts/player-animations/clips.py and run npm run content:player-animations.";

        private const int StandingSwingLayer = 1;
        private const int UpperBodySwingLayer = 2;
        private const float PlantedHeightMeters = 0.02f;
        private const int CycleSamples = 120;

        private static readonly int _locomotionState = Animator.StringToHash("Locomotion");
        private static readonly int _swingState = Animator.StringToHash("Swing");
        private static readonly int _velocityRightId = Animator.StringToHash("VelocityRight");
        private static readonly int _velocityForwardId = Animator.StringToHash("VelocityForward");
        private static readonly int _swingTimeId = Animator.StringToHash("SwingTime");

        private GameObject _prefab;
        private GameObject _character;
        private Animator _animator;
        private float _runMetersPerSecond;

        [SetUp]
        public void SetUp()
        {
            _prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            _character = Object.Instantiate(_prefab);
            _animator = _character.GetComponentInChildren<Animator>();
            _animator.enabled = true;
            ServerConfigFile.TryLoad(ServerConfigFile.DefaultPath, out ServerConfig config, new List<string>());
            _runMetersPerSecond = config.Movement.SpeedMetersPerSecond;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_character);
        }

        [Test]
        public void Animator_InThePrefab_IsOffUntilTheViewTurnsItOn()
        {
            // GIVEN
            Animator animator = _prefab.GetComponentInChildren<Animator>(true);

            // WHEN
            bool isAnimating = animator.enabled;

            // THEN
            Assert.That(
                isAnimating,
                Is.False,
                "The dedicated server strips the view and bots turn it off, so an Animator that is on by itself would "
                    + "animate every character where nobody sees it."
            );
        }

        [TestCase(nameof(CharacterAnimationView))]
        [TestCase(nameof(CombatActionTracker))]
        [TestCase(nameof(SwingView))]
        [TestCase(nameof(CharacterTintView))]
        [TestCase(nameof(CharacterSoundView))]
        [TestCase(nameof(AudioSource))]
        public void Prefab_ViewsOfTheBody_ExistOnlyOnClients(string component)
        {
            // GIVEN
            const int client = 1;

            // WHEN
            int role = GetRestrictedRoles().GetValueOrDefault(component);

            // THEN
            Assert.That(
                role,
                Is.EqualTo(client),
                "The dedicated server must not run a view every frame: give the component the Client multiplayer role."
            );
        }

        [TestCase(0, "Locomotion")]
        [TestCase(0, "Dodge")]
        [TestCase(0, "Jump")]
        [TestCase(0, "Death")]
        [TestCase(StandingSwingLayer, "Swing")]
        [TestCase(StandingSwingLayer, "Empty")]
        [TestCase(UpperBodySwingLayer, "Swing")]
        [TestCase(UpperBodySwingLayer, "Empty")]
        [TestCase(3, "Hit")]
        [TestCase(3, "Empty")]
        public void Controller_StateTheViewPlays_Exists(int layer, string state)
        {
            // THEN
            Assert.That(
                _animator.HasState(layer, Animator.StringToHash(state)),
                Is.True,
                "The view plays this state by name, so without it the character keeps its last pose." + RebuildHint
            );
        }

        [Test]
        public void Controller_EveryClip_IsHumanoid()
        {
            // GIVEN

            // WHEN
            AnimationClip[] clips = GetClips();

            // THEN
            Assert.That(
                clips,
                Is.Not.Empty.And.All.Not.Null,
                "A state without a clip leaves the character in a T-pose."
            );
            Assert.That(
                clips.Where(clip => !clip.isHumanMotion).Select(clip => clip.name),
                Is.Empty,
                "The character's avatar plays only humanoid clips; any other leaves it in a T-pose."
            );
        }

        [Test]
        public void Controller_IdleAndRuns_AreTheClipsThatLoop()
        {
            // GIVEN
            IEnumerable<string> expected = GetClips()
                .Select(clip => clip.name)
                .Where(name => name.Contains("Idle") || name.Contains("Run"));

            // WHEN
            IEnumerable<string> looping = GetClips().Where(clip => clip.isLooping).Select(clip => clip.name);

            // THEN
            Assert.That(
                looping,
                Is.EquivalentTo(expected),
                "A run that does not loop freezes after one step, and a death that loops gets up again."
            );
        }

        // Standing, and running forward, right, backward and left: the upper body strikes to the front over any legs.
        [TestCase(0f, 0f)]
        [TestCase(0f, 1f)]
        [TestCase(1f, 0f)]
        [TestCase(0f, -1f)]
        [TestCase(-1f, 0f)]
        public void Swing_AtTheStrikeMark_HasTheBladeInFront(float right, float forward)
        {
            // GIVEN
            PlayRun(right, forward, cycleTime: 0f);

            // WHEN
            PlaySwing(SwingClipTime.StrikeMark, isStanding: right == 0f && forward == 0f);

            // THEN
            Assert.That(
                GetBladeBearing(),
                Is.EqualTo(0f).Within(20f),
                "The blade must cross the front of the character as the hitbox opens." + RebuildHint
            );
        }

        [TestCase(0f, 1f)]
        [TestCase(1f, 0f)]
        [TestCase(0f, -1f)]
        [TestCase(-1f, 0f)]
        public void Locomotion_AtTheServersRunningSpeed_KeepsThePlantedFootInPlace(float right, float forward)
        {
            // GIVEN
            Vector3 velocity = new Vector3(right, 0f, forward) * _runMetersPerSecond;

            // WHEN
            float slip = MeasureFootSlip(right, forward, velocity);

            // THEN
            Assert.That(
                slip,
                Is.LessThan(0.1f),
                "The feet slide more than 10 cm a step. When the server's running speed changed, change RUN_SPEED in "
                    + "clips.py and RunSpeed in import-clips.cs with it."
                    + RebuildHint
            );
        }

        private AnimationClip[] GetClips()
        {
            return _animator.runtimeAnimatorController.animationClips.Distinct().ToArray();
        }

        private void PlayRun(float right, float forward, float cycleTime)
        {
            _animator.SetFloat(_velocityRightId, right * _runMetersPerSecond);
            _animator.SetFloat(_velocityForwardId, forward * _runMetersPerSecond);
            _animator.Play(_locomotionState, 0, cycleTime);
            _animator.Update(0f);
        }

        private void PlaySwing(float clipTime, bool isStanding)
        {
            _animator.SetFloat(_swingTimeId, clipTime);
            _animator.SetLayerWeight(StandingSwingLayer, isStanding ? 1f : 0f);
            _animator.Play(_swingState, StandingSwingLayer);
            _animator.Play(_swingState, UpperBodySwingLayer);
            _animator.Update(0f);
        }

        private float GetBladeBearing()
        {
            MeshFilter sword = FindPart("Sword").GetComponentInChildren<MeshFilter>();
            Vector3 tip = sword.transform.TransformPoint(Vector3.up * sword.sharedMesh.bounds.max.y);
            return Mathf.Atan2(tip.x, tip.z) * Mathf.Rad2Deg;
        }

        // The clips run in place, so the ground passes under the character at its running speed.
        private float MeasureFootSlip(float right, float forward, Vector3 velocity)
        {
            Transform foot = FindPart("Ball_L");
            PlayRun(right, forward, 0f);
            float cycleSeconds = _animator.GetCurrentAnimatorStateInfo(0).length;
            Vector3? landing = null;
            float slip = 0f;
            for (int sample = 0; sample < CycleSamples; sample++)
            {
                // Half a cycle ahead of the left foot's landing, so its step on the ground is not cut in two.
                float cycle = ((float)sample / CycleSamples) + 0.5f;
                PlayRun(right, forward, cycle);
                if (foot.position.y > PlantedHeightMeters)
                {
                    continue;
                }

                var onGround = Vector3.ProjectOnPlane(foot.position + (velocity * (cycle * cycleSeconds)), Vector3.up);
                landing ??= onGround;
                slip = Mathf.Max(slip, Vector3.Distance(landing.Value, onGround));
            }

            Assert.That(landing, Is.Not.Null, "The foot never touches the ground." + RebuildHint);
            return slip;
        }

        private Transform FindPart(string partName)
        {
            return _character.GetComponentsInChildren<Transform>().Single(part => part.name == partName);
        }

        // Unity keeps the multiplayer roles of a prefab's components in a hidden component of its own.
        private Dictionary<string, int> GetRestrictedRoles()
        {
            Component data = _prefab
                .GetComponents<Component>()
                .Single(component => component.GetType().Name == "MultiplayerRolesData");
            SerializedProperty masks = new SerializedObject(data).FindProperty("m_ComponentsRolesMasks");
            return Enumerable
                .Range(0, masks.arraySize)
                .Select(masks.GetArrayElementAtIndex)
                .ToDictionary(
                    mask => mask.FindPropertyRelative("m_Object").objectReferenceValue.GetType().Name,
                    mask => mask.FindPropertyRelative("m_RolesMask").intValue
                );
        }
    }
}
