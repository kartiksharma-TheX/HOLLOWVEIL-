using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HOLLOWVEIL.EditorTools
{
    // Headless Android build used by .github/workflows/build-android-apk.yml
    // game-ci buildMethod: HOLLOWVEIL.EditorTools.AndroidBuildPipeline.BuildAndroidFromCI
    //
    // Env:
    //   HV_ANDROID_FORMAT = apk only (sideload debug build; no AAB/Play Store output).
    //   HV_REQUIRE_ENTITY = 1 to fail if the locked model is not present and hash-matched.
    //       The Phase 1 workflow keeps the model excluded while its licence is unconfirmed.
    //   ANDROID_KEYSTORE_PATH / ANDROID_KEYSTORE_PASS / ANDROID_KEYALIAS_NAME / ANDROID_KEYALIAS_PASS
    //       optional; otherwise Unity's debug keystore signs this development build.
    //   HV_BAKE_LIGHTMAPS = 1 to bake lightmaps/probes before building (slow; off in CI).
    public static class AndroidBuildPipeline
    {
        private const string BundleId = "com.hollowveil.ninthfloor";
        private const string ProductName = "HOLLOWVEIL: The Ninth Floor";
        private const string BuildRoot = "Build/Android";

        [MenuItem("HOLLOWVEIL/Configure Android Player Settings")]
        public static void ConfigureMenu() { ConfigurePlayer(); AssetDatabase.SaveAssets(); }

        [MenuItem("HOLLOWVEIL/Build Android APK (local editor)")]
        public static void BuildApkMenu()
        {
            Environment.SetEnvironmentVariable("HV_ANDROID_FORMAT", "apk");
            BuildAndroidFromCI();
        }

        public static void BuildAndroidFromCI()
        {
            bool requireEntity = Environment.GetEnvironmentVariable("HV_REQUIRE_ENTITY") == "1";
            if (requireEntity)
            {
                string entityError;
                if (!BuildHyperRealChawl.VerifyEntityHash(true, out entityError))
                    throw new BuildFailedException(entityError);
            }

            ConfigurePlayer();
            string scene = HVBootstrapSceneBuilder.BuildBootstrapScene();
            MaybeBakeLighting();

            string format = (Environment.GetEnvironmentVariable("HV_ANDROID_FORMAT") ?? "apk").ToLowerInvariant();
            if (format != "apk")
                throw new BuildFailedException("Phase 1 produces a sideload APK only; AAB/Play Store output is out of scope.");

            Directory.CreateDirectory(BuildRoot);
            string output = Path.Combine(BuildRoot, "HOLLOWVEIL.apk");
            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.Android.splitApplicationBinary = false;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { scene },
                locationPathName = output,
                target = BuildTarget.Android,
                options = BuildOptions.Development | BuildOptions.AllowDebugging
            };

            BuildReport report = null;
            try
            {
                report = BuildPipeline.BuildPlayer(options);
                WriteBuildReport(report, output);
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException("Android build failed: " + report.summary.result +
                                                   " (" + report.summary.totalErrors + " errors)");
                Debug.Log("[HOLLOWVEIL] Android debug APK OK: " + output +
                          " (" + report.summary.totalSize + " bytes; " + report.summary.totalWarnings + " warnings)");
            }
            catch
            {
                if (report != null) WriteBuildReport(report, output);
                throw;
            }
        }

        private static void WriteBuildReport(BuildReport report, string output)
        {
            Directory.CreateDirectory(BuildRoot);
            var lines = new List<string>
            {
                "HOLLOWVEIL Unity Android build report",
                "Unity version: " + Application.unityVersion,
                "Target: Android ARM64 / debug APK",
                "Output: " + output,
                "APK exists: " + File.Exists(output)
            };

            if (report != null)
            {
                lines.Add("Result: " + report.summary.result);
                lines.Add("Build size bytes: " + report.summary.totalSize);
                lines.Add("Errors: " + report.summary.totalErrors);
                lines.Add("Warnings: " + report.summary.totalWarnings);
            }
            else
            {
                lines.Add("Result: BuildPlayer did not return a report.");
            }

            if (File.Exists(output)) lines.Add("APK file bytes: " + new FileInfo(output).Length);
            lines.Add("Bootstrap downloader code is present but uncompiled/unverified; no remote catalog or content is hosted.");
            lines.Add("Locked ghost: excluded until written licence confirmation.");
            File.WriteAllLines(Path.Combine(BuildRoot, "build-report.txt"), lines);

            string editorLog = Application.consoleLogPath;
            if (!string.IsNullOrEmpty(editorLog) && File.Exists(editorLog))
                File.Copy(editorLog, Path.Combine(BuildRoot, "Editor.log"), true);
        }

        public static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "HOLLOWVEIL";
            PlayerSettings.productName = ProductName;
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, BundleId);

            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29; // Android 10
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            PlayerSettings.Android.splitApplicationBinary = false;
            PlayerSettings.Android.useCustomKeystore = false;

            string keystore = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PATH");
            if (!string.IsNullOrEmpty(keystore) && File.Exists(keystore))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = keystore;
                PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASS") ?? "";
                PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("ANDROID_KEYALIAS_NAME") ?? "";
                PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("ANDROID_KEYALIAS_PASS") ?? "";
            }

            // Both input handlers so editor WASD/mouse testing and Android touch UI coexist.
            SetActiveInputHandlingBoth();
            ConfigureUrpIfPresent();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
        }

        private static void SetActiveInputHandlingBoth()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop != null) { prop.intValue = 2; so.ApplyModifiedPropertiesWithoutUndo(); } // 2 = Both
        }

        private static void ConfigureUrpIfPresent()
        {
            string[] guids = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset");
            UniversalRenderPipelineAsset rp = null;
            if (guids.Length > 0)
                rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));

            if (rp == null)
            {
                // Auto-create the URP 17 pipeline so CI never needs a human in the Editor:
                // Vulkan + Linear (set above), HDR on, depth texture for SSAO/focus-hunt,
                // 35 m shadows, 2 cascades, MSAA 2x, render scale 0.9 for mobile ARM64.
                Directory.CreateDirectory(Path.Combine(Application.dataPath, "Settings"));
                var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                rendererData.name = "HV_UniversalRenderer";
                AssetDatabase.CreateAsset(rendererData, "Assets/Settings/HV_UniversalRenderer.asset");

                rp = UniversalRenderPipelineAsset.Create(rendererData);
                rp.name = "HV_URP_HighFidelity";
                rp.supportsHDR = true;
                rp.supportsCameraDepthTexture = true;
                rp.supportsCameraOpaqueTexture = false;
                rp.msaaSampleCount = 2;
                rp.renderScale = 0.9f;
                rp.shadowDistance = 35f;
                rp.shadowCascadeCount = 2;
                rp.colorGradingMode = ColorGradingMode.HighDynamicRange;
                AssetDatabase.CreateAsset(rp, "Assets/Settings/HV_URP_HighFidelity.asset");
                Debug.Log("[HOLLOWVEIL] Created URP asset Assets/Settings/HV_URP_HighFidelity.asset. " +
                          "Add the Screen Space Ambient Occlusion renderer feature to HV_UniversalRenderer in the Editor " +
                          "(its type is internal to URP, so it is not auto-created here); depth texture is already enabled for it.");
            }
            if (rp != null) GraphicsSettings.defaultRenderPipeline = rp;
        }

        private static void MaybeBakeLighting()
        {
            if (Environment.GetEnvironmentVariable("HV_BAKE_LIGHTMAPS") != "1") return;
            Debug.Log("[HOLLOWVEIL] Baking lightmaps / probes (HV_BAKE_LIGHTMAPS=1)...");
            Lightmapping.Bake();
        }

    }
}
