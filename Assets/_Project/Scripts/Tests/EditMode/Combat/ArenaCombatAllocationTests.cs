using NUnit.Framework;
using ProjectS.Shared.Characters;
using AllocationConstraints = UnityEngine.TestTools.Constraints.ConstraintExtensions;

namespace ProjectS.Tests.EditMode.Combat
{
    public class ArenaCombatAllocationTests
    {
        // Enough rounds for the lists of the test itself to stop growing.
        private const uint WarmUpRounds = 5;
        private const uint TicksPerRound = 100;

        private static readonly CharacterId _attacker = new(1);
        private static readonly CharacterId _target = new(2);

        private ArenaFight _fight;

        [SetUp]
        public void SetUp()
        {
            _fight = new ArenaFight();
            _fight.Join(_attacker);
            _fight.Join(_target);
            _fight.HitValidator.SetTargets(_attacker, new[] { _target });
            for (uint round = 0; round < WarmUpRounds; round++)
            {
                PlayRound(round);
            }
        }

        [TearDown]
        public void TearDown()
        {
            _fight.Dispose();
        }

        [Test]
        public void EndTick_AttackThatLandsAndADodge_AllocatesNothing()
        {
            // GIVEN
            int hitsBefore = _fight.Hits.Count;

            // WHEN
            void playRound() => PlayRound(WarmUpRounds);

            // THEN
            Assert.That(
                playRound,
                AllocationConstraints.AllocatingGCMemory(Is.Not),
                "The server fights this for every character on every tick and must leave no garbage."
            );
            Assert.That(_fight.Hits.Count, Is.EqualTo(hitsBefore + 1), "The round must have landed its hit.");
        }

        // An attack, every tick until its hit lands, and then a dodge of the one it hit.
        private void PlayRound(uint round)
        {
            uint first = 1000 + (round * TicksPerRound);
            _fight.Attack(_attacker, first);
            for (uint tick = first; tick <= first + ArenaFight.WindupTicks; tick++)
            {
                _fight.Combat.StartTick(tick);
                _fight.Combat.EndTick(tick);
            }

            _fight.Dodge(_target, first + ArenaFight.WindupTicks + 1);
        }
    }
}
