using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class SerializationTests
    {
        private static readonly Type[] _tunableTypes =
        {
            typeof(bool),
            typeof(byte),
            typeof(short),
            typeof(int),
            typeof(long),
            typeof(uint),
            typeof(ulong),
            typeof(float),
            typeof(double),
        };

        [Test]
        public void SerializedFields_InterfaceType_UseSerializeReference()
        {
            // GIVEN
            IEnumerable<FieldInfo> fields = SerializedFields();

            // WHEN
            string[] offenders = fields
                .Where(field => ElementType(field.FieldType).IsInterface)
                .Where(field => !field.IsDefined(typeof(SerializeReference), false))
                .Select(ProjectAssemblies.Describe)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Unity does not serialize interface-typed fields, so these stay null. Serialize a concrete "
                    + "MonoBehaviour or ScriptableObject type, or use [SerializeReference] for plain C# "
                    + "implementations."
            );
        }

        [Test]
        public void SerializedFields_TunableValue_HasTooltip()
        {
            // GIVEN
            IEnumerable<FieldInfo> fields = SerializedFields();

            // WHEN
            string[] offenders = fields
                .Where(field => _tunableTypes.Contains(field.FieldType))
                .Where(field => !field.IsDefined(typeof(TooltipAttribute), false))
                .Select(ProjectAssemblies.Describe)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Add a [Tooltip] that states the unit and a sensible range to every number or flag a designer tunes "
                    + "in the Inspector."
            );
        }

        [Test]
        public void ScriptableObjects_PublicState_IsReadOnly()
        {
            // GIVEN
            IEnumerable<Type> scriptableObjects = ProjectAssemblies.RuntimeTypes.Where(type =>
                typeof(ScriptableObject).IsAssignableFrom(type)
            );

            // WHEN
            string[] writableMembers = scriptableObjects
                .SelectMany(type =>
                    type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                        .Where(field => !field.IsInitOnly)
                        .Cast<MemberInfo>()
                        .Concat(
                            type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                                .Where(property => property.SetMethod != null && property.SetMethod.IsPublic)
                                .Where(property => !IsInitOnly(property.SetMethod))
                        )
                )
                .Select(ProjectAssemblies.Describe)
                .ToArray();

            // THEN
            Assert.That(
                writableMembers,
                Is.Empty,
                "ScriptableObjects hold shared configuration that does not change at runtime. Use "
                    + "[SerializeField] private fields with read-only properties, and keep runtime state in the object "
                    + "that owns it."
            );
        }

        [Test]
        public void ScriptableObjects_RuntimeState_IsNotDeclared()
        {
            // GIVEN
            IEnumerable<Type> scriptableObjects = ProjectAssemblies.RuntimeTypes.Where(type =>
                typeof(ScriptableObject).IsAssignableFrom(type)
            );

            // WHEN
            string[] stateFields = scriptableObjects
                .SelectMany(type => type.GetFields(ProjectAssemblies.DeclaredMembers))
                .Where(field => !field.IsStatic && !field.IsInitOnly && !field.IsLiteral && !IsSerializedByUnity(field))
                .Select(ProjectAssemblies.Describe)
                .ToArray();

            // THEN
            Assert.That(
                stateFields,
                Is.Empty,
                "A ScriptableObject is shared configuration: every user sees a change, and in the Editor it survives "
                    + "Play Mode. Keep runtime state (non-serialized, writable fields and auto-properties) in the object "
                    + "that owns it. See .claude/rules/unity-architecture.md Rule 9."
            );
        }

        private static IEnumerable<FieldInfo> SerializedFields()
        {
            return ProjectAssemblies
                .RuntimeTypes.Where(type =>
                    typeof(UnityEngine.Object).IsAssignableFrom(type)
                    || type.IsDefined(typeof(SerializableAttribute), false)
                )
                .SelectMany(type => type.GetFields(ProjectAssemblies.DeclaredMembers))
                .Where(ProjectAssemblies.IsWrittenInSource)
                .Where(IsSerializedByUnity);
        }

        private static bool IsSerializedByUnity(FieldInfo field)
        {
            return !field.IsStatic
                && !field.IsInitOnly
                && !field.IsDefined(typeof(NonSerializedAttribute), false)
                && (
                    field.IsPublic
                    || field.IsDefined(typeof(SerializeField), false)
                    || field.IsDefined(typeof(SerializeReference), false)
                );
        }

        // Unity serializes arrays and List<T> as collections; any other generic is a single value of that type.
        private static Type ElementType(Type type)
        {
            if (type.IsArray)
            {
                return type.GetElementType();
            }

            return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)
                ? type.GetGenericArguments()[0]
                : type;
        }

        private static bool IsInitOnly(MethodInfo setter)
        {
            return setter
                .ReturnParameter.GetRequiredCustomModifiers()
                .Any(modifier => modifier.FullName == "System.Runtime.CompilerServices.IsExternalInit");
        }
    }
}
