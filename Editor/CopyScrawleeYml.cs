using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace Scrawlee.Editor
{
    /// <summary>
    /// WebGL builds: copies <c>Assets/scrawlee.yml</c> into the build folder,
    /// next to index.html, where Scrawlee (and the local mode of Build and Run)
    /// reads it.
    /// </summary>
    public static class CopyScrawleeYml
    {
        const string Source = "Assets/scrawlee.yml";

        [PostProcessBuild(1)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.WebGL) return;
            if (!File.Exists(Source))
            {
                Debug.LogWarning("Scrawlee: no Assets/scrawlee.yml, so this build declares no cloud data.");
                return;
            }
            File.Copy(Source, Path.Combine(path, "scrawlee.yml"), true);
        }
    }
}
