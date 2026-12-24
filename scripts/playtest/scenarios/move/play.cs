public sealed class Scenario : PlayScenario
{
    protected override bool Play(float s)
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
        if (s > 15 && s < 17) Turn(900f * Time.unscaledDeltaTime);
        return false;
    }
}
