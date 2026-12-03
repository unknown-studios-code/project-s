using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class CommandTests
    {
        private static readonly string[] _suffixes = { "Request", "Command" };

        private static readonly string[] _layersOutsideTheWireFormat =
        {
            ProjectAssemblies.Simulation,
            ProjectAssemblies.Client,
            ProjectAssemblies.Server,
        };

        [Test]
        public void Commands_InstanceFields_AreReadOnly()
        {
            // GIVEN
            IEnumerable<FieldInfo> fields = CommandInstanceFields();

            // WHEN
            string[] offenders = fields.Where(field => !field.IsInitOnly).Select(ProjectAssemblies.Describe).ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Make requests and commands immutable: readonly fields or get-only / init properties, set through the "
                    + "constructor, so a rejected command leaves no partial state. Network message structs in Shared "
                    + "are exempt: FishNet's serializer writes their public fields."
            );
        }

        [Test]
        public void Commands_InstanceFields_HoldNoMutableOrEngineReference()
        {
            // GIVEN
            IEnumerable<FieldInfo> fields = CommandInstanceFields();

            // WHEN
            string[] offenders = fields
                .Where(field =>
                    ProjectAssemblies.IsMutableCollection(field.FieldType)
                    || typeof(UnityEngine.Object).IsAssignableFrom(field.FieldType)
                )
                .Select(field => $"{ProjectAssemblies.Describe(field)} ({field.FieldType.Name})")
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "A readonly field that holds a List, an array or a Unity object still lets the command change after "
                    + "validation. Carry IDs and values instead: an IReadOnlyList<T> copy, a struct, an entity ID."
            );
        }

        private static IEnumerable<FieldInfo> CommandInstanceFields()
        {
            return ProjectAssemblies
                .RuntimeTypes.Where(IsCommand)
                .SelectMany(type => type.GetFields(ProjectAssemblies.DeclaredMembers))
                .Where(field => !field.IsStatic);
        }

        // A command is named for what it is, or implements a project interface that is: once a marker interface such
        // as ICommand exists, every type that implements it is checked whatever its name.
        private static bool IsCommand(Type type)
        {
            string assembly = type.Assembly.GetName().Name;
            return _layersOutsideTheWireFormat.Any(layer => ProjectAssemblies.IsInLayer(assembly, layer))
                && (type.IsClass || type.IsValueType)
                && !type.IsEnum
                && !typeof(Delegate).IsAssignableFrom(type)
                && (HasCommandName(type) || type.GetInterfaces().Any(IsProjectCommandInterface));
        }

        private static bool IsProjectCommandInterface(Type type)
        {
            return ProjectAssemblies.IsRuntime(type.Assembly.GetName().Name) && HasCommandName(type);
        }

        private static bool HasCommandName(Type type)
        {
            return _suffixes.Any(suffix => type.Name.EndsWith(suffix, StringComparison.Ordinal));
        }
    }
}
