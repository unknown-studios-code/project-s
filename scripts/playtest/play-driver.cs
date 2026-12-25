// Plays the owned character for play.mjs: it does the steps an agent sends, one after another, through a virtual keyboard and
// mouse, and says what the screen shows. play.mjs compiles it in memory in the open Editor (unity command script run), so it
// is never part of a build or needs a .meta. Later commands are compiled on their own and do not know this type: they find
// the object by its name, send steps with SendMessage and read the state with ToString.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using FishNet.Managing;
using FishNet.Object;
using ProjectS.Shared.Characters;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

public static class PlayDriverEntry
{
    public static string Start()
    {
        var go = new GameObject("PlayDriver");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<PlayDriver>();
        return "started";
    }
}

[DefaultExecutionOrder(-32000)]
public sealed class PlayDriver : MonoBehaviour
{
    private const float TapSeconds = 0.08f, AimedDegrees = 2f, NearMeters = 1.9f, LongestTurnSeconds = 5f;

    private readonly Queue<string> _steps = new();
    private readonly HashSet<Key> _keys = new();
    private readonly List<PlayerCharacter> _characters = new();
    private readonly List<string> _events = new();
    private Keyboard _keyboard;
    private Mouse _mouse;
    private NetworkManager _nm;
    private Camera _camera;
    private Vector2 _pointer, _look;
    private bool _isPressed;
    // What the current step does on each frame, given the seconds since it began. It says when it is done.
    private Func<float, bool> _step;
    private string _stepText = "";
    private float _stepStart;

    // Called through SendMessage: steps separated by semicolons.
    private void Do(string steps)
    {
        foreach (string step in steps.Split(';').Select(each => each.Trim()).Where(each => each.Length > 0)) _steps.Enqueue(step);
    }

    private void Start()
    {
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        _keyboard = InputSystem.AddDevice<Keyboard>("DriverKeyboard");
        _mouse = InputSystem.AddDevice<Mouse>("DriverMouse");
        _nm = FindFirstObjectByType<NetworkManager>();
        _camera = Camera.main;
        _pointer = Middle();
    }

    private Vector2 Middle() => new Vector2(_camera.pixelWidth, _camera.pixelHeight) / 2f;

    private void OnDestroy()
    {
        if (_keyboard != null) InputSystem.RemoveDevice(_keyboard);
        if (_mouse != null) InputSystem.RemoveDevice(_mouse);
    }

