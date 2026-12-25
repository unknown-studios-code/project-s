// Plays the owned character with a virtual keyboard and mouse and records what the client shows, frame by frame. What it plays
// is the Scenario class of scenarios/<name>/play.cs: run-playtest.mjs joins that file to this one and compiles both in memory
// in the open Editor (unity command script run), so neither is ever part of a build or needs a .meta. It writes frames.csv
// and events.csv into the run's folder under Logs/playtest/<name>/.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using FishNet.Managing;
using FishNet.Object;
using ProjectS.Shared.Characters;
using ProjectS.Shared.Combat;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public static class PlayRecorderEntry
{
    public static string Start(string folder, float settleSeconds, float playSeconds, int seed)
    {
        var go = new GameObject("PlayRecorder");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<PlayRecorder>().Prepare(folder, settleSeconds, playSeconds, seed);
        return "started";
    }
}

[DefaultExecutionOrder(-32000)]
public sealed class PlayRecorder : MonoBehaviour
{
    private readonly PlayScenario _scenario = new Scenario();
    private readonly StringBuilder _frames = new();
    private readonly StringBuilder _events = new();
    private readonly List<string> _names = new();
    private string _folder;
    private float _settleSeconds, _playSeconds, _t0;
    private int _seed;
    private bool _button, _finished, _hasNames, _isRowStarted;
    private Keyboard _keyboard;
    private Mouse _mouse;
    private NetworkManager _nm;
    private PlayerCharacter _me, _other;
    private Camera _camera;
    private Transform _leftFoot, _rightFoot, _sword;
    private Renderer _slash;
    private Vector3 _swordTip;
    private CinemachineBrain _brain;
    private Animator _animator, _otherAnimator;
    private AudioSource _audio, _otherAudio;

    public void Prepare(string folder, float settleSeconds, float playSeconds, int seed)
    {
        (_folder, _settleSeconds, _playSeconds, _seed) = (folder, settleSeconds, playSeconds, seed);
    }

    private void Start()
    {
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        _keyboard = InputSystem.AddDevice<Keyboard>("RecorderKeyboard");
        _mouse = InputSystem.AddDevice<Mouse>("RecorderMouse");
        _nm = FindFirstObjectByType<NetworkManager>();
        _camera = Camera.main;
        _brain = _camera.GetComponent<CinemachineBrain>();
        _t0 = Time.realtimeSinceStartup;
        Application.onBeforeRender += Record;
    }

    private void OnDestroy()
    {
        Application.onBeforeRender -= Record;
        if (_keyboard != null) InputSystem.RemoveDevice(_keyboard);
        if (_mouse != null) InputSystem.RemoveDevice(_mouse);
    }

