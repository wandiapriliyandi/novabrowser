using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using CefSharp;
using CefSharp.Handler;
using CefSharp.WinForms;

namespace NovaCef
{
    // Jendela Nova Chromium — Milestone 1 (inti harian):
    // navigasi + address bar (bingkai WinForms milik Nova), tab strip host,
    // multi-profil dasar via RequestContext per profil, popup -> tab baru,
    // dan TAB TIDUR sederhana (dispose browser tab tak aktif, buat ulang saat dibuka).
    // Arsitektur & batas jujurnya: lihat RENCANA.md §3-§4.
    public class MainForm : Form
    {
        public const string HomeUrl = "https://www.google.com";

        private readonly Dictionary<string, RequestContext> contexts =
            new Dictionary<string, RequestContext>(StringComparer.OrdinalIgnoreCase);
        private readonly List<TabData> tabs = new List<TabData>();

        private TextBox addressBox;
        private Button backButton;
        private Button forwardButton;
        private ComboBox profileBox;
        private Label statusLabel;
        private TabControl tabStrip;
        private Timer sleepTimer;
        private bool rebuildingProfileBox;

        private class TabData
        {
            public TabPage Page;
            public ChromiumWebBrowser Browser;   // null saat tidur
            public string Profile;
            public string Url = HomeUrl;
            public string Title = "Tab Baru";
            public DateTime LastActive = DateTime.Now;
            public bool IsLoading;
            public bool Sleeping;
            public double ScrollY;
            public bool RestoreScrollPending;
        }

        // Popup (window.open / target _blank / OAuth) dijadikan TAB BARU seprofil,
        // bukan jendela Chrome lepas — meniru perbaikan popup Nova lama (v1.7.8/1.7.11).
        private class TabPopupHandler : LifeSpanHandler
        {
            private readonly MainForm form;
            private readonly TabData owner;

            public TabPopupHandler(MainForm form, TabData owner)
            {
                this.form = form;
                this.owner = owner;
            }

            protected override bool OnBeforePopup(IWebBrowser chromiumWebBrowser, IBrowser browser,
                IFrame frame, string targetUrl, string targetFrameName,
                WindowOpenDisposition targetDisposition, bool userGesture,
                IPopupFeatures popupFeatures, IWindowInfo windowInfo,
                IBrowserSettings browserSettings, ref bool noJavascriptAccess,
                out IWebBrowser newBrowser)
            {
                newBrowser = null;
                if (!string.IsNullOrEmpty(targetUrl))
                {
                    string url = targetUrl;
                    string profile = owner.Profile;
                    form.BeginInvoke((Action)(() => form.AddTab(url, profile, true)));
                }
                return true; // true = popup bawaan dibatalkan, sudah ditangani host
            }
        }

        public MainForm()
        {
            Text = "Nova Chromium — Milestone 1 (basis CefSharp Chrome runtime)";
            Width = 1280;
            Height = 860;
            StartPosition = FormStartPosition.CenterScreen;

            BuildToolbar();
            tabStrip = new TabControl { Dock = DockStyle.Fill };
            tabStrip.SelectedIndexChanged += (s, e) => OnTabSelected();
            Controls.Add(tabStrip);

            sleepTimer = new Timer { Interval = 15000 };
            sleepTimer.Tick += (s, e) => SleepCheck();
            sleepTimer.Start();

            FormClosing += (s, e) =>
            {
                sleepTimer.Stop();
                foreach (var t in tabs)
                {
                    if (t.Browser != null)
                    {
                        t.Browser.Dispose();
                        t.Browser = null;
                    }
                }
            };

            // BISECT V3 (PERBAIKAN-CRASH): tab pertama dibuat LANGSUNG di
            // konstruktor, persis prototipe (dulu: di event Shown).
            AddTab(HomeUrl, "Default", true);
        }

        private void BuildToolbar()
        {
            var bar = new Panel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(4, 5, 4, 0) };

