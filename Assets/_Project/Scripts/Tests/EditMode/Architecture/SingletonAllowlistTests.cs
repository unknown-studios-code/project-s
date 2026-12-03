using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class SingletonAllowlistTests
    {
        private static readonly string[] _instanceNames = { "Instance", "Current", "Singleton" };

        // Each entry is a type's full name and the reason it needs global access, so the reason lives with the
        // exception instead of in a pull request.
        private static readonly (string type, string reason)[] _allowlist = Array.Empty<(string, string)>();

        [Test]
        public void RuntimeClasses_GlobalInstance_OnlyOnAllowlist()
        {
            // GIVEN
            IEnumerable<Type> classes = ProjectAssemblies.RuntimeTypes.Where(type => type.IsClass);

            // WHEN
            string[] singletons = classes
                .Where(IsSingleton)
                .Select(type => type.FullName)
                .Where(name => !_allowlist.Any(entry => entry.type == name))
                .ToArray();

            // THEN
            Assert.That(
                singletons,
                Is.Empty,
                "Pass the instance in (serialized reference or constructor) instead of exposing a static one, "
                    + "readonly or not. An immutable type may keep static sentinels (static readonly Item None). "
                    + "If global access is truly needed, add (type, reason) to SingletonAllowlistTests._allowlist."
            );
        }

        private static bool IsSingleton(Type type)
        {
            MemberInfo[] staticMembers = type.GetMembers(ProjectAssemblies.DeclaredMembers)
                .Where(member => member is FieldInfo { IsStatic: true } || IsStaticProperty(member))
                .Where(ProjectAssemblies.IsWrittenInSource)
                .ToArray();

            bool hasInstanceName = staticMembers.Any(member => _instanceNames.Contains(member.Name));
            bool hasSharedSelfReference = staticMembers.Any(member =>
                RefersToSelf(type, MemberType(member)) && (IsMutable(member) || !IsImmutable(type))
            );
            return hasInstanceName || hasSharedSelfReference;
        }

        // A sentinel (static readonly Item None) is safe only when nobody can change it.
        private static bool IsImmutable(Type type)
        {
            for (Type current = type; current != null && current != typeof(object); current = current.BaseType)
            {
                if (
                    current
                        .GetFields(ProjectAssemblies.DeclaredMembers)
                        .Any(field =>
                            !field.IsStatic
                            && (!field.IsInitOnly || ProjectAssemblies.IsMutableCollection(field.FieldType))
                        )
                )
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsStaticProperty(MemberInfo member)
        {
            return member is PropertyInfo property && (property.GetMethod ?? property.SetMethod).IsStatic;
        }

        private static bool IsMutable(MemberInfo member)
        {
            return member switch
            {
                FieldInfo field => !field.IsInitOnly && !field.IsLiteral,
                PropertyInfo property => property.SetMethod != null,
                _ => false,
            };
        }

        private static Type MemberType(MemberInfo member)
        {
            return member is FieldInfo field ? field.FieldType : ((PropertyInfo)member).PropertyType;
        }

        private static bool RefersToSelf(Type type, Type memberType)
        {
            return type.IsAssignableFrom(memberType)
                || (memberType.IsGenericParameter && memberType.DeclaringType == type)
                || (memberType.IsInterface && memberType.IsAssignableFrom(type));
        }
    }
}
