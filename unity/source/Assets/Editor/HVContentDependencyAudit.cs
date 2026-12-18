using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Build.Layout;
using UnityEngine.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEngine;

namespace HOLLOWVEIL.EditorTools
{
    // Conservative preflight only. This is not an authorization to publish:
    // the actual built bundle layout still needs independent verification.
    public static class HVContentDependencyAudit
    {
        [Serializable] private sealed class Plan { public AssetApproval[] assets; }
        [Serializable] private sealed class AssetApproval
        {
            public string path;
            public string sha256;
            public string asset_id;
            public string name;
            public string author;
            public string licence;
            public string source_url;
            public string preview_url;
            public string approval_reference;
            public string notice;
            public long size_bytes;
            public bool approved;
        }

        // Build locally only after the approval audit. No publishing is performed here.
        // A separate verified bundle-layout and catalog gate is still required.
        public static void BuildApprovedContentForCI()
        {
            AuditForCI();
            ProjectConfigData.GenerateBuildLayout = true;
            ProjectConfigData.BuildLayoutReportFileFormat = ProjectConfigData.ReportFileFormat.JSON;
            string layoutPath = Path.Combine(Addressables.LibraryPath, "buildlayout.json");
            if (File.Exists(layoutPath)) File.Delete(layoutPath); // never validate an old build
            AddressablesPlayerBuildResult result;
            AddressableAssetSettings.BuildPlayerContent(out result);
            if (result == null || !String.IsNullOrEmpty(result.Error))
                throw new BuildFailedException("Addressables build failed: " +
                    (result == null ? "no result" : result.Error));
            ExportBuildLayout(layoutPath);
            Debug.Log("[HOLLOWVEIL] Local Addressables build completed. Layout MUST pass the offline audit; nothing published.");
        }

        [Serializable] private sealed class LayoutAsset { public string path; public string kind; }
        [Serializable] private sealed class LayoutBundle
        {
            public string name;
            public long layout_size_bytes;
            public List<LayoutAsset> assets = new List<LayoutAsset>();
        }
        [Serializable] private sealed class LayoutExport
        {
            public string format = "hollowveil-buildlayout-v1";
            public string source = "Unity Addressables BuildLayout";
            public bool complete;
            public List<LayoutBundle> bundles = new List<LayoutBundle>();
        }

        private static void ExportBuildLayout(string path)
        {
            if (!File.Exists(path)) throw new BuildFailedException("Fresh Addressables BuildLayout was not generated.");
            var layout = BuildLayout.Open(path, false, false);
            if (layout == null || !layout.ReadFull() || !String.IsNullOrEmpty(layout.BuildError))
                throw new BuildFailedException("BuildLayout could not be read or reports an error.");
            var export = new LayoutExport();
            try
            {
                foreach (var bundle in BuildLayoutHelpers.EnumerateBundles(layout))
                {
                    if (bundle == null || bundle.Files == null || bundle.Files.Count == 0 || bundle.FileSize > Int64.MaxValue)
                        throw new BuildFailedException("BuildLayout contains an incomplete bundle.");
                    var output = new LayoutBundle { name = bundle.Name, layout_size_bytes = (long)bundle.FileSize };
                    foreach (var file in bundle.Files)
                    {
                        if (file == null || file.Assets == null || file.OtherAssets == null || file.MonoScriptCount != 0)
                            throw new BuildFailedException("BuildLayout contains unauditable file or script data.");
                        foreach (var asset in file.Assets)
                        {
                            if (asset == null || String.IsNullOrEmpty(asset.AssetPath))
                                throw new BuildFailedException("BuildLayout contains an explicit asset without a path.");
                            output.assets.Add(new LayoutAsset { path = asset.AssetPath, kind = "explicit" });
                        }
                        foreach (var asset in file.OtherAssets)
                        {
                            if (asset == null || String.IsNullOrEmpty(asset.AssetPath))
                                throw new BuildFailedException("BuildLayout contains an implicit asset without a path.");
                            output.assets.Add(new LayoutAsset { path = asset.AssetPath, kind = "implicit" });
                        }
                    }
                    if (output.assets.Count == 0) throw new BuildFailedException("BuildLayout contains an unauditable empty bundle.");
                    export.bundles.Add(output);
                }
                if (export.bundles.Count == 0) throw new BuildFailedException("BuildLayout contains no bundles.");
                export.complete = true;
                Directory.CreateDirectory("Build/ContentAudit");
                File.WriteAllText("Build/ContentAudit/layout.json", JsonUtility.ToJson(export, true));
            }
            finally { layout.Close(); }
        }

