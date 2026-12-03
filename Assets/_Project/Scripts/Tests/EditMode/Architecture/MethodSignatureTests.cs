using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class MethodSignatureTests
    {
        private const int MaximumParameters = 3;

        [Test]
        public void RuntimeMethods_ParameterCount_IsAtMostThree()
        {
            // GIVEN
            IEnumerable<MethodInfo> methods = ProjectAssemblies
                .RuntimeAndEditorTypes.Where(type => !typeof(Delegate).IsAssignableFrom(type))
                .SelectMany(type =>
                    type.GetMethods(ProjectAssemblies.DeclaredMembers)
                        .Where(method => !IsInterfaceImplementation(type, method) && !IsUnityMessage(type, method))
                )
                .Where(ProjectAssemblies.IsWrittenInSource);

            // WHEN
            string[] offenders = methods
                .Where(method => method.GetParameters().Length > MaximumParameters)
                .Select(method => $"{ProjectAssemblies.Describe(method)} ({method.GetParameters().Length} parameters)")
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Use fewer arguments: group related values into a struct or class. "
                    + "Constructors and Unity messages (whose signature Unity fixes) are exempt."
            );
        }

        private static bool IsInterfaceImplementation(Type type, MethodInfo method)
        {
            if (type.IsInterface)
            {
                return false;
            }

            return type.GetInterfaces().Select(type.GetInterfaceMap).Any(map => map.TargetMethods.Contains(method));
        }

        private static bool IsUnityMessage(Type type, MethodInfo method)
        {
            bool isUnityCallbackType =
                typeof(UnityEngine.Object).IsAssignableFrom(type)
                || typeof(UnityEditor.AssetPostprocessor).IsAssignableFrom(type)
                || typeof(UnityEditor.AssetModificationProcessor).IsAssignableFrom(type);

            return isUnityCallbackType && !method.IsPublic && method.Name.StartsWith("On", StringComparison.Ordinal);
        }
    }
}
