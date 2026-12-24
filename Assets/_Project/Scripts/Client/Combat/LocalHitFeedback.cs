using System;
using System.Collections.Generic;
using FishNet.Managing.Timing;
using ProjectS.Client.Characters;
using ProjectS.Shared.Characters;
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
        private const double MillisecondsPerSecond = 1000d;

        // The answer to a swing takes the round trip, and on top of it the ticks the request and the changed health wait
        // for on each side, and some jitter.
        private const uint AnswerMarginTicks = 5;

        private static readonly ProfilerMarker _tickMarker = new("LocalHitFeedback.Tick");

        private readonly CharacterRoster _roster;
        private readonly TimeManager _timeManager;
        private readonly HitCameraShake _cameraShake;
        private CombatActionTracker _myActions;
        private CharacterAnimationView _myAnimation;
        private DealtHitDetector _dealtHits;

        public LocalHitFeedback(CharacterRoster roster, TimeManager timeManager, HitCameraShake cameraShake)
        {
            _roster = roster;
            _timeManager = timeManager;
            _cameraShake = cameraShake;

            _timeManager.OnTick += OnTimeManagerTick;
            _roster.CharacterJoined += OnRosterCharacterJoined;
            _roster.CharacterLeft += OnRosterCharacterLeft;
            _roster.CharacterHealthChanged += OnRosterCharacterHealthChanged;
        }

        public void Dispose()
        {
            _timeManager.OnTick -= OnTimeManagerTick;
            _roster.CharacterJoined -= OnRosterCharacterJoined;
            _roster.CharacterLeft -= OnRosterCharacterLeft;
            _roster.CharacterHealthChanged -= OnRosterCharacterHealthChanged;
        }

        private void OnTimeManagerTick()
        {
            PlayerCharacter mine = _roster.Mine;
            if (mine == null)
            {
                return;
            }

            CombatTimeline action = _myActions.GetTimeline();
            if (action.State != CombatActionState.Active)
            {
                return;
            }

            using (_tickMarker.Auto())
            {
                var pose = new Pose(mine.transform.position, _myActions.AttackAim);
                var swing = new ShownSwing(action.LastAttackStartTick, _timeManager.LocalTick, pose);
                IReadOnlyList<RosterMember> others = _roster.Others;
                for (int i = 0; i < others.Count; i++)
                {
                    _dealtHits.SeeTarget(swing, others[i].Id, others[i].Character.Movement.Graphic.position);
                }
            }
        }

        private void OnRosterCharacterJoined(RosterMember member)
        {
            if (member.IsMine)
            {
                _myActions = member.Character.GetComponent<CombatActionTracker>();
                _myAnimation = member.Character.GetComponent<CharacterAnimationView>();
                _dealtHits = new DealtHitDetector(member.Character.GetComponent<SwingView>().GetFootprint());
            }
        }

        private void OnRosterCharacterLeft(RosterMember member)
        {
            _dealtHits?.Forget(member.Id);
        }

        private void OnRosterCharacterHealthChanged(MemberHealthChange changed)
        {
            if (!changed.Change.IsDamage)
            {
                return;
            }

            if (changed.Member.IsMine)
            {
                _cameraShake.ShakeHitTaken(changed.Change);
            }
            else if (_roster.Mine != null)
            {
                ShowIfDealtByMe(changed);
            }
        }

        private void ShowIfDealtByMe(MemberHealthChange changed)
        {
            uint roundTripTicks = _timeManager.TimeToTicks(_timeManager.RoundTripTime / MillisecondsPerSecond);
            uint answerTicks = roundTripTicks + AnswerMarginTicks;
            if (_dealtHits.TryClaimHit(changed.Member.Id, _timeManager.LocalTick, answerTicks))
            {
                _myAnimation.HoldPose(changed.Change);
                _cameraShake.ShakeHitDealt(changed.Change);
            }
        }
    }
}
