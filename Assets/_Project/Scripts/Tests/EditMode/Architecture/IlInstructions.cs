using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace ProjectS.Tests.EditMode.Architecture
{
    // Reads compiled method bodies, so architecture tests can check what code calls, loads and subscribes, not
    // only what it declares.
    internal static class IlInstructions
    {
        private static readonly Dictionary<short, OpCode> _opCodes = typeof(OpCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (OpCode)field.GetValue(null))
            .ToDictionary(opCode => opCode.Value);

        // Operand sizes other than the 4-byte default. A table, not a switch: OperandType has an obsolete member that
        // a switch handling every member would have to name.
        private static readonly Dictionary<OperandType, int> _operandSizes = new()
        {
            [OperandType.InlineNone] = 0,
            [OperandType.ShortInlineBrTarget] = 1,
            [OperandType.ShortInlineI] = 1,
            [OperandType.ShortInlineVar] = 1,
            [OperandType.InlineVar] = 2,
            [OperandType.InlineI8] = 8,
            [OperandType.InlineR] = 8,
        };

        /// <summary>Gets every method and constructor a type declares, the bodies the IL checks read.</summary>
        internal static IEnumerable<MethodBase> DeclaredBodies(Type type)
        {
            return type.GetMethods(ProjectAssemblies.DeclaredMembers)
                .Cast<MethodBase>()
                .Concat(type.GetConstructors(ProjectAssemblies.DeclaredMembers));
        }

        /// <summary>Reads a method body as instructions, with method and field operands resolved.</summary>
        internal static IEnumerable<(OpCode opCode, MemberInfo operand)> Read(MethodBase method)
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

                MemberInfo operand = null;
                if (opCode.OperandType == OperandType.InlineMethod)
                {
                    operand = Resolve(method, BitConverter.ToInt32(il, position), ResolveMethod);
                }
                else if (opCode.OperandType == OperandType.InlineField)
                {
                    operand = Resolve(method, BitConverter.ToInt32(il, position), ResolveField);
                }

                yield return (opCode, operand);
                position += OperandSize(opCode.OperandType, il, position);
            }
        }

        /// <summary>Gets the methods a body calls or takes the address of (ldftn).</summary>
        internal static IEnumerable<MethodBase> CalledMethods(MethodBase method)
        {
            return Read(method).Select(instruction => instruction.operand).OfType<MethodBase>();
        }

        private static MemberInfo Resolve(
            MethodBase method,
            int token,
            Func<Module, int, (Type[] typeArguments, Type[] methodArguments), MemberInfo> resolve
        )
        {
            try
            {
                Type[] typeArguments = method.DeclaringType is { IsGenericType: true } declaring
                    ? declaring.GetGenericArguments()
                    : null;
                Type[] methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
                return resolve(method.Module, token, (typeArguments, methodArguments));
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static MemberInfo ResolveMethod(
            Module module,
            int token,
            (Type[] typeArguments, Type[] methodArguments) context
        )
        {
            return module.ResolveMethod(token, context.typeArguments, context.methodArguments);
        }

        private static MemberInfo ResolveField(
            Module module,
            int token,
            (Type[] typeArguments, Type[] methodArguments) context
        )
        {
            return module.ResolveField(token, context.typeArguments, context.methodArguments);
        }

        private static int OperandSize(OperandType operandType, byte[] il, int position)
        {
            if (operandType == OperandType.InlineSwitch)
            {
                return 4 + (4 * BitConverter.ToInt32(il, position));
            }

            return _operandSizes.TryGetValue(operandType, out int size) ? size : 4;
        }
    }
}
