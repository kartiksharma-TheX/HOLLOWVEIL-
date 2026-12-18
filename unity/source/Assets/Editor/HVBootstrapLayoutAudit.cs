using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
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

        private static string FileHash(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        // Do not infer bundle counts from an absent layout. Only an empty entry set
        // and no local bundle files permit the bootstrap-only no-content outcome.
        private static string Classify(int entryCount, int layoutCount, int bundleFiles)
        {
            if (layoutCount > 0) return "PARSE_LAYOUT";
            if (entryCount == 0 && bundleFiles == 0) return "NO_ADDRESSABLE_CONTENT";
            return "REQUIRE_BUILD_LAYOUT";
        }

        private static void CheckClassification()
        {
            if (Classify(0, 0, 0) != "NO_ADDRESSABLE_CONTENT" ||
                Classify(1, 0, 0) != "REQUIRE_BUILD_LAYOUT" ||
                Classify(0, 0, 1) != "REQUIRE_BUILD_LAYOUT" ||
                Classify(0, 1, 0) != "PARSE_LAYOUT")
                throw new BuildFailedException("[HV_LAYOUT] Bootstrap classification self-test failed.");
            Line("classification_self_test=passed; cases=4");
        }

        public static void Run()
        {
            Line("mode=bootstrap-only; no game asset checkout; publication=disabled");
            CheckClassification();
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

            // Addressables 2.10.3 exposes this editor project setting publicly.
            ProjectConfigData.GenerateBuildLayout = true;
            ProjectConfigData.BuildLayoutReportFileFormat = ProjectConfigData.ReportFileFormat.JSON;
            Line("debug_build_layout_enabled=" + ProjectConfigData.GenerateBuildLayout +
                 "; report_format=" + ProjectConfigData.BuildLayoutReportFileFormat);
            if (!ProjectConfigData.GenerateBuildLayout)
                throw new BuildFailedException("[HV_LAYOUT] Debug Build Layout generation is disabled.");

            string layoutPath = Path.Combine(Addressables.LibraryPath, "buildlayout.json");
            string reportsPath = Addressables.BuildReportPath;
            if (File.Exists(layoutPath)) File.Delete(layoutPath);
            Line("stale_legacy_layout_removed=" + !File.Exists(layoutPath));
            // Keep any timestamped reports, but remember their hashes so only new or
            // changed reports can be selected. CI normally starts with an empty Library.
            var previous = new Dictionary<string, string>(StringComparer.Ordinal);
            if (Directory.Exists(reportsPath))
                foreach (string path in Directory.GetFiles(reportsPath, "buildlayout_*.json"))
                    previous[path] = FileHash(path);
            Line("existing_timestamped_reports=" + previous.Count);
            AddressablesPlayerBuildResult result;
            AddressableAssetSettings.BuildPlayerContent(out result);
            if (result == null || !String.IsNullOrEmpty(result.Error))
                throw new BuildFailedException("[HV_LAYOUT] Addressables build failed: " + (result == null ? "no result" : result.Error));
            Line("addressables_build=success");
            var fresh = new List<string>();
            if (File.Exists(layoutPath)) fresh.Add(layoutPath);
            if (Directory.Exists(reportsPath))
                foreach (string path in Directory.GetFiles(reportsPath, "buildlayout_*.json"))
                {
                    string oldHash;
                    if (!previous.TryGetValue(path, out oldHash) || oldHash != FileHash(path)) fresh.Add(path);
                }
            Line("fresh_layout_candidates=" + fresh.Count);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            int bundleFiles = Directory.GetFiles(projectRoot, "*.bundle", SearchOption.AllDirectories).Length;
            Line("local_bundle_files=" + bundleFiles);
            string classification = Classify(entries, fresh.Count, bundleFiles);
            if (classification == "NO_ADDRESSABLE_CONTENT")
            {
                Line("status=NO_ADDRESSABLE_CONTENT; layout=NOT_GENERATED; content_available=false; publication=disabled");
                return;
            }
            if (classification == "REQUIRE_BUILD_LAYOUT")
                throw new BuildFailedException("[HV_LAYOUT] Content entries or bundle files require a fresh BuildLayout.");
            // 2.10.3 normally writes a timestamped report and a legacy copy.
            // Refuse ambiguous mismatching fresh reports instead of guessing.
            string chosen = fresh[0];
            string digest = FileHash(chosen);
            foreach (string candidate in fresh)
                if (FileHash(candidate) != digest)
                    throw new BuildFailedException("[HV_LAYOUT] Fresh BuildLayout files disagree; cannot select safely.");
            Line("layout_location=unity/source/" + chosen + "; sha256=" + digest);
            var layout = BuildLayout.Open(chosen, false, false);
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
            Line("status=NO_ADDRESSABLE_CONTENT; dependency_mapping=empty; content_available=false; publication=disabled");
        }
    }
}