    private void Update()
    {
        FindCharacters();
        _look = Vector2.zero;
        if (_step == null && _steps.Count > 0) Begin(_steps.Dequeue());
        if (_step != null && Finishes()) _step = null;
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(_keys.ToArray()));
        InputSystem.QueueStateEvent(_mouse, new MouseState { position = _pointer, delta = _look, buttons = (ushort)(_isPressed ? 1 : 0) });
    }

    private bool Finishes()
    {
        try
        {
            return _step(Time.unscaledTime - _stepStart);
        }
        catch (Exception exception) when (IsBadStep(exception))
        {
            Fail(exception.Message);
            return true;
        }
    }

    // What a step that cannot be done throws: a key or an element that does not exist, a word that is no number, nobody to aim at.
    private static bool IsBadStep(Exception exception) =>
        exception is ArgumentException or FormatException or OverflowException or IndexOutOfRangeException or InvalidOperationException;

    private void Fail(string reason)
    {
        Log("cannot do '" + _stepText + "': " + reason);
        _steps.Clear();
        _keys.Clear();
        _isPressed = false;
    }

    private void Begin(string text)
    {
        (_stepText, _stepStart) = (text, Time.unscaledTime);
        string[] words = text.Split(new[] { ' ' }, 2);
        string rest = words.Length > 1 ? words[1].Trim() : "";
        try
        {
            _step = Read(words[0], rest);
        }
        catch (Exception exception) when (IsBadStep(exception))
        {
            Fail(exception.Message);
        }
    }

    private Func<float, bool> Read(string verb, string rest)
    {
        switch (verb)
        {
            case "hold":
                string[] parts = rest.Split(' ');
                return Hold(parts[0].Split('+').Select(ToKey).ToArray(), Number(parts[1]));
            case "tap":
                return Hold(rest.Split('+').Select(ToKey).ToArray(), TapSeconds);
            case "down":
                return Once(() => _keys.UnionWith(rest.Split('+').Select(ToKey)));
            case "up":
                return Once(() => _keys.ExceptWith(rest.Split('+').Select(ToKey)));
            case "attack":
                return Press();
            case "wait":
                return Wait(Number(rest));
            case "turn":
                float yaw = _camera.transform.eulerAngles.y + Number(rest);
                return since => TurnTo(yaw, since);
            case "aim":
                return since => TurnTo(BearingTo(Nearest()), since);
            case "approach":
                return Approach(Number(rest));
            case "point":
                Vector2 place = FindPlace(rest);
                return Once(() => _pointer = place);
            case "click":
                _pointer = FindPlace(rest);
                Func<float, bool> press = Press();
                // The panel has to see the pointer arrive before the press.
                return since =>
                {
                    if (since <= TapSeconds || !press(since - TapSeconds)) return false;
                    // Away from the button, or the next attack would press it again.
                    _pointer = Middle();
                    return true;
                };
            case "type":
                return Once(() => { foreach (char letter in rest) InputSystem.QueueTextEvent(_keyboard, letter); });
            default:
                throw new ArgumentException("no step '" + verb + "'");
        }
    }

    private static Func<float, bool> Once(Action action) => _ => { action(); return true; };

    private static Func<float, bool> Wait(float seconds) => since => since >= seconds;

    private Func<float, bool> Hold(Key[] keys, float seconds) => since =>
    {
        if (since < seconds) { _keys.UnionWith(keys); return false; }
        _keys.ExceptWith(keys);
        return true;
    };

    private Func<float, bool> Press() => since =>
    {
        _isPressed = since < TapSeconds;
        // One more moment with the button up, so two presses in a row are two.
        return since > 2f * TapSeconds;
    };

    private Func<float, bool> Approach(float seconds) => since =>
    {
        PlayerCharacter other = Nearest();
        TurnTo(BearingTo(other), 0f);
        bool isThere = Vector3.Distance(Place(other), Place(Mine())) < NearMeters;
        if (isThere || since > seconds) { _keys.Remove(Key.W); return true; }
        _keys.Add(Key.W);
        return false;
    };

    // Turns the camera as fast as a hand would.
    private bool TurnTo(float yaw, float since)
    {
        float error = Mathf.DeltaAngle(_camera.transform.eulerAngles.y, yaw);
        if (Mathf.Abs(error) < AimedDegrees) return true;
        if (since > LongestTurnSeconds) throw new InvalidOperationException("the camera did not turn");
        _look.x = Mathf.Clamp(error * 0.25f, -12f, 12f) / 0.1f * Mathf.Min(1f, Time.unscaledDeltaTime * 60f);
        return false;
    }

    private static Key ToKey(string name) => (Key)Enum.Parse(typeof(Key), name, true);

    private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);

    private static Vector3 Place(PlayerCharacter character) => character.Movement.Graphic.position;

    private PlayerCharacter Mine() => _characters.FirstOrDefault(c => c != null && c.IsOwner) ?? throw new InvalidOperationException("I have no character");

    private PlayerCharacter Nearest() =>
        _characters.Where(c => c != null && !c.IsOwner).OrderBy(c => Vector3.Distance(Place(c), Place(Mine()))).FirstOrDefault()
        ?? throw new InvalidOperationException("nobody else is here");

    private float BearingTo(PlayerCharacter other)
    {
        Vector3 to = Place(other) - Place(Mine());
        return Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
    }

    private void FindCharacters()
    {
        _characters.RemoveAll(c => c == null);
        foreach (NetworkObject n in _nm.ClientManager.Objects.Spawned.Values)
        {
            if (!n.TryGetComponent(out PlayerCharacter c) || _characters.Contains(c)) continue;
            _characters.Add(c);
            string who = NameOf(c);
            c.Combat.AttackStarted += _ => Log(who + " attacks");
            c.Combat.DodgeStarted += () => Log(who + " dodges");
            c.Combat.AttackRejected += reason => Log("the server refused my attack: " + reason);
            c.Combat.DodgeRejected += _ => Log("the server refused my dodge");
            c.Health.HealthChanged += _ => Log(who + " has " + c.Health.Current + " health");
        }
    }

    private static string NameOf(PlayerCharacter c) => c.IsOwner ? "me" : "other " + c.Id.Value;

    private void Log(string text) => _events.Add(string.Format(CultureInfo.InvariantCulture, "{0:F2} {1}", Time.unscaledTime, text));

    // Every element with a name that is on screen, in the pixels a pointer uses.
    private IEnumerable<(VisualElement Element, Rect Pixels)> ShownElements()
    {
        foreach (UIDocument document in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
        {
            VisualElement root = document.rootVisualElement;
            if (root?.panel == null) continue;
            Rect panel = root.panel.visualTree.worldBound;
            // Screen gives the size of the Editor's window to a command, and the camera always that of the game.
            Vector2 scale = new(_camera.pixelWidth / panel.width, _camera.pixelHeight / panel.height);
            foreach (VisualElement element in root.Query<VisualElement>().Build())
            {
                Rect bound = element.worldBound;
                bool isShown = element.resolvedStyle.display != DisplayStyle.None && element.resolvedStyle.visibility == Visibility.Visible && bound.width > 0f;
                bool isNamed = element != root && !string.IsNullOrEmpty(element.name) && !element.name.StartsWith("unity-", StringComparison.Ordinal);
                if (isShown && isNamed) yield return (element, new Rect(bound.x * scale.x, bound.y * scale.y, bound.width * scale.x, bound.height * scale.y));
            }
        }
    }

    // A named element's middle, or "x,y" in pixels from the top left as a capture shows them.
    private Vector2 FindPlace(string where)
    {
        Vector2 fromTop;
        if (where.Contains(','))
        {
            string[] xy = where.Split(',');
            fromTop = new Vector2(Number(xy[0]), Number(xy[1]));
        }
        else
        {
            var found = ShownElements().Where(shown => shown.Element.name == where).ToList();
            if (found.Count == 0) throw new ArgumentException("no element named '" + where + "' is on screen");
            fromTop = found[0].Pixels.center;
        }
        return new Vector2(fromTop.x, _camera.pixelHeight - fromTop.y);
    }

    // What the screen shows, and what happened since the last time somebody asked.
    public override string ToString()
    {
        var text = new StringBuilder();
        void Line(string label, string value) => text.Append(label.PadRight(10)).Append(value).Append('\n');
        string At(Vector3 p) => string.Format(CultureInfo.InvariantCulture, "({0:F2}, {1:F2}, {2:F2})", p.x, p.y, p.z);
        Line("doing", _step == null && _steps.Count == 0 ? "nothing" : _stepText + ", then " + _steps.Count + " more");
        Line("time", string.Format(CultureInfo.InvariantCulture, "{0:F2} s, round trip {1} ms, screen {2}x{3}", Time.unscaledTime, _nm.TimeManager.RoundTripTime, _camera.pixelWidth, _camera.pixelHeight));
        PlayerCharacter me = _characters.FirstOrDefault(c => c != null && c.IsOwner);
        foreach (PlayerCharacter c in _characters.Where(c => c != null).OrderByDescending(c => c.IsOwner))
        {
            string where = At(Place(c)) + " facing " + Mathf.RoundToInt(c.Movement.Graphic.eulerAngles.y);
            if (!c.IsOwner && me != null)
            {
                float side = Mathf.DeltaAngle(_camera.transform.eulerAngles.y, BearingTo(c));
                where += string.Format(CultureInfo.InvariantCulture, ", {0:F1} m away, {1:F0} degrees {2} of where I look", Vector3.Distance(Place(c), Place(me)), Mathf.Abs(side), side < 0f ? "left" : "right");
            }
            Line(NameOf(c), where + ", health " + c.Health.Current + ", " + c.Movement.Phase);
        }
        foreach (var (element, pixels) in ShownElements())
        {
            string label = element is TextElement { text: { Length: > 0 } shown } ? " \"" + shown + "\"" : "";
            Line("ui", element.name + label + string.Format(CultureInfo.InvariantCulture, " at {0:F0},{1:F0}, {2:F0}x{3:F0}{4}", pixels.center.x, pixels.center.y, pixels.width, pixels.height, element.enabledInHierarchy ? "" : ", disabled"));
        }
        foreach (string e in _events) Line("event", e);
        _events.Clear();
        return text.ToString();
    }
}
