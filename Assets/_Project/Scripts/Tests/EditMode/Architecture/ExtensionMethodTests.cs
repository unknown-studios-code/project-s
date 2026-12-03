using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class ExtensionMethodTests
    {
        private const string Suffix = "Extensions";

        [Test]
        public void ExtensionClasses_Name_IsExtendedTypePlusExtensions()
        {
            // GIVEN
            IEnumerable<Type> extensionClasses = ProjectAssemblies.RuntimeAndEditorTypes.Where(type =>
                type.IsDefined(typeof(ExtensionAttribute), false)
            );

            // WHEN
            string[] offenders = extensionClasses
                .SelectMany(type =>
                    ExtendedTypeNames(type).Where(name => type.Name != name + Suffix).Select(name => (type, name))
                )
                .Select(pair => $"{pair.type.FullName} extends {pair.name}; expected {pair.name}{Suffix}")
                .Distinct()
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Put extension methods in a static class named <ExtendedType>Extensions, one class per extended type "
                    + "(TransformExtensions, Vector3Extensions)."
            );
        }

        private static IEnumerable<string> ExtendedTypeNames(Type type)
        {
            return type.GetMethods(ProjectAssemblies.DeclaredMembers)
                .Where(method => method.IsDefined(typeof(ExtensionAttribute), false))
                .Select(method => method.GetParameters()[0].ParameterType)
                .Where(extended => !extended.IsGenericParameter)
                .Select(extended => extended.IsByRef ? extended.GetElementType() : extended)
                .Select(extended => extended.Name.Split('`')[0])
                .Distinct();
        }
    }
}
