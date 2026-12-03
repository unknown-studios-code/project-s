using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class NetworkedTypeTests
    {
        [Test]
        public void NetworkedTypes_Assembly_IsShared()
        {
            // GIVEN
            IEnumerable<Type> networkedTypes = ProjectAssemblies.RuntimeTypes.Where(IsNetworked);

            // WHEN
            string[] offenders = networkedTypes
                .Where(type => !ProjectAssemblies.IsInLayer(type.Assembly.GetName().Name, ProjectAssemblies.Shared))
                .Select(type => $"{type.FullName} ({type.Assembly.GetName().Name})")
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Move NetworkBehaviours and broadcasts to ProjectS.Shared. Server-side handling goes behind an "
                    + "interface declared in Shared and implemented in Server; client feedback goes through events "
                    + "that Client subscribes to."
            );
        }

        private static bool IsNetworked(Type type)
        {
            return ProjectAssemblies.InheritsFrom(type, ProjectAssemblies.FishNetNetworkBehaviour)
                || type.GetInterfaces().Any(contract => contract.FullName == ProjectAssemblies.FishNetBroadcast);
        }
    }
}
