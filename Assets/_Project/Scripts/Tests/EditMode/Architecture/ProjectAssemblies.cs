using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace ProjectS.Tests.EditMode.Architecture
{
    internal static class ProjectAssemblies
    {
        internal const string Simulation = "ProjectS.Simulation";
        internal const string Shared = "ProjectS.Shared";
        internal const string Client = "ProjectS.Client";
        internal const string Server = "ProjectS.Server";
        internal const string Editor = "ProjectS.Editor";
        internal const string Tests = "ProjectS.Tests";

        internal const string FishNetNetworkBehaviour = "FishNet.Object.NetworkBehaviour";
        internal const string FishNetBroadcast = "FishNet.Broadcast.IBroadcast";

#pragma warning disable RS0030 // BindingFlags.NonPublic is banned in tests that exercise behavior, not in these
        internal const BindingFlags DeclaredMembers =
            BindingFlags.Instance
            | BindingFlags.Static
            | BindingFlags.Public
            | BindingFlags.NonPublic
            | BindingFlags.DeclaredOnly;
#pragma warning restore RS0030

        private static readonly string[] _runtimeLayers = { Simulation, Shared, Client, Server };

        internal static IEnumerable<Type> RuntimeTypes => TypesOf(IsRuntime);

        internal static IEnumerable<Type> TestTypes => TypesOf(name => IsInLayer(name, Tests));

        internal static IEnumerable<Type> RuntimeAndEditorTypes =>
            TypesOf(name => IsRuntime(name) || IsInLayer(name, Editor));

        internal static bool IsInLayer(string assemblyName, string layer)
        {
            return assemblyName == layer || assemblyName.StartsWith(layer + ".", StringComparison.Ordinal);
        }

        internal static bool IsRuntime(string assemblyName)
        {
            return _runtimeLayers.Any(layer => IsInLayer(assemblyName, layer));
        }

        internal static string Describe(MemberInfo member)
        {
            return $"{member.DeclaringType?.FullName}.{member.Name}";
        }

        internal static bool IsWrittenInSource(MemberInfo member)
        {
            if (IsCompilerGenerated(member) || IsExplicitInterfaceImplementation(member))
            {
                return false;
            }

            MethodInfo method = member switch
            {
                MethodInfo methodInfo => methodInfo,
                PropertyInfo property => property.GetMethod ?? property.SetMethod,
                _ => null,
            };

            if (method == null)
            {
                return true;
            }

            return !(member is MethodInfo && IsAccessor(method)) && !IsOverride(method);
        }

        internal static bool InheritsFrom(Type type, string baseTypeFullName)
        {
            for (Type current = type?.BaseType; current != null; current = current.BaseType)
            {
                if (current.FullName == baseTypeFullName)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsCompilerGenerated(MemberInfo member)
        {
            return member.IsDefined(typeof(CompilerGeneratedAttribute), false) || member.Name.Contains('<');
        }

        private static bool IsExplicitInterfaceImplementation(MemberInfo member)
        {
            return member.Name.Contains('.');
        }

        private static bool IsAccessor(MethodInfo method)
        {
            return method.IsSpecialName;
        }

        private static bool IsOverride(MethodInfo method)
        {
            return method.GetBaseDefinition().DeclaringType != method.DeclaringType;
        }

        private static IEnumerable<Type> TypesOf(Func<string, bool> isIncluded)
        {
            return AppDomain
                .CurrentDomain.GetAssemblies()
                .Where(assembly => isIncluded(assembly.GetName().Name))
                .SelectMany(LoadableTypes)
                .Where(type => !type.IsDefined(typeof(CompilerGeneratedAttribute), false));
        }

        private static IEnumerable<Type> LoadableTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                return exception.Types.Where(type => type != null);
            }
        }
    }
}
