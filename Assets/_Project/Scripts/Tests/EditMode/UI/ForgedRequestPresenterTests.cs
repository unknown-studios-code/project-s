using NUnit.Framework;
using ProjectS.Client.UI.Debug;
using ProjectS.Shared.Combat;

namespace ProjectS.Tests.EditMode.UI
{
    public class ForgedRequestPresenterTests
    {
        [Test]
        public void ShowForgedMoveQueued_Tick_NamesTheTickToLookFor()
        {
            // GIVEN
            var view = new FakeForgedRequestView();
            var presenter = new ForgedRequestPresenter(view);

            // WHEN
            presenter.ShowForgedMoveQueued(900);

            // THEN
            Assert.That(
                view.Status,
                Does.Contain("tick 900"),
                "The developer finds the rejection in the server log by the tick the panel shows."
            );
        }

        [Test]
        public void ShowNoOwnedCharacter_NothingToForge_SaysThereIsNoCharacter()
        {
            // GIVEN
            var view = new FakeForgedRequestView();
            var presenter = new ForgedRequestPresenter(view);

            // WHEN
            presenter.ShowNoOwnedCharacter();

            // THEN
            Assert.That(
                view.Status,
                Does.StartWith("No owned character"),
                "A click before the character spawns must say why nothing was sent."
            );
        }

        [Test]
        public void ShowForgedAttackSent_FutureTick_NamesTheTickAndTheExpectedRejection()
        {
            // GIVEN
            var view = new FakeForgedRequestView();
            var presenter = new ForgedRequestPresenter(view);

            // WHEN
            presenter.ShowForgedAttackSent(900, AttackRejectionReason.TickInFuture);

            // THEN
            Assert.That(
                view.Status,
                Does.Contain("tick 900").And.Contain("TickInFuture"),
                "The developer finds the rejection in the server log by its tick and the reason it should show."
            );
        }

        [Test]
        public void ShowCooldownAttackQueued_AttackTick_NamesTheTickOfTheRealAttack()
        {
            // GIVEN
            var view = new FakeForgedRequestView();
            var presenter = new ForgedRequestPresenter(view);

            // WHEN
            presenter.ShowCooldownAttackQueued(900);

            // THEN
            Assert.That(
                view.Status,
                Does.Contain("tick 900"),
                "The panel names the tick of the real attack whose cooldown the forged one falls into."
            );
        }

        [Test]
        public void ShowDodgeOnCooldownQueued_Tick_NamesTheTickAndTheExpectedRejection()
        {
            // GIVEN
            var view = new FakeForgedRequestView();
            var presenter = new ForgedRequestPresenter(view);

            // WHEN
            presenter.ShowDodgeOnCooldownQueued(900);

            // THEN
            Assert.That(
                view.Status,
                Does.Contain("tick 900").And.Contain("OnCooldown"),
                "The developer finds the forged dodge's rejection in the server log near the tick, by its reason."
            );
        }

        private sealed class FakeForgedRequestView : IForgedRequestView
        {
            public string Status { get; private set; }

            public void ShowStatus(string text)
            {
                Status = text;
            }
        }
    }
}
