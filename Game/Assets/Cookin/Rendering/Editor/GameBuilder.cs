using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace Cookin.Rendering.Editor
{
    /// <summary>Builds a normal Windows program or a web page, in Game/Builds.</summary>
    public static class GameBuilder
    {
        const string Program = "Builds/Cooking Simulator.exe", WebPage = "Builds/Web";

        [MenuItem("Cooking Simulator/Build Windows Game")]
        public static string Build() => Build(Program, BuildTarget.StandaloneWindows64);

        [MenuItem("Cooking Simulator/Build Web Version")]
        public static string BuildWeb()
        {
            PlayerSettings.WebGL.template = "PROJECT:CookingSimulator";
            // GitHub Pages does not announce compressed files, so the page unpacks them itself.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.initialMemorySize = 256;
            // Speed matters more than download size here. The slower "LTO" build was tried and gained nothing. Needs Chrome or Edge 91, Firefox 89 or Safari 16.4, or newer.
            PlayerSettings.WebGL.wasm2023 = true;
            EditorUserBuildSettings.SetPlatformSettings("WebGL", "CodeOptimization", "RuntimeSpeed");
            return Build(WebPage, BuildTarget.WebGL);
        }

        static string Build(string where, BuildTarget target)
        {
            PlayerSettings.productName = "Cooking Simulator";
            BuildReport report = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, where, target, BuildOptions.None);
            BuildSummary summary = report.summary;
            return $"{summary.result}: {Path.GetFullPath(where)}, {summary.totalErrors} errors, {summary.totalTime.TotalSeconds:F0} s";
        }
    }
}
