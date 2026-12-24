// The Input System's file extension.
// cspell:words inputactions
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

namespace ProjectS.Tests.EditMode.Input
{
    public class PlayerInputBindingTests
    {
        private const string ActionsPath = "Assets/_Project/Settings/Input/InputSystemActions.inputactions";

        // The Player actions PlayerInputSource reads, each of which a player presses on its own.
        private static readonly string[] _pressedActions = { "Attack", "Dodge", "Jump" };

        private InputActionMap _player;

        [SetUp]
        public void SetUp()
        {
            _player = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath).FindActionMap("Player");
        }

        [TestCase("Jump", "<Keyboard>/space")]
        [TestCase("Dodge", "<Keyboard>/shift")]
        public void KeyboardBinding_Action_IsItsKeyInTheGdd(string action, string key)
        {
            // GIVEN

            // WHEN
            string[] keys = GetKeys(action);

            // THEN
            Assert.That(
                keys,
                Is.EqualTo(new[] { key }),
                $"{action} must be on the key the GDD gives it (Systems Backlog, Controls)."
            );
        }

        [Test]
        public void KeyboardBindings_PressedActions_ShareNoKey()
        {
            // GIVEN

            // WHEN
            string[] keys = _pressedActions.SelectMany(GetKeys).ToArray();

            // THEN
            Assert.That(keys, Is.Unique, "One key press must not ask for two actions at once.");
        }

        private string[] GetKeys(string action)
        {
            return _player
                .FindAction(action, throwIfNotFound: true)
                .bindings.Select(binding => binding.effectivePath)
                .Where(path => path.StartsWith("<Keyboard>", System.StringComparison.Ordinal))
                .ToArray();
        }
    }
}
