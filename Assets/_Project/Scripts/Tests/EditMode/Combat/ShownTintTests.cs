using NUnit.Framework;
using ProjectS.Client.Combat;

namespace ProjectS.Tests.EditMode.Combat
{
    public class ShownTintTests
    {
        private const float FlashEnd = 10.15f;
        private const uint DodgeEnd = 111;

        [Test]
        public void AdvanceTo_NothingStarted_ShowsNoTint()
        {
            // GIVEN
            var tint = default(ShownTint);

            // WHEN
            CharacterTint shown = tint.AdvanceTo(10f, 100);

            // THEN
            Assert.That(shown, Is.EqualTo(CharacterTint.None), "A character at rest keeps its own colors.");
        }

        [TestCase(10.14f, 103u, CharacterTint.HitFlash)]
        [TestCase(FlashEnd, 104u, CharacterTint.Invulnerable)]
        [TestCase(10.4f, DodgeEnd - 1, CharacterTint.Invulnerable)]
        [TestCase(10.5f, DodgeEnd, CharacterTint.None)]
        public void AdvanceTo_DodgeStartedDuringAFlash_ShowsTheRestOfTheDodge(float time, uint tick, object expected)
        {
            // GIVEN
            var tint = default(ShownTint);
            tint.StartFlash(FlashEnd);
            tint.StartInvulnerability(DodgeEnd);

            // WHEN
            CharacterTint shown = tint.AdvanceTo(time, tick);

            // THEN
            Assert.That(
                shown,
                Is.EqualTo(expected),
                "The end of a hit flash must not take away the tint of a dodge that still protects the character."
            );
        }

        [Test]
        public void AdvanceTo_DodgeEndsDuringAFlash_KeepsTheFlash()
        {
            // GIVEN
            var tint = default(ShownTint);
            tint.StartInvulnerability(DodgeEnd);
            tint.StartFlash(FlashEnd);

            // WHEN
            CharacterTint shown = tint.AdvanceTo(10.1f, DodgeEnd);

            // THEN
            Assert.That(shown, Is.EqualTo(CharacterTint.HitFlash), "A hit must be seen for as long as any other.");
        }

        [Test]
        public void EndInvulnerability_DuringAFlash_LeavesOnlyTheFlash()
        {
            // GIVEN
            var tint = default(ShownTint);
            tint.StartFlash(FlashEnd);
            tint.StartInvulnerability(DodgeEnd);

            // WHEN
            tint.EndInvulnerability();

            // THEN
            Assert.That(
                (tint.AdvanceTo(10.1f, 103), tint.AdvanceTo(FlashEnd, 104)),
                Is.EqualTo((CharacterTint.HitFlash, CharacterTint.None)),
                "A dodge the server refused never protected anyone, and the hit that came with it still shows."
            );
        }
    }
}
