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
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public static class PlayRecorderEntry
{
    public static string Start(string scenario)
    {
        var go = new GameObject("PlayRecorder") { hideFlags = HideFlags.DontSave };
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
    private int _swingsSeen, _shot;
    private bool _finished;
    private Camera _camera;
    // Compiling this file freezes the Editor for most of a second, so the scenario starts once that has passed; the report
    // leaves out the frames before it (settleSeconds in report.mjs).
    private const float SettleSeconds = 1.5f;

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
        _t0 = Time.realtimeSinceStartup;
        Application.onBeforeRender += Record;
        _frames.AppendLine("t,dt,tick,rootX,rootZ,rootYaw,grX,grZ,grYaw,camX,camZ,camYaw,keys,oRootX,oRootZ,oGrX,oGrZ,hp,ohp,rtt");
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
            if (n.IsOwner && _me == null) { _me = c; Hook(c, "me"); }
            else if (!n.IsOwner && _other == null) { _other = c; Hook(c, "other"); }
        }
        return _me != null && _other != null;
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
        else button = Shots();
        if (button != _button) { _button = button; if (button) Log("press.attack"); }
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(new List<Key>(_keys).ToArray()));
        InputSystem.QueueStateEvent(_mouse, new MouseState { delta = _look, buttons = (ushort)(_button ? 1 : 0) });
        float limit = Scenario == "move" ? 17f : Scenario == "shots" ? 6f : Scenario == "dodge" ? 75f : 50f;
        if (_scenarioTime > limit) Finish();
    }

    private void Move(float s)
    {
        Set(Key.W, (s > 1 && s < 3) || (s > 12 && s < 16));
        bool strafe = s > 4 && s < 8;
        int half = (int)((s - 4) / 0.5f);
        Set(Key.D, strafe && half % 2 == 0);
        Set(Key.A, strafe && half % 2 == 1);
        Set(Key.Space, (s > 9 && s < 9.1f) || (s > 10.6f && s < 10.7f));
        if (s > 13 && s < 15) _look.x = 900f * Time.unscaledDeltaTime;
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
        Vector3 shown = _other.Movement.Graphic.position;
        float error = AimAt(shown);
        float distance = Vector3.Distance(shown, _me.Movement.Graphic.position);
        Set(Key.W, distance > 1.9f);
        if (distance < 2.4f && Mathf.Abs(error) < 8f && Time.unscaledTime > _nextAttack)
        {
            // The client drops a press made inside the cooldown, so the next one waits it out with a little to spare.
            _nextAttack = Time.unscaledTime + (float)(_me.Combat.Rules.Value.Timings.CooldownTicks * _nm.TimeManager.TickDelta) + 0.1f;
            return true;
        }
        return false;
    }

    private void Dodge()
    {
        AimAt(_other.Movement.Graphic.position);
        bool press = _pressAt > 0f && Time.unscaledTime >= _pressAt;
        Set(Key.Space, press);
        if (press) _pressAt = -1f;
    }

    private bool Shots()
    {
        AimAt(_other.Movement.Graphic.position);
        bool press = _scenarioTime > 2f && _scenarioTime < 2.05f;
        if (_scenarioTime > 1.9f && _shot < 24) { ScreenCapture.CaptureScreenshot($"Logs/playtest/{Scenario}/{_shot:00}.png"); Log("shot." + _shot); _shot++; }
        return press;
    }

    private void Record()
    {
        if (_finished || _me == null || _other == null) return;
        Vector3 r = _me.transform.position, g = _me.Movement.Graphic.position, c = _camera.transform.position, o = _other.transform.position, og = _other.Movement.Graphic.position;
        _frames.AppendFormat(CultureInfo.InvariantCulture, "{0:F5},{1:F5},{2},{3:F4},{4:F4},{5:F2},{6:F4},{7:F4},{8:F2},{9:F4},{10:F4},{11:F2},{12},{13:F4},{14:F4},{15:F4},{16:F4},{17},{18},{19}\n",
            Time.realtimeSinceStartup - _t0, Time.unscaledDeltaTime, _nm.TimeManager.LocalTick, r.x, r.z, _me.transform.eulerAngles.y, g.x, g.z, _me.Movement.Graphic.eulerAngles.y,
            c.x, c.z, _camera.transform.eulerAngles.y, string.Join("+", _keys), o.x, o.z, og.x, og.z, _me.Health.Current, _other.Health.Current, _nm.TimeManager.RoundTripTime);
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
