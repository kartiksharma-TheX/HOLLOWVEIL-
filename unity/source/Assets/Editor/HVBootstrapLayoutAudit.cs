using System;
using System.IO;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Build.Layout;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace HOLLOWVEIL.EditorTools
{
    // Isolated bootstrap-only diagnostic. The runner sparse-checks out no game asset files.
    // It is not a content release and never uploads a BuildLayout or any other file.
    public static class HVBootstrapLayoutAudit
    {
        private static void Line(string text) { Debug.Log("[HV_LAYOUT] " + text); }

        public static void Run()
        {
            Line("mode=bootstrap-only; no game asset checkout; publication=disabled");
            var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            if (settings == null) throw new BuildFailedException("[HV_LAYOUT] Cannot create Addressables settings");
            int entries = 0;
            foreach (var group in settings.groups)
            {
                if (group == null) continue;
                foreach (var entry in group.entries)
                {
                    entries++;
                    Line("prebuild_entry=" + entry.AssetPath + "; ledger_id=UNMATCHED; approval=NOT_VERIFIED");
                }
            }
            Line("prebuild_entries=" + entries);
            if (entries != 0)
                throw new BuildFailedException("[HV_LAYOUT] Non-empty Addressables entries blocked before build; no content is approved.");

            ProjectConfigData.GenerateBuildLayout = true;
            ProjectConfigData.BuildLayoutReportFileFormat = ProjectConfigData.ReportFileFormat.JSON;
            string layoutPath = Path.Combine(Addressables.LibraryPath, "buildlayout.json");
            if (File.Exists(layoutPath)) File.Delete(layoutPath);
            AddressablesPlayerBuildResult result;
            AddressableAssetSettings.BuildPlayerContent(out result);
            if (result == null || !String.IsNullOrEmpty(result.Error))
                throw new BuildFailedException("[HV_LAYOUT] Addressables build failed: " + (result == null ? "no result" : result.Error));
            Line("addressables_build=success");
            Line("layout_location=unity/source/" + layoutPath);
            if (!File.Exists(layoutPath))
                throw new BuildFailedException("[HV_LAYOUT] Addressables build returned success but no fresh BuildLayout was generated.");
            var layout = BuildLayout.Open(layoutPath, false, false);
            if (layout == null || !layout.ReadFull() || !String.IsNullOrEmpty(layout.BuildError))
                throw new BuildFailedException("[HV_LAYOUT] BuildLayout could not be read or reports an error.");
            int bundles = 0, assets = 0;
            ulong bytes = 0, uncompressed = 0;
            try
            {
                foreach (var bundle in BuildLayoutHelpers.EnumerateBundles(layout))
                {
                    if (bundle == null || bundle.Files == null || bundle.Files.Count == 0)
                        throw new BuildFailedException("[HV_LAYOUT] BuildLayout contains an incomplete bundle.");
                    bundles++;
                    bytes += bundle.FileSize;
                    uncompressed += bundle.UncompressedFileSize;
                    Line("bundle=" + bundle.Name + "; file_bytes=" + bundle.FileSize + "; layout_uncompressed_bytes=" + bundle.UncompressedFileSize);
                    if (bundle.FileSize >= 200000000)
                        throw new BuildFailedException("[HV_LAYOUT] Bundle exceeds strict <200000000 limit.");
                    foreach (var file in bundle.Files)
                    {
                        if (file == null || file.Assets == null || file.OtherAssets == null)
                            throw new BuildFailedException("[HV_LAYOUT] Incomplete bundle asset data.");
                        if (file.MonoScriptCount != 0)
                            throw new BuildFailedException("[HV_LAYOUT] Unmapped script content in bundle is blocked.");
                        foreach (var asset in file.Assets)
                        {
                            assets++;
                            Line("explicit_asset=" + (asset == null ? "MISSING" : asset.AssetPath) + "; ledger_id=UNMATCHED; licence=UNVERIFIED; approval=NOT_APPROVED");
                        }
                        foreach (var asset in file.OtherAssets)
                        {
                            assets++;
                            Line("implicit_asset=" + (asset == null ? "MISSING" : asset.AssetPath) + "; ledger_id=UNMATCHED; licence=UNVERIFIED; approval=NOT_APPROVED");
                        }
                    }
                }
                Line("bundle_count=" + bundles + "; included_asset_count=" + assets + "; total_bundle_file_bytes=" + bytes + "; layout_uncompressed_bytes=" + uncompressed);
            }
            finally { layout.Close(); }
            // This diagnostic has no individually approved content. Any dependency is forbidden;
            // zero bundles still means bootstrap-only, not a playable release.
            if (assets != 0 || bundles != 0)
                throw new BuildFailedException("[HV_LAYOUT] Built-in/unapproved content encountered; approval gate FAILED, nothing published.");
            Line("dependency_mapping=empty; content_release=NOT_PLAYABLE; publication=disabled");
        }
    }
}
