// UnityEngine spells its math helpers Mathf.
// cspell:words Mathf
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectS.Client.Bots;
using ProjectS.Simulation.Combat;
using UnityEngine;
using AllocationConstraints = UnityEngine.TestTools.Constraints.ConstraintExtensions;

namespace ProjectS.Tests.EditMode.Bots
{
    public class BotBrainTests
    {
        private const uint StartTick = 60;
        private const int FullHealth = 100;
        private const float ReachMeters = 2.5f;
        private const float WanderMeters = 20f;
        private const float Tolerance = 1e-4f;

        // The server config's timings at 30 ticks per second: windup 8, active 3, recovery 11, cooldown 24.
        private const uint AttackCooldownTicks = 24;
        private const uint DodgeCooldownTicks = 30;

        private static readonly AttackRules _attackRules = new(new AttackTimings(8, 3, 11, AttackCooldownTicks));
        private static readonly DodgeRules _dodgeRules = new(new DodgeDefinition(DodgeCooldownTicks, 11, 4f));
        private static readonly Vector2[] _nobody = Array.Empty<Vector2>();

        [TestCase(1, new uint[] { 5, 11 })]
        [TestCase(2, new uint[] { 4, 10 })]
        [TestCase(6, new uint[] { 0, 6 })]
        public void IsDecisionTick_SeedOffset_DecidesOnlyOnItsOwnTicks(int seed, uint[] expected)
        {
            // GIVEN
            BotBrain brain = CreateBrain(seed);

            // WHEN
            uint[] decisionTicks = Enumerable
                .Range(0, 12)
                .Select(tick => (uint)tick)
                .Where(brain.IsDecisionTick)
                .ToArray();

            // THEN
            Assert.That(
                decisionTicks,
                Is.EqualTo(expected),
                "A bot must decide once every six ticks, on ticks its seed shifts, so bots spread their decisions."
            );
        }

        [Test]
        public void Decide_SameSeedAndInputs_GiveTheSameIntents()
        {
            // GIVEN
            BotBrain first = CreateBrain(seed: 7, dodgeChance: 0.5f);
            BotBrain second = CreateBrain(seed: 7, dodgeChance: 0.5f);

            // WHEN
            BotIntent[] firstIntents = PlayScriptedFight(first);
            BotIntent[] secondIntents = PlayScriptedFight(second);

            // THEN
            Assert.That(
                secondIntents,
                Is.EqualTo(firstIntents),
                "Two bots with the same seed that see the same things must want the same things."
            );
        }

        [Test]
        public void Decide_CharacterWithinEngageRange_MovesTowardTheNearest()
        {
            // GIVEN
            BotBrain brain = CreateBrain();
            Vector2[] others = { new(10f, 0f), new(0f, -6f) };

            // WHEN
            BotIntent intent = brain.Decide(Situation(StartTick, others));

            // THEN
            Assert.That(
                Vector2.Distance(intent.Direction, Vector2.down),
                Is.LessThan(Tolerance),
                "The bot must run at full speed toward the nearest character, 6 m south of it."
            );
            Assert.That(
                intent.AimYawDegrees,
                Is.EqualTo(180f).Within(Tolerance),
                "The bot must face the character it runs at."
            );
        }

        [Test]
        public void Decide_NobodyWithinEngageRange_WandersInsideTheWanderRadius()
        {
            // GIVEN
            BotBrain brain = CreateBrain(seed: 3);
            Vector2[] farAway = { new(100f, 0f) };
            Vector2 position = Vector2.zero;
            float farthestMeters = 0f;

            // WHEN
            for (uint decision = 0; decision < 400; decision++)
            {
                BotIntent intent = brain.Decide(Situation(decision * 6, farAway, position));
                position += intent.Direction;
                farthestMeters = Mathf.Max(farthestMeters, position.magnitude);
            }

            // THEN
            Assert.That(
                farthestMeters,
                Is.InRange(WanderMeters / 2f, WanderMeters + 1f),
                "Alone, the bot must roam the arena but stay within the 20 m wander radius, give or take its last step."
            );
        }

        [TestCase(2f, true)]
        [TestCase(3f, false)]
        public void Decide_TargetAtDistance_AttacksOnlyWithinReach(float meters, bool expected)
        {
            // GIVEN
            BotBrain brain = CreateBrain();
            Vector2[] others = { new(meters, 0f) };

            // WHEN
            BotIntent intent = brain.Decide(Situation(StartTick, others));

            // THEN
            Assert.That(
                intent.ShouldAttack,
                Is.EqualTo(expected),
                $"With a 2.5 m reach, a target {meters} m away decides whether the bot swings."
            );
        }

        [TestCase(AttackCooldownTicks + BotBrain.TimingMarginTicks - 1, false)]
        [TestCase(AttackCooldownTicks + BotBrain.TimingMarginTicks, true)]
        public void Decide_AttackAgainInReach_WaitsForTheCooldownAndMargin(uint ticksLater, bool expected)
        {
            // GIVEN
            BotBrain brain = CreateBrain();
            Vector2[] others = { new(2f, 0f) };
            brain.Decide(Situation(StartTick, others));

            // WHEN
            BotIntent intent = brain.Decide(Situation(StartTick + ticksLater, others));

            // THEN
            Assert.That(
                intent.ShouldAttack,
                Is.EqualTo(expected),
                "The bot must wait the server's cooldown plus its margin, so the server never refuses it as OnCooldown."
            );
        }

