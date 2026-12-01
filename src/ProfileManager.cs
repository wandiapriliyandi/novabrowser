using System;
using System.Drawing;
using System.IO;

namespace NovaBrowser {
    public class ProfileManager {
        public static string AppRoot {
            get {
                return AppDomain.CurrentDomain.BaseDirectory;
            }
        }

        public static string ProfilesDirectory {
            get {
                try {
                    // Gunakan %LocalAppData%\NovaBrowser\profiles (standar Windows, izin penuh tanpa admin)
                    string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    string dir = Path.Combine(localAppData, "NovaBrowser", "profiles");
                    if (!Directory.Exists(dir)) {
                        Directory.CreateDirectory(dir);
                    }
                    return dir;
                } catch {
                    try {
                        string fallbackDir = Path.Combine(AppRoot, "profiles");
                        if (!Directory.Exists(fallbackDir)) {
                            Directory.CreateDirectory(fallbackDir);
                        }
                        return fallbackDir;
                    } catch {
                        string tempDir = Path.Combine(Path.GetTempPath(), "NovaBrowser", "profiles");
                        if (!Directory.Exists(tempDir)) {
                            Directory.CreateDirectory(tempDir);
                        }
                        return tempDir;
                    }
                }
            }
        }

        public static string AppDataRoot {
            get {
                string profilesDir = ProfilesDirectory;
                try {
                    string parent = Path.GetDirectoryName(profilesDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                    if (!string.IsNullOrEmpty(parent)) return parent;
                } catch { }
                return profilesDir;
            }
        }

        public static string GlobalExtensionsDirectory {
            get { return Path.Combine(AppDataRoot, "extensions"); }
        }

        public static string GlobalExtensionsRegistryPath {
            get { return Path.Combine(AppDataRoot, "extensions.json"); }
        }

        public static string GlobalExtensionsStatePath {
            get { return Path.Combine(AppDataRoot, "extensions-state.json"); }
        }

        public string CurrentProfile { get; set; }
        public string ProxyServer { get; set; }
        public bool DisableWebSecurity { get; set; }
        public bool UseDoH { get; set; } // DNS over HTTPS

        public ProfileManager(string profileName = "Default") {
            this.CurrentProfile = string.IsNullOrWhiteSpace(profileName) ? "Default" : profileName;
            this.ProxyServer = string.Empty;
            this.DisableWebSecurity = false;
            this.UseDoH = false;
        }

        public string GetUserDataFolder() {
            try {
                string profilePath = Path.Combine(ProfilesDirectory, this.CurrentProfile);
                if (!Directory.Exists(profilePath)) {
                    Directory.CreateDirectory(profilePath);
                }
                return profilePath;
            } catch {
                string safePath = Path.Combine(Path.GetTempPath(), "NovaBrowser", "profiles", this.CurrentProfile);
                try {
                    if (!Directory.Exists(safePath)) Directory.CreateDirectory(safePath);
                } catch { }
                return safePath;
            }
        }

        public string BuildCommandLineArguments() {
            var args = new System.Text.StringBuilder();

            // Disable WebRTC leak if proxy is set or pentest mode
            if (!string.IsNullOrEmpty(this.ProxyServer)) {
                args.Append(" --proxy-server=\"" + this.ProxyServer + "\"");
            }

            // Disable web security (CORS/CSP bypass for API testing)
            if (this.DisableWebSecurity) {
                args.Append(" --disable-web-security --allow-running-insecure-content --ignore-certificate-errors");
            }

            // DNS Over HTTPS (Cloudflare 1.1.1.1 Anti-Blokir)
            if (this.UseDoH) {
                args.Append(" --enable-features=DnsOverHttps --dns-over-https-templates=\"https://cloudflare-dns.com/dns-query{?dns}\"");
            }

            // Opsi Hemat Memori & Stabilitas Maksimal WebView2
            args.Append(" --disable-background-networking");
            args.Append(" --disable-component-update");
            args.Append(" --disable-default-apps");
            args.Append(" --disable-domain-reliability");
            args.Append(" --disable-sync");
            args.Append(" --disable-speech-api");

            return args.ToString().Trim();
        }

        public static string SanitizeProfileName(string rawName) {
            if (string.IsNullOrWhiteSpace(rawName)) {
                return string.Empty;
            }
            string trimmed = rawName.Trim();
            char[] invalid = Path.GetInvalidFileNameChars();
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < trimmed.Length; i++) {
                char c = trimmed[i];
                bool isInvalid = false;
                for (int j = 0; j < invalid.Length; j++) {
                    if (c == invalid[j]) {
                        isInvalid = true;
                        break;
                    }
                }
                if (!isInvalid) {
                    sb.Append(c);
                }
            }
            string cleaned = sb.ToString().Trim();
            if (cleaned == "." || cleaned == "..") {
                return string.Empty;
            }
            return cleaned;
        }

