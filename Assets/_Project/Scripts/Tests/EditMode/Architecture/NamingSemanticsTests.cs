using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class NamingSemanticsTests
    {
        private static readonly Regex _booleanName = new("^(?i:is|has|can|should|was|will|did|does|are)[A-Z0-9]");

        private static readonly Regex _booleanMethodName = new(
            "^(Is|Has|Can|Should|Was|Will|Did|Does|Are|Try)[A-Z0-9]"
        );

        private static readonly string[] _booleanVerbs = { "Equals", "Contains", "Matches", "Overlaps", "Intersects" };

        private static readonly string[] _singularEndings = { "ss", "us", "is" };

        private static readonly Regex _lastWord = new("[A-Z][a-z0-9]*$");

        private static readonly string[] _irregularParticiples =
        {
            "Begun",
            "Broken",
            "Built",
            "Chosen",
            "Dealt",
            "Done",
            "Drawn",
            "Found",
            "Given",
            "Hit",
            "Held",
            "Kept",
            "Left",
            "Lost",
            "Made",
            "Paid",
            "Read",
            "Reset",
            "Sent",
            "Set",
            "Shown",
            "Sold",
            "Spent",
            "Split",
            "Taken",
            "Thrown",
            "Won",
        };

        [Test]
        public void BooleanMembers_Name_AsksAQuestion()
        {
            // GIVEN
            IEnumerable<MemberInfo> booleans = ProjectAssemblies
                .RuntimeAndEditorTypes.SelectMany(type => type.GetMembers(ProjectAssemblies.DeclaredMembers))
                .Where(member =>
                    (member is FieldInfo { FieldType: var fieldType } && fieldType == typeof(bool))
                    || (member is PropertyInfo { PropertyType: var propertyType } && propertyType == typeof(bool))
                )
                .Where(ProjectAssemblies.IsWrittenInSource);

            // WHEN
            string[] offenders = booleans
                .Where(member => !_booleanName.IsMatch(member.Name.TrimStart('_')))
                .Select(ProjectAssemblies.Describe)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Name booleans as a question: IsDead, HasTarget, CanDodge, ShouldRespawn (_isDead for private fields)."
            );
        }

        [Test]
        public void BooleanMethodsAndParameters_Name_AsksAQuestion()
        {
            // GIVEN
            MethodInfo[] methods = ProjectAssemblies
                .RuntimeAndEditorTypes.Where(type => !typeof(Delegate).IsAssignableFrom(type))
                .SelectMany(type =>
                    type.GetMethods(ProjectAssemblies.DeclaredMembers)
                        .Where(method =>
                            !ProjectAssemblies.IsInterfaceImplementation(type, method)
                            && !ProjectAssemblies.IsEngineCallback(type, method)
                        )
                )
                .Where(ProjectAssemblies.IsWrittenInSource)
                .ToArray();

            // WHEN
            IEnumerable<string> methodOffenders = methods
                .Where(method => method.ReturnType == typeof(bool))
                .Where(method => !_booleanMethodName.IsMatch(method.Name) && !_booleanVerbs.Contains(method.Name))
                .Select(ProjectAssemblies.Describe);
            IEnumerable<string> parameterOffenders = methods.SelectMany(method =>
                method
                    .GetParameters()
                    .Where(parameter =>
                        parameter.ParameterType == typeof(bool) && !_booleanName.IsMatch(parameter.Name)
                    )
                    .Select(parameter => $"{ProjectAssemblies.Describe(method)}({parameter.Name})")
            );
            string[] offenders = methodOffenders.Concat(parameterOffenders).ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "A method that returns bool and a bool parameter ask a question: IsInRange, CanDodge, TryGetTarget, "
                    + "isCritical. Equals, Contains, Matches, Overlaps and Intersects read as questions already."
            );
        }

        [Test]
        public void FlagsEnums_Declaration_PluralWithNoneAsZero()
        {
            // GIVEN
            IEnumerable<Type> flagsEnums = ProjectAssemblies.RuntimeAndEditorTypes.Where(type =>
                type.IsEnum && type.IsDefined(typeof(FlagsAttribute), false)
            );

            // WHEN
            string[] offenders = flagsEnums
                .Where(type => !type.Name.EndsWith('s') || !HasNoneAsZero(type))
                .Select(type => type.FullName)
                .ToArray();

            // THEN
            Assert.That(offenders, Is.Empty, "A [Flags] enum has a plural name (AttackModes) and a None = 0 member.");
        }

        [Test]
        public void Enums_Name_IsSingularUnlessFlags()
        {
            // GIVEN
            IEnumerable<Type> plainEnums = ProjectAssemblies.RuntimeAndEditorTypes.Where(type =>
                type.IsEnum && !type.IsDefined(typeof(FlagsAttribute), false)
            );

            // WHEN
            string[] offenders = plainEnums
                .Where(type => LooksPlural(type.Name))
                .Select(type => type.FullName)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Name an enum in the singular (AttackMode); only a [Flags] enum is plural (AttackModes)."
            );
        }

        [Test]
        public void FlagsEnums_Values_ArePowersOfTwoOrCombinations()
        {
            // GIVEN
            IEnumerable<Type> flagsEnums = ProjectAssemblies.RuntimeAndEditorTypes.Where(type =>
                type.IsEnum && type.IsDefined(typeof(FlagsAttribute), false)
            );

            // WHEN
            string[] offenders = flagsEnums
                .SelectMany(type => InvalidFlagValues(type).Select(name => $"{type.FullName}.{name}"))
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Give each [Flags] member a power of two (1 << n), or define it as a combination of other members "
                    + "(MeleeAndSpecial = Melee | Special)."
            );
        }

        [Test]
        public void Events_Declaration_UseActionAndAParticiple()
        {
            // GIVEN
            IEnumerable<EventInfo> events = ProjectAssemblies.RuntimeAndEditorTypes.SelectMany(type =>
                type.GetEvents(ProjectAssemblies.DeclaredMembers)
            );

            // WHEN
            string[] offenders = events
                .Where(declaration =>
                    !IsActionWithOnePayload(declaration.EventHandlerType) || !IsParticiple(declaration.Name)
                )
                .Select(ProjectAssemblies.Describe)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Declare events as event Action or event Action<T>, named as a verb phrase ending in a "
                    + "participle: OpeningDoor before, DoorOpened after. Pass several values as one "
                    + "readonly struct. Add an irregular participle to _irregularParticiples if the name is correct."
            );
        }

        [Test]
        public void EventPayloads_StructType_IsReadOnly()
        {
            // GIVEN
            IEnumerable<Type> payloads = ProjectAssemblies
                .RuntimeAndEditorTypes.SelectMany(type => type.GetEvents(ProjectAssemblies.DeclaredMembers))
                .Select(declaration => declaration.EventHandlerType)
                .Where(handler => handler.IsGenericType && handler.GetGenericTypeDefinition() == typeof(Action<>))
                .Select(handler => handler.GetGenericArguments()[0])
                .Where(payload => payload.IsValueType && !payload.IsPrimitive && !payload.IsEnum)
                .Distinct();

            // WHEN
            string[] offenders = payloads
                .Where(payload => !IsReadOnlyStruct(payload))
                .Select(payload => payload.FullName)
                .ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Declare event payload structs as readonly struct, so subscribers cannot change what others receive."
            );
        }

        private static IEnumerable<string> InvalidFlagValues(Type enumType)
        {
            (string Name, ulong Value)[] members = Enum.GetNames(enumType)
                .Select(name => (name, Convert.ToUInt64(Enum.Parse(enumType, name))))
                .ToArray();
            ulong singleBits = members
                .Where(member => member.Value != 0 && (member.Value & (member.Value - 1)) == 0)
                .Aggregate(0UL, (mask, member) => mask | member.Value);

            return members.Where(member => (member.Value & ~singleBits) != 0).Select(member => member.Name);
        }

        private static bool HasNoneAsZero(Type enumType)
        {
            return Enum.GetNames(enumType).Contains("None") && Convert.ToInt64(Enum.Parse(enumType, "None")) == 0;
        }

        private static bool LooksPlural(string typeName)
        {
            return typeName.EndsWith('s')
                && !_singularEndings.Any(ending => typeName.EndsWith(ending, StringComparison.Ordinal));
        }

        private static bool IsActionWithOnePayload(Type handlerType)
        {
            return handlerType == typeof(Action)
                || (handlerType.IsGenericType && handlerType.GetGenericTypeDefinition() == typeof(Action<>));
        }

        private static bool IsParticiple(string eventName)
        {
            string lastWord = _lastWord.Match(eventName).Value;
            return lastWord.EndsWith("ed", StringComparison.Ordinal)
                || lastWord.EndsWith("ing", StringComparison.Ordinal)
                || _irregularParticiples.Contains(lastWord);
        }

        private static bool IsReadOnlyStruct(Type type)
        {
            return type.GetCustomAttributes(false)
                .Any(attribute =>
                    attribute.GetType().FullName == "System.Runtime.CompilerServices.IsReadOnlyAttribute"
                );
        }
    }
}
