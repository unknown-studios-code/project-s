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
                        .Where(method =>
                            !ProjectAssemblies.IsInterfaceImplementation(type, method)
                            && !ProjectAssemblies.IsEngineCallback(type, method)
                        )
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
    }
}
