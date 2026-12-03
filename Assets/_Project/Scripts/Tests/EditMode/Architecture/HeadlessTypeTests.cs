using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class HeadlessTypeTests
    {
        private static readonly Type[] _presentationTypes =
        {
            typeof(Camera),
            typeof(AudioSource),
            typeof(AudioListener),
        };

        private static readonly string[] _presentationNamespaces = { "UnityEngine.UI", "UnityEngine.UIElements" };

        [TestCase(ProjectAssemblies.Shared)]
        [TestCase(ProjectAssemblies.Server)]
        public void LayerMembers_DeclaredTypes_ExcludePresentation(string layer)
        {
            // GIVEN
            IEnumerable<Type> types = ProjectAssemblies.RuntimeTypes.Where(type =>
                ProjectAssemblies.IsInLayer(type.Assembly.GetName().Name, layer)
            );

            // WHEN
            string[] offenders = types
                .SelectMany(DeclaredTypes)
                .Where(declared => IsPresentation(declared.type))
                .Select(declared => $"{declared.member} uses {declared.type.FullName}")
                .Distinct()
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "The dedicated server has no UI, camera or audio. Move members that need them to ProjectS.Client."
            );
        }

        private static IEnumerable<(string member, Type type)> DeclaredTypes(Type owner)
        {
            foreach (FieldInfo field in owner.GetFields(ProjectAssemblies.DeclaredMembers))
            {
                yield return (ProjectAssemblies.Describe(field), field.FieldType);
            }

            foreach (PropertyInfo property in owner.GetProperties(ProjectAssemblies.DeclaredMembers))
            {
                yield return (ProjectAssemblies.Describe(property), property.PropertyType);
            }

            foreach (MethodInfo method in owner.GetMethods(ProjectAssemblies.DeclaredMembers))
            {
                yield return (ProjectAssemblies.Describe(method), method.ReturnType);

                foreach (ParameterInfo parameter in method.GetParameters())
                {
                    yield return (ProjectAssemblies.Describe(method), parameter.ParameterType);
                }
            }
        }

        private static bool IsPresentation(Type type)
        {
            if (type.HasElementType)
            {
                return IsPresentation(type.GetElementType());
            }

            if (type.IsGenericType && type.GetGenericArguments().Any(IsPresentation))
            {
                return true;
            }

            return _presentationTypes.Any(presentation => presentation.IsAssignableFrom(type))
                || _presentationNamespaces.Any(name =>
                    type.Namespace == name
                    || (type.Namespace ?? string.Empty).StartsWith(name + ".", StringComparison.Ordinal)
                );
        }
    }
}
