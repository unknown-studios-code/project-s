using ProjectS.Client.Combat;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Combat;
using Unity.Profiling;
using UnityEngine;

namespace ProjectS.Client.Audio
{
    /// <summary>
    /// Plays the sounds of a character's combat from where it stands: a whoosh on each swing, loudest as the blade comes
    /// through, and an impact each time a hit takes health from it. An impact has two layers, a body and a bite, each
    /// picked from its own clips, so two hits in a row rarely sound the same.
    /// </summary>
    public sealed class CharacterSoundView : MonoBehaviour
    {
        private static readonly ProfilerMarker _updateMarker = new("CharacterSoundView.Update");

        [SerializeField]
        [Tooltip("The character's one audio source, set up for 3D sound. Overlapping sounds share it.")]
        private AudioSource _source;

        [SerializeField]
        [Tooltip("The tracker of the character whose swings this view sounds.")]
        private CombatActionTracker _actions;

        [SerializeField]
        [Tooltip("The CharacterCombat of this character, for the timings the server sent.")]
        private CharacterCombat _combat;

        [SerializeField]
        [Tooltip("The CharacterHealth of this character, whose drops sound an impact.")]
        private CharacterHealth _health;

        [SerializeField]
        [Tooltip("The whoosh of a swing; each swing plays one of them.")]
        private AudioClip[] _swings;

        [SerializeField]
        [Tooltip(
            "Seconds into every swing clip at which it is loudest: the moment the blade comes through. 0.05 to 0.3."
        )]
        [Range(0.01f, 0.5f)]
        private float _swingPeakSeconds = 0.12f;

        [SerializeField]
        [Tooltip("The volume of a swing, from 0 to 1. Keep it under the impact, which has to stand out.")]
        [Range(0f, 1f)]
        private float _swingVolume = 0.5f;

        [SerializeField]
        [Tooltip("The low layer of an impact, its weight; each hit plays one of them.")]
        private AudioClip[] _impactBodies;

        [SerializeField]
        [Tooltip("The volume of the low layer, from 0 to 1.")]
        [Range(0f, 1f)]
        private float _impactBodyVolume = 0.6f;

        [SerializeField]
        [Tooltip("The bright layer of an impact, its edge; each hit plays one of them.")]
        private AudioClip[] _impactBites;

        [SerializeField]
        [Tooltip("The volume of the bright layer, from 0 to 1.")]
        [Range(0f, 1f)]
        private float _impactBiteVolume = 0.7f;

        [SerializeField]
        [Tooltip(
            "How far the pitch of each sound strays from its clip, as a share of it. 0 to 0.15; 0.06 is a semitone."
        )]
        [Range(0f, 0.3f)]
        private float _pitchVariation = 0.06f;

        private uint? _soundedSwingTick;

        private void OnEnable()
        {
            _soundedSwingTick = null;
            _health.HealthChanged += OnCharacterHealthChanged;
        }

        private void Update()
        {
            using (_updateMarker.Auto())
            {
                CombatTimeline action = _actions.GetTimeline();
                bool isSwinging = action.State is CombatActionState.Windup or CombatActionState.Active;
                if (isSwinging && _soundedSwingTick != action.LastAttackStartTick)
                {
                    SoundSwingWhenDue(action.LastAttackStartTick);
                }
            }
        }

        private void OnDisable()
        {
            _health.HealthChanged -= OnCharacterHealthChanged;
        }

        private void SoundSwingWhenDue(uint startTick)
        {
            float tickSeconds = (float)_combat.TimeManager.TickDelta;
            float windupSeconds = _combat.Rules.Value.Timings.WindupTicks * tickSeconds;
            var timing = new SwingSoundTiming(windupSeconds, _swingPeakSeconds);
            if (_actions.GetTicksSince(startTick) * tickSeconds < timing.StartSeconds)
            {
                return;
            }

            _soundedSwingTick = startTick;
            _source.pitch = timing.Pitch * GetVariation();
            PlayAny(_swings, _swingVolume);
        }

        private void OnCharacterHealthChanged(HealthChange change)
        {
            if (!change.IsDamage)
            {
                return;
            }

            // One pitch for both layers: the source has only one, and a hit is one sound.
            _source.pitch = GetVariation();
            PlayAny(_impactBodies, _impactBodyVolume);
            PlayAny(_impactBites, _impactBiteVolume);
        }

        private void PlayAny(AudioClip[] clips, float volume)
        {
            _source.PlayOneShot(clips[Random.Range(0, clips.Length)], volume);
        }

        private float GetVariation()
        {
            return Random.Range(1f - _pitchVariation, 1f + _pitchVariation);
        }
    }
}
