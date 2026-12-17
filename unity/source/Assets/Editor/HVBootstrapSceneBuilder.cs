using System.IO;
using HOLLOWVEIL.Bootstrap;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace HOLLOWVEIL.EditorTools
{
    public static class HVBootstrapSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/HV_Bootstrap.unity";

        public static string BuildBootstrapScene()
        {
            // Create the Addressables settings asset and the empty local runtime catalog/settings
            // required by the Addressables runtime before it loads the hosted catalog.
            if (AddressableAssetSettingsDefaultObject.GetSettings(true) == null)
                throw new System.InvalidOperationException("Could not create Addressables settings for the bootstrap player.");
            AddressablesPlayerBuildResult addressablesResult;
            AddressableAssetSettings.BuildPlayerContent(out addressablesResult);
            if (addressablesResult == null || !string.IsNullOrEmpty(addressablesResult.Error))
                throw new System.InvalidOperationException("Bootstrap Addressables build failed: " +
                    (addressablesResult == null ? "no build result" : addressablesResult.Error));

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("BootstrapCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.035f, 0.05f, 1f);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camera.tag = "MainCamera";

            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            new GameObject("HV_BootstrapController").AddComponent<HVBootstrapController>();

            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Scenes"));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[HOLLOWVEIL] Bootstrap-only Android scene prepared: " + ScenePath);
            return ScenePath;
        }
    }
}
