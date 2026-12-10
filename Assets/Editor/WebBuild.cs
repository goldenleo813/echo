using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using Unity.Scripting.LifecycleManagement;

namespace Echo.EditorTools
{
    // Builds the browser version for itch.io (Echo > Build WebGL for itch.io).
    // itch.io serves files without Content-Encoding headers, so the build is gzip-compressed
    // with Unity's decompression fallback: the loader unpacks it in JavaScript.
    [NoAutoStaticsCleanup]
    public static class WebBuild
    {
        public const string OutputDir = "Builds/WebGL";
        public const int Width = 960, Height = 540;    // also the embed size to set on itch.io

        [MenuItem("Echo/Build WebGL for itch.io")]
        public static void BuildFromMenu()
        {
            var result = Build();
            EditorUtility.DisplayDialog("Echo", result, "OK");
        }

        public static string Build()
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.template = "APPLICATION:Default";
            PlayerSettings.defaultWebScreenWidth = Width;
            PlayerSettings.defaultWebScreenHeight = Height;

            if (Directory.Exists(OutputDir)) Directory.Delete(OutputDir, true);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Echo.unity" },
                locationPathName = OutputDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            });
            var s = report.summary;
            return $"result={s.result} errors={s.totalErrors} warnings={s.totalWarnings} size={s.totalSize} time={s.totalTime} path={s.outputPath}";
        }
    }
}
