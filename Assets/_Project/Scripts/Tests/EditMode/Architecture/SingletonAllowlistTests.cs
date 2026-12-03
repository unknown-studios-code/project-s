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

        private static readonly string[] _allowlist = Array.Empty<string>();

        [Test]
        public void RuntimeClasses_GlobalInstance_OnlyOnAllowlist()
        {
            // GIVEN
            IEnumerable<Type> classes = ProjectAssemblies.RuntimeTypes.Where(type => type.IsClass);

            // WHEN
            string[] singletons = classes
                .Where(IsSingleton)
                .Select(type => type.FullName)
                .Where(name => !_allowlist.Contains(name))
                .ToArray();

            // THEN
            Assert.That(
                singletons,
                Is.Empty,
                "Pass the instance in (serialized reference or constructor) instead of exposing a static one. "
                    + "If global access is truly needed, add the type to SingletonAllowlistTests._allowlist with a reason."
            );
        }

        private static bool IsSingleton(Type type)
        {
            MemberInfo[] staticMembers = type.GetMembers(ProjectAssemblies.DeclaredMembers)
                .Where(member => member is FieldInfo { IsStatic: true } || IsStaticProperty(member))
                .Where(ProjectAssemblies.IsWrittenInSource)
                .ToArray();

            bool hasInstanceName = staticMembers.Any(member => _instanceNames.Contains(member.Name));
            bool hasMutableSelfReference = staticMembers.Any(member =>
                IsMutable(member) && RefersToSelf(type, MemberType(member))
            );
            return hasInstanceName || hasMutableSelfReference;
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
