public sealed class Scenario : PlayScenario
{
    // In seconds: jumps on the spot, jumps out of a run, then a dodge in every jump and one after it. From AirSwingsFrom it
    // fights with swings that open in the air, and at the end it cheats.
    private static readonly float[] StandingJumps = { 1f, 2.2f, 3.4f, 4.6f, 5.8f }, RunningJumps = { 7.6f, 8.8f, 10f, 11.2f, 12.4f }, DodgedJumps = { 14.5f, 16.5f, 18.5f, 20.5f, 22.5f };
    private const float AirDodgeSeconds = 0.3f, GroundDodgeSeconds = 1.1f, AirSwingsFrom = 24.5f, ForgingFrom = 50f;
    // After the attack press: the jump peaks about when the basic attack's hitbox opens.
    private const float AirSwingJumpSeconds = 0.2f, KeySeconds = 0.08f;

    private float _jumpAt = -1f;
    private Vector3? _runTarget;
    private bool _isForging;

    protected override bool Play(float s)
    {
        if (s >= ForgingFrom) { Forge(); return false; }
        if (s >= AirSwingsFrom) return AirSwing();
        // The pillars stand between multiples of 12 m, so a run along one of those has nothing in its way.
        _runTarget ??= new Vector3(Mine.x > 0f ? -28f : 28f, Mine.y, Mathf.Round(Mine.z / 12f) * 12f);
        AimAt(_runTarget.Value);
        Set(Key.W, s > 7f && s < 13.4f);
        Press(Key.Space, "press.jump.standing", StandingJumps);
        Press(Key.Space, "press.jump.running", RunningJumps);
        Press(Key.Space, "press.jump.dodged", DodgedJumps);
        Press(Key.LeftShift, "press.dodge.air", DodgedJumps, AirDodgeSeconds);
        Press(Key.LeftShift, "press.dodge.ground", DodgedJumps, GroundDodgeSeconds);
        return false;
    }

    // The chase, with a jump under every swing so that its hitbox opens in mid-air.
    private bool AirSwing()
    {
        bool attack = Chase();
        // The hitbox opens in front of the character, so a person steps back from an opponent that stands against them.
        Set(Key.S, Vector3.Distance(Shown, Mine) < 1.5f);
        if (attack) _jumpAt = Time.unscaledTime + AirSwingJumpSeconds;
        Set(Key.Space, _jumpAt > 0f && Time.unscaledTime >= _jumpAt && Time.unscaledTime < _jumpAt + KeySeconds);
        return attack;
    }

    // A cheating client: it asks for a jump on every tick, past the check that drops the ones the server would refuse.
    private void Forge()
    {
        if (_isForging) return;
        _isForging = true;
        ReleaseAll();
        Stage.Log("server.rejections." + CountRejections());
        Stage.Me.Movement.SetInputProvider(new JumpEveryTick());
        Stage.Log("forge.start");
    }

    private int CountRejections()
    {
        // The server still writes to its log.
        using var log = new StreamReader(new FileStream(Path.Combine(Stage.Folder, "server.log"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        int count = 0;
        while (log.ReadLine() is { } line) if (line.Contains("Rejected ")) count++;
        return count;
    }

    private sealed class JumpEveryTick : ICharacterInputProvider
    {
        public MoveRequest GetMoveRequest() => new MoveRequest(0, 0, 0).WithJump();
        public bool TryConsumeAttackPress() => false;
    }
}
