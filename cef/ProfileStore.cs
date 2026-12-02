using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace NovaCef
{
    // Daftar profil Nova Chromium (Milestone 1, dasar saja):
    // data di %LocalAppData%\NovaBrowserCef\profiles\<NamaProfil>\
    // Satu folder cache CEF (RequestContext CachePath) per profil = isolasi
    // cookie/storage antar profil, meniru model profil Nova WebView2 lama.
    public static class ProfileStore
    {
        public static string RootDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NovaBrowserCef");
            }
        }

        public static string ProfilesDir
        {
            get { return Path.Combine(RootDir, "profiles"); }
        }

        // Folder ekstensi global Nova lama (v1.10.13+): dipakai untuk memuat
        // Muse from Meta di semua profil Chromium lewat --load-extension.
        public static string LegacyGlobalExtensionsDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NovaBrowser", "extensions");
            }
        }

        public static string MuseExtensionFolder
        {
            get { return Path.Combine(LegacyGlobalExtensionsDir, "muse-from-meta"); }
        }

        public static string SanitizeProfileName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }
            string name = Regex.Replace(raw.Trim(), @"[^A-Za-z0-9 _\-]", "");
            name = name.Trim();
            if (name.Length == 0 || name.Length > 40)
            {
                return null;
            }
            return name;
        }

        public static List<string> ListProfiles()
        {
            var result = new List<string>();
            Directory.CreateDirectory(ProfilesDir);
            // "Default" selalu ada dan selalu pertama.
            Directory.CreateDirectory(ProfileDir("Default"));
            result.Add("Default");
            foreach (string dir in Directory.GetDirectories(ProfilesDir))
            {
                string name = Path.GetFileName(dir);
                if (!string.Equals(name, "Default", StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(name);
                }
            }
            result.Sort((a, b) =>
            {
                if (a == "Default") return -1;
                if (b == "Default") return 1;
                return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
            });
            return result;
        }

        public static string CreateProfile(string rawName)
        {
            string name = SanitizeProfileName(rawName);
            if (name == null)
            {
                return null;
            }
            Directory.CreateDirectory(ProfileDir(name));
            return name;
        }

        public static string ProfileDir(string profileName)
        {
            return Path.Combine(ProfilesDir, profileName);
        }
    }
}
