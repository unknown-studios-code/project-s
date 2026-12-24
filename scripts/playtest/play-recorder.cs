// Plays the owned character with a virtual keyboard and mouse and records what the client shows, frame by frame.
// scripts/playtest/run-playtest.mjs compiles this file in memory in the open Editor (unity command script run), so it is
// never part of a build and needs no .meta. It writes frames.csv and events.csv to Logs/playtest/<scenario>/.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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
    public static string Start(string scenario)
    {
        var go = new GameObject("PlayRecorder");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<PlayRecorder>().Scenario = scenario;
        return "started " + scenario;
    }
}

[DefaultExecutionOrder(-32000)]
public sealed class PlayRecorder : MonoBehaviour
{
    public string Scenario;
    private readonly StringBuilder _frames = new();
    private readonly StringBuilder _events = new();
    private readonly HashSet<Key> _keys = new();
    private Keyboard _keyboard;
    private Mouse _mouse;
    private bool _button;
    private Vector2 _look;
    private NetworkManager _nm;
    private PlayerCharacter _me, _other;
    private float _t0, _scenarioTime, _nextAttack, _pressAt = -1f, _lastDodge = -10f;
    private int _swingsSeen, _swingsMade, _shot;
    private bool _finished;
    private Camera _camera;
    private Transform _leftFoot, _rightFoot, _sword;
    private Renderer _slash;
    private Vector3 _swordTip;
    private CinemachineBrain _brain;
    private Animator _animator, _otherAnimator;
    private AudioSource _audio, _otherAudio;
    private float _nextShot;
    private float _jumpAt = -1f;
    private Vector3? _runTarget;
    private Vector3? _pillar, _wayOut;
    private bool _hasLeftCover;
    private bool _isForging;
    // Compiling this file freezes the Editor for most of a second, and its client then needs up to two more to catch up with
    // the server, so the scenario starts once that has passed; the report
    // leaves out the frames before it (settleSeconds in report.mjs).
    private const float SettleSeconds = 3f;
    // One swing in this many is made at nothing in the chase, to prove that only a hit is felt.
    private const int SwingsPerMiss = 4;
    private const float KeySeconds = 0.08f;

    // The jump scenario, in seconds: jumps on the spot, jumps out of a run, then a dodge in every jump and one after it.
    // From AirSwingsFrom it fights with swings that open in the air, and at the end it cheats.
    private static readonly float[] StandingJumps = { 1f, 2.2f, 3.4f, 4.6f, 5.8f }, RunningJumps = { 7.6f, 8.8f, 10f, 11.2f, 12.4f }, DodgedJumps = { 14.5f, 16.5f, 18.5f, 20.5f, 22.5f };
    private const float AirDodgeSeconds = 0.3f, GroundDodgeSeconds = 1.1f, AirSwingsFrom = 24.5f, ForgingFrom = 50f, JumpScenarioSeconds = 52.5f;
    // After the attack press: the jump peaks about when the basic attack's hitbox opens.
    private const float AirSwingJumpSeconds = 0.2f;

    // The cover scenario, in seconds: it stands against a pillar with the opponent on the other side and lets it swing, from
    // CoverSwingsFrom it swings back, since an opponent under attack only dodges, and from OpenFrom it leaves the pillar and
    // they fight in the open, to prove that the same swings hit there.
    private const float CoverSwingsFrom = 10f, OpenFrom = 19f, CoverScenarioSeconds = 36f;
    // The pillars stand halfway between multiples of 12 m. This far from the middle of one, a body touches it.
    private const float PillarSpacingMeters = 12f, CoverMeters = 1.25f, OpenMeters = 5f;

