using NUnit.Framework;
using ProjectS.Client.Combat;
using ProjectS.Simulation.Combat;

namespace ProjectS.Tests.EditMode.Combat
{
    public class PresentedCombatTimelineTests
    {
        private const uint WindupTicks = 8;
        private const uint ActiveTicks = 3;
        private const uint RecoveryTicks = 11;
        private const uint DodgeTicks = 11;
        private const uint AttackTick = 1000;
        private const uint DodgeTick = AttackTick + 4;
        private const uint HitTick = AttackTick + WindupTicks;

        private AttackRules _attackRules;
        private DodgeRules _dodgeRules;
        private PresentedCombatTimeline _timeline;

        [SetUp]
        public void SetUp()
        {
            _attackRules = new AttackRules(new AttackTimings(WindupTicks, ActiveTicks, RecoveryTicks, 30));
            _dodgeRules = new DodgeRules(new DodgeDefinition(30, DodgeTicks, 4f));
            _timeline = new PresentedCombatTimeline();
        }

        [TestCase(AttackTick, CombatActionState.Windup)]
        [TestCase(HitTick - 1, CombatActionState.Windup)]
        [TestCase(HitTick, CombatActionState.Active)]
        [TestCase(HitTick + ActiveTicks - 1, CombatActionState.Active)]
        [TestCase(HitTick + ActiveTicks, CombatActionState.Recovery)]
        [TestCase(HitTick + ActiveTicks + RecoveryTicks, CombatActionState.Idle)]
        public void StartAttack_TicksPass_ShowsThePhaseTheServerIsIn(uint tick, CombatActionState expected)
        {
            // GIVEN

            // WHEN
            _timeline.StartAttack(AttackTick);

            // THEN
            Assert.That(GetStateAt(tick), Is.EqualTo(expected), "The swing on screen must follow the server's phases.");
        }

        [Test]
        public void StartAttack_LastSwingStillRecovering_StartsTheNewSwing()
        {
            // GIVEN
            // The notices of another player's attacks can arrive closer together than the attacks were.
            _timeline.StartAttack(AttackTick);

            // WHEN
            _timeline.StartAttack(AttackTick + WindupTicks + ActiveTicks + 1);

            // THEN
            Assert.That(
                GetStateAt(AttackTick + WindupTicks + ActiveTicks + 1),
                Is.EqualTo(CombatActionState.Windup),
                "The server said a new swing started, so its wind-up must show."
            );
        }

        [Test]
        public void UndoAttack_RefusedAttack_StandsIdle()
        {
            // GIVEN
            _timeline.StartAttack(AttackTick);

            // WHEN
            _timeline.UndoAttack();

            // THEN
            Assert.That(
                GetStateAt(HitTick),
                Is.EqualTo(CombatActionState.Idle),
                "The server never started this swing, so no strike may show."
            );
        }

        [TestCase(HitTick)]
        [TestCase(DodgeTick + DodgeTicks)]
        public void StartDodge_DuringTheWindup_CancelsTheSwing(uint tick)
        {
            // GIVEN
            _timeline.StartAttack(AttackTick);

            // WHEN
            _timeline.StartDodge(DodgeTick);

            // THEN
            Assert.That(
                GetStateAt(tick),
                Is.Not.EqualTo(CombatActionState.Active).And.Not.EqualTo(CombatActionState.Recovery),
                "A dodge cancels the swing, which must not come back when the dodge ends."
            );
        }

        [TestCase(DodgeTick + DodgeTicks - 1, CombatActionState.Dodge)]
        [TestCase(DodgeTick + DodgeTicks, CombatActionState.Idle)]
        public void StartDodge_TicksPass_LastsTheInvulnerability(uint tick, CombatActionState expected)
        {
            // GIVEN

            // WHEN
            _timeline.StartDodge(DodgeTick);

            // THEN
            Assert.That(
                GetStateAt(tick),
                Is.EqualTo(expected),
                "The dodge on screen must end with the server's dodge."
            );
        }

        [Test]
        public void UndoDodge_DodgeRefusedDuringAWindup_BringsTheSwingBack()
        {
            // GIVEN
            _timeline.StartAttack(AttackTick);
            _timeline.StartDodge(DodgeTick);

            // WHEN
            _timeline.UndoDodge(DodgeTick);

            // THEN
            Assert.That(
                GetStateAt(HitTick),
                Is.EqualTo(CombatActionState.Active),
                "The server refused the dodge, so its swing still hits: the strike must show when it does."
            );
        }

        [Test]
        public void UndoDodge_StandingStill_StandsIdle()
        {
            // GIVEN
            _timeline.StartDodge(DodgeTick);

            // WHEN
            _timeline.UndoDodge(DodgeTick);

            // THEN
            Assert.That(
                GetStateAt(DodgeTick + 1),
                Is.EqualTo(CombatActionState.Idle),
                "A character that never dodged must not go on dashing on screen."
            );
        }

        [Test]
        public void UndoDodge_AttackStartedSince_KeepsTheAttack()
        {
            // GIVEN
            uint nextAttackTick = DodgeTick + DodgeTicks;
            _timeline.StartDodge(DodgeTick);
            _timeline.StartAttack(nextAttackTick);

            // WHEN
            _timeline.UndoDodge(DodgeTick);

            // THEN
            Assert.That(
                GetStateAt(nextAttackTick + WindupTicks),
                Is.EqualTo(CombatActionState.Active),
                "A late refusal of an old dodge must not stop the swing that followed it."
            );
        }

        [Test]
        public void UndoDodge_AttackAndDodgeBothRefused_StandsIdle()
        {
            // GIVEN
            _timeline.StartAttack(AttackTick);
            _timeline.StartDodge(DodgeTick);
            _timeline.UndoAttack();

            // WHEN
            _timeline.UndoDodge(DodgeTick);

            // THEN
            Assert.That(
                GetStateAt(HitTick),
                Is.EqualTo(CombatActionState.Idle),
                "The server refused both, so the refused dodge must not bring back the refused swing."
            );
        }

        [Test]
        public void Clear_DuringASwing_StandsIdle()
        {
            // GIVEN
            _timeline.StartAttack(AttackTick);

            // WHEN
            _timeline.Clear();

            // THEN
            Assert.That(
                GetStateAt(HitTick),
                Is.EqualTo(CombatActionState.Idle),
                "The swing of a character that died in its wind-up never lands, so it must not show."
            );
        }

        private CombatActionState GetStateAt(uint tick)
        {
            return _timeline.GetTimelineAt(tick, _attackRules, _dodgeRules).State;
        }
    }
}
