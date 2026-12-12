using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SwipeClean.Editor.Build
{
    public static class BuildCommand
    {
        private static readonly string[] PlayerScenes =
        {
            "Assets/SwipeClean/Scenes/Boot.unity",
            "Assets/SwipeClean/Scenes/Frontend.unity",
            "Assets/SwipeClean/Scenes/Gameplay.unity"
        };

        [MenuItem("SwipeClean/Build/Android Development")]
        public static void BuildAndroidDevelopment() => BuildAndroid(true);

        [MenuItem("SwipeClean/Build/Android Release")]
        public static void BuildAndroidRelease() => BuildAndroid(false);

        public static void BuildAndroidM1Candidate()
        {
            var output = Path.GetFullPath($"Builds/Android/SwipeClean-{PlayerSettings.bundleVersion}-m1.apk");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            Build(BuildTarget.Android, output, BuildOptions.Development);
        }

        [MenuItem("SwipeClean/Build/Android M1 Diagnostics")]
        public static void BuildAndroidM1Diagnostics()
        {
            var target = NamedBuildTarget.Android;
            var applicationId = PlayerSettings.GetApplicationIdentifier(target);
            var productName = PlayerSettings.productName;
            var version = PlayerSettings.bundleVersion;
            var versionCode = PlayerSettings.Android.bundleVersionCode;
            try
            {
                PlayerSettings.SetApplicationIdentifier(target, "com.example.swipeclean.m1diagnostics");
                PlayerSettings.productName = "SwipeClean M1 Diagnostics";
                PlayerSettings.bundleVersion = $"{version}-m1diag.1";
                PlayerSettings.Android.bundleVersionCode = 100000 + versionCode;
                var output = Path.GetFullPath($"Builds/Android/SwipeClean-{PlayerSettings.bundleVersion}.apk");
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                Build(BuildTarget.Android, output, BuildOptions.Development,
                    new[] { "SWIPECLEAN_M1_DIAGNOSTICS" });
            }
            finally
            {
                PlayerSettings.SetApplicationIdentifier(target, applicationId);
                PlayerSettings.productName = productName;
                PlayerSettings.bundleVersion = version;
                PlayerSettings.Android.bundleVersionCode = versionCode;
                AssetDatabase.SaveAssets();
            }
        }

        [MenuItem("SwipeClean/Build/iOS Development Export")]
        public static void BuildIosDevelopment() => BuildIos(true);

        public static void BuildAndroid(bool development)
        {
            var suffix = development ? "development" : "release";
            var output = Path.GetFullPath($"Builds/Android/SwipeClean-{suffix}.apk");
            Directory.CreateDirectory(Path.GetDirectoryName(output) ?? "Builds/Android");
            var options = development
                ? BuildOptions.Development | BuildOptions.AllowDebugging
                : BuildOptions.None;
            Build(BuildTarget.Android, output, options);
        }

        public static void BuildIos(bool development)
        {
            var suffix = development ? "development" : "release";
            var output = Path.GetFullPath($"Builds/iOS/{suffix}");
            Directory.CreateDirectory(output);
            var options = development ? BuildOptions.Development | BuildOptions.ConnectWithProfiler : BuildOptions.None;
            Build(BuildTarget.iOS, output, options);
        }

        private static void Build(BuildTarget target, string outputPath, BuildOptions options, string[] extraDefines = null)
        {
            for (var i = 0; i < PlayerScenes.Length; i++)
            {
                if (!File.Exists(PlayerScenes[i]))
                {
                    throw new BuildFailedException($"Required scene is missing: {PlayerScenes[i]}. Run SwipeClean > Project > Configure Project.");
                }
            }

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = PlayerScenes,
                target = target,
                locationPathName = outputPath,
                options = options,
                extraScriptingDefines = extraDefines ?? Array.Empty<string>()
            });

            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new BuildFailedException($"{target} build failed: {report.summary.result} ({report.summary.totalErrors} errors).");
            }

            Debug.Log($"[SwipeClean] {target} build succeeded: {outputPath} ({report.summary.totalSize} bytes).");
        }
    }
}
