using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectS.Editor.Build
{
    /// <summary>
    /// Removes every scene object that carries a debug UI component from the scenes of a release build, so release
    /// builds hold neither a missing script nor the debug layout it references (unity-ui-toolkit Rule 10).
    /// The Editor and development builds keep the objects, which is how the debug panels register themselves.
    /// Bump the callback version whenever this logic changes, so Unity stops reusing scenes it processed before.
    /// </summary>
    [BuildCallbackVersion(1)]
    internal sealed class DebugUIBuildStep : IProcessSceneWithReport
    {
        // Matched by name, because the Editor layer must not reference the Client debug assembly.
        private const string DebugAssemblyName = "ProjectS.Client.UI.Debug";

        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            // Unity passes no report when it processes the scene to enter Play Mode.
            if (report == null)
            {
                return;
            }

            StripDebugObjects(scene.GetRootGameObjects(), report.summary.options);
        }

        /// <summary>
        /// Destroys, in a build without <see cref="BuildOptions.Development"/>, every object under the given roots
        /// that carries a component from the debug UI assembly. Other objects are left as they are.
        /// </summary>
        internal static void StripDebugObjects(IReadOnlyList<GameObject> roots, BuildOptions options)
        {
            if ((options & BuildOptions.Development) != 0)
            {
                return;
            }

            foreach (GameObject root in roots)
            {
                foreach (Component component in root.GetComponentsInChildren<Component>(includeInactive: true))
                {
                    // A parent destroyed earlier in this loop has already taken its children with it.
                    if (component != null && IsDebugComponent(component))
                    {
                        Object.DestroyImmediate(component.gameObject);
                    }
                }
            }
        }

        private static bool IsDebugComponent(Component component)
        {
            return component.GetType().Assembly.GetName().Name == DebugAssemblyName;
        }
    }
}
