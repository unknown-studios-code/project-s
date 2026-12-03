using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class CommandTests
    {
        private static readonly string[] _suffixes = { "Request", "Command" };

        private static readonly string[] _layersOutsideTheWireFormat =
        {
            ProjectAssemblies.Simulation,
            ProjectAssemblies.Server,
        };

        [Test]
        public void Commands_InstanceFields_AreReadOnly()
        {
            // GIVEN
            IEnumerable<Type> commands = ProjectAssemblies.RuntimeTypes.Where(IsCommand);

            // WHEN
            string[] offenders = commands
                .SelectMany(type => type.GetFields(ProjectAssemblies.DeclaredMembers))
                .Where(field => !field.IsStatic && !field.IsInitOnly)
                .Select(ProjectAssemblies.Describe)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Make requests and commands immutable: readonly fields or get-only / init properties, set through the "
                    + "constructor, so a rejected command leaves no partial state. Network message structs in Shared "
                    + "are exempt: FishNet's serializer writes their public fields."
            );
        }

        private static bool IsCommand(Type type)
        {
            string assembly = type.Assembly.GetName().Name;
            return _layersOutsideTheWireFormat.Any(layer => ProjectAssemblies.IsInLayer(assembly, layer))
                && (type.IsClass || type.IsValueType)
                && !type.IsEnum
                && !typeof(Delegate).IsAssignableFrom(type)
                && _suffixes.Any(suffix => type.Name.EndsWith(suffix, StringComparison.Ordinal));
        }
    }
}