            backButton = new Button { Text = "◀", Width = 34 };
            backButton.Click += (s, e) => { var t = Current; if (t != null && t.Browser != null) t.Browser.Back(); };
            forwardButton = new Button { Text = "▶", Width = 34 };
            forwardButton.Click += (s, e) => { var t = Current; if (t != null && t.Browser != null) t.Browser.Forward(); };
            var refreshButton = new Button { Text = "⟳", Width = 34 };
            refreshButton.Click += (s, e) => { var t = Current; if (t != null && t.Browser != null) t.Browser.Reload(); };
            var homeButton = new Button { Text = "⌂", Width = 34 };
            homeButton.Click += (s, e) => NavigateCurrent(HomeUrl);

            addressBox = new TextBox { Width = 520 };
            addressBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    NavigateCurrent(addressBox.Text);
                }
            };
            var goButton = new Button { Text = "Go", Width = 44 };
            goButton.Click += (s, e) => NavigateCurrent(addressBox.Text);

            var profileLabel = new Label { Text = "Profil tab baru:", AutoSize = true, Padding = new Padding(10, 5, 0, 0) };
            profileBox = new ComboBox { Width = 130, DropDownStyle = ComboBoxStyle.DropDownList };
            RefreshProfileBox("Default");
            var addProfileButton = new Button { Text = "+ Profil", Width = 64 };
            addProfileButton.Click += (s, e) => AddProfileClicked();

            var newTabButton = new Button { Text = "+ Tab", Width = 54 };
            newTabButton.Click += (s, e) => AddTab(HomeUrl, SelectedProfile, true);
            var extButton = new Button { Text = "Ekstensi", Width = 74 };
            extButton.Click += (s, e) => NavigateCurrent("chrome://extensions");
            var museButton = new Button { Text = "muse.ai", Width = 66 };
            museButton.Click += (s, e) => NavigateCurrent("https://muse.ai");

            statusLabel = new Label { Text = "", AutoSize = true, Padding = new Padding(10, 5, 0, 0) };

            bar.Controls.Add(statusLabel);
            bar.Controls.Add(museButton);
            bar.Controls.Add(extButton);
            bar.Controls.Add(newTabButton);
            bar.Controls.Add(addProfileButton);
            bar.Controls.Add(profileBox);
            bar.Controls.Add(profileLabel);
            bar.Controls.Add(goButton);
            bar.Controls.Add(addressBox);
            bar.Controls.Add(homeButton);
            bar.Controls.Add(refreshButton);
            bar.Controls.Add(forwardButton);
            bar.Controls.Add(backButton);
            // Panel biasa: urutan visual diatur manual lewat Dock kanan untuk label status.
            foreach (Control c in bar.Controls) { c.Dock = DockStyle.None; }
            LayoutToolbar(bar);
            Controls.Add(bar);
        }

        private void LayoutToolbar(Panel bar)
        {
            // Susun manual kiri->kanan (Panel + Dock=None supaya sederhana & stabil).
            int x = 4;
            var order = new List<Control>();
            // Controls ditambahkan terbalik di atas; ambil berdasarkan tipe/urutan nama:
            order.Add(backButton); order.Add(forwardButton);
            // refresh & home ditemukan dari koleksi:
            foreach (Control c in bar.Controls)
            {
                if (c is Button && (c.Text == "⟳" || c.Text == "⌂")) order.Add(c);
            }
            order.Add(addressBox);
            foreach (Control c in bar.Controls)
            {
                if (c is Button && c.Text == "Go") order.Add(c);
            }
            foreach (Control c in bar.Controls)
            {
                if (c is Label && c.Text == "Profil tab baru:") order.Add(c);
            }
            order.Add(profileBox);
            foreach (Control c in bar.Controls)
            {
                if (c is Button && (c.Text == "+ Profil" || c.Text == "+ Tab" || c.Text == "Ekstensi" || c.Text == "muse.ai")) order.Add(c);
            }
            order.Add(statusLabel);
            foreach (var c in order)
            {
                c.Location = new Point(x, 5);
                x += c.Width + 4;
            }
            addressBox.Width = 460;
        }

        private string SelectedProfile
        {
            get
            {
                var v = profileBox != null ? profileBox.SelectedItem as string : null;
                return string.IsNullOrEmpty(v) ? "Default" : v;
            }
        }

        private void RefreshProfileBox(string select)
        {
            rebuildingProfileBox = true;
            profileBox.Items.Clear();
            foreach (var p in ProfileStore.ListProfiles())
            {
                profileBox.Items.Add(p);
            }
            int idx = profileBox.Items.IndexOf(select);
            profileBox.SelectedIndex = idx >= 0 ? idx : 0;
            rebuildingProfileBox = false;
        }

        private void AddProfileClicked()
        {
            using (var dlg = new Form())
            {
                dlg.Text = "Profil baru";
                dlg.Width = 320; dlg.Height = 130;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false; dlg.MinimizeBox = false;
                var box = new TextBox { Left = 12, Top = 12, Width = 280 };
                var ok = new Button { Text = "Buat", Left = 140, Top = 44, Width = 70, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Batal", Left = 222, Top = 44, Width = 70, DialogResult = DialogResult.Cancel };
                dlg.Controls.Add(box); dlg.Controls.Add(ok); dlg.Controls.Add(cancel);
                dlg.AcceptButton = ok; dlg.CancelButton = cancel;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    string created = ProfileStore.CreateProfile(box.Text);
                    if (created != null)
                    {
                        RefreshProfileBox(created);
                        AddTab(HomeUrl, created, true);
                    }
                    else
                    {
                        MessageBox.Show(this, "Nama profil tidak valid (huruf/angka/spasi, maks 40).",
                            "Nova Chromium", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            }
        }

        private RequestContext ContextFor(string profile)
        {
            RequestContext ctx;
            if (!contexts.TryGetValue(profile, out ctx))
            {
                var settings = new RequestContextSettings
                {
                    CachePath = ProfileStore.ProfileDir(profile),
                    PersistSessionCookies = true,
                };
                ctx = new RequestContext(settings);
                contexts[profile] = ctx;
            }
            return ctx;
        }

        private TabData Current
        {
            get
            {
                if (tabStrip == null || tabStrip.SelectedTab == null) return null;
                return tabStrip.SelectedTab.Tag as TabData;
            }
        }

        public void AddTab(string url, string profile, bool activate)
        {
            var data = new TabData
            {
                Profile = string.IsNullOrEmpty(profile) ? "Default" : profile,
                Url = string.IsNullOrEmpty(url) ? HomeUrl : url,
                LastActive = DateTime.Now,
            };
            data.Page = new TabPage();
            data.Page.Tag = data;
            tabs.Add(data);
            tabStrip.TabPages.Add(data.Page);
            CreateBrowser(data);
            UpdateTabText(data);
            if (activate)
            {
                tabStrip.SelectedTab = data.Page;
            }
        }

        private void CreateBrowser(TabData data)
        {
            // BISECT V1 (PERBAIKAN-CRASH): RequestContext per profil DIMATIKAN —
            // browser memakai konteks global bawaan, persis prototipe yang sehat.
            // Tersangka #1: CachePath kustom per profil di mode Chrome-style.
            var browser = new ChromiumWebBrowser(data.Url)
            {
                Dock = DockStyle.Fill,
                // BISECT V3 (PERBAIKAN-CRASH): LifeSpanHandler DIMATIKAN sementara.
                // Tersangka #3: handler popup + urutan pembuatan kontrol.
                // LifeSpanHandler = new TabPopupHandler(this, data),
            };
            data.Browser = browser;
            data.Page.Controls.Add(browser);

            browser.AddressChanged += (s, e) =>
            {
                BeginInvoke((Action)(() =>
                {
                    data.Url = e.Address;
                    if (Current == data && !addressBox.Focused)
                    {
                        addressBox.Text = e.Address;
                    }
                }));
            };
            browser.TitleChanged += (s, e) =>
            {
                BeginInvoke((Action)(() =>
                {
                    data.Title = string.IsNullOrEmpty(e.Title) ? data.Url : e.Title;
                    UpdateTabText(data);
                }));
            };
            browser.LoadingStateChanged += (s, e) =>
            {
                BeginInvoke((Action)(() =>
                {
                    data.IsLoading = e.IsLoading;
                    if (Current == data)
                    {
                        backButton.Enabled = e.CanGoBack;
                        forwardButton.Enabled = e.CanGoForward;
                        statusLabel.Text = e.IsLoading ? "memuat…" : "siap";
                    }
                    if (!e.IsLoading && data.RestoreScrollPending)
                    {
                        data.RestoreScrollPending = false;
                        var b = data.Browser;
                        if (b != null && data.ScrollY > 0)
                        {
                            b.EvaluateScriptAsync("window.scrollTo(0," +
                                data.ScrollY.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")");
                        }
                    }
                }));
            };
        }

        private void UpdateTabText(TabData data)
        {
            string title = data.Title;
            if (title.Length > 28) title = title.Substring(0, 28) + "…";
            data.Page.Text = (data.Sleeping ? "(tidur) " : "") + "[" + data.Profile + "] " + title;
            data.Page.ToolTipText = data.Url;
        }

        private void OnTabSelected()
        {
            var data = Current;
            if (data == null) return;
            data.LastActive = DateTime.Now;
            if (data.Sleeping)
            {
                WakeTab(data);
            }
            if (!addressBox.Focused)
            {
                addressBox.Text = data.Url;
            }
            statusLabel.Text = data.Sleeping ? "membangunkan tab…" : "";
        }

        private void NavigateCurrent(string url)
        {
            var data = Current;
            if (data == null)
            {
                AddTab(NormalizeUrl(url), SelectedProfile, true);
                return;
            }
            if (data.Sleeping)
            {
                data.Url = NormalizeUrl(url);
                WakeTab(data);
                return;
            }
            data.Browser.Load(NormalizeUrl(url));
        }

        private static string NormalizeUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return HomeUrl;
            url = url.Trim();
            if (url.Contains("://") || url.StartsWith("about:") || url.StartsWith("chrome://"))
            {
                return url;
            }
            // Teks dengan titik tanpa spasi dianggap alamat; selain itu pencarian Google.
            if (!url.Contains(" ") && url.Contains("."))
            {
                return "https://" + url;
            }
            return "https://www.google.com/search?q=" + Uri.EscapeDataString(url);
        }

        // === TAB TIDUR (Milestone 1, versi host) ===
        // CEF tidak punya API tab-discard ala Chrome, jadi tab tak aktif melewati
        // ambang dibuang kontrol browsernya (proses renderer-nya ikut lepas) dan
        // dibuat ulang dari RequestContext yang sama saat tab dibuka lagi.
        // State halaman (form/JS/media) hilang — batas ini dicatat di RENCANA.md §4.
        private void SleepCheck()
        {
            var now = DateTime.Now;
            foreach (var t in tabs)
            {
                if (t.Sleeping || t.Browser == null) continue;
                if (Current == t) continue;
                if (t.IsLoading) continue;
                if ((now - t.LastActive).TotalMinutes < Program.SleepThresholdMinutes) continue;
                SleepTab(t);
            }
        }

        private async void SleepTab(TabData data)
        {
            var browser = data.Browser;
            if (browser == null || data.Sleeping) return;
            try
            {
                var resp = await browser.EvaluateScriptAsync("window.scrollY");
                if (resp != null && resp.Success && resp.Result != null)
                {
                    data.ScrollY = Convert.ToDouble(resp.Result);
                }
            }
            catch { /* posisi scroll best effort saja */ }

            if (data.Browser == null) return;
            data.Page.Controls.Remove(browser);
            browser.Dispose();
            data.Browser = null;
            data.Sleeping = true;
            UpdateTabText(data);
        }

        private void WakeTab(TabData data)
        {
            data.Sleeping = false;
            data.RestoreScrollPending = data.ScrollY > 0;
            CreateBrowser(data);
            UpdateTabText(data);
            data.LastActive = DateTime.Now;
        }
    }
}
