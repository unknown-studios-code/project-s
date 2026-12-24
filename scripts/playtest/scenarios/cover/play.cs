public sealed class Scenario : PlayScenario
{
    // In seconds: it stands against a pillar with the opponent on the other side and lets it swing, from SwingsFrom it swings
    // back, since an opponent under attack only dodges, and from OpenFrom it leaves the pillar and they fight in the open, to
    // prove that the same swings hit there.
    private const float SwingsFrom = 10f, OpenFrom = 19f;
    // The pillars stand halfway between multiples of 12 m. This far from the middle of one, a body touches it.
    private const float PillarSpacingMeters = 12f, CoverMeters = 1.25f, OpenMeters = 5f;

    private Vector3? _pillar, _wayOut;
    private bool _hasLeft;

    protected override bool Play(float s) => s < OpenFrom ? Cover(s) : Leave() && Chase();

    // Keeps the pillar between the two: it stands at the face opposite the opponent, who walks up to the other one.
    private bool Cover(float s)
    {
        _pillar ??= new Vector3(MiddleOfPillar(Mine.x), Mine.y, MiddleOfPillar(Mine.z));
        Vector3 away = _pillar.Value - Shown, from = Mine - _pillar.Value;
        Vector3 face = Mathf.Abs(away.x) > Mathf.Abs(away.z) ? Vector3.right * Mathf.Sign(away.x) : Vector3.forward * Mathf.Sign(away.z);
        float turn = Vector3.SignedAngle(from, face, Vector3.up);
        // Around the corners first, wide enough not to walk into them.
        Vector3 place = _pillar.Value + (Mathf.Abs(turn) < 35f ? face * CoverMeters : Quaternion.Euler(0f, Mathf.Sign(turn) * 35f, 0f) * new Vector3(from.x, 0f, from.z).normalized * 2f);
        place.y = Mine.y;
        bool isThere = Vector3.Distance(place, Mine) < 0.2f;
        float error = AimAt(isThere ? Shown : place);
        Set(Key.W, !isThere && Mathf.Abs(error) < 25f);
        return isThere && s > SwingsFrom && Vector3.Distance(Shown, Mine) < 2.9f && SwingAt(error);
    }

    // Walks off to the side, where the opponent can follow: from behind the pillar it would only walk into it.
    private bool Leave()
    {
        Vector3 from = Mine - _pillar.Value;
        _hasLeft |= new Vector2(from.x, from.z).magnitude > OpenMeters;
        if (_hasLeft) return true;
        _wayOut ??= Vector3.Cross(Vector3.up, from).normalized;
        float error = AimAt(_pillar.Value + _wayOut.Value * (OpenMeters + 1f));
        Set(Key.W, Mathf.Abs(error) < 25f);
        return false;
    }

    private static float MiddleOfPillar(float value) => (Mathf.Floor(value / PillarSpacingMeters) + 0.5f) * PillarSpacingMeters;
}
