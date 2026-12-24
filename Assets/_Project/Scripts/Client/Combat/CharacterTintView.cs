using System;
using ProjectS.Shared.Combat;
using Unity.Profiling;
using UnityEngine;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// Placeholder hit and dodge feedback: tints the character's renderers for a moment each time the health this client
    /// received drops, and pale for a dodge's invulnerability window, from the moment the dodge starts on this client (on
    /// the owner as its movement predicts it, on the others when the server's notice arrives).
    /// </summary>
    /// <remarks>
    /// The tint goes through a MaterialPropertyBlock, so the shared materials stay untouched. A renderer has one block, and
    /// setting it replaces all of it: every tint of the body belongs here, because a second view would erase this one's.
    /// </remarks>
    public sealed class CharacterTintView : MonoBehaviour
    {
        private static readonly ProfilerMarker _updateMarker = new("CharacterTintView.Update");
        private static readonly int _baseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField]
        [Tooltip("The CharacterHealth whose drops flash the character.")]
        private CharacterHealth _health;

        [SerializeField]
        [Tooltip("The CharacterCombat whose dodges this view shows.")]
        private CharacterCombat _combat;

        [SerializeField]
        [Tooltip("The renderers of the character's graphic that take the tint.")]
        private Renderer[] _renderers;

        [SerializeField]
        [Tooltip("The tint of a hit, applied to the materials' base color.")]
        private Color _flashColor = new(1f, 0.25f, 0.25f, 1f);

        [SerializeField]
        [Tooltip("How long one flash lasts, in seconds. 0.05 to 0.5; 0.15 reads as a hit without hiding the next one.")]
        [Range(0.05f, 0.5f)]
        private float _flashSeconds = 0.15f;

        [SerializeField]
        [Tooltip("The tint of an invulnerable character, applied to the materials' base color.")]
        private Color _invulnerableColor = new(0.65f, 0.85f, 1f, 1f);

        private MaterialPropertyBlock _flashBlock;
        private MaterialPropertyBlock _invulnerableBlock;
        private MaterialPropertyBlock _clearBlock;
        private ShownTint _tint;
        private CharacterTint _shown;

        private void Awake()
        {
            _flashBlock = new MaterialPropertyBlock();
            _flashBlock.SetColor(_baseColorId, _flashColor);
            _invulnerableBlock = new MaterialPropertyBlock();
            _invulnerableBlock.SetColor(_baseColorId, _invulnerableColor);
            _clearBlock = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            _health.HealthChanged += OnCharacterHealthChanged;
            _combat.DodgeStarted += OnCombatDodgeStarted;
            _combat.DodgeRejected += OnCombatDodgeRejected;
        }

        private void Update()
        {
            // Every tint starts in a handler below, which shows it at once.
            if (_shown == CharacterTint.None)
            {
                return;
            }

            using (_updateMarker.Auto())
            {
                ShowCurrent();
            }
        }

        private void OnDisable()
        {
            _health.HealthChanged -= OnCharacterHealthChanged;
            _combat.DodgeStarted -= OnCombatDodgeStarted;
            _combat.DodgeRejected -= OnCombatDodgeRejected;
            _tint = default;
            Show(CharacterTint.None);
        }

        private void OnCharacterHealthChanged(HealthChange change)
        {
            if (!change.IsDamage)
            {
                return;
            }

            _tint.StartFlash(Time.time + _flashSeconds);
            ShowCurrent();
        }

        private void OnCombatDodgeStarted()
        {
            // Until the server's settings arrive there is no window to show.
            if (!_combat.DodgeRules.HasValue)
            {
                return;
            }

            uint invulnerabilityTicks = _combat.DodgeRules.Value.Definition.InvulnerabilityTicks;
            _tint.StartInvulnerability(_combat.TimeManager.LocalTick + invulnerabilityTicks);
            ShowCurrent();
        }

        private void OnCombatDodgeRejected(uint requestTick)
        {
            // The server never started the dodge, so the character it hits must not look invulnerable.
            _ = requestTick;
            _tint.EndInvulnerability();
            ShowCurrent();
        }

        private void ShowCurrent()
        {
            Show(_tint.AdvanceTo(Time.time, _combat.TimeManager.LocalTick));
        }

        private void Show(CharacterTint tint)
        {
            if (tint == _shown)
            {
                return;
            }

            _shown = tint;
            MaterialPropertyBlock block = GetBlock(tint);
            for (int i = 0; i < _renderers.Length; i++)
            {
                _renderers[i].SetPropertyBlock(block);
            }
        }

        private MaterialPropertyBlock GetBlock(CharacterTint tint)
        {
            return tint switch
            {
                CharacterTint.None => _clearBlock,
                CharacterTint.Invulnerable => _invulnerableBlock,
                CharacterTint.HitFlash => _flashBlock,
                _ => throw new ArgumentOutOfRangeException(nameof(tint), tint, "Unknown tint."),
            };
        }
    }
}
