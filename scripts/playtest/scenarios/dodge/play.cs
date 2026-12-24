public sealed class Scenario : PlayScenario
{
    // Reaction times to try, in seconds after the swing appears; -1 does not dodge, to prove the swing would have hit.
    private static readonly float[] Delays = { 0f, 0.1f, 0.2f, 0.25f, 0.3f, 0.35f, -1f };

    private float _pressAt = -1f, _lastDodge = -10f;
    private int _swingsSeen;

    public override void OnOpponentAttack()
    {
        if (Elapsed <= 0f || Vector3.Distance(Stage.Me.transform.position, Stage.Other.transform.position) > 3.2f) return;
        if (Time.unscaledTime - _lastDodge < 1.35f || _pressAt > 0f) { Stage.Log("swing.skipped"); return; }
        float delay = Delays[_swingsSeen % Delays.Length];
        _swingsSeen++;
        Stage.Log("swing.delay." + delay.ToString("F2", CultureInfo.InvariantCulture));
        _pressAt = delay < 0f ? -1f : Time.unscaledTime + delay;
        if (delay >= 0f) _lastDodge = Time.unscaledTime;
    }

    protected override bool Play(float s)
    {
        AimAt(Shown);
        bool press = _pressAt > 0f && Time.unscaledTime >= _pressAt;
        Set(Key.LeftShift, press);
        if (press) _pressAt = -1f;
        return false;
    }
}
