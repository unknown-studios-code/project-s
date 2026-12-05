using NUnit.Framework;
using ProjectS.Client.UI.Debug;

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
