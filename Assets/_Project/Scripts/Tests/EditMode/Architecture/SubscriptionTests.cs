using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class SubscriptionTests
    {
        private static readonly (string add, string remove)[] _methodPairs =
        {
            ("RegisterCallback", "UnregisterCallback"),
            ("RegisterValueChangedCallback", "UnregisterValueChangedCallback"),
            ("AddListener", "RemoveListener"),
        };

        [Test]
        public void Subscriptions_EachSubscribe_HasUnsubscribeInSameType()
        {
            // GIVEN
            IEnumerable<Type> types = ProjectAssemblies.RuntimeAndEditorTypes;

            // WHEN
            string[] offenders = types
                .SelectMany(type =>
                    UnpairedSubscriptions(type).Select(subscription => $"{type.FullName}: {subscription}")
                )
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Undo each subscription in the same type: -= for an event, UnregisterCallback for RegisterCallback, "
                    + "UnregisterValueChangedCallback for RegisterValueChangedCallback, RemoveListener for "
                    + "AddListener. Components subscribe in OnEnable and unsubscribe in OnDisable; plain C# types "
                    + "unsubscribe in Dispose."
            );
        }

        private static IEnumerable<string> UnpairedSubscriptions(Type type)
        {
            var subscribed = new HashSet<string>();
            var unsubscribed = new HashSet<string>();

            foreach (MethodBase called in IlInstructions.DeclaredBodies(type).SelectMany(IlInstructions.CalledMethods))
            {
                string target = $"{called.DeclaringType?.Name}.";

                if (called.IsSpecialName && called.Name.StartsWith("add_", StringComparison.Ordinal))
                {
                    subscribed.Add(target + called.Name["add_".Length..]);
                }
                else if (called.IsSpecialName && called.Name.StartsWith("remove_", StringComparison.Ordinal))
                {
                    unsubscribed.Add(target + called.Name["remove_".Length..]);
                }

                foreach ((string add, string remove) in _methodPairs)
                {
                    if (called.Name == add)
                    {
                        subscribed.Add(target + CallbackKey(add, called));
                    }
                    else if (called.Name == remove)
                    {
                        unsubscribed.Add(target + CallbackKey(add, called));
                    }
                }
            }

            return subscribed.Except(unsubscribed);
        }

        private static string CallbackKey(string add, MethodBase called)
        {
            return called.IsGenericMethod
                ? $"{add}<{string.Join(",", called.GetGenericArguments().Select(argument => argument.Name))}>"
                : add;
        }
    }
}