        public static bool CreateProfile(string rawName, out string createdName, out string errorMessage) {
            createdName = SanitizeProfileName(rawName);
            errorMessage = string.Empty;
            if (string.IsNullOrEmpty(createdName)) {
                errorMessage = "Nama profil tidak valid atau kosong.";
                return false;
            }
            try {
                string[] existing = GetAvailableProfiles();
                for (int i = 0; i < existing.Length; i++) {
                    if (string.Equals(existing[i], createdName, StringComparison.OrdinalIgnoreCase)) {
                        errorMessage = "Profil '" + createdName + "' sudah ada.";
                        return false;
                    }
                }
                string targetDir = Path.Combine(ProfilesDirectory, createdName);
                Directory.CreateDirectory(targetDir);
                WriteColorMeta(targetDir, ComputeProfileColorIndex(createdName));
                return true;
            } catch (Exception ex) {
                errorMessage = "Gagal membuat profil: " + ex.Message;
                return false;
            }
        }

        public static bool RenameProfile(string oldName, string rawNewName, out string newName, out string errorMessage) {
            newName = SanitizeProfileName(rawNewName);
            errorMessage = string.Empty;
            if (string.IsNullOrWhiteSpace(oldName) ||
                string.Equals(oldName.Trim(), "Default", StringComparison.OrdinalIgnoreCase)) {
                errorMessage = "Profil Default tidak dapat diubah namanya.";
                return false;
            }
            if (string.IsNullOrEmpty(newName)) {
                errorMessage = "Nama profil baru tidak valid atau kosong.";
                return false;
            }
            string[] existing = GetAvailableProfiles();
            for (int i = 0; i < existing.Length; i++) {
                if (string.Equals(existing[i], newName, StringComparison.OrdinalIgnoreCase)) {
                    errorMessage = "Profil '" + newName + "' sudah ada.";
                    return false;
                }
            }
            string oldDir = Path.Combine(ProfilesDirectory, oldName.Trim());
            string newDir = Path.Combine(ProfilesDirectory, newName);
            if (!Directory.Exists(oldDir)) {
                errorMessage = "Folder profil '" + oldName + "' tidak ditemukan.";
                return false;
            }
            try {
                Directory.Move(oldDir, newDir);
                return true;
            } catch (IOException ex) {
                errorMessage = "Gagal memindahkan folder profil (mungkin masih digunakan): " + ex.Message;
                return false;
            } catch (Exception ex) {
                errorMessage = "Gagal mengubah nama profil: " + ex.Message;
                return false;
            }
        }

        public static bool DeleteProfile(string profileName, out string errorMessage) {
            errorMessage = string.Empty;
            if (string.IsNullOrWhiteSpace(profileName) ||
                string.Equals(profileName.Trim(), "Default", StringComparison.OrdinalIgnoreCase)) {
                errorMessage = "Profil Default tidak dapat dihapus.";
                return false;
            }
            string targetDir = Path.Combine(ProfilesDirectory, profileName.Trim());
            if (!Directory.Exists(targetDir)) {
                errorMessage = "Folder profil '" + profileName + "' tidak ditemukan.";
                return false;
            }
            try {
                Directory.Delete(targetDir, true);
                return true;
            } catch (IOException ex) {
                errorMessage = "Gagal menghapus folder profil (mungkin masih digunakan): " + ex.Message;
                return false;
            } catch (Exception ex) {
                errorMessage = "Gagal menghapus profil: " + ex.Message;
                return false;
            }
        }

