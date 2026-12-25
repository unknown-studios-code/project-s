public sealed class Scenario : PlayScenario
{
    // What the other scenarios never try: keys pressed together, half pressed and in the wrong order, in the middle of a fight.
    private static readonly Key[] Directions = { Key.W, Key.A, Key.S, Key.D };
    private const float ShortestSeconds = 0.05f, LongestSeconds = 0.7f, FastestTurn = 1500f;

    private System.Random _random;
    private float _nextChoice, _turn;
    private bool _isAttacking, _isAiming;

    protected override bool Play(float s)
    {
        _random ??= new System.Random(Stage.Seed);
        if (s >= _nextChoice) Choose(s);
        if (_isAiming) AimAt(Shown);
        else Turn(_turn * Time.unscaledDeltaTime);
        return _isAttacking;
    }

    private void Choose(float s)
    {
        _nextChoice = s + Mathf.Lerp(ShortestSeconds, LongestSeconds, (float)_random.NextDouble());
        foreach (Key direction in Directions) Set(direction, Happens(0.4));
        Set(Key.Space, Happens(0.25));
        Set(Key.LeftShift, Happens(0.25));
        _isAttacking = Happens(0.4);
        _isAiming = Happens(0.5);
        _turn = Happens(0.5) ? Mathf.Lerp(-FastestTurn, FastestTurn, (float)_random.NextDouble()) : 0f;
    }

    private bool Happens(double chance) => _random.NextDouble() < chance;
}
