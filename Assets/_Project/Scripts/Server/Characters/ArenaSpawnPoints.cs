using UnityEngine;

namespace ProjectS.Server.Characters
{
    /// <summary>Lists where characters appear in the arena. Lives on a server-only object of the arena scene.</summary>
    public sealed class ArenaSpawnPoints : MonoBehaviour
    {
        [SerializeField]
        [Tooltip(
            "Child transforms where characters appear, used in this order and from the first again after the last."
        )]
        private Transform[] _points;

        public Pose[] GetPoses()
        {
            var poses = new Pose[_points.Length];
            for (int i = 0; i < _points.Length; i++)
            {
                poses[i] = new Pose(_points[i].position, _points[i].rotation);
            }

            return poses;
        }
    }
}