    private void Log(string e) => _events.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:F4},{1},{2}", Time.realtimeSinceStartup - _t0, _nm.TimeManager.LocalTick, e));

    private bool FindPlayers()
    {
        if (_me != null && _other != null) return true;
        foreach (NetworkObject n in _nm.ClientManager.Objects.Spawned.Values)
        {
            if (!n.TryGetComponent(out PlayerCharacter c)) continue;
            if (n.IsOwner && _me == null) { _me = c; Hook(c, "me"); FindBody(c); _animator = c.GetComponentInChildren<Animator>(); _audio = c.GetComponent<AudioSource>(); }
            else if (!n.IsOwner && _other == null) { _other = c; Hook(c, "other"); _otherAnimator = c.GetComponentInChildren<Animator>(); _otherAudio = c.GetComponent<AudioSource>(); }
        }
        if (_me == null || _other == null) return false;
        _scenario.Begin(new PlayStage(_me, _other, _camera, _nm, _folder, _seed, Log));
        return true;
    }

    // The bones and the sword the screen shows, which is what a player judges the feet and the strike by.
    private void FindBody(PlayerCharacter c)
    {
        foreach (Transform part in c.GetComponentsInChildren<Transform>(true))
        {
            if (part.name == "Ball_L") _leftFoot = part;
            else if (part.name == "Ball_R") _rightFoot = part;
            else if (part.name == "Sword") _sword = part;
            else if (part.name == "Slash") _slash = part.GetComponent<Renderer>();
        }
        _swordTip = Vector3.up * _sword.GetComponentInChildren<MeshFilter>().sharedMesh.bounds.max.y;
    }

    // Where the tip of the blade is around the character, in degrees clockwise from its front.
    private float BladeBearing()
    {
        Transform graphic = _me.Movement.Graphic;
        Vector3 to = _sword.TransformPoint(_swordTip) - graphic.position;
        return Mathf.DeltaAngle(graphic.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
    }

    private void Hook(PlayerCharacter c, string who)
    {
        c.Combat.AttackStarted += _ => { Log(who + ".attack"); if (who == "other") _scenario.OnOpponentAttack(); };
        c.Combat.DodgeStarted += () => Log(who + ".dodge");
        c.Combat.AttackRejected += r => Log(who + ".attackRejected." + r);
        c.Combat.DodgeRejected += _ => Log(who + ".dodgeRejected");
        c.Health.HealthChanged += h => Log(who + ".health." + c.Health.Current);
    }

    private void Update()
    {
        if (_finished || !FindPlayers() || Time.realtimeSinceStartup - _t0 < _settleSeconds) return;
        bool button = _scenario.PlayFrame();
        if (button != _button) { _button = button; if (button) Log("press.attack"); }
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(_scenario.Keys.ToArray()));
        InputSystem.QueueStateEvent(_mouse, new MouseState { delta = _scenario.Look, buttons = (ushort)(_button ? 1 : 0) });
        if (_scenario.Elapsed > _playSeconds) Finish();
    }

    // Everything the reports read, each value beside its name. A report asks for it by that name.
    private void Record()
    {
        if (_finished || _me == null || _other == null) return;
        Transform graphic = _me.Movement.Graphic, otherGraphic = _other.Movement.Graphic;
        Add("t", Time.realtimeSinceStartup - _t0, 5);
        Add("dt", Time.unscaledDeltaTime, 5);
        Add("tick", _nm.TimeManager.LocalTick);
        Add("rootX", _me.transform.position.x);
        Add("rootZ", _me.transform.position.z);
        Add("rootYaw", _me.transform.eulerAngles.y, 2);
        Add("grX", graphic.position.x);
        Add("grY", graphic.position.y);
        Add("grZ", graphic.position.z);
        Add("grYaw", graphic.eulerAngles.y, 2);
        Add("camX", _camera.transform.position.x);
        Add("camZ", _camera.transform.position.z);
        Add("camYaw", _camera.transform.eulerAngles.y, 2);
        Add("keys", string.Join("+", _scenario.Keys));
        Add("oRootX", _other.transform.position.x);
        Add("oRootZ", _other.transform.position.z);
        Add("oGrX", otherGraphic.position.x);
        Add("oGrY", otherGraphic.position.y);
        Add("oGrZ", otherGraphic.position.z);
        Add("hp", _me.Health.Current);
        Add("ohp", _other.Health.Current);
        Add("rtt", _nm.TimeManager.RoundTripTime);
        Add("lfX", _leftFoot.position.x);
        Add("lfY", _leftFoot.position.y);
        Add("lfZ", _leftFoot.position.z);
        Add("rfX", _rightFoot.position.x);
        Add("rfY", _rightFoot.position.y);
        Add("rfZ", _rightFoot.position.z);
        Add("blade", BladeBearing(), 2);
        Add("slash", _slash.enabled ? 1 : 0);
        Add("pose", _animator.speed, 2);
        Add("oPose", _otherAnimator.speed, 2);
        Add("shake", ShakeMeters(), 5);
        Add("sound", _audio.isPlaying ? 1 : 0);
        Add("oSound", _otherAudio.isPlaying ? 1 : 0);
        Add("jump", ShowsJump(_animator));
        Add("oJump", ShowsJump(_otherAnimator));
        _frames.Append('\n');
        _hasNames = true;
        _isRowStarted = false;
    }

    private void Add(string name, float value, int decimals = 4) => Add(name, value.ToString("F" + decimals, CultureInfo.InvariantCulture));

    private void Add(string name, long value) => Add(name, value.ToString(CultureInfo.InvariantCulture));

    private void Add(string name, string value)
    {
        if (!_hasNames) _names.Add(name);
        if (_isRowStarted) _frames.Append(',');
        _frames.Append(value);
        _isRowStarted = true;
    }

    // Whether the legs show the jump, or are on their way into it.
    private static int ShowsJump(Animator animator)
    {
        AnimatorStateInfo body = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        return body.IsName("Jump") ? 1 : 0;
    }

    // How far the camera is from where it orbits to: what a shake moves it by.
    private float ShakeMeters()
    {
        ICinemachineCamera active = _brain.ActiveVirtualCamera;
        return active == null ? 0f : Vector3.Distance(_camera.transform.position, active.State.RawPosition);
    }

    private void Finish()
    {
        _finished = true;
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
        InputSystem.QueueStateEvent(_mouse, new MouseState());
        // The runner waits for frames.csv, so it is written last.
        File.WriteAllText(Path.Combine(_folder, "events.csv"), _events.ToString());
        File.WriteAllText(Path.Combine(_folder, "frames.csv"), string.Join(",", _names) + "\n" + _frames);
        Debug.Log("PlayRecorder finished " + _folder);
    }
}

/// <summary>What a scenario plays with: the two characters, the camera it aims by and where the recording goes.</summary>
public sealed class PlayStage
{
    public PlayStage(PlayerCharacter me, PlayerCharacter other, Camera camera, NetworkManager network, string folder, int seed, Action<string> log)
    {
        (Me, Other, Camera, Network, Folder, Seed, Log) = (me, other, camera, network, folder, seed, log);
    }

