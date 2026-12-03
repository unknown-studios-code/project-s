using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Architecture
{
    public class EventConventionTests
    {
        private const string RaisePrefix = "Raise";
        private const string HandlerPrefix = "On";

        [Test]
        public void Events_Invoke_OnlyInsideRaiseMethod()
        {
            // GIVEN
            IEnumerable<Type> types = ProjectAssemblies.RuntimeAndEditorTypes;

            // WHEN
            string[] offenders = types.SelectMany(InvokesOutsideRaise).ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Raise an event only through private void Raise<Event>() (protected when a subclass raises it), so "
                    + "every raise has one place that builds the payload (unity-code-style Rule 3)."
            );
        }

        [Test]
        public void EventHandlers_Name_IsOnSubjectEvent()
        {
            // GIVEN
            IEnumerable<Type> types = ProjectAssemblies.RuntimeAndEditorTypes;

            // WHEN
            string[] offenders = types.SelectMany(MisnamedHandlers).ToArray();

            // THEN
            Assert.That(
                offenders,
                Is.Empty,
                "Name each event handler On + subject + event (OnDoorOpened for door.Opened), so it says what it "
                    + "reacts to and is not taken for a Unity message (unity-code-style Rule 3)."
            );
        }

        // A field-like event's backing field has the event's name; reading it outside the accessors means raising
        // or inspecting the event.
        private static IEnumerable<string> InvokesOutsideRaise(Type type)
        {
            var events = type.GetEvents(ProjectAssemblies.DeclaredMembers)
                .Select(declared => declared.Name)
                .ToHashSet();
            if (events.Count == 0)
            {
                yield break;
            }

            foreach (MethodBase body in IlInstructions.DeclaredBodies(type).Where(body => !body.IsSpecialName))
            {
                foreach ((OpCode opCode, MemberInfo operand) in IlInstructions.Read(body))
                {
                    if (
                        opCode == OpCodes.Ldfld
                        && operand is FieldInfo field
                        && field.DeclaringType == type
                        && events.Contains(field.Name)
                        && body.Name != RaisePrefix + field.Name
                    )
                    {
                        yield return $"{type.FullName}.{body.Name} raises {field.Name}; move it into {RaisePrefix}{field.Name}()";
                    }
                }
            }
        }

        private static IEnumerable<string> MisnamedHandlers(Type type)
        {
            foreach (MethodBase body in IlInstructions.DeclaredBodies(type))
            {
                MethodBase handler = null;
                foreach ((OpCode opCode, MemberInfo operand) in IlInstructions.Read(body))
                {
                    if ((opCode == OpCodes.Ldftn || opCode == OpCodes.Ldvirtftn) && operand is MethodBase target)
                    {
                        handler = target;
                    }
                    else if (operand is MethodBase { IsSpecialName: true } called && IsEventAdd(called))
                    {
                        string eventName = TrimHandlerPrefix(called.Name["add_".Length..]);
                        if (handler != null && !IsGenerated(handler) && !IsHandlerName(handler.Name, eventName))
                        {
                            yield return $"{type.FullName}: {handler.Name} handles {called.DeclaringType?.Name}.{eventName}";
                        }

                        handler = null;
                    }
                }
            }
        }

        private static bool IsEventAdd(MethodBase method)
        {
            return method.Name.StartsWith("add_", StringComparison.Ordinal);
        }

        // Third-party events already named On... (FishNet's TimeManager.OnTick) are matched without that prefix.
        private static string TrimHandlerPrefix(string eventName)
        {
            return eventName.StartsWith(HandlerPrefix, StringComparison.Ordinal) && eventName.Length > 2
                ? eventName[HandlerPrefix.Length..]
                : eventName;
        }

        private static bool IsHandlerName(string handlerName, string eventName)
        {
            return handlerName.StartsWith(HandlerPrefix, StringComparison.Ordinal)
                && handlerName.EndsWith(eventName, StringComparison.Ordinal)
                && handlerName.Length > HandlerPrefix.Length + eventName.Length;
        }

        // Lambdas are reported by check:source, which asks for a named method that -= can remove.
        private static bool IsGenerated(MethodBase method)
        {
            return method.Name.Contains('<');
        }
    }
}
