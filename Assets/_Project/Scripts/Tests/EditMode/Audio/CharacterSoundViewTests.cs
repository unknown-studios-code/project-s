using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectS.Client.Audio;
using UnityEditor;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Audio
{
    /// <summary>
    /// Checks the sounds the character plays as they are imported, since replacing one is replacing its file.
    /// </summary>
    public class CharacterSoundViewTests
    {
        private const string PrefabPath = "Assets/_Project/Content/Characters/PlayerBase/PF_PlayerBase.prefab";
        private const float LoudnessWindowSeconds = 0.02f;

        private GameObject _prefab;
        private SerializedObject _view;

        [SetUp]
        public void SetUp()
        {
            _prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            _view = new SerializedObject(_prefab.GetComponent<CharacterSoundView>());
        }

        [TestCase("_swings")]
        [TestCase("_impactBodies")]
        [TestCase("_impactBites")]
        public void Clips_OfOneSound_AreAtLeastTwo(string field)
        {
            // GIVEN

            // WHEN
            AudioClip[] clips = GetClips(field);

            // THEN
            Assert.That(clips, Has.Length.AtLeast(2).And.All.Not.Null, "One clip played on every hit soon grates.");
        }

        [Test]
        public void Swings_LoudestMoment_IsWhereTheViewExpectsIt()
        {
            // GIVEN
            float expected = _view.FindProperty("_swingPeakSeconds").floatValue;

            // WHEN
            IEnumerable<float> peaks = GetClips("_swings").Select(GetLoudestSeconds);

            // THEN
            Assert.That(
                peaks,
                Is.All.EqualTo(expected).Within(0.02f),
                "The whoosh must be loudest as the blade comes through. Set Swing Peak Seconds of the CharacterSoundView on "
                    + "PF_PlayerBase to where the clips peak, or trim the clips until they agree."
            );
        }

        [Test]
        public void Impact_LoudestMoment_IsLouderThanAnySwing()
        {
            // GIVEN
            float swingVolume = _view.FindProperty("_swingVolume").floatValue;
            float bodyVolume = _view.FindProperty("_impactBodyVolume").floatValue;

            // WHEN
            float loudestSwing = GetClips("_swings").Max(GetLoudness) * swingVolume;
            float quietestImpact = GetClips("_impactBodies").Min(GetLoudness) * bodyVolume;

            // THEN
            Assert.That(quietestImpact, Is.GreaterThan(1.5f * loudestSwing), "A hit must stand out from a miss.");
        }

        [Test]
        public void Clips_Import_IsReadyToPlayAtOnceIn3D()
        {
            // GIVEN
            IEnumerable<AudioClip> clips = GetClips("_swings")
                .Concat(GetClips("_impactBodies"))
                .Concat(GetClips("_impactBites"));

            // WHEN
            string[] offenders = clips
                .Where(clip =>
                    clip.channels != 1 || clip.loadType != AudioClipLoadType.DecompressOnLoad || !clip.preloadAudioData
                )
                .Select(clip => clip.name)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Import a combat sound with Force To Mono, Decompress On Load and Preload Audio Data: a stereo clip loses "
                    + "a channel in 3D, and one that loads on its first play is late for it."
            );
        }

        [Test]
        public void Source_OnTheCharacter_IsHeardFromWhereItStands()
        {
            // GIVEN

            // WHEN
            AudioSource source = _prefab.GetComponent<AudioSource>();

            // THEN
            Assert.That(source.spatialBlend, Is.EqualTo(1f), "A hit across the arena would sound next to the player.");
            Assert.That(source.dopplerLevel, Is.Zero, "A respawn across the arena would bend the pitch.");
            Assert.That(source.playOnAwake, Is.False, "A character makes no sound by appearing.");
            Assert.That(
                source.rolloffMode,
                Is.EqualTo(AudioRolloffMode.Linear),
                "Far fights must fade out to silence."
            );
        }

        private AudioClip[] GetClips(string field)
        {
            SerializedProperty clips = _view.FindProperty(field);
            return Enumerable
                .Range(0, clips.arraySize)
                .Select(index => (AudioClip)clips.GetArrayElementAtIndex(index).objectReferenceValue)
                .ToArray();
        }

        private static float GetLoudestSeconds(AudioClip clip)
        {
            float[] loudness = GetLoudnessByWindow(clip);
            float step = clip.length / loudness.Length;
            return (System.Array.IndexOf(loudness, loudness.Max()) * step) + (LoudnessWindowSeconds / 2f);
        }

        private static float GetLoudness(AudioClip clip)
        {
            return GetLoudnessByWindow(clip).Max();
        }

        // The root mean square of the samples in a window that starts at each quarter of a window.
        private static float[] GetLoudnessByWindow(AudioClip clip)
        {
            float[] samples = new float[clip.samples];
            clip.GetData(samples, 0);
            int length = (int)(LoudnessWindowSeconds * clip.frequency);
            return Enumerable
                .Range(0, samples.Length / (length / 4))
                .Select(window => samples.Skip(window * length / 4).Take(length))
                .Select(window => Mathf.Sqrt(window.Sum(sample => sample * sample) / length))
                .ToArray();
        }
    }
}
