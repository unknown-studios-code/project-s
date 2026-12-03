using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class NetworkedTypeTests
    {
        private const string FishNetNamespace = "FishNet";
        private const string SyncTypeNamespace = "FishNet.Object.Synchronizing";

        private static readonly string[] _frameMessages = { "Update", "FixedUpdate", "LateUpdate" };

        private static readonly string[] _rpcAttributes =
        {
            "ServerRpcAttribute",
            "ObserversRpcAttribute",
            "TargetRpcAttribute",
        };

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

        [TestCase(ProjectAssemblies.Shared)]
        [TestCase(ProjectAssemblies.Server)]
        public void HeadlessLayerTypes_FrameMessages_AreNotDeclared(string layer)
        {
            // GIVEN
            IEnumerable<MethodInfo> methods = ProjectAssemblies
                .RuntimeTypes.Where(type => ProjectAssemblies.IsInLayer(type.Assembly.GetName().Name, layer))
                .SelectMany(type => type.GetMethods(ProjectAssemblies.DeclaredMembers));

            // WHEN
            string[] offenders = methods
                .Where(method => ProjectAssemblies.IsUnityMessage(method) && _frameMessages.Contains(method.Name))
                .Select(ProjectAssemblies.Describe)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Advance authoritative gameplay in TimeManager.OnTick, not in Update: the tick is the same on every "
                    + "machine and frame time is not (unity-netcode Rule 4)."
            );
        }

        [Test]
        public void NetworkedMembers_ReplicatedTypes_AreNotUnityObjects()
        {
            // GIVEN
            IEnumerable<Type> networkedTypes = ProjectAssemblies.RuntimeTypes.Where(IsNetworked);

            // WHEN
            string[] offenders = networkedTypes.SelectMany(ReplicatedUnityObjects).ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Replicate IDs and compact values, never Unity objects: send the entity's ID and look it up on the "
                    + "other side (unity-netcode Rule 6)."
            );
        }

        private static bool IsNetworked(Type type)
        {
            return ProjectAssemblies.InheritsFrom(type, ProjectAssemblies.FishNetNetworkBehaviour) || IsBroadcast(type);
        }

        private static bool IsBroadcast(Type type)
        {
            return type.GetInterfaces().Any(contract => contract.FullName == ProjectAssemblies.FishNetBroadcast);
        }

        private static IEnumerable<string> ReplicatedUnityObjects(Type type)
        {
            FieldInfo[] fields = type.GetFields(ProjectAssemblies.DeclaredMembers)
                .Where(field => !field.IsStatic)
                .ToArray();

            IEnumerable<(string member, Type replicated)> syncTypes = fields
                .Where(field => field.FieldType.IsGenericType && field.FieldType.Namespace == SyncTypeNamespace)
                .SelectMany(field => field.FieldType.GetGenericArguments().Select(argument => (field.Name, argument)));

            IEnumerable<(string member, Type replicated)> broadcastFields = IsBroadcast(type)
                ? fields.Select(field => (field.Name, field.FieldType))
                : Enumerable.Empty<(string, Type)>();

            IEnumerable<(string member, Type replicated)> rpcParameters = type.GetMethods(
                    ProjectAssemblies.DeclaredMembers
                )
                .Where(IsRpc)
                .SelectMany(method =>
                    method.GetParameters().Select(parameter => (method.Name, parameter.ParameterType))
                );

            return syncTypes
                .Concat(broadcastFields)
                .Concat(rpcParameters)
                .Where(entry => IsUnityObject(entry.replicated))
                .Select(entry => $"{type.FullName}.{entry.member} ({entry.replicated.Name})");
        }

        private static bool IsRpc(MethodInfo method)
        {
            return method
                .GetCustomAttributes(false)
                .Select(attribute => attribute.GetType())
                .Any(attribute =>
                    _rpcAttributes.Contains(attribute.Name)
                    && (attribute.Namespace ?? string.Empty).StartsWith(FishNetNamespace, StringComparison.Ordinal)
                );
        }

        private static bool IsUnityObject(Type type)
        {
            Type element = type.IsArray ? type.GetElementType() : type;
            return typeof(UnityEngine.Object).IsAssignableFrom(element)
                || (element.IsGenericType && element.GetGenericArguments().Any(IsUnityObject));
        }
    }
}
