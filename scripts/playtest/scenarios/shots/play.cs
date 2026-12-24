public sealed class Scenario : PlayScenario
{
    private const int Shots = 24;

    private float _nextShot;
    private int _shot;

    protected override bool Play(float s)
    {
        AimAt(Shown);
        if (s > 1.9f && s >= _nextShot && _shot < Shots)
        {
            // Spread over the whole swing and a little after it, however long the server makes it.
            var timings = Stage.Me.Combat.Rules.Value.Timings;
            _nextShot = s + (Seconds(timings.WindupTicks + timings.ActiveTicks + timings.RecoveryTicks) + 0.3f) / Shots;
            ScreenCapture.CaptureScreenshot(Path.Combine(Stage.Folder, $"{_shot:00}.png"));
            Stage.Log("shot." + _shot);
            _shot++;
        }
        return s > 2f && s < 2.05f;
    }
}
