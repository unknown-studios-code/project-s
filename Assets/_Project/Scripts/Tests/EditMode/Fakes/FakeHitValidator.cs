using System;
using System.Collections.Generic;
using ProjectS.Server.Combat;
using ProjectS.Shared.Characters;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Fakes
{
    /// <summary>
    /// Answers each hit with the targets the test set for its attacker, in the order given, as if the rollback had
    /// found them closest first, and records every hit it was asked about.
    /// </summary>
    internal sealed class FakeHitValidator : IHitValidator
    {
        private readonly Dictionary<CharacterId, CharacterId[]> _targetsByAttacker = new();
        private readonly List<PendingHit> _queries = new();

        public IReadOnlyList<PendingHit> Queries => _queries;

        public void SetTargets(CharacterId attacker, CharacterId[] targets)
        {
            _targetsByAttacker[attacker] = targets;
        }

        public int FindTargets(PendingHit hit, Vector3 origin, CharacterId[] targets)
        {
            _queries.Add(hit);
            if (!_targetsByAttacker.TryGetValue(hit.Attacker, out CharacterId[] found))
            {
                return 0;
            }

            int count = Math.Min(found.Length, targets.Length);
            Array.Copy(found, targets, count);
            return count;
        }
    }
}