        public static string[] GetAvailableProfiles() {
            try {
                string defaultDir = Path.Combine(ProfilesDirectory, "Default");
                if (!Directory.Exists(defaultDir)) {
                    Directory.CreateDirectory(defaultDir);
                }

                string[] dirs = Directory.GetDirectories(ProfilesDirectory);
                var list = new System.Collections.Generic.List<string>();
                for (int i = 0; i < dirs.Length; i++) {
                    string name = Path.GetFileName(dirs[i]);
                    if (!string.IsNullOrEmpty(name) && !string.Equals(name, "Default", StringComparison.OrdinalIgnoreCase)) {
                        list.Add(name);
                    }
                }
                list.Sort(StringComparer.OrdinalIgnoreCase);
                list.Insert(0, "Default");
                return list.ToArray();
            } catch {
                return new string[] { "Default" };
            }
        }

        private static readonly Color[] ProfilePalette = new Color[] {
            Color.FromArgb(56, 189, 248),  // Sky Blue
            Color.FromArgb(52, 211, 153),  // Emerald
            Color.FromArgb(251, 146, 60),  // Orange
            Color.FromArgb(167, 139, 250), // Violet
            Color.FromArgb(244, 114, 182), // Pink
            Color.FromArgb(250, 204, 21),  // Yellow
            Color.FromArgb(45, 212, 191),  // Teal
            Color.FromArgb(248, 113, 113), // Coral Red
            Color.FromArgb(129, 140, 248), // Indigo
            Color.FromArgb(163, 230, 53),  // Lime
            Color.FromArgb(232, 121, 249), // Fuchsia
            Color.FromArgb(34, 211, 238)   // Cyan
        };

        private static int ComputeProfileColorIndex(string profileName) {
            string normalized = profileName.Trim().ToLowerInvariant();
            uint hash = 2166136261u;
            for (int i = 0; i < normalized.Length; i++) {
                hash ^= (uint)normalized[i];
                hash *= 16777619u;
            }
            return (int)(hash % (uint)ProfilePalette.Length);
        }

        private static void WriteColorMeta(string profileDir, int colorIndex) {
            try {
                if (Directory.Exists(profileDir)) {
                    File.WriteAllText(Path.Combine(profileDir, "profile.meta"), "colorIndex=" + colorIndex);
                }
            } catch {
                // Best-effort metadata write
            }
        }

        public static Color GetProfileColor(string profileName) {
            if (string.IsNullOrWhiteSpace(profileName) ||
                string.Equals(profileName.Trim(), "Default", StringComparison.OrdinalIgnoreCase)) {
                return Color.FromArgb(51, 65, 85); // Netral bawaan tema
            }

            string trimmed = profileName.Trim();
            string profileDir = Path.Combine(ProfilesDirectory, trimmed);
            string metaPath = Path.Combine(profileDir, "profile.meta");
            try {
                if (File.Exists(metaPath)) {
                    string content = File.ReadAllText(metaPath).Trim();
                    if (content.StartsWith("colorIndex=", StringComparison.OrdinalIgnoreCase)) {
                        int parsed;
                        if (int.TryParse(content.Substring("colorIndex=".Length).Trim(), out parsed) &&
                            parsed >= 0 && parsed < ProfilePalette.Length) {
                            return ProfilePalette[parsed];
                        }
                    }
                }
            } catch {
                // Fallback to FNV-1a hash
            }

            int index = ComputeProfileColorIndex(trimmed);
            WriteColorMeta(profileDir, index);
            return ProfilePalette[index];
        }

        public static Color BlendColor(Color baseColor, Color tintColor, double tintRatio) {
            if (tintRatio < 0.0) tintRatio = 0.0;
            if (tintRatio > 1.0) tintRatio = 1.0;
            int r = (int)(baseColor.R * (1.0 - tintRatio) + tintColor.R * tintRatio);
            int g = (int)(baseColor.G * (1.0 - tintRatio) + tintColor.G * tintRatio);
            int b = (int)(baseColor.B * (1.0 - tintRatio) + tintColor.B * tintRatio);
            return Color.FromArgb(r, g, b);
        }
    }
}

