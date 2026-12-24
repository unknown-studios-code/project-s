using ProjectS.Shared.Combat;
using Unity.Profiling;
using UnityEngine;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// Placeholder dodge feedback: fades the character's renderers toward a pale tint for the dodge's invulnerability
    /// window, from the moment the dodge starts on this client (on the owner as its movement predicts it, on the
    /// others when the server's notice arrives). The pack's materials are opaque, so the fade is a tint through a
    /// MaterialPropertyBlock rather than transparency, and the shared materials stay untouched.
    /// </summary>
    public sealed class DodgeView : MonoBehaviour
    {
        private static readonly ProfilerMarker _updateMarker = new("DodgeView.Update");
        private static readonly int _baseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField]
        [Tooltip("The CharacterCombat whose dodges this view shows.")]
        private CharacterCombat _combat;

        [SerializeField]
        [Tooltip("The renderers of the character's graphic that fade while it is invulnerable.")]
        private Renderer[] _renderers;

        [SerializeField]
        [Tooltip("The tint of an invulnerable character, applied to the materials' base color.")]
        private Color _invulnerableColor = new(0.65f, 0.85f, 1f, 1f);

        private MaterialPropertyBlock _invulnerableBlock;
        private MaterialPropertyBlock _clearBlock;
        private uint _invulnerabilityEndTick;
        private bool _isInvulnerable;

        private void Awake()
        {
            _invulnerableBlock = new MaterialPropertyBlock();
            _invulnerableBlock.SetColor(_baseColorId, _invulnerableColor);
            _clearBlock = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            _combat.DodgeStarted += OnCombatDodgeStarted;
            _combat.DodgeRejected += OnCombatDodgeRejected;
        }

        private void Update()
        {
            if (!_isInvulnerable)
            {
                return;
            }

            using (_updateMarker.Auto())
            {
                if (_combat.TimeManager.LocalTick >= _invulnerabilityEndTick)
                {
                    Clear();
                }
            }
        }

        private void OnDisable()
        {
            _combat.DodgeStarted -= OnCombatDodgeStarted;
            _combat.DodgeRejected -= OnCombatDodgeRejected;
            Clear();
        }

        private void OnCombatDodgeStarted()
        {
            // Until the server's settings arrive there is no window to show.
            if (!_combat.DodgeRules.HasValue)
            {
                return;
            }

            uint invulnerabilityTicks = _combat.DodgeRules.Value.Definition.InvulnerabilityTicks;
            _invulnerabilityEndTick = _combat.TimeManager.LocalTick + invulnerabilityTicks;
            SetBlock(_invulnerableBlock);
            _isInvulnerable = true;
        }

        private void OnCombatDodgeRejected(uint requestTick)
        {
            // The server never started the dodge, so the character it hits must not look invulnerable.
            _ = requestTick;
            Clear();
        }

        private void Clear()
        {
            SetBlock(_clearBlock);
            _isInvulnerable = false;
        }

        private void SetBlock(MaterialPropertyBlock block)
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                _renderers[i].SetPropertyBlock(block);
            }
        }
    }
}
