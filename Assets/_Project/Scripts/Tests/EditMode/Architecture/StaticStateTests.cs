using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class StaticStateTests
    {
        [Test]
        public void RuntimeTypes_StaticFields_AreConstOrReadOnly()
        {
            // GIVEN
            IEnumerable<FieldInfo> staticFields = RuntimeStaticFields();

            // WHEN
            string[] offenders = staticFields
                .Where(field => !field.IsLiteral && !field.IsInitOnly)
                .Select(ProjectAssemblies.Describe)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Keep no writable static fields or static auto-properties: global state leaks between EditMode tests "
                    + "and keeps central services from moving out of the process. Pass state in from the caller, or "
                    + "keep it in an instance the caller owns."
            );
        }

        [Test]
        public void RuntimeTypes_ReadOnlyStaticFields_HoldNoMutableCollection()
        {
            // GIVEN
            IEnumerable<FieldInfo> staticFields = RuntimeStaticFields();

            // WHEN
            string[] offenders = staticFields
                .Where(field => field.IsInitOnly && ProjectAssemblies.IsMutableCollection(field.FieldType))
                .Select(field => $"{ProjectAssemblies.Describe(field)} ({field.FieldType.Name})")
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "A static readonly List, Dictionary, HashSet, Queue, Stack or array is still global mutable state: "
                    + "anyone can add to it. Keep the collection in an instance the caller owns, or expose an "
                    + "immutable view (ReadOnlySpan<T>, IReadOnlyList<T> over a private copy) of constant data."
            );
        }

        private static IEnumerable<FieldInfo> RuntimeStaticFields()
        {
            return ProjectAssemblies
                .RuntimeTypes.Where(type => !type.IsEnum)
                .SelectMany(type => type.GetFields(ProjectAssemblies.DeclaredMembers))
                .Where(field => field.IsStatic);
        }
    }
}
