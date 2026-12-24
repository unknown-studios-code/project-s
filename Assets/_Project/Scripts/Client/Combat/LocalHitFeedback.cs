using System;
using System.Collections.Generic;
using FishNet.Managing.Client;
using FishNet.Managing.Timing;
using FishNet.Object;
using ProjectS.Client.Characters;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using ProjectS.Simulation.Combat;
using Unity.Profiling;
using UnityEngine;

namespace ProjectS.Client.Combat
{
    /// <summary>
    /// Makes the hits of the character the local player owns felt by that player alone: the camera shakes when it is hit,
    /// and when its swing hits someone the camera shakes less and its own pose pauses with the target's. What every
    /// client shows of a hit, whoever dealt it, belongs to the views on each character.
    /// </summary>
    internal sealed class LocalHitFeedback : IDisposable
    {
        // The arena's client limit (Network.MaximumClients, 250) with room to spare; the dictionary grows past it.
        private const int CharacterCapacity = 256;

        private const double MillisecondsPerSecond = 1000d;

        // The answer to a swing takes the round trip, and on top of it the ticks the request and the changed health wait
        // for on each side, and some jitter.
        private const uint AnswerMarginTicks = 5;

        private static readonly ProfilerMarker _tickMarker = new("LocalHitFeedback.Tick");

        private readonly ClientManager _clientManager;
        private readonly TimeManager _timeManager;
        private readonly HitCameraShake _cameraShake;
        private readonly Dictionary<int, HitTarget> _targets = new(CharacterCapacity);
        private PlayerCharacter _ownedCharacter;
        private CombatActionTracker _ownedActions;
        private CharacterAnimationView _ownedAnimation;
        private DealtHitDetector _dealtHits;

        public LocalHitFeedback(ClientManager clientManager, HitCameraShake cameraShake)
        {
            _clientManager = clientManager;
            _timeManager = clientManager.NetworkManager.TimeManager;
            _cameraShake = cameraShake;

            _timeManager.OnTick += OnTimeManagerTick;
            _clientManager.Objects.OnSpawnedAdd += OnClientObjectsSpawnedAdd;
            _clientManager.Objects.OnSpawnedRemove += OnClientObjectsSpawnedRemove;
            _clientManager.Objects.OnSpawnedClear += OnClientObjectsSpawnedClear;
        }

        public void Dispose()
        {
            _timeManager.OnTick -= OnTimeManagerTick;
            _clientManager.Objects.OnSpawnedAdd -= OnClientObjectsSpawnedAdd;
            _clientManager.Objects.OnSpawnedRemove -= OnClientObjectsSpawnedRemove;
            _clientManager.Objects.OnSpawnedClear -= OnClientObjectsSpawnedClear;
            ForgetCharacters();
        }

        /// <summary>Tells the feedback that the health of another character changed.</summary>
        public void ReportHealthChange(int targetId, HealthChange change)
        {
            if (!change.IsDamage || _ownedCharacter == null)
            {
                return;
            }

            uint roundTripTicks = _timeManager.TimeToTicks(_timeManager.RoundTripTime / MillisecondsPerSecond);
            if (_dealtHits.TryClaimHit(targetId, _timeManager.LocalTick, roundTripTicks + AnswerMarginTicks))
            {
                _ownedAnimation.HoldPose(change);
                _cameraShake.ShakeHitDealt(change);
            }
        }

        private void OnTimeManagerTick()
        {
            if (_ownedCharacter == null)
            {
                return;
            }

            CombatTimeline action = _ownedActions.GetTimeline();
            if (action.State != CombatActionState.Active)
            {
                return;
            }

            using (_tickMarker.Auto())
            {
                var pose = new Pose(_ownedCharacter.transform.position, _ownedActions.AttackAim);
                var swing = new ShownSwing(action.LastAttackStartTick, _timeManager.LocalTick, pose);
                foreach (HitTarget target in _targets.Values)
                {
                    _dealtHits.SeeTarget(swing, target.Id, target.Character.Movement.Graphic.position);
                }
            }
        }

        // FishNet sets the owner before it raises this, but marks the object as client-initialized only afterwards,
        // so ownership is read from Owner.IsLocalClient rather than IsOwner.
        private void OnClientObjectsSpawnedAdd(int objectId, NetworkObject spawned)
        {
            if (!spawned.TryGetComponent(out PlayerCharacter character))
            {
                return;
            }

            if (spawned.Owner.IsLocalClient)
            {
                _ownedCharacter = character;
                _ownedActions = character.GetComponent<CombatActionTracker>();
                _ownedAnimation = character.GetComponent<CharacterAnimationView>();
                _dealtHits = new DealtHitDetector(character.GetComponent<SwingView>().GetFootprint());
                _ownedCharacter.Health.HealthChanged += OnOwnedCharacterHealthChanged;
                return;
            }

            _targets[objectId] = new HitTarget(objectId, character, this);
        }

        private void OnOwnedCharacterHealthChanged(HealthChange change)
        {
            if (change.IsDamage)
            {
                _cameraShake.ShakeHitTaken(change);
            }
        }

        private void OnClientObjectsSpawnedRemove(int objectId, NetworkObject removed)
        {
            if (_ownedCharacter != null && removed.gameObject == _ownedCharacter.gameObject)
            {
                ForgetOwnedCharacter();
            }

            if (_targets.Remove(objectId, out HitTarget target))
            {
                target.Dispose();
                _dealtHits?.Forget(objectId);
            }
        }

        private void OnClientObjectsSpawnedClear()
        {
            ForgetCharacters();
        }

        private void ForgetCharacters()
        {
            ForgetOwnedCharacter();
            foreach (HitTarget target in _targets.Values)
            {
                target.Dispose();
            }

            _targets.Clear();
        }

        private void ForgetOwnedCharacter()
        {
            if (_ownedCharacter == null)
            {
                return;
            }

            _ownedCharacter.Health.HealthChanged -= OnOwnedCharacterHealthChanged;
            _ownedCharacter = null;
            _dealtHits = null;
        }
    }
}
