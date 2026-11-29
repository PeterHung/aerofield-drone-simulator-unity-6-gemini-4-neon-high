using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aerofield.Editor
{
    /// <summary>
    /// Headless CLI WebGL builder for AEROFIELD Unity.
    /// Run: Unity -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod Aerofield.Editor.WebGLBuilder.BuildWebGL
    /// </summary>
    public static class WebGLBuilder
    {
        private static void EnsureResourceMaterials()
        {
            const string dir = "Assets/Resources/Materials";
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(dir))
                AssetDatabase.CreateFolder("Assets/Resources", "Materials");

            CreateMatIfMissing(dir + "/DefaultLit.mat", "Standard");
            CreateMatIfMissing(dir + "/DefaultUnlit.mat", "Unlit/Color");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void CreateMatIfMissing(string path, string shaderName)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            Shader s = Shader.Find(shaderName);
            if (s == null) return;
            var mat = new Material(s);
            AssetDatabase.CreateAsset(mat, path);
        }

        public static void BuildWebGL()
        {
            EnsureResourceMaterials();

            string outDir = Path.GetFullPath("Builds/WebGL");
            if (Directory.Exists(outDir))
                Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);

            // Disable built-in .br/.gz compression so Cloudflare Tunnel handles Brotli/Gzip transparently
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.threadsSupport = false;
            PlayerSettings.WebGL.template = "APPLICATION:Minimal";
            PlayerSettings.companyName = "PeterHung";
            PlayerSettings.productName = "AEROFIELD Unity";
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultWebScreenWidth = 1440;
            PlayerSettings.defaultWebScreenHeight = 900;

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
            WriteResponsiveIndexHtml(Path.Combine(outDir, "index.html"));
        }

        private static void WriteResponsiveIndexHtml(string htmlPath)
        {
            const string html = @"<!DOCTYPE html>
<html lang=""zh-Hant"">
<head>
  <meta charset=""utf-8"">
  <meta name=""viewport"" content=""width=device-width, initial-scale=1.0, user-scalable=no"">
  <title>AEROFIELD · Unity 6 無人多旋翼機基本級術科模擬器</title>
  <style>
    html, body { margin: 0; padding: 0; width: 100%; height: 100%; overflow: hidden; background: #1f373e; font-family: -apple-system, BlinkMacSystemFont, 'Noto Sans TC', sans-serif; }
    #unity-canvas { width: 100vw; height: 100vh; display: block; background: #1f373e; }
    #loading { position: fixed; inset: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; color: #f3f5f0; gap: 14px; background: #1f373e; z-index: 10; }
    .bar-bg { width: 280px; height: 8px; border-radius: 999px; background: rgba(255,255,255,0.16); overflow: hidden; }
    .bar-fill { width: 0%; height: 100%; background: #ea773d; transition: width 0.15s ease; }
  </style>
</head>
<body>
  <div id=""loading"">
    <div style=""font-size:22px;font-weight:700;letter-spacing:0.06em;"">AEROFIELD · Unity 6</div>
    <div style=""font-size:13px;color:#b8cfc7;"">正在載入無人多旋翼機基本級術科模擬器…</div>
    <div class=""bar-bg""><div id=""bar"" class=""bar-fill""></div></div>
  </div>
  <canvas id=""unity-canvas"" tabindex=""-1""></canvas>
  <script src=""Build/WebGL.loader.js""></script>
  <script>
    const bar = document.getElementById('bar');
    const loading = document.getElementById('loading');
    createUnityInstance(document.querySelector('#unity-canvas'), {
      arguments: [],
      dataUrl: 'Build/WebGL.data',
      frameworkUrl: 'Build/WebGL.framework.js',
      codeUrl: 'Build/WebGL.wasm',
      streamingAssetsUrl: 'StreamingAssets',
      companyName: 'PeterHung',
      productName: 'AEROFIELD Unity',
      productVersion: '1.0.0',
    }, (progress) => {
      bar.style.width = Math.round(progress * 100) + '%';
    }).then(() => {
      loading.style.display = 'none';
    }).catch((msg) => {
      loading.innerHTML = '<div style=""color:#ffb4a2"">載入失敗：' + msg + '</div>';
    });
  </script>
</body>
</html>";
            File.WriteAllText(htmlPath, html);
        }
    }
}
