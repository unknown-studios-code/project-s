using System.Collections.Generic;
using NUnit.Framework;
using ProjectS.Server.Characters;
using ProjectS.Shared.Characters;

namespace ProjectS.Tests.EditMode.Characters
{
    public class CharacterIdAllocatorTests
    {
        private const int AllocationCount = 1000;

        [Test]
        public void Allocate_ManyCharacters_ReturnsUniqueIds()
        {
            // GIVEN
            var allocator = new CharacterIdAllocator();
            var ids = new List<CharacterId>(AllocationCount);

            // WHEN
            for (int i = 0; i < AllocationCount; i++)
            {
                ids.Add(allocator.Allocate());
            }

            // THEN
            Assert.That(ids, Is.Unique, "Two characters of one session must never share an ID.");
        }

        [Test]
        public void Allocate_ManyCharacters_NeverReturnsTheDefaultId()
        {
            // GIVEN
            var allocator = new CharacterIdAllocator();
            var ids = new List<CharacterId>(AllocationCount);

            // WHEN
            for (int i = 0; i < AllocationCount; i++)
            {
                ids.Add(allocator.Allocate());
            }

            // THEN
            Assert.That(
                ids,
                Has.None.EqualTo(default(CharacterId)),
                "The default ID means unassigned and must never name a character."
            );
        }
    }
}