    public PlayerCharacter Me { get; }

    public PlayerCharacter Other { get; }

    public Camera Camera { get; }

    public NetworkManager Network { get; }

    public string Folder { get; }

    /// <summary>Gets what a scenario that plays at random starts from. Each run of a playtest has its own.</summary>
    public int Seed { get; }

    /// <summary>Gets what writes a line to events.csv.</summary>
    public Action<string> Log { get; }
}

/// <summary>
/// Presses keys and moves the mouse like a person, one frame at a time. A scenario overrides <see cref="Play"/>; what more
/// than one of them does is here.
/// </summary>
public abstract class PlayScenario
{
    // One swing in this many is made at nothing in the chase, to prove that only a hit is felt.
    private const int SwingsPerMiss = 4;
    private const float KeySeconds = 0.08f;

    private readonly HashSet<Key> _keys = new();
    private PlayStage _stage;
    private Vector2 _look;
    private float _nextAttack;
    private int _swingsMade;

    /// <summary>Gets the keys held down in this frame.</summary>
    public IReadOnlyCollection<Key> Keys => _keys;

    /// <summary>Gets how far the mouse moves in this frame.</summary>
    public Vector2 Look => _look;

    /// <summary>Gets the seconds played so far.</summary>
    public float Elapsed { get; private set; }

    protected PlayStage Stage => _stage;

    // A person aims at what the screen shows, so the graphics are the places to play by.
    protected Vector3 Mine => _stage.Me.Movement.Graphic.position;

    protected Vector3 Shown => _stage.Other.Movement.Graphic.position;

    /// <summary>Starts the scenario once both characters are there. Later calls change nothing.</summary>
    public void Begin(PlayStage stage) => _stage ??= stage;

    /// <summary>Plays one frame.</summary>
    /// <returns>Whether the attack button is down.</returns>
    public bool PlayFrame()
    {
        _look = Vector2.zero;
        Elapsed += Time.unscaledDeltaTime;
        return Play(Elapsed);
    }

    /// <summary>Called when the opponent starts a swing on this screen, also before the scenario plays.</summary>
    public virtual void OnOpponentAttack() { }

    /// <summary>Presses what a person would press in this frame.</summary>
    /// <param name="s">The seconds played so far.</param>
    /// <returns>Whether the attack button is down.</returns>
    protected abstract bool Play(float s);

    protected void Set(Key k, bool down)
    {
        if (down ? _keys.Add(k) : _keys.Remove(k)) _stage.Log("key." + k + (down ? ".down" : ".up"));
    }

    protected void ReleaseAll() => _keys.Clear();

    protected void Turn(float mouse) => _look.x = mouse;

    // Holds a key for a moment at each time, moved by an offset, and logs the press. It leaves the key alone at other times.
    protected void Press(Key key, string name, float[] times, float offset = 0f)
    {
        foreach (float time in times)
        {
            float since = Elapsed - time - offset;
            if (since >= 0f && since < KeySeconds && !_keys.Contains(key)) { _stage.Log(name); Set(key, true); }
            else if (since >= KeySeconds && since < 0.5f) Set(key, false);
        }
    }

    // Turns the camera toward a place, as fast as a hand would, and gives the degrees still to go.
    protected float AimAt(Vector3 target)
    {
        Vector3 to = target - Mine;
        float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        float error = Mathf.DeltaAngle(_stage.Camera.transform.eulerAngles.y, want);
        _look.x = Mathf.Clamp(error * 0.25f, -12f, 12f) / 0.1f * Mathf.Min(1f, Time.unscaledDeltaTime * 60f);
        return error;
    }

    protected bool SwingAt(float error)
    {
        if (Mathf.Abs(error) >= 8f || Time.unscaledTime <= _nextAttack) return false;
        _swingsMade++;
        // The client drops a press made inside the cooldown, so the next one waits it out with a little to spare.
        _nextAttack = Time.unscaledTime + Seconds(_stage.Me.Combat.Rules.Attack.CooldownTicks) + 0.1f;
        return true;
    }

    // Runs after the opponent and swings at them.
    protected bool Chase()
    {
        bool isMiss = _swingsMade % SwingsPerMiss == SwingsPerMiss - 1 && Time.unscaledTime > _nextAttack;
        float error = AimAt(isMiss ? 2f * Mine - Shown : Shown);
        float distance = Vector3.Distance(Shown, Mine);
        Set(Key.W, distance > 1.9f && !isMiss);
        // A deliberate miss needs no opponent in reach: waiting for one would leave the character standing with its back turned.
        return (isMiss || distance < 2.4f) && SwingAt(error);
    }

    protected float Seconds(uint ticks) => (float)(ticks * _stage.Network.TimeManager.TickDelta);
}
