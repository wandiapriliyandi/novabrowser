using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace NovaBrowser {
    /// <summary>
    /// Mengelola ekstensi Chrome (unpacked) per profil pada WebView2.
    /// </summary>
    public static class ExtensionManager {
        private static readonly object syncLock = new object();
        private static readonly Dictionary<string, HashSet<string>> loadedInProcess =
            new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        public static string GetRegistryPath(string userDataFolder) {
            return Path.Combine(userDataFolder, "extensions.json");
        }

        public static string GetExtensionsRoot(string userDataFolder) {
            return Path.Combine(userDataFolder, "extensions");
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
            var result = new List<string>();
            if (string.IsNullOrEmpty(userDataFolder)) return result;
            string path = GetRegistryPath(userDataFolder);
            if (!File.Exists(path)) return result;

            try {
                string json = File.ReadAllText(path, Encoding.UTF8);
                return ParseJsonStringArray(json);
            } catch {
                return result;
            }
        }

        public static void SaveRegistry(string userDataFolder, List<string> folders) {
            if (string.IsNullOrEmpty(userDataFolder)) return;
            Directory.CreateDirectory(userDataFolder);
            string path = GetRegistryPath(userDataFolder);
            string json = SerializeJsonStringArray(folders);
            File.WriteAllText(path, json, Encoding.UTF8);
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

            foreach (string folder in folders) {
                if (string.IsNullOrWhiteSpace(folder)) continue;
                if (!Directory.Exists(folder)) continue;
                if (!File.Exists(Path.Combine(folder, "manifest.json"))) continue;

                bool alreadyTracked;
                lock (syncLock) {
                    alreadyTracked = loadedSet.Contains(folder);
                }
                if (alreadyTracked) continue;

                // Jika profil WebView2 sudah memuat ekstensi ini (persisten), tetap tandai di proses ini.
                try {
                    await profile.AddBrowserExtensionAsync(folder);
                } catch {
                    // Abaikan jika sudah terpasang atau gagal memuat agar tab tetap berjalan.
                }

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
            await ext.RemoveAsync();

            if (!string.IsNullOrEmpty(userDataFolder)) {
                List<string> folders = LoadRegistry(userDataFolder);
                if (!string.IsNullOrEmpty(folderPath)) {
                    folders.RemoveAll(f => string.Equals(f, folderPath, StringComparison.OrdinalIgnoreCase));
                    SaveRegistry(userDataFolder, folders);
                    lock (syncLock) {
                        GetLoadedSet(userDataFolder).Remove(folderPath);
                    }
                    try {
                        if (Directory.Exists(folderPath)) Directory.Delete(folderPath, true);
                    } catch { }
                }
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
    }

    /// <summary>
    /// Dialog manajemen ekstensi Chrome per profil.
    /// </summary>
    public class ExtensionManagerForm : Form {
        private readonly CoreWebView2Profile profile;
        private readonly string userDataFolder;
        private ListView lvExtensions;
        private Button btnAdd;
        private Button btnToggle;
        private Button btnRemove;
        private Button btnClose;
        private Label lblNote;
        private readonly List<CoreWebView2BrowserExtension> currentExtensions = new List<CoreWebView2BrowserExtension>();

        public ExtensionManagerForm(CoreWebView2Profile profile, string userDataFolder) {
            this.profile = profile;
            this.userDataFolder = userDataFolder;
            InitializeUI();
            this.Load += async (s, e) => await RefreshListAsync();
        }

        private void InitializeUI() {
            this.Text = "Ekstensi Chrome (Profil Ini)";
            this.Size = new Size(560, 420);
            this.MinimumSize = new Size(480, 340);
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Color.FromArgb(15, 23, 42);
            this.ForeColor = Color.FromArgb(241, 245, 249);
            this.Font = new Font("Segoe UI", 9.5f);

            lblNote = new Label {
                Text = "Hanya folder ekstensi unpacked (manifest.json di root). File .crx & instal langsung dari Chrome Web Store tidak didukung WebView2.",
                Dock = DockStyle.Top,
                Height = 40,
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

            btnToggle = CreateButton("Aktifkan/Nonaktifkan", Color.FromArgb(51, 65, 85));
            btnToggle.Click += async (s, e) => await OnToggleClickedAsync();

            btnRemove = CreateButton("Hapus", Color.FromArgb(185, 28, 28));
            btnRemove.Click += async (s, e) => await OnRemoveClickedAsync();

            btnClose = CreateButton("Tutup", Color.FromArgb(51, 65, 85));
            btnClose.Click += (s, e) => this.Close();

            pnlButtons.Controls.Add(btnAdd);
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
                await ExtensionManager.SetEnabledAsync(ext, !ext.IsEnabled);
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
            if (MessageBox.Show(this, "Hapus ekstensi \"" + name + "\" dari profil ini?", "Konfirmasi Hapus",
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
    }
}