        private static bool IsHttps(string value)
        {
            Uri uri;
            return !String.IsNullOrEmpty(value) && Uri.TryCreate(value, UriKind.Absolute, out uri) &&
                   uri.Scheme == Uri.UriSchemeHttps && String.IsNullOrEmpty(uri.UserInfo);
        }

        // Strict RFC-4180-style parser: reject malformed CSV instead of guessing approval status.
        private static Dictionary<string, Dictionary<string, string>> ReadLedger(string path)
        {
            if (!File.Exists(path)) throw new BuildFailedException("Missing asset ledger.");
            string csv = File.ReadAllText(path).TrimStart('\uFEFF');
            var records = new List<List<string>>();
            var record = new List<string>();
            var cell = new System.Text.StringBuilder();
            bool quoted = false, closedQuote = false;
            for (int i = 0; i < csv.Length; i++)
            {
                char c = csv[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < csv.Length && csv[i + 1] == '"') { cell.Append('"'); i++; }
                        else { quoted = false; closedQuote = true; }
                    }
                    else cell.Append(c);
                }
                else if (c == '"')
                {
                    if (cell.Length != 0 || closedQuote) throw new BuildFailedException("Malformed ledger CSV.");
                    quoted = true;
                }
                else if (c == ',' || c == '\n' || c == '\r')
                {
                    record.Add(cell.ToString()); cell.Length = 0; closedQuote = false;
                    if (c == '\n' || c == '\r')
                    {
                        if (c == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n') i++;
                        records.Add(record); record = new List<string>();
                    }
                }
                else
                {
                    if (closedQuote) throw new BuildFailedException("Malformed ledger CSV.");
                    cell.Append(c);
                }
            }
            if (quoted) throw new BuildFailedException("Malformed ledger CSV.");
            if (cell.Length > 0 || record.Count > 0 || closedQuote) { record.Add(cell.ToString()); records.Add(record); }
            if (records.Count == 0) throw new BuildFailedException("Empty asset ledger.");
            var header = records[0];
            string[] required = { "asset_id", "name", "author", "licence", "source_url", "tier", "approval_status" };
            foreach (string key in required)
                if (!header.Contains(key) || header.IndexOf(key) != header.LastIndexOf(key))
                    throw new BuildFailedException("Ledger missing or duplicates field: " + key);
            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            for (int i = 1; i < records.Count; i++)
            {
                if (records[i].Count != header.Count) throw new BuildFailedException("Malformed ledger row.");
                var row = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string key in required) row.Add(key, records[i][header.IndexOf(key)]);
                if (String.IsNullOrWhiteSpace(row["asset_id"]) || result.ContainsKey(row["asset_id"]))
                    throw new BuildFailedException("Missing or duplicate ledger asset ID.");
                result.Add(row["asset_id"], row);
            }
            return result;
        }

        public static void AuditForCI()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string planPath = Path.GetFullPath(Path.Combine(projectRoot, "../content/approved-assets.json"));
            if (!File.Exists(planPath)) throw new BuildFailedException("Missing approved asset plan.");
            Plan plan = JsonUtility.FromJson<Plan>(File.ReadAllText(planPath));
            if (plan == null || plan.assets == null || plan.assets.Length == 0)
                throw new BuildFailedException("No approved assets; content audit stopped.");

            var ledger = ReadLedger(Path.GetFullPath(Path.Combine(projectRoot, "../legal/ASSET_LEDGER.csv")));
            var approved = new Dictionary<string, AssetApproval>(StringComparer.Ordinal);
            foreach (AssetApproval asset in plan.assets)
            {
                if (asset == null || !asset.approved || String.IsNullOrEmpty(asset.path) ||
                    !asset.path.StartsWith("unity/source/Assets/", StringComparison.Ordinal) ||
                    asset.path.IndexOf("..", StringComparison.Ordinal) >= 0 || asset.path.IndexOf('\\') >= 0)
                    throw new BuildFailedException("Invalid or unapproved asset record.");
                Dictionary<string, string> row;
                if (String.IsNullOrWhiteSpace(asset.asset_id) || !ledger.TryGetValue(asset.asset_id, out row) ||
                    !String.Equals(row["approval_status"].Trim(), "APPROVED", StringComparison.OrdinalIgnoreCase) ||
                    row["name"] != asset.name || row["author"] != asset.author ||
                    row["licence"] != asset.licence || row["source_url"] != asset.source_url ||
                    String.IsNullOrWhiteSpace(asset.approval_reference) || String.IsNullOrWhiteSpace(asset.notice) ||
                    !IsHttps(asset.source_url) || !IsHttps(asset.preview_url) ||
                    (asset.licence != "CC0" && asset.licence != "CC-BY" && asset.licence != "MIT" && asset.licence != "INDIVIDUALLY_CLEARED"))
                    throw new BuildFailedException("Asset ledger/approval is missing, blocked, pending or invalid: " + asset.path);
                string combined = (row["name"] + " " + row["licence"] + " " + row["tier"]).ToLowerInvariant();
                if (combined.Contains("blocked") || combined.Contains("pending") || combined.Contains("to confirm") ||
                    combined.Contains("sayuri") || combined.Contains("lxh_ghost"))
                    throw new BuildFailedException("Blocked ledger entry: " + asset.path);
                string localPath = asset.path.Substring("unity/source/".Length);
                if (approved.ContainsKey(localPath)) throw new BuildFailedException("Duplicate approval: " + localPath);
                approved.Add(localPath, asset);
            }

            var settings = AddressableAssetSettingsDefaultObject.GetSettings(false);
            if (settings == null) throw new BuildFailedException("No Addressables settings have been prepared.");
            var dependencies = new HashSet<string>(StringComparer.Ordinal);
            int entryCount = 0;
            foreach (var group in settings.groups)
            {
                if (group == null) continue;
                foreach (var entry in group.entries)
                {
                    string path = entry.AssetPath;
                    if (String.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path))
                        throw new BuildFailedException("Missing or folder entry: approve explicit files rather than folders.");
                    entryCount++;
                    foreach (string dependency in AssetDatabase.GetDependencies(path, true)) dependencies.Add(dependency);
                }
            }
            if (entryCount == 0 || dependencies.Count == 0)
                throw new BuildFailedException("No Addressables content entries; an empty catalog is not playable.");

            foreach (string dependency in dependencies)
            {
                AssetApproval asset;
                if (!dependency.StartsWith("Assets/", StringComparison.Ordinal) || !approved.TryGetValue(dependency, out asset))
                    throw new BuildFailedException("Unapproved or unsupported dependency: " + dependency);
                string lower = dependency.ToLowerInvariant();
                if (lower.Contains("sayuri") || lower.Contains("lxh_ghost_final"))
                    throw new BuildFailedException("Blocked asset dependency: " + dependency);
                string fullPath = Path.Combine(projectRoot, dependency);
                string current = projectRoot;
                foreach (string part in dependency.Split('/'))
                {
                    current = Path.Combine(current, part);
                    if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                        throw new BuildFailedException("Symlink dependency is not permitted: " + dependency);
                }
                if (!File.Exists(fullPath) || new FileInfo(fullPath).Length != asset.size_bytes)
                    throw new BuildFailedException("Approved asset missing or size changed: " + dependency);
                string digest;
                using (var input = File.OpenRead(fullPath))
                using (var sha = SHA256.Create())
                    digest = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
                if (!String.Equals(digest, asset.sha256, StringComparison.Ordinal) ||
                    digest == "5de2929de320b1691f0c4293fe3919782f2fd29894cd89ea6d996a38fcf348f6")
                    throw new BuildFailedException("Asset hash changed or matches the blocked ghost: " + dependency);
            }
            Debug.Log("[HOLLOWVEIL] Dependency preflight passed for " + dependencies.Count +
                      " assets. This does not authorize bundle publication.");
        }
    }
}
