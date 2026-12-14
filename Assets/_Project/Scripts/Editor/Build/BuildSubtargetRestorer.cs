using UnityEditor;

namespace ProjectS.Editor.Build
{
    /// <summary>
    /// Puts back the Editor's standalone subtarget on the next Editor update. Changing it makes the Editor compile the scripts again, so
    /// done at once the reload would cut off the reply to the unity command that started the build.
    /// </summary>
    internal sealed class BuildSubtargetRestorer
    {
        private readonly StandaloneBuildSubtarget _subtarget;

        private BuildSubtargetRestorer(StandaloneBuildSubtarget subtarget)
        {
            _subtarget = subtarget;
        }

        /// <summary>Schedules the restore of a subtarget for the next Editor update.</summary>
        /// <param name="subtarget">The subtarget the Editor had before the build.</param>
        public static void RestoreLater(StandaloneBuildSubtarget subtarget)
        {
            var restorer = new BuildSubtargetRestorer(subtarget);
            EditorApplication.delayCall += restorer.OnDelayCall;
        }

        private void OnDelayCall()
        {
            EditorApplication.delayCall -= OnDelayCall;
            EditorUserBuildSettings.standaloneBuildSubtarget = _subtarget;
        }
    }
}
