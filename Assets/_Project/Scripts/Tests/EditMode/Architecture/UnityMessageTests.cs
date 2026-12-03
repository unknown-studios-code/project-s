using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class UnityMessageTests
    {
        private static readonly HashSet<string> _messageNames = new()
        {
            "Awake",
            "OnEnable",
            "Start",
            "FixedUpdate",
            "Update",
            "LateUpdate",
            "OnDisable",
            "OnDestroy",
            "OnValidate",
            "Reset",
            "OnGUI",
            "OnApplicationFocus",
            "OnApplicationPause",
            "OnApplicationQuit",
            "OnBecameVisible",
            "OnBecameInvisible",
            "OnDrawGizmos",
            "OnDrawGizmosSelected",
            "OnTriggerEnter",
            "OnTriggerStay",
            "OnTriggerExit",
            "OnCollisionEnter",
            "OnCollisionStay",
            "OnCollisionExit",
        };

        [Test]
        public void UnityMessages_Access_IsPrivate()
        {
            // GIVEN
            IEnumerable<Type> unityObjects = ProjectAssemblies.RuntimeTypes.Where(type =>
                typeof(UnityEngine.Object).IsAssignableFrom(type)
            );

            // WHEN
            string[] offenders = unityObjects
                .SelectMany(type => type.GetMethods(ProjectAssemblies.DeclaredMembers))
                .Where(method => _messageNames.Contains(method.Name) && !method.IsStatic)
                .Where(method => ProjectAssemblies.IsWrittenInSource(method) && !method.IsPrivate)
                .Where(method => !IsFishNetAwake(method))
                .Select(ProjectAssemblies.Describe)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Declare Unity messages (Awake, Update, OnEnable...) private. When a subclass must extend one, call a "
                    + "protected virtual method from the private message."
            );
        }

        // FishNet's code generator makes Awake public virtual on every NetworkBehaviour, written or not, to run its own
        // initialization.
        private static bool IsFishNetAwake(MethodInfo method)
        {
            return method.Name == "Awake"
                && ProjectAssemblies.InheritsFrom(method.DeclaringType, ProjectAssemblies.FishNetNetworkBehaviour);
        }
    }
}
