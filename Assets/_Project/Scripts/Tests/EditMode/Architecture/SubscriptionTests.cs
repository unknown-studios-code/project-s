using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class SubscriptionTests
    {
        private static readonly Dictionary<short, OpCode> _opCodes = typeof(OpCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (OpCode)field.GetValue(null))
            .ToDictionary(opCode => opCode.Value);

        private static readonly (string add, string remove)[] _methodPairs =
        {
            ("RegisterCallback", "UnregisterCallback"),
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
                    + "RemoveListener for AddListener. Components subscribe in OnEnable and unsubscribe in OnDisable; "
                    + "plain C# types unsubscribe in Dispose."
            );
        }

        private static IEnumerable<string> UnpairedSubscriptions(Type type)
        {
            var subscribed = new HashSet<string>();
            var unsubscribed = new HashSet<string>();

            foreach (
                MethodBase called in type.GetMethods(ProjectAssemblies.DeclaredMembers)
                    .Cast<MethodBase>()
                    .Concat(type.GetConstructors(ProjectAssemblies.DeclaredMembers))
                    .SelectMany(CalledMethods)
            )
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

        private static IEnumerable<MethodBase> CalledMethods(MethodBase method)
        {
            byte[] il = method.GetMethodBody()?.GetILAsByteArray();
            if (il == null)
            {
                yield break;
            }

            int position = 0;
            while (position < il.Length)
            {
                short value = il[position] == 0xFE ? (short)(0xFE00 | il[position + 1]) : il[position];
                position += il[position] == 0xFE ? 2 : 1;

                if (!_opCodes.TryGetValue(value, out OpCode opCode))
                {
                    yield break;
                }

                if (opCode.OperandType == OperandType.InlineMethod)
                {
                    MethodBase called = Resolve(method, BitConverter.ToInt32(il, position));
                    if (called != null)
                    {
                        yield return called;
                    }
                }

                position += OperandSize(opCode.OperandType, il, position);
            }
        }

        private static MethodBase Resolve(MethodBase method, int token)
        {
            try
            {
                Type[] typeArguments = method.DeclaringType is { IsGenericType: true } declaring
                    ? declaring.GetGenericArguments()
                    : null;
                Type[] methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
                return method.Module.ResolveMethod(token, typeArguments, methodArguments);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static int OperandSize(OperandType operandType, byte[] il, int position)
        {
            return operandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(il, position)),
                _ => 4,
            };
        }
    }
}
