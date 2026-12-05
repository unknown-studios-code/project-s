using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Configuration
{
    public class ConfigSchemaAssertTests
    {
        private const string SectionKey = "Creatures.Definitions";

        [Test]
        public void DuplicateIds_RepeatedId_NamesTheKeyAndTheValue()
        {
            // GIVEN
            string[] ids = { "Wolf", "Boar", "Wolf" };

            // WHEN
            string[] duplicates = ConfigSchemaAssert.DuplicateIds(SectionKey, ids, id => id);

            // THEN
            Assert.That(
                duplicates,
                Has.Exactly(1).Matches<string>(line => line.Contains(SectionKey) && line.Contains("Wolf")),
                "A repeated Id must be reported once, naming the section key and the repeated value."
            );
        }

        [Test]
        public void DuplicateIds_DistinctIds_ReportsNothing()
        {
            // GIVEN
            string[] ids = { "Wolf", "Boar" };

            // WHEN
            string[] duplicates = ConfigSchemaAssert.DuplicateIds(SectionKey, ids, id => id);

            // THEN
            Assert.That(duplicates, Is.Empty, "Distinct Ids must not be reported as duplicates.");
        }
    }
}