    // Reaction times to try, in seconds after the swing appears; -1 does not dodge, to prove the swing would have hit.
    private static readonly float[] Delays = { 0f, 0.1f, 0.2f, 0.25f, 0.3f, 0.35f, -1f };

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
        _frames.AppendLine("t,dt,tick,rootX,rootZ,rootYaw,grX,grZ,grYaw,camX,camZ,camYaw,keys,oRootX,oRootZ,oGrX,oGrZ,hp,ohp,rtt,grY,lfX,lfY,lfZ,rfX,rfY,rfZ,blade,slash,pose,oPose,shake,sound,oSound,oGrY,jump,oJump");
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
        return _me != null && _other != null;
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
        c.Combat.AttackStarted += _ => { Log(who + ".attack"); if (who == "other") OnOtherAttack(); };
        c.Combat.DodgeStarted += () => Log(who + ".dodge");
        c.Combat.AttackRejected += r => Log(who + ".attackRejected." + r);
        c.Combat.DodgeRejected += _ => Log(who + ".dodgeRejected");
        c.Health.HealthChanged += h => Log(who + ".health." + c.Health.Current);
    }

    private void OnOtherAttack()
    {
        if (Scenario != "dodge" || _scenarioTime <= 0f || Vector3.Distance(_me.transform.position, _other.transform.position) > 3.2f) return;
        if (Time.unscaledTime - _lastDodge < 1.35f || _pressAt > 0f) { Log("swing.skipped"); return; }
        float d = Delays[_swingsSeen % Delays.Length];
        _swingsSeen++;
        Log("swing.delay." + d.ToString("F2", CultureInfo.InvariantCulture));
        _pressAt = d < 0f ? -1f : Time.unscaledTime + d;
        if (d >= 0f) _lastDodge = Time.unscaledTime;
    }

    private void Set(Key k, bool down)
    {
        if (down ? _keys.Add(k) : _keys.Remove(k)) Log("key." + k + (down ? ".down" : ".up"));
    }

    private void Update()
    {
        if (_finished || !FindPlayers() || Time.realtimeSinceStartup - _t0 < SettleSeconds) return;
        _look = Vector2.zero;
        _scenarioTime += Time.unscaledDeltaTime;
        bool button = false;
        if (Scenario == "move") Move(_scenarioTime);
        else if (Scenario == "chase") button = Chase();
        else if (Scenario == "dodge") Dodge();
        else if (Scenario == "jump") button = Jump(_scenarioTime);
        else if (Scenario == "cover") button = _scenarioTime < OpenFrom ? Cover() : LeaveCover() && Chase();
        else button = Shots();
        if (button != _button) { _button = button; if (button) Log("press.attack"); }
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(new List<Key>(_keys).ToArray()));
        InputSystem.QueueStateEvent(_mouse, new MouseState { delta = _look, buttons = (ushort)(_button ? 1 : 0) });
        float limit = Scenario == "move" ? 22f : Scenario == "jump" ? JumpScenarioSeconds : Scenario == "cover" ? CoverScenarioSeconds : Scenario == "shots" ? 6f : Scenario == "dodge" ? 75f : 50f;
        if (_scenarioTime > limit) Finish();
    }

    private void Move(float s)
    {
        Set(Key.W, (s > 1 && s < 3) || (s > 14 && s < 18));
        // Two seconds each way, because foot slip is measured on whole steps at full speed, then a change every half second,
        // because that is what shows a snap. As long to the right as to the left, so it ends where it began.
        bool strafe = s > 4 && s < 10;
        bool right = s < 6 || (s > 8 && (int)((s - 8) / 0.5f) % 2 == 0);
        Set(Key.D, strafe && right);
        Set(Key.A, strafe && !right);
        Set(Key.S, s > 19 && s < 21);
        Set(Key.LeftShift, (s > 11 && s < 11.1f) || (s > 12.6f && s < 12.7f));
        if (s > 15 && s < 17) _look.x = 900f * Time.unscaledDeltaTime;
    }

    private float AimAt(Vector3 target)
    {
        Vector3 to = target - _me.Movement.Graphic.position;
        float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        float error = Mathf.DeltaAngle(_camera.transform.eulerAngles.y, want);
        _look.x = Mathf.Clamp(error * 0.25f, -12f, 12f) / 0.1f * Mathf.Min(1f, Time.unscaledDeltaTime * 60f);
        return error;
    }

    private bool Chase()
    {
        // A person aims at what the screen shows, so the graphic is the target.
        Vector3 shown = _other.Movement.Graphic.position, mine = _me.Movement.Graphic.position;
        bool isMiss = _swingsMade % SwingsPerMiss == SwingsPerMiss - 1 && Time.unscaledTime > _nextAttack;
        float error = AimAt(isMiss ? 2f * mine - shown : shown);
        float distance = Vector3.Distance(shown, mine);
        Set(Key.W, distance > 1.9f && !isMiss);
        // A deliberate miss needs no opponent in reach: waiting for one would leave the character standing with its back turned.
        return (isMiss || distance < 2.4f) && SwingAt(error);
    }

    private bool SwingAt(float error)
    {
        if (Mathf.Abs(error) >= 8f || Time.unscaledTime <= _nextAttack) return false;
        _swingsMade++;
        // The client drops a press made inside the cooldown, so the next one waits it out with a little to spare.
        _nextAttack = Time.unscaledTime + (float)(_me.Combat.Rules.Value.Timings.CooldownTicks * _nm.TimeManager.TickDelta) + 0.1f;
        return true;
    }

    // Keeps the pillar between the two: it stands at the face opposite the opponent, who walks up to the other one.
    private bool Cover()
    {
        Vector3 mine = _me.Movement.Graphic.position, shown = _other.Movement.Graphic.position;
        _pillar ??= new Vector3(MiddleOfPillar(mine.x), mine.y, MiddleOfPillar(mine.z));
        Vector3 away = _pillar.Value - shown, from = mine - _pillar.Value;
        Vector3 face = Mathf.Abs(away.x) > Mathf.Abs(away.z) ? Vector3.right * Mathf.Sign(away.x) : Vector3.forward * Mathf.Sign(away.z);
        float turn = Vector3.SignedAngle(from, face, Vector3.up);
        // Around the corners first, wide enough not to walk into them.
        Vector3 place = _pillar.Value + (Mathf.Abs(turn) < 35f ? face * CoverMeters : Quaternion.Euler(0f, Mathf.Sign(turn) * 35f, 0f) * new Vector3(from.x, 0f, from.z).normalized * 2f);
        place.y = mine.y;
        bool isThere = Vector3.Distance(place, mine) < 0.2f;
        float error = AimAt(isThere ? shown : place);
        Set(Key.W, !isThere && Mathf.Abs(error) < 25f);
        return isThere && _scenarioTime > CoverSwingsFrom && Vector3.Distance(shown, mine) < 2.9f && SwingAt(error);
    }

    // Walks off to the side, where the opponent can follow: from behind the pillar it would only walk into it.
    private bool LeaveCover()
    {
        Vector3 from = _me.Movement.Graphic.position - _pillar.Value;
        _hasLeftCover |= new Vector2(from.x, from.z).magnitude > OpenMeters;
        if (_hasLeftCover) return true;
        _wayOut ??= Vector3.Cross(Vector3.up, from).normalized;
        float error = AimAt(_pillar.Value + _wayOut.Value * (OpenMeters + 1f));
        Set(Key.W, Mathf.Abs(error) < 25f);
        return false;
    }

    private static float MiddleOfPillar(float value) => (Mathf.Floor(value / PillarSpacingMeters) + 0.5f) * PillarSpacingMeters;

    private void Dodge()
    {
        AimAt(_other.Movement.Graphic.position);
        bool press = _pressAt > 0f && Time.unscaledTime >= _pressAt;
        Set(Key.LeftShift, press);
        if (press) _pressAt = -1f;
    }

    private bool Jump(float s)
    {
        if (s >= ForgingFrom) { Forge(); return false; }
        if (s >= AirSwingsFrom) return AirSwing();
        // The pillars stand between multiples of 12 m, so a run along one of those has nothing in its way.
        Vector3 start = _me.Movement.Graphic.position;
        _runTarget ??= new Vector3(start.x > 0f ? -28f : 28f, start.y, Mathf.Round(start.z / 12f) * 12f);
        AimAt(_runTarget.Value);
        Set(Key.W, s > 7f && s < 13.4f);
        Press(Key.Space, "press.jump.standing", s, StandingJumps, 0f);
        Press(Key.Space, "press.jump.running", s, RunningJumps, 0f);
        Press(Key.Space, "press.jump.dodged", s, DodgedJumps, 0f);
        Press(Key.LeftShift, "press.dodge.air", s, DodgedJumps, AirDodgeSeconds);
        Press(Key.LeftShift, "press.dodge.ground", s, DodgedJumps, GroundDodgeSeconds);
        return false;
    }

    // Holds a key for a moment at each time, moved by an offset, and logs the press. It leaves the key alone at other times.
    private void Press(Key key, string name, float s, float[] times, float offset)
    {
        foreach (float time in times)
        {
            float since = s - time - offset;
            if (since >= 0f && since < KeySeconds && !_keys.Contains(key)) { Log(name); Set(key, true); }
            else if (since >= KeySeconds && since < 0.5f) Set(key, false);
        }
    }

    // The chase again, with a jump under every swing so that its hitbox opens in mid-air.
    private bool AirSwing()
    {
        bool attack = Chase();
        // The hitbox opens in front of the character, so a person steps back from an opponent that stands against them.
        Set(Key.S, Vector3.Distance(_other.Movement.Graphic.position, _me.Movement.Graphic.position) < 1.5f);
        if (attack) _jumpAt = Time.unscaledTime + AirSwingJumpSeconds;
        Set(Key.Space, _jumpAt > 0f && Time.unscaledTime >= _jumpAt && Time.unscaledTime < _jumpAt + KeySeconds);
        return attack;
    }

    // A cheating client: it asks for a jump on every tick, past the check that drops the ones the server would refuse.
    private void Forge()
    {
        if (_isForging) return;
        _isForging = true;
        _keys.Clear();
        Log("server.rejections." + CountRejections());
        _me.Movement.SetInputProvider(new JumpEveryTick());
        Log("forge.start");
    }

    private int CountRejections()
    {
        // The server still writes to its log.
        using var log = new StreamReader(new FileStream($"Logs/playtest/{Scenario}/server.log", FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        int count = 0;
        while (log.ReadLine() is { } line) if (line.Contains("Rejected ")) count++;
        return count;
    }

    private sealed class JumpEveryTick : ICharacterInputProvider
    {
        public MoveRequest GetMoveRequest() => new MoveRequest(0, 0, 0).WithJump();
        public bool TryConsumeAttackPress() => false;
    }

    private bool Shots()
    {
        AimAt(_other.Movement.Graphic.position);
        bool press = _scenarioTime > 2f && _scenarioTime < 2.05f;
        if (_scenarioTime > 1.9f && _scenarioTime >= _nextShot && _shot < 24)
        {
            // Spread over the whole swing and a little after it, however long the server makes it.
            var timings = _me.Combat.Rules.Value.Timings;
            float swing = (float)((timings.WindupTicks + timings.ActiveTicks + timings.RecoveryTicks) * _nm.TimeManager.TickDelta);
            _nextShot = _scenarioTime + (swing + 0.3f) / 24f;
            ScreenCapture.CaptureScreenshot($"Logs/playtest/{Scenario}/{_shot:00}.png");
            Log("shot." + _shot);
            _shot++;
        }
        return press;
    }

    private void Record()
    {
        if (_finished || _me == null || _other == null) return;
        Vector3 lf = _leftFoot.position, rf = _rightFoot.position;
        Vector3 r = _me.transform.position, g = _me.Movement.Graphic.position, c = _camera.transform.position, o = _other.transform.position, og = _other.Movement.Graphic.position;
        _frames.AppendFormat(CultureInfo.InvariantCulture, "{0:F5},{1:F5},{2},{3:F4},{4:F4},{5:F2},{6:F4},{7:F4},{8:F2},{9:F4},{10:F4},{11:F2},{12},{13:F4},{14:F4},{15:F4},{16:F4},{17},{18},{19},{20:F4},{21:F4},{22:F4},{23:F4},{24:F4},{25:F4},{26:F4},{27:F2},{28},{29:F2},{30:F2},{31:F5},{32},{33},{34:F4},{35},{36}\n",
            Time.realtimeSinceStartup - _t0, Time.unscaledDeltaTime, _nm.TimeManager.LocalTick, r.x, r.z, _me.transform.eulerAngles.y, g.x, g.z, _me.Movement.Graphic.eulerAngles.y,
            c.x, c.z, _camera.transform.eulerAngles.y, string.Join("+", _keys), o.x, o.z, og.x, og.z, _me.Health.Current, _other.Health.Current, _nm.TimeManager.RoundTripTime,
            g.y, lf.x, lf.y, lf.z, rf.x, rf.y, rf.z, BladeBearing(), _slash.enabled ? 1 : 0,
            _animator.speed, _otherAnimator.speed, ShakeMeters(), _audio.isPlaying ? 1 : 0, _otherAudio.isPlaying ? 1 : 0, og.y, ShowsJump(_animator), ShowsJump(_otherAnimator));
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
        File.WriteAllText($"Logs/playtest/{Scenario}/events.csv", _events.ToString());
        File.WriteAllText($"Logs/playtest/{Scenario}/frames.csv", _frames.ToString());
        Debug.Log("PlayRecorder finished " + Scenario);
    }
}
