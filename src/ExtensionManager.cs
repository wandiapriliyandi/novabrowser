using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace NovaBrowser {
    /// <summary>
    /// Mengelola ekstensi Chrome (unpacked) pada WebView2.
    /// Sejak v1.10.13 daftar ekstensi bersifat GLOBAL untuk semua profil:
    /// satu registry bersama di root data NovaBrowser (di luar folder profil).
    /// Keadaan ekstensi per WebView2 environment tetap dimuat per profil.
    /// </summary>
    public static class ExtensionManager {
        private static readonly object syncLock = new object();
        private static readonly Dictionary<string, HashSet<string>> loadedInProcess =
            new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        private static bool migrationDone = false;

        public static string GetGlobalRegistryPath() {
            return ProfileManager.GlobalExtensionsRegistryPath;
        }

        public static string GetGlobalExtensionsRoot() {
            return ProfileManager.GlobalExtensionsDirectory;
        }

        public static string GetRegistryPath(string userDataFolder) {
            return GetGlobalRegistryPath();
        }

        public static string GetExtensionsRoot(string userDataFolder) {
            return GetGlobalExtensionsRoot();
        }

        private static HashSet<string> GetLoadedSet(string userDataFolder) {
            lock (syncLock) {
                HashSet<string> set;
                if (!loadedInProcess.TryGetValue(userDataFolder, out set)) {
                    set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    loadedInProcess[userDataFolder] = set;
                }
                return set;
            }
        }

        public static List<string> LoadRegistry(string userDataFolder) {
            EnsureMigration();
            var result = new List<string>();
            string path = GetGlobalRegistryPath();
            if (!File.Exists(path)) return result;

            try {
                string json = File.ReadAllText(path, Encoding.UTF8);
                return ParseJsonStringArray(json);
            } catch {
                return result;
            }
        }

        public static void SaveRegistry(string userDataFolder, List<string> folders) {
            string path = GetGlobalRegistryPath();
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string json = SerializeJsonStringArray(folders);
            File.WriteAllText(path, json, Encoding.UTF8);
        }

        private static void AddUnique(List<string> list, string item) {
            if (string.IsNullOrEmpty(item)) return;
            for (int i = 0; i < list.Count; i++) {
                if (string.Equals(list[i], item, StringComparison.OrdinalIgnoreCase)) return;
            }
            list.Add(item);
        }

        private static string MigrateOneFolder(string folder, string globalRoot) {
            if (string.IsNullOrWhiteSpace(folder)) return null;
            if (!Directory.Exists(folder)) return null;
            if (!File.Exists(Path.Combine(folder, "manifest.json"))) return null;

            string full = Path.GetFullPath(folder);
            string globalFull = Path.GetFullPath(globalRoot);
            if (full.StartsWith(globalFull, StringComparison.OrdinalIgnoreCase)) {
                return full;
            }

            string baseName = SanitizeFolderName(Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
            if (string.IsNullOrEmpty(baseName)) baseName = "extension";
            string dest = Path.Combine(globalRoot, baseName);
            if (Directory.Exists(dest)) {
                // Nama sama di folder global dianggap ekstensi yang sama: jangan dobel.
                // Tapi pertahankan "key" dari salinan lama bila salinan global belum
                // memilikinya: tanpa key, ID ekstensi diturunkan dari path folder dan
                // berubah-ubah antar lokasi (global vs per profil), sehingga layanan
                // yang memeriksa ID resmi (mis. native messaging) menolaknya.
                TryInjectKeyFromManifest(
                    Path.Combine(full, "manifest.json"),
                    Path.Combine(dest, "manifest.json"));
                return dest;
            }
            Directory.CreateDirectory(globalRoot);
            CopyDirectoryRecursive(full, dest);
            return dest;
        }

        /// <summary>
        /// Migrasi sekali per proses: gabungkan registry global yang ada +
        /// registry per profil lama dari SEMUA profil + folder ekstensi yang
        /// ditemukan di folder extensions tiap profil ke registry global,
        /// tanpa dobel. File per profil lama tidak dihapus (fallback baca-saja).
        /// </summary>
        private static void EnsureMigration() {
            lock (syncLock) {
                if (migrationDone) return;
                migrationDone = true;
            }
            try {
                string globalRoot = GetGlobalExtensionsRoot();
                var merged = new List<string>();

                string globalPath = GetGlobalRegistryPath();
                if (File.Exists(globalPath)) {
                    try {
                        var existing = ParseJsonStringArray(File.ReadAllText(globalPath, Encoding.UTF8));
                        for (int i = 0; i < existing.Count; i++) {
                            string migrated = MigrateOneFolder(existing[i], globalRoot);
                            if (migrated != null) AddUnique(merged, migrated);
                        }
                    } catch { }
                }

                string profilesDir = null;
                try { profilesDir = ProfileManager.ProfilesDirectory; } catch { }
                if (!string.IsNullOrEmpty(profilesDir) && Directory.Exists(profilesDir)) {
                    string[] profileDirs = new string[0];
                    try { profileDirs = Directory.GetDirectories(profilesDir); } catch { }
                    for (int p = 0; p < profileDirs.Length; p++) {
                        string legacyRegistry = Path.Combine(profileDirs[p], "extensions.json");
                        if (File.Exists(legacyRegistry)) {
                            try {
                                var entries = ParseJsonStringArray(File.ReadAllText(legacyRegistry, Encoding.UTF8));
                                for (int i = 0; i < entries.Count; i++) {
                                    string migrated = MigrateOneFolder(entries[i], globalRoot);
                                    if (migrated != null) AddUnique(merged, migrated);
                                }
                            } catch { }
                        }
                        string legacyRoot = Path.Combine(profileDirs[p], "extensions");
                        if (Directory.Exists(legacyRoot)) {
                            string[] subDirs = new string[0];
                            try { subDirs = Directory.GetDirectories(legacyRoot); } catch { }
                            for (int s = 0; s < subDirs.Length; s++) {
                                try {
                                    string migrated = MigrateOneFolder(subDirs[s], globalRoot);
                                    if (migrated != null) AddUnique(merged, migrated);
                                } catch { }
                            }
                        }
                    }
                }

                SaveRegistry(null, merged);
            } catch {
                // Migrasi bersifat best-effort: kegagalan tidak boleh menghentikan browser.
            }
        }

        public static bool GetGlobalEnabled(string folder, bool defaultValue) {
            if (string.IsNullOrEmpty(folder)) return defaultValue;
            var map = LoadStateMap();
            bool value;
            if (TryGetState(map, folder, out value)) return value;
            return defaultValue;
        }

        public static void SetGlobalEnabled(string folder, bool enabled) {
            if (string.IsNullOrEmpty(folder)) return;
            var map = LoadStateMap();
            SetState(map, folder, enabled);
            SaveStateMap(map);
        }

        public static void RemoveGlobalEnabled(string folder) {
            if (string.IsNullOrEmpty(folder)) return;
            var map = LoadStateMap();
            for (int i = map.Count - 1; i >= 0; i--) {
                if (string.Equals(map[i].Key, folder, StringComparison.OrdinalIgnoreCase)) {
                    map.RemoveAt(i);
                }
            }
            SaveStateMap(map);
        }

        private static bool TryGetState(List<KeyValuePair<string, bool>> map, string folder, out bool value) {
            for (int i = 0; i < map.Count; i++) {
                if (string.Equals(map[i].Key, folder, StringComparison.OrdinalIgnoreCase)) {
                    value = map[i].Value;
                    return true;
                }
            }
            value = false;
            return false;
        }

        private static void SetState(List<KeyValuePair<string, bool>> map, string folder, bool enabled) {
            for (int i = 0; i < map.Count; i++) {
                if (string.Equals(map[i].Key, folder, StringComparison.OrdinalIgnoreCase)) {
                    map[i] = new KeyValuePair<string, bool>(map[i].Key, enabled);
                    return;
                }
            }
            map.Add(new KeyValuePair<string, bool>(folder, enabled));
        }

        private static List<KeyValuePair<string, bool>> LoadStateMap() {
            var map = new List<KeyValuePair<string, bool>>();
            try {
                string path = ProfileManager.GlobalExtensionsStatePath;
                if (!File.Exists(path)) return map;
                string json = File.ReadAllText(path, Encoding.UTF8);
                int i = 0;
                int n = json.Length;
                while (i < n) {
                    if (json[i] == '"') {
                        int endQ;
                        string key = ReadJsonString(json, i, out endQ);
                        int j = SkipWhitespace(json, endQ + 1);
                        if (j < n && json[j] == ':') {
                            j = SkipWhitespace(json, j + 1);
                            if (j + 4 <= n && string.Compare(json.Substring(j, 4), "true", StringComparison.OrdinalIgnoreCase) == 0) {
                                SetState(map, key, true);
                                i = j + 4;
                                continue;
                            }
                            if (j + 5 <= n && string.Compare(json.Substring(j, 5), "false", StringComparison.OrdinalIgnoreCase) == 0) {
                                SetState(map, key, false);
                                i = j + 5;
                                continue;
                            }
                        }
                        i = endQ + 1;
                    } else {
                        i++;
                    }
                }
            } catch { }
            return map;
        }

        private static void SaveStateMap(List<KeyValuePair<string, bool>> map) {
            try {
                string path = ProfileManager.GlobalExtensionsStatePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var sb = new StringBuilder();
                sb.Append("{\n");
                for (int i = 0; i < map.Count; i++) {
                    sb.Append("  \"");
                    sb.Append(EscapeJsonString(map[i].Key));
                    sb.Append("\": ");
                    sb.Append(map[i].Value ? "true" : "false");
                    if (i < map.Count - 1) sb.Append(",");
                    sb.Append("\n");
                }
                sb.Append("}");
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            } catch { }
        }

        /// <summary>
        /// ID resmi ekstensi dari field "key" di manifest (kunci publik CRX):
        /// 16 byte pertama SHA-256 dari kunci DER, dipetakan ke huruf a-p.
        /// Mengembalikan null bila manifest tidak membawa "key" (ID unpacked
        /// biasa diturunkan dari path dan tidak stabil antar lokasi folder).
        /// </summary>
        public static string ComputeExtensionId(string manifestJson) {
            try {
                string key = ExtractStringProperty(manifestJson, "key");
                if (string.IsNullOrEmpty(key)) return null;
                byte[] der = Convert.FromBase64String(key);
                using (SHA256 sha = SHA256.Create()) {
                    byte[] hash = sha.ComputeHash(der);
                    var sb = new StringBuilder(32);
                    for (int i = 0; i < 16; i++) {
                        sb.Append((char)('a' + (hash[i] >> 4)));
                        sb.Append((char)('a' + (hash[i] & 15)));
                    }
                    return sb.ToString();
                }
            } catch {
                return null;
            }
        }

        /// <summary>
        /// Salin field "key" dari manifest sumber ke manifest tujuan bila tujuan
        /// belum memilikinya. Menjaga ID ekstensi tetap sama dengan ID resminya
        /// di Chrome Web Store setelah folder dipindah/disalin Nova.
        /// </summary>
        private static void TryInjectKeyFromManifest(string sourceManifestPath, string destManifestPath) {
            try {
                if (!File.Exists(sourceManifestPath) || !File.Exists(destManifestPath)) return;
                string destJson = File.ReadAllText(destManifestPath, Encoding.UTF8);
                if (!string.IsNullOrEmpty(ExtractStringProperty(destJson, "key"))) return;
                string srcJson = File.ReadAllText(sourceManifestPath, Encoding.UTF8);
                string key = ExtractStringProperty(srcJson, "key");
                if (string.IsNullOrEmpty(key)) return;
                int brace = destJson.IndexOf('{');
                if (brace < 0) return;
                string injected = destJson.Substring(0, brace + 1)
                    + "\n  \"key\": \"" + key + "\","
                    + destJson.Substring(brace + 1);
                File.WriteAllText(destManifestPath, injected, Encoding.UTF8);
            } catch { }
        }

        /// <summary>
        /// Hapus registrasi basi di environment profil: ekstensi yang namanya sama
        /// dengan ekstensi registry yang membawa "key", tetapi ID-nya BUKAN ID resmi
        /// dari key itu (registrasi lama hasil turunan path, mis. dari folder
        /// per profil sebelum v1.10.13). Tanpa pembersihan ini ekstensi yang sama
        /// berjalan dobel dengan ID berbeda di profil yang sama.
        /// Ekstensi tanpa "key" tidak pernah disentuh.
        /// </summary>
        private static async Task PruneStaleKeyedDuplicatesAsync(
            CoreWebView2Profile profile, List<string> folders) {
            try {
                var keyedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var keyedNames = new List<string>();
                for (int i = 0; i < folders.Count; i++) {
                    string folder = folders[i];
                    if (string.IsNullOrEmpty(folder)) continue;
                    string manifestPath = Path.Combine(folder, "manifest.json");
                    if (!File.Exists(manifestPath)) continue;
                    string manifestJson;
                    try {
                        manifestJson = File.ReadAllText(manifestPath, Encoding.UTF8);
                    } catch {
                        continue;
                    }
                    string id = ComputeExtensionId(manifestJson);
                    if (string.IsNullOrEmpty(id)) continue;
                    keyedIds.Add(id);
                    string rawName = ExtractStringProperty(manifestJson, "name") ?? "";
                    string defaultLocale = ExtractStringProperty(manifestJson, "default_locale") ?? "";
                    string resolvedName = ResolveLocalizedName(rawName, folder, defaultLocale) ?? "";
                    if (!string.IsNullOrWhiteSpace(resolvedName)) {
                        keyedNames.Add(resolvedName.Trim());
                    }
                }
                if (keyedIds.Count == 0 || keyedNames.Count == 0) return;

                IReadOnlyList<CoreWebView2BrowserExtension> all = null;
                try {
                    all = await profile.GetBrowserExtensionsAsync();
                } catch {
                    return;
                }
                if (all == null) return;
                for (int i = 0; i < all.Count; i++) {
                    CoreWebView2BrowserExtension ext = all[i];
                    try {
                        if (ext == null) continue;
                        if (!string.IsNullOrEmpty(ext.Id) && keyedIds.Contains(ext.Id)) continue;
                        string extName = ext.Name != null ? ext.Name.Trim() : "";
                        if (string.IsNullOrEmpty(extName)) continue;
                        bool nameMatch = false;
                        for (int n = 0; n < keyedNames.Count; n++) {
                            if (string.Equals(keyedNames[n], extName, StringComparison.OrdinalIgnoreCase)) {
                                nameMatch = true;
                                break;
                            }
                        }
                        if (nameMatch) {
                            await ext.RemoveAsync();
                        }
                    } catch { }
                }
            } catch { }
        }

        public static async Task EnsureProfileExtensionsLoadedAsync(CoreWebView2Profile profile, string userDataFolder) {
            if (profile == null || string.IsNullOrEmpty(userDataFolder)) return;

            List<string> folders = LoadRegistry(userDataFolder);
            if (folders.Count == 0) return;

            HashSet<string> loadedSet = GetLoadedSet(userDataFolder);
            IReadOnlyList<CoreWebView2BrowserExtension> existing = null;
            try {
                existing = await profile.GetBrowserExtensionsAsync();
            } catch {
                existing = null;
            }

            // Bersihkan registrasi dobel basi (ID turunan path) untuk ekstensi
            // registry yang kini membawa "key" resmi, sebelum memuat ulang.
            if (existing != null && existing.Count > 0) {
                await PruneStaleKeyedDuplicatesAsync(profile, folders);
            }

            foreach (string folder in folders) {
                if (string.IsNullOrWhiteSpace(folder)) continue;
                if (!Directory.Exists(folder)) continue;
                if (!File.Exists(Path.Combine(folder, "manifest.json"))) continue;

                bool alreadyTracked;
                lock (syncLock) {
                    alreadyTracked = loadedSet.Contains(folder);
                }
                if (alreadyTracked) continue;

                // Folder global yang sama dimuat ke environment tiap profil seperti biasa.
                CoreWebView2BrowserExtension added = null;
                try {
                    added = await profile.AddBrowserExtensionAsync(folder);
                } catch {
                    // Abaikan jika sudah terpasang atau gagal memuat agar tab tetap berjalan.
                }

                // Terapkan keadaan enable GLOBAL (satu keadaan untuk semua profil).
                bool wantEnabled = GetGlobalEnabled(folder, true);
                try {
                    CoreWebView2BrowserExtension target = added;
                    if (target == null) {
                        var all = await profile.GetBrowserExtensionsAsync();
                        for (int i = 0; i < all.Count; i++) {
                            string resolved = ResolveExtensionFolder(all[i], userDataFolder);
                            if (!string.IsNullOrEmpty(resolved) &&
                                string.Equals(resolved, folder, StringComparison.OrdinalIgnoreCase)) {
                                target = all[i];
                                break;
                            }
                        }
                    }
                    if (target != null && target.IsEnabled != wantEnabled) {
                        await target.EnableAsync(wantEnabled);
                    }
                } catch { }

                lock (syncLock) {
                    loadedSet.Add(folder);
                }
            }
        }

        public static async Task<CoreWebView2BrowserExtension> InstallFromFolderAsync(
            CoreWebView2Profile profile, string userDataFolder, string sourceFolder) {
            if (profile == null) throw new ArgumentNullException("profile");
            if (string.IsNullOrEmpty(userDataFolder)) throw new ArgumentNullException("userDataFolder");
            if (string.IsNullOrEmpty(sourceFolder) || !Directory.Exists(sourceFolder)) {
                throw new DirectoryNotFoundException("Folder ekstensi tidak ditemukan.");
            }

            string manifestPath = Path.Combine(sourceFolder, "manifest.json");
            if (!File.Exists(manifestPath)) {
                throw new InvalidOperationException("File manifest.json tidak ditemukan di root folder ekstensi.");
            }

            EnsureMigration();

            // Folder sumber yang sudah berada di folder global dipakai apa adanya (tanpa salinan dobel).
            string globalRootFull = Path.GetFullPath(GetGlobalExtensionsRoot());
            string sourceFull = Path.GetFullPath(sourceFolder);
            if (sourceFull.StartsWith(globalRootFull, StringComparison.OrdinalIgnoreCase)) {
                CoreWebView2BrowserExtension existingExt = await profile.AddBrowserExtensionAsync(sourceFull);
                List<string> registered = LoadRegistry(userDataFolder);
                bool alreadyRegistered = false;
                for (int i = 0; i < registered.Count; i++) {
                    if (string.Equals(registered[i], sourceFull, StringComparison.OrdinalIgnoreCase)) {
                        alreadyRegistered = true;
                        break;
                    }
                }
                if (!alreadyRegistered) {
                    registered.Add(sourceFull);
                    SaveRegistry(userDataFolder, registered);
                }
                SetGlobalEnabled(sourceFull, true);
                lock (syncLock) {
                    GetLoadedSet(userDataFolder).Add(sourceFull);
                }
                return existingExt;
            }

            string extRoot = GetExtensionsRoot(userDataFolder);
            Directory.CreateDirectory(extRoot);

            string baseName = SanitizeFolderName(Path.GetFileName(sourceFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
            if (string.IsNullOrEmpty(baseName)) baseName = "extension";

            string destFolder = Path.Combine(extRoot, baseName);
            int suffix = 1;
            while (Directory.Exists(destFolder)) {
                destFolder = Path.Combine(extRoot, baseName + "_" + suffix);
                suffix++;
            }

            CopyDirectoryRecursive(sourceFolder, destFolder);

            CoreWebView2BrowserExtension ext;
            try {
                ext = await profile.AddBrowserExtensionAsync(destFolder);
            } catch {
                try {
                    if (Directory.Exists(destFolder)) Directory.Delete(destFolder, true);
                } catch { }
                throw;
            }

            List<string> folders = LoadRegistry(userDataFolder);
            if (!folders.Contains(destFolder)) {
                folders.Add(destFolder);
                SaveRegistry(userDataFolder, folders);
            }
            SetGlobalEnabled(destFolder, true);

            lock (syncLock) {
                GetLoadedSet(userDataFolder).Add(destFolder);
            }

            return ext;
        }

        public static async Task SetEnabledAsync(CoreWebView2BrowserExtension ext, bool enabled) {
            if (ext == null) throw new ArgumentNullException("ext");
            await ext.EnableAsync(enabled);
        }

        public static async Task RemoveAsync(
            CoreWebView2Profile profile, string userDataFolder, CoreWebView2BrowserExtension ext, string folderPath) {
            if (ext == null) throw new ArgumentNullException("ext");

            // Folder ditentukan dari registry GLOBAL bila tidak diberikan,
            // supaya penghapusan dari profil mana pun berlaku untuk semua profil.
            string resolvedFolder = folderPath;
            if (string.IsNullOrEmpty(resolvedFolder)) {
                try { resolvedFolder = ResolveExtensionFolder(ext, userDataFolder); } catch { }
            }

            await ext.RemoveAsync();

            if (!string.IsNullOrEmpty(resolvedFolder)) {
                List<string> folders = LoadRegistry(userDataFolder);
                folders.RemoveAll(f => string.Equals(f, resolvedFolder, StringComparison.OrdinalIgnoreCase));
                SaveRegistry(userDataFolder, folders);
                RemoveGlobalEnabled(resolvedFolder);
                lock (syncLock) {
                    foreach (var set in loadedInProcess.Values) {
                        set.Remove(resolvedFolder);
                    }
                }
                try {
                    if (Directory.Exists(resolvedFolder)) Directory.Delete(resolvedFolder, true);
                } catch { }
            }
        }

        private static string SanitizeFolderName(string name) {
            if (string.IsNullOrEmpty(name)) return "extension";
            char[] invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(name.Length);
            foreach (char c in name) {
                bool isInvalid = false;
                for (int i = 0; i < invalid.Length; i++) {
                    if (c == invalid[i]) { isInvalid = true; break; }
                }
                sb.Append(isInvalid ? '_' : c);
            }
            return sb.ToString().Trim();
        }

        private static void CopyDirectoryRecursive(string sourceDir, string destDir) {
            Directory.CreateDirectory(destDir);
            foreach (string file in Directory.GetFiles(sourceDir)) {
                string destFile = Path.Combine(destDir, Path.GetFileName(file));
                File.Copy(file, destFile, true);
            }
            foreach (string subDir in Directory.GetDirectories(sourceDir)) {
                string destSubDir = Path.Combine(destDir, Path.GetFileName(subDir));
                CopyDirectoryRecursive(subDir, destSubDir);
            }
        }

        private static string SerializeJsonStringArray(List<string> items) {
            var sb = new StringBuilder();
            sb.Append("[\n");
            for (int i = 0; i < items.Count; i++) {
                sb.Append("  \"");
                sb.Append(EscapeJsonString(items[i]));
                sb.Append("\"");
                if (i < items.Count - 1) sb.Append(",");
                sb.Append("\n");
            }
            sb.Append("]");
            return sb.ToString();
        }

        private static string EscapeJsonString(string s) {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length + 8);
            foreach (char c in s) {
                switch (c) {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        private static List<string> ParseJsonStringArray(string json) {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(json)) return list;

            int i = 0;
            int n = json.Length;
            while (i < n) {
                if (json[i] == '"') {
                    i++;
                    var sb = new StringBuilder();
                    while (i < n) {
                        char c = json[i++];
                        if (c == '\\' && i < n) {
                            char esc = json[i++];
                            switch (esc) {
                                case '\\': sb.Append('\\'); break;
                                case '"': sb.Append('"'); break;
                                case 'r': sb.Append('\r'); break;
                                case 'n': sb.Append('\n'); break;
                                case 't': sb.Append('\t'); break;
                                default: sb.Append(esc); break;
                            }
                        } else if (c == '"') {
                            break;
                        } else {
                            sb.Append(c);
                        }
                    }
                    list.Add(sb.ToString());
                } else {
                    i++;
                }
            }
            return list;
        }

        private static int SkipWhitespace(string json, int index) {
            while (index < json.Length && char.IsWhiteSpace(json[index])) {
                index++;
            }
            return index;
        }

        private static int SkipJsonString(string json, int startQuoteIndex) {
            int i = startQuoteIndex + 1;
            while (i < json.Length) {
                char c = json[i];
                if (c == '\\') {
                    i += 2;
                    continue;
                }
                if (c == '"') {
                    return i;
                }
                i++;
            }
            return json.Length - 1;
        }

        private static string ReadJsonString(string json, int startQuoteIndex, out int endQuoteIndex) {
            var sb = new StringBuilder();
            int i = startQuoteIndex + 1;
            while (i < json.Length) {
                char c = json[i];
                if (c == '\\' && i + 1 < json.Length) {
                    char esc = json[i + 1];
                    switch (esc) {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        default: sb.Append(esc); break;
                    }
                    i += 2;
                    continue;
                }
                if (c == '"') {
                    endQuoteIndex = i;
                    return sb.ToString();
                }
                sb.Append(c);
                i++;
            }
            endQuoteIndex = json.Length - 1;
            return sb.ToString();
        }

        public static string ExtractTopLevelObjectBlock(string json, string key) {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key)) return null;
            int depth = 0;
            int i = 0;
            while (i < json.Length) {
                char c = json[i];
                if (c == '"') {
                    int endQ;
                    string propName = ReadJsonString(json, i, out endQ);
                    i = endQ + 1;
                    if (depth == 1 && string.Equals(propName, key, StringComparison.Ordinal)) {
                        int j = SkipWhitespace(json, i);
                        if (j < json.Length && json[j] == ':') {
                            j = SkipWhitespace(json, j + 1);
                            if (j < json.Length && json[j] == '{') {
                                int blockStart = j;
                                int blockDepth = 0;
                                int k = j;
                                while (k < json.Length) {
                                    char bc = json[k];
                                    if (bc == '"') {
                                        k = SkipJsonString(json, k) + 1;
                                        continue;
                                    }
                                    if (bc == '{') blockDepth++;
                                    else if (bc == '}') {
                                        blockDepth--;
                                        if (blockDepth == 0) {
                                            return json.Substring(blockStart, k - blockStart + 1);
                                        }
                                    }
                                    k++;
                                }
                            }
                        }
                    }
                    continue;
                }
                if (c == '{') depth++;
                else if (c == '}') depth--;
                i++;
            }
            return null;
        }

        public static string ExtractStringProperty(string jsonObject, string key) {
            if (string.IsNullOrEmpty(jsonObject) || string.IsNullOrEmpty(key)) return null;
            int depth = 0;
            int i = 0;
            while (i < jsonObject.Length) {
                char c = jsonObject[i];
                if (c == '"') {
                    int endQ;
                    string propName = ReadJsonString(jsonObject, i, out endQ);
                    i = endQ + 1;
                    if (depth == 1 && string.Equals(propName, key, StringComparison.Ordinal)) {
                        int j = SkipWhitespace(jsonObject, i);
                        if (j < jsonObject.Length && jsonObject[j] == ':') {
                            j = SkipWhitespace(jsonObject, j + 1);
                            if (j < jsonObject.Length && jsonObject[j] == '"') {
                                int valEnd;
                                return ReadJsonString(jsonObject, j, out valEnd);
                            }
                        }
                    }
                    continue;
                }
                if (c == '{') depth++;
                else if (c == '}') depth--;
                i++;
            }
            return null;
        }

        public static string GetExtensionUiPath(string manifestJson) {
            if (string.IsNullOrEmpty(manifestJson)) return null;
            string[] candidates = new string[] {
                ExtractStringProperty(ExtractTopLevelObjectBlock(manifestJson, "side_panel"), "default_path"),
                ExtractStringProperty(ExtractTopLevelObjectBlock(manifestJson, "action"), "default_popup"),
                ExtractStringProperty(ExtractTopLevelObjectBlock(manifestJson, "browser_action"), "default_popup"),
                ExtractStringProperty(ExtractTopLevelObjectBlock(manifestJson, "options_ui"), "page"),
                ExtractStringProperty(manifestJson, "options_page")
            };
            for (int i = 0; i < candidates.Length; i++) {
                if (!string.IsNullOrWhiteSpace(candidates[i])) {
                    string normalized = candidates[i].Trim().TrimStart('/');
                    if (!string.IsNullOrEmpty(normalized)) {
                        return normalized;
                    }
                }
            }
            return null;
        }

        private static string ResolveLocalizedName(string rawName, string folder, string defaultLocale) {
            if (string.IsNullOrEmpty(rawName)) return rawName;
            string trimmed = rawName.Trim();
            if (!trimmed.StartsWith("__MSG_", StringComparison.OrdinalIgnoreCase) || !trimmed.EndsWith("__", StringComparison.Ordinal)) {
                return rawName;
            }
            string msgKey = trimmed.Substring(6, trimmed.Length - 8);
            if (string.IsNullOrEmpty(msgKey)) return rawName;

            string localesDir = Path.Combine(folder, "_locales");
            if (!Directory.Exists(localesDir)) return rawName;

            var localeCandidates = new List<string>();
            if (!string.IsNullOrEmpty(defaultLocale)) localeCandidates.Add(defaultLocale.Trim());
            localeCandidates.Add("en");
            localeCandidates.Add("en_US");
            try {
                string[] subDirs = Directory.GetDirectories(localesDir);
                for (int i = 0; i < subDirs.Length; i++) {
                    string locName = Path.GetFileName(subDirs[i]);
                    if (!string.IsNullOrEmpty(locName) && !localeCandidates.Contains(locName)) {
                        localeCandidates.Add(locName);
                    }
                }
            } catch { }

            for (int i = 0; i < localeCandidates.Count; i++) {
                string msgPath = Path.Combine(Path.Combine(localesDir, localeCandidates[i]), "messages.json");
                if (!File.Exists(msgPath)) continue;
                try {
                    string msgJson = File.ReadAllText(msgPath, Encoding.UTF8);
                    string block = ExtractTopLevelObjectBlock(msgJson, msgKey);
                    string msg = ExtractStringProperty(block, "message");
                    if (!string.IsNullOrWhiteSpace(msg)) {
                        return msg.Trim();
                    }
                } catch { }
            }
            return rawName;
        }

        /// <summary>
        /// Normalisasi satu entri registry GLOBAL menjadi path folder absolut.
        /// Entri global menyimpan path absolut dan dipakai apa adanya; entri
        /// yang hanya menyimpan NAMA folder diselesaikan terhadap folder
        /// extensions global di root data NovaBrowser. Sejak v1.10.13 registry
        /// bersifat global, jadi resolusi TIDAK PERNAH menebak dari daftar
        /// per profil (akar bug Run di profil selain tempat ekstensi terpasang).
        /// </summary>
        public static string NormalizeGlobalRegistryEntry(string entry) {
            if (string.IsNullOrWhiteSpace(entry)) return null;
            string trimmed = entry.Trim();
            try {
                if (Path.IsPathRooted(trimmed)) {
                    return Path.GetFullPath(trimmed);
                }
                return Path.GetFullPath(Path.Combine(GetGlobalExtensionsRoot(), trimmed));
            } catch {
                return null;
            }
        }

        /// <summary>
        /// Semua kandidat folder ekstensi GLOBAL yang valid (ada + berisi
        /// manifest.json): entri registry global yang dinormalisasi, ditambah
        /// hasil pindai langsung folder extensions global (jaring pengaman bila
        /// entri registry basi/hilang tetapi folder globalnya nyata ada).
        /// Daftar per profil TIDAK dibaca sama sekali.
        /// </summary>
        public static List<string> CollectGlobalCandidateFolders() {
            var folders = new List<string>();
            List<string> rawFolders = LoadRegistry(null);
            for (int i = 0; i < rawFolders.Count; i++) {
                string f = NormalizeGlobalRegistryEntry(rawFolders[i]);
                if (!string.IsNullOrEmpty(f) && Directory.Exists(f) &&
                    File.Exists(Path.Combine(f, "manifest.json"))) {
                    AddUnique(folders, f);
                }
            }
            try {
                string globalRoot = GetGlobalExtensionsRoot();
                if (Directory.Exists(globalRoot)) {
                    string[] subDirs = Directory.GetDirectories(globalRoot);
                    for (int i = 0; i < subDirs.Length; i++) {
                        string f = Path.GetFullPath(subDirs[i]);
                        if (File.Exists(Path.Combine(f, "manifest.json"))) {
                            AddUnique(folders, f);
                        }
                    }
                }
            } catch { }
            return folders;
        }

        private static bool IsBackupFolderName(string folder) {
            string name = Path.GetFileName(folder ?? "") ?? "";
            return name.IndexOf(".bak", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("bak-stale", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Pilih SATU folder dari kandidat yang skornya seri: utamakan yang
        /// ID key manifest-nya cocok dengan ID ekstensi, lalu yang punya
        /// halaman UI, lalu yang BUKAN folder cadangan (.bak), lalu path
        /// terpendek. Kandidat seri untuk ekstensi yang sama (salinan dobel
        /// lama) membawa manifest & UI path yang sama, jadi memilih salah
        /// satunya tetap benar — menyerah hanya memperparah bug.
        /// </summary>
        private static string PickBestFolder(List<string> candidates, string extId) {
            if (candidates == null || candidates.Count == 0) return null;
            if (candidates.Count == 1) return candidates[0];
            string best = null;
            int bestRank = int.MinValue;
            for (int i = 0; i < candidates.Count; i++) {
                string folder = candidates[i];
                int rank = 0;
                try {
                    string manifestJson = File.ReadAllText(Path.Combine(folder, "manifest.json"), Encoding.UTF8);
                    string idFromKey = ComputeExtensionId(manifestJson);
                    if (!string.IsNullOrEmpty(extId) && !string.IsNullOrEmpty(idFromKey) &&
                        string.Equals(idFromKey, extId, StringComparison.OrdinalIgnoreCase)) {
                        rank += 100;
                    }
                    if (!string.IsNullOrEmpty(GetExtensionUiPath(manifestJson))) {
                        rank += 40;
                    }
                } catch { }
                if (!IsBackupFolderName(folder)) rank += 10;
                rank -= Math.Min(folder.Length, 99) / 10;
                if (rank > bestRank) {
                    bestRank = rank;
                    best = folder;
                }
            }
            return best;
        }

        /// <summary>
        /// Selesaikan folder ekstensi untuk tombol Run dari registry GLOBAL
        /// saja (v1.10.15). Parameter userDataFolder dipertahankan untuk
        /// kompatibilitas pemanggil lama dan SENGAJA tidak dipakai: folder
        /// profil aktif (mis. "91") tidak lagi menentukan hasil, jadi Run
        /// bekerja dari profil mana pun selama ekstensinya terdaftar global.
        /// Urutan bukti: (1) ID resmi dari "key" manifest == ext.Id;
        /// (2) nama manifest (mentah / hasil resolusi _locales) == ext.Name;
        /// (3) nama folder / nama saling memuat; seri dipecahkan oleh
        /// PickBestFolder (ID key + UI path menang). Fallback: satu-satunya
        /// folder global, atau satu-satunya folder global ber-UI. Null hanya
        /// bila folder global benar-benar tidak ada / tidak cocok sama sekali.
        /// </summary>
        public static string ResolveExtensionFolder(CoreWebView2BrowserExtension ext, string userDataFolder) {
            if (ext == null) return null;
            List<string> folders = CollectGlobalCandidateFolders();
            if (folders.Count == 0) return null;

            string extName = ext.Name != null ? ext.Name.Trim() : "";
            string extId = ext.Id != null ? ext.Id.Trim() : "";
            int bestScore = 0;
            var bestFolders = new List<string>();
            var uiFolders = new List<string>();

            for (int i = 0; i < folders.Count; i++) {
                string folder = folders[i];
                string manifestJson;
                try {
                    manifestJson = File.ReadAllText(Path.Combine(folder, "manifest.json"), Encoding.UTF8);
                } catch {
                    continue;
                }

                string rawName = ExtractStringProperty(manifestJson, "name") ?? "";
                string defaultLocale = ExtractStringProperty(manifestJson, "default_locale") ?? "";
                string resolvedName = ResolveLocalizedName(rawName, folder, defaultLocale) ?? "";
                string folderName = Path.GetFileName(folder) ?? "";

                if (!string.IsNullOrEmpty(GetExtensionUiPath(manifestJson))) {
                    uiFolders.Add(folder);
                }

                int score = 0;
                string idFromKey = ComputeExtensionId(manifestJson);
                if (!string.IsNullOrEmpty(extId) && !string.IsNullOrEmpty(idFromKey) &&
                    string.Equals(idFromKey, extId, StringComparison.OrdinalIgnoreCase)) {
                    score = 100;
                } else if (!string.IsNullOrEmpty(extName)) {
                    if (string.Equals(resolvedName.Trim(), extName, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(rawName.Trim(), extName, StringComparison.OrdinalIgnoreCase)) {
                        score = 50;
                    } else if (string.Equals(folderName.Trim(), extName, StringComparison.OrdinalIgnoreCase) ||
                               (!string.IsNullOrEmpty(resolvedName) &&
                                (extName.IndexOf(resolvedName.Trim(), StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 resolvedName.Trim().IndexOf(extName, StringComparison.OrdinalIgnoreCase) >= 0))) {
                        score = 20;
                    }
                }

                if (score > bestScore) {
                    bestScore = score;
                    bestFolders.Clear();
                    bestFolders.Add(folder);
                } else if (score == bestScore && score > 0) {
                    bestFolders.Add(folder);
                }
            }

            if (bestScore > 0) {
                return PickBestFolder(bestFolders, extId);
            }
            if (folders.Count == 1) {
                return folders[0];
            }
            if (uiFolders.Count == 1) {
                return uiFolders[0];
            }
            return null;
        }

        /// <summary>
        /// Keterangan folder yang dicari jalur Run, untuk pesan gagal yang
        /// jujur: menyebut folder extensions global + file registry global,
        /// bukan lagi pesan ambigu "dari daftar profil ini".
        /// </summary>
        public static string DescribeGlobalRunSearch(string extTitle, string extId) {
            string target = GetGlobalExtensionsRoot();
            if (!string.IsNullOrEmpty(extTitle)) {
                target += " (ekstensi \"" + extTitle + "\"" +
                    (string.IsNullOrEmpty(extId) ? "" : ", ID " + extId) + ")";
            }
            return target + " / registry " + GetGlobalRegistryPath();
        }
    }

    /// <summary>
    /// Dialog manajemen ekstensi Chrome GLOBAL (berlaku untuk semua profil).
    /// </summary>
    public class ExtensionManagerForm : Form {
        private readonly CoreWebView2Profile profile;
        private readonly string userDataFolder;
        private readonly Action<string, string, string> onRunExtension;
        private ListView lvExtensions;
        private Button btnAdd;
        private Button btnRun;
        private Button btnToggle;
        private Button btnRemove;
        private Button btnClose;
        private Label lblNote;
        private readonly List<CoreWebView2BrowserExtension> currentExtensions = new List<CoreWebView2BrowserExtension>();

        public ExtensionManagerForm(CoreWebView2Profile profile, string userDataFolder, Action<string, string, string> onRunExtension = null) {
            this.profile = profile;
            this.userDataFolder = userDataFolder;
            this.onRunExtension = onRunExtension;
            InitializeUI();
            this.Load += async (s, e) => await RefreshListAsync();
        }

        private void InitializeUI() {
            this.Text = "Ekstensi Chrome (Global — Semua Profil)";
            this.Size = new Size(560, 420);
            this.MinimumSize = new Size(480, 340);
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Color.FromArgb(15, 23, 42);
            this.ForeColor = Color.FromArgb(241, 245, 249);
            this.Font = new Font("Segoe UI", 9.5f);

            lblNote = new Label {
                Text = "Ekstensi bersifat GLOBAL: terdaftar untuk SEMUA profil, dikelola dari profil mana pun. Hanya folder ekstensi unpacked (manifest.json di root). File .crx & instal langsung dari Chrome Web Store tidak didukung WebView2.",
                Dock = DockStyle.Top,
                Height = 52,
                Padding = new Padding(12, 8, 12, 4),
                ForeColor = Color.FromArgb(148, 163, 184),
                BackColor = Color.FromArgb(15, 23, 42),
                Font = new Font("Segoe UI", 8.5f)
            };

            lvExtensions = new ListView {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                GridLines = false,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.FromArgb(241, 245, 249)
            };
            lvExtensions.Columns.Add("Nama Ekstensi", 340);
            lvExtensions.Columns.Add("Status", 140);

            var pnlButtons = new FlowLayoutPanel {
                Dock = DockStyle.Bottom,
                Height = 52,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(10, 10, 10, 10),
                BackColor = Color.FromArgb(15, 23, 42)
            };

            btnAdd = CreateButton("+ Tambah dari Folder", Color.FromArgb(37, 99, 235));
            btnAdd.Click += async (s, e) => await OnAddClickedAsync();

            btnRun = CreateButton("▶ Run", Color.FromArgb(16, 185, 129));
            btnRun.Click += async (s, e) => await OnRunClickedAsync();

            btnToggle = CreateButton("Aktifkan/Nonaktifkan", Color.FromArgb(51, 65, 85));
            btnToggle.Click += async (s, e) => await OnToggleClickedAsync();

            btnRemove = CreateButton("Hapus", Color.FromArgb(185, 28, 28));
            btnRemove.Click += async (s, e) => await OnRemoveClickedAsync();

            btnClose = CreateButton("Tutup", Color.FromArgb(51, 65, 85));
            btnClose.Click += (s, e) => this.Close();

            pnlButtons.Controls.Add(btnAdd);
            pnlButtons.Controls.Add(btnRun);
            pnlButtons.Controls.Add(btnToggle);
            pnlButtons.Controls.Add(btnRemove);
            pnlButtons.Controls.Add(btnClose);

            this.Controls.Add(lvExtensions);
            this.Controls.Add(lblNote);
            this.Controls.Add(pnlButtons);
        }

        private Button CreateButton(string text, Color backColor) {
            return new Button {
                Text = text,
                AutoSize = true,
                Height = 32,
                Padding = new Padding(8, 0, 8, 0),
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = Color.White,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0)
            };
        }

        private async Task RefreshListAsync() {
            if (profile == null) return;
            try {
                var list = await profile.GetBrowserExtensionsAsync();
                currentExtensions.Clear();
                lvExtensions.Items.Clear();
                foreach (var ext in list) {
                    currentExtensions.Add(ext);
                    var item = new ListViewItem(string.IsNullOrEmpty(ext.Name) ? ext.Id : ext.Name);
                    item.SubItems.Add(ext.IsEnabled ? "Aktif" : "Nonaktif");
                    item.Tag = ext;
                    lvExtensions.Items.Add(item);
                }
            } catch (Exception ex) {
                MessageBox.Show(this, "Gagal memuat daftar ekstensi: " + ex.Message, "Ekstensi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private CoreWebView2BrowserExtension GetSelectedExtension() {
            if (lvExtensions.SelectedItems.Count == 0) return null;
            return lvExtensions.SelectedItems[0].Tag as CoreWebView2BrowserExtension;
        }

        private async Task OnAddClickedAsync() {
            using (var dlg = new FolderBrowserDialog()) {
                dlg.Description = "Pilih folder ekstensi Chrome unpacked (yang berisi manifest.json)";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try {
                    await ExtensionManager.InstallFromFolderAsync(profile, userDataFolder, dlg.SelectedPath);
                    await RefreshListAsync();
                } catch (Exception ex) {
                    MessageBox.Show(this, "Gagal memasang ekstensi:\n" + ex.Message, "Ekstensi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private async Task OnToggleClickedAsync() {
            var ext = GetSelectedExtension();
            if (ext == null) {
                MessageBox.Show(this, "Pilih ekstensi terlebih dahulu.", "Ekstensi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try {
                bool newState = !ext.IsEnabled;
                await ExtensionManager.SetEnabledAsync(ext, newState);
                string folder = ExtensionManager.ResolveExtensionFolder(ext, userDataFolder);
                if (!string.IsNullOrEmpty(folder)) {
                    ExtensionManager.SetGlobalEnabled(folder, newState);
                }
                await RefreshListAsync();
            } catch (Exception ex) {
                MessageBox.Show(this, "Gagal mengubah status ekstensi:\n" + ex.Message, "Ekstensi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task OnRemoveClickedAsync() {
            var ext = GetSelectedExtension();
            if (ext == null) {
                MessageBox.Show(this, "Pilih ekstensi terlebih dahulu.", "Ekstensi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string name = string.IsNullOrEmpty(ext.Name) ? ext.Id : ext.Name;
            if (MessageBox.Show(this, "Hapus ekstensi \"" + name + "\" dari SEMUA profil?", "Konfirmasi Hapus",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) {
                return;
            }

            try {
                await ExtensionManager.RemoveAsync(profile, userDataFolder, ext, null);
                await RefreshListAsync();
            } catch (Exception ex) {
                MessageBox.Show(this, "Gagal menghapus ekstensi:\n" + ex.Message, "Ekstensi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task OnRunClickedAsync() {
            var ext = GetSelectedExtension();
            if (ext == null) {
                MessageBox.Show(this, "Pilih ekstensi terlebih dahulu.", "Ekstensi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string extTitle = string.IsNullOrEmpty(ext.Name) ? ext.Id : ext.Name;
            if (!ext.IsEnabled) {
                try {
                    await ExtensionManager.SetEnabledAsync(ext, true);
                    string runFolder = ExtensionManager.ResolveExtensionFolder(ext, userDataFolder);
                    if (!string.IsNullOrEmpty(runFolder)) {
                        ExtensionManager.SetGlobalEnabled(runFolder, true);
                    }
                } catch (Exception ex) {
                    string err = "Gagal mengaktifkan ekstensi \"" + extTitle + "\": " + ex.Message;
                    if (onRunExtension != null) {
                        onRunExtension(extTitle, null, err);
                        this.Close();
                    } else {
                        MessageBox.Show(this, err, "Ekstensi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    return;
                }
            }

            string folder = ExtensionManager.ResolveExtensionFolder(ext, userDataFolder);
            if (string.IsNullOrEmpty(folder)) {
                string err = "Folder ekstensi tidak ditemukan di registry global NovaBrowser, jadi halaman UI-nya tidak dapat dibuka otomatis. Folder yang dicari: " +
                    ExtensionManager.DescribeGlobalRunSearch(extTitle, ext.Id) + ".";
                if (onRunExtension != null) {
                    onRunExtension(extTitle, null, err);
                    this.Close();
                } else {
                    MessageBox.Show(this, err, "Ekstensi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return;
            }

            string uiPath = null;
            try {
                string manifestJson = File.ReadAllText(Path.Combine(folder, "manifest.json"), Encoding.UTF8);
                uiPath = ExtensionManager.GetExtensionUiPath(manifestJson);
            } catch {
                uiPath = null;
            }

            if (string.IsNullOrEmpty(uiPath)) {
                string err = "Ekstensi \"" + extTitle + "\" tidak memiliki halaman UI (side_panel, popup action, maupun options page), jadi tidak ada yang dapat ditampilkan di side panel.";
                if (onRunExtension != null) {
                    onRunExtension(extTitle, null, err);
                    this.Close();
                } else {
                    MessageBox.Show(this, err, "Ekstensi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }

            string url = "chrome-extension://" + ext.Id + "/" + uiPath;
            if (onRunExtension != null) {
                onRunExtension(extTitle, url, null);
                this.Close();
            } else {
                MessageBox.Show(this, "URL UI Ekstensi:\n" + url, "Ekstensi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }
}
