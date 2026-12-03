using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class SimulationStateTests
    {
        [Test]
        public void SimulationTypes_StaticFields_AreConstOrReadOnly()
        {
            // GIVEN
            IEnumerable<Type> simulationTypes = ProjectAssemblies.RuntimeTypes.Where(type =>
                ProjectAssemblies.IsInLayer(type.Assembly.GetName().Name, ProjectAssemblies.Simulation)
            );

            // WHEN
            string[] offenders = simulationTypes
                .SelectMany(type => type.GetFields(ProjectAssemblies.DeclaredMembers))
                .Where(field => field.IsStatic && !field.IsLiteral && !field.IsInitOnly)
                .Select(ProjectAssemblies.Describe)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Simulation has no writable static fields or static auto-properties. Pass state in from the caller, "
                    + "or keep it in an instance the caller owns."
            );
        }
    }
}