        [TestCase(2f, true)]
        [TestCase(5f, false)]
        public void Decide_CharacterAtDistanceStartedAnAttack_DodgesOnlyWithinReach(float meters, bool expected)
        {
            // GIVEN
            BotBrain brain = CreateBrain();
            var attacker = new Vector2(meters, 0f);
            brain.ObserveAttackStart(StartTick, Vector2.zero, attacker);

            // WHEN
            BotIntent intent = brain.Decide(Situation(StartTick, new[] { attacker }));

            // THEN
            Assert.That(
                intent.ShouldDodge,
                Is.EqualTo(expected),
                $"An attack started {meters} m away decides whether the bot dodges it (2.5 m reach)."
            );
        }

        [TestCase(DodgeCooldownTicks + BotBrain.TimingMarginTicks - 1, false)]
        [TestCase(DodgeCooldownTicks + BotBrain.TimingMarginTicks, true)]
        public void Decide_ThreatAfterADodge_WaitsForTheCooldownAndMargin(uint ticksLater, bool expected)
        {
            // GIVEN
            BotBrain brain = CreateBrain();
            var attacker = new Vector2(2f, 0f);
            brain.ObserveAttackStart(StartTick, Vector2.zero, attacker);
            brain.Decide(Situation(StartTick, _nobody));
            brain.ObserveAttackStart(StartTick + ticksLater, Vector2.zero, attacker);

            // WHEN
            BotIntent intent = brain.Decide(Situation(StartTick + ticksLater, _nobody));

            // THEN
            Assert.That(
                intent.ShouldDodge,
                Is.EqualTo(expected),
                "The bot must wait the dodge cooldown plus its margin, so the server never refuses it as OnCooldown."
            );
        }

        [Test]
        public void Decide_ThreatAsItsOwnSwingNearsActive_DoesNotDodge()
        {
            // GIVEN
            BotBrain brain = CreateBrain();
            Vector2[] others = { new(2f, 0f) };
            brain.Decide(Situation(StartTick, others));
            brain.ObserveAttackStart(StartTick + 6, Vector2.zero, others[0]);

            // WHEN
            BotIntent intent = brain.Decide(Situation(StartTick + 6, others));

            // THEN
            Assert.That(
                intent.ShouldDodge,
                Is.False,
                "Six ticks into its own swing, two before Active, a dodge could reach the server during Active."
            );
        }

        [TestCase(0, false)]
        [TestCase(20, false)]
        [TestCase(30, true)]
        public void Decide_DeadOrHitsInFlightCouldKillIt_HoldsItsAttack(int health, bool expected)
        {
            // GIVEN
            BotBrain brain = CreateBrain();
            Vector2[] others = { new(2f, 0f) };
            brain.Decide(Situation(0, _nobody, Vector2.zero, health + 10));
            brain.Decide(Situation(6, _nobody, Vector2.zero, health));
            brain.ObserveAttackStart(StartTick, Vector2.zero, new Vector2(0f, 5f));
            brain.ObserveAttackStart(StartTick, Vector2.zero, new Vector2(0f, -5f));

            // WHEN
            BotIntent intent = brain.Decide(Situation(StartTick, others, Vector2.zero, health));

            // THEN
            Assert.That(
                intent.ShouldAttack,
                Is.EqualTo(expected),
                "A dead bot, or one two 10-point hits in flight may have killed, would be refused as Dead."
            );
        }

        [Test]
        public void Decide_DuringAFight_AllocatesNothing()
        {
            // GIVEN
            BotBrain brain = CreateBrain(dodgeChance: 0.5f);
            var others = new List<Vector2> { new(2f, 0f), new(8f, 3f) };
            brain.Decide(Situation(StartTick, others));
            BotSituation situation = Situation(StartTick + 6, others);

            // WHEN
            void decide() => brain.Decide(situation);

            // THEN
            Assert.That(
                decide,
                AllocationConstraints.AllocatingGCMemory(Is.Not),
                "A decision runs for every bot several times a second and must leave no garbage."
            );
        }

        private static BotBrain CreateBrain(int seed = 1, float dodgeChance = 0f)
        {
            var settings = new BotSettings(true, seed, 6, 15f, ReachMeters, dodgeChance, 0f, WanderMeters);
            return new BotBrain(settings, _attackRules, _dodgeRules);
        }

        private static BotSituation Situation(
            uint tick,
            IReadOnlyList<Vector2> others,
            Vector2 position = default,
            int health = FullHealth
        )
        {
            return new BotSituation(tick, position, phase: default, health, others);
        }

        // Two decisions facing a character in reach that keeps attacking, then two alone, and so on.
        private static BotIntent[] PlayScriptedFight(BotBrain brain)
        {
            Vector2[] others = { new(2f, 1f) };
            var intents = new BotIntent[40];
            for (uint decision = 0; decision < intents.Length; decision++)
            {
                bool isFighting = decision % 4 < 2;
                if (isFighting)
                {
                    brain.ObserveAttackStart(decision * 6, Vector2.zero, others[0]);
                }

                intents[decision] = brain.Decide(Situation(decision * 6, isFighting ? others : _nobody));
            }

            return intents;
        }
    }
}
