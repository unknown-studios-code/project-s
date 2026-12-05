using ProjectS.Shared.Combat;
using Unity.Profiling;
using UnityEngine;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// Placeholder hit feedback: tints the character's renderers for a moment each time the health this client
    /// received drops, through a MaterialPropertyBlock so the shared materials stay untouched.
    /// </summary>
    public sealed class HitFlashView : MonoBehaviour
    {
        private static readonly ProfilerMarker _updateMarker = new("HitFlashView.Update");
        private static readonly int _baseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField]
        [Tooltip("The CharacterHealth whose drops flash the character.")]
        private CharacterHealth _health;

        [SerializeField]
        [Tooltip("The renderers of the character's graphic that flash.")]
        private Renderer[] _renderers;

        [SerializeField]
        [Tooltip("The tint of a flash, applied to the materials' base color.")]
        private Color _flashColor = new(1f, 0.25f, 0.25f, 1f);

        [SerializeField]
        [Tooltip("How long one flash lasts, in seconds. 0.05 to 0.5; 0.15 reads as a hit without hiding the next one.")]
        [Range(0.05f, 0.5f)]
        private float _flashSeconds = 0.15f;

        private MaterialPropertyBlock _flashBlock;
        private MaterialPropertyBlock _clearBlock;
        private float _flashEndTime;
        private bool _isFlashing;

        private void Awake()
        {
            _flashBlock = new MaterialPropertyBlock();
            _flashBlock.SetColor(_baseColorId, _flashColor);
            _clearBlock = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            _health.HealthChanged += OnCharacterHealthChanged;
        }

        private void Update()
        {
            if (!_isFlashing)
            {
                return;
            }

            using (_updateMarker.Auto())
            {
                if (Time.time >= _flashEndTime)
                {
                    SetBlock(_clearBlock);
                    _isFlashing = false;
                }
            }
        }

        private void OnDisable()
        {
            _health.HealthChanged -= OnCharacterHealthChanged;
            SetBlock(_clearBlock);
            _isFlashing = false;
        }

        private void OnCharacterHealthChanged(HealthChange change)
        {
            if (!change.IsDamage)
            {
                return;
            }

            SetBlock(_flashBlock);
            _flashEndTime = Time.time + _flashSeconds;
            _isFlashing = true;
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
