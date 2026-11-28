using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Aerofield.Editor
{
    /// <summary>
    /// Headless CLI WebGL builder for AEROFIELD Unity.
    /// Run: Unity -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod Aerofield.Editor.WebGLBuilder.BuildWebGL
    /// </summary>
    public static class WebGLBuilder
    {
        public static void BuildWebGL()
        {
            string outDir = Path.GetFullPath("Builds/WebGL");
            Directory.CreateDirectory(outDir);

            // Disable built-in .br/.gz compression so Cloudflare Tunnel handles Brotli/Gzip transparently
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.threadsSupport = false;
            PlayerSettings.companyName = "PeterHung";
            PlayerSettings.productName = "AEROFIELD Unity";
            PlayerSettings.runInBackground = true;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"WebGL build failed: {report.summary.result} ({report.summary.totalErrors} errors)");
                EditorApplication.Exit(1);
                return;
            }

            Debug.Log($"WebGL build succeeded: {outDir} ({report.summary.totalSize / (1024f * 1024f):F2} MB)");
        }
    }
}
