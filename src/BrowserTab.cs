using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace NovaBrowser {
    public class BrowserTab : UserControl {
        private static System.Collections.Generic.Dictionary<string, CoreWebView2Environment> envCache = new System.Collections.Generic.Dictionary<string, CoreWebView2Environment>();

        public static void RenameProfileEnvCache(string oldName, string newName) {
            if (string.IsNullOrWhiteSpace(oldName) || string.IsNullOrWhiteSpace(newName)) return;
            string oldPrefix = oldName.Trim() + "_";
            string newPrefix = newName.Trim() + "_";
            lock (envCache) {
                var keysToMove = new System.Collections.Generic.List<string>();
                foreach (var key in envCache.Keys) {
                    if (key.StartsWith(oldPrefix, StringComparison.OrdinalIgnoreCase)) {
                        keysToMove.Add(key);
                    }
                }
                foreach (var oldKey in keysToMove) {
                    var env = envCache[oldKey];
                    envCache.Remove(oldKey);
                    string newKey = newPrefix + oldKey.Substring(oldPrefix.Length);
                    envCache[newKey] = env;
                }
            }
        }

        private WebView2 webView;
        private MainForm mainForm;
        private ProfileManager profileManager;
        private bool isInitialized = false;
        private bool isPopupMode = false;
        private CoreWebView2Environment activeEnvironment;
        private TaskCompletionSource<CoreWebView2> coreReadyTcs = new TaskCompletionSource<CoreWebView2>();
        private string pendingUrl = "";

        public string CurrentUrl {
            get {
                if (webView != null && webView.CoreWebView2 != null) {
                    return webView.CoreWebView2.Source ?? "";
                }
                return pendingUrl;
            }
        }

        public string PageTitle { get; private set; }
        public bool IsLoading { get; private set; }
        public string ProfileName {
            get {
                return profileManager != null ? profileManager.CurrentProfile : "Default";
            }
        }
        public CoreWebView2 Core {
            get { return webView != null ? webView.CoreWebView2 : null; }
        }
        public CoreWebView2Environment Environment {
            get { return activeEnvironment; }
        }
        public string GetUserDataFolder() {
            return profileManager != null ? profileManager.GetUserDataFolder() : "";
        }

        public event Action<BrowserTab, string> TitleChanged;
        public event Action<BrowserTab, string> UrlChanged;
        public event Action<BrowserTab, bool> LoadingStateChanged;
        public event Action<BrowserTab> CloseRequested;
        public event Action<BrowserTab> PanelActivated;

        public BrowserTab(MainForm form, ProfileManager profMgr, string initialUrl = "", bool isPopup = false) {
            this.mainForm = form;
            this.profileManager = profMgr;
            this.isPopupMode = isPopup;
            this.PageTitle = isPopup ? "Popup" : "Tab Baru";
            this.pendingUrl = string.IsNullOrEmpty(initialUrl) ? "about:blank" : initialUrl;
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(15, 23, 42);
            this.Enter += (s, e) => { if (PanelActivated != null) PanelActivated(this); };

            InitializeWebView();
        }

        public Task<CoreWebView2> WaitForCoreWebView2Async() {
            return coreReadyTcs.Task;
        }

        private async void InitializeWebView() {
            try {
                webView = new WebView2() {
                    Dock = DockStyle.Fill
                };
                webView.GotFocus += (s, e) => { if (PanelActivated != null) PanelActivated(this); };
                this.Controls.Add(webView);

                string userDataFolder = profileManager.GetUserDataFolder();
                string args = profileManager.BuildCommandLineArguments();
                string envKey = profileManager.CurrentProfile + "_" + args;

                CoreWebView2Environment environment;
                lock (envCache) {
                    if (!envCache.TryGetValue(envKey, out environment)) {
                        environment = null;
                    }
                }

                if (environment == null) {
                    bool failed = false;
                    try {
                        var envOptions = new CoreWebView2EnvironmentOptions(args);
                        envOptions.AreBrowserExtensionsEnabled = true;
                        environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder, envOptions);
                    } catch {
                        failed = true;
                    }

                    if (failed || environment == null) {
                        try {
                            var extOnlyOptions = new CoreWebView2EnvironmentOptions() { AreBrowserExtensionsEnabled = true };
                            environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder, extOnlyOptions);
                        } catch {
                            environment = null;
                        }
                    }

                    if (environment == null) {
                        environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder, null);
                    }

                    lock (envCache) {
                        envCache[envKey] = environment;
                    }
                }

                this.activeEnvironment = environment;
                await webView.EnsureCoreWebView2Async(environment);

                ConfigureSettings();
                HookEvents();

                try {
                    await ExtensionManager.EnsureProfileExtensionsLoadedAsync(webView.CoreWebView2.Profile, userDataFolder);
                } catch { }

                isInitialized = true;
                coreReadyTcs.TrySetResult(webView.CoreWebView2);

                if (!isPopupMode) {
                    if (!string.IsNullOrEmpty(pendingUrl) && pendingUrl != "about:blank") {
                        webView.CoreWebView2.Navigate(pendingUrl);
                    } else {
                        NavigateToHomepage();
                    }
                }
            } catch (Exception ex) {
                coreReadyTcs.TrySetResult(null);
                ShowInitError(ex.Message);
            }
        }

        private void ShowInitError(string error) {
            Label lbl = new Label() {
                Text = "Gagal memuat engine WebView2:\n" + error + "\n\nPastikan Microsoft Edge WebView2 Runtime terpasang di sistem.",
                ForeColor = Color.FromArgb(248, 113, 113),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 11)
            };
            this.Controls.Add(lbl);
        }

        private void ConfigureSettings() {
            if (webView == null || webView.CoreWebView2 == null) return;

            var s = webView.CoreWebView2.Settings;
            // Developer Mode Penuh
            s.AreDevToolsEnabled = true;
            s.AreDefaultContextMenusEnabled = true;
            s.IsScriptEnabled = true;
            s.IsWebMessageEnabled = true;

            // Simpan Sandi & Autofill
            s.IsPasswordAutosaveEnabled = true;
            s.IsGeneralAutofillEnabled = true;

            s.IsStatusBarEnabled = false;
            s.AreDefaultScriptDialogsEnabled = true;
        }

        private void HookEvents() {
            if (webView == null || webView.CoreWebView2 == null) return;

            webView.CoreWebView2.NavigationStarting += (s, e) => {
                IsLoading = true;
                if (LoadingStateChanged != null) LoadingStateChanged(this, true);
            };

            webView.CoreWebView2.NavigationCompleted += (s, e) => {
                IsLoading = false;
                if (LoadingStateChanged != null) LoadingStateChanged(this, false);
            };

            webView.CoreWebView2.SourceChanged += (s, e) => {
                string url = webView.CoreWebView2.Source;
                if (UrlChanged != null) UrlChanged(this, url);
            };

            webView.CoreWebView2.DocumentTitleChanged += (s, e) => {
                string title = webView.CoreWebView2.DocumentTitle;
                if (string.IsNullOrWhiteSpace(title)) title = "Tab Baru";
                this.PageTitle = title;
                if (TitleChanged != null) TitleChanged(this, title);
            };

            webView.CoreWebView2.NewWindowRequested += async (s, e) => {
                var deferral = e.GetDeferral();
                try {
                    BrowserTab popupTab = mainForm.AddPopupTab(this.profileManager);
                    CoreWebView2 popupCore = await popupTab.WaitForCoreWebView2Async();
                    if (popupCore != null) {
                        e.NewWindow = popupCore;
                        e.Handled = true;
                    } else if (!string.IsNullOrEmpty(e.Uri)) {
                        mainForm.AddNewTab(e.Uri, true, this.profileManager);
                        e.Handled = true;
                    }
                } finally {
                    deferral.Complete();
                }
            };

            webView.CoreWebView2.WindowCloseRequested += (s, e) => {
                if (CloseRequested != null) CloseRequested(this);
            };

            webView.CoreWebView2.ProcessFailed += (s, e) => {
                try {
                    // Pulihkan WebView hanya jika renderer crash ringan tanpa mematikan browser jika proses utama sudah exit
                    if (e.ProcessFailedKind != CoreWebView2ProcessFailedKind.BrowserProcessExited) {
                        webView.Reload();
                    }
                } catch { }
            };
        }

        public void Navigate(string url) {
            if (string.IsNullOrWhiteSpace(url)) return;

            if (url.Equals("novalite://newtab", StringComparison.OrdinalIgnoreCase) ||
                url.Equals("about:blank", StringComparison.OrdinalIgnoreCase) ||
                url.Equals("home", StringComparison.OrdinalIgnoreCase)) {
                NavigateToHomepage();
                return;
            }

            url = OmniboxHelper.ResolveUrl(url);

            if (isInitialized && webView != null && webView.CoreWebView2 != null) {
                webView.CoreWebView2.Navigate(url);
            } else {
                pendingUrl = url;
            }
        }

        public void NavigateToHomepage() {
            string html = Homepage.GetHtml();
            if (isInitialized && webView != null && webView.CoreWebView2 != null) {
                webView.CoreWebView2.NavigateToString(html);
            }
        }

        public void GoBack() {
            if (isInitialized && webView != null && webView.CanGoBack) {
                webView.GoBack();
            }
        }

        public void GoForward() {
            if (isInitialized && webView != null && webView.CanGoForward) {
                webView.GoForward();
            }
        }

        public void Reload() {
            if (isInitialized && webView != null && webView.CoreWebView2 != null) {
                webView.CoreWebView2.Reload();
            }
        }

        public void HardReload() {
            if (isInitialized && webView != null && webView.CoreWebView2 != null) {
                // Hard reload bypass cache via JS location.reload(true) or navigation
                webView.CoreWebView2.ExecuteScriptAsync("location.reload(true);");
            }
        }

        public void OpenDevTools() {
            if (isInitialized && webView != null && webView.CoreWebView2 != null) {
                webView.CoreWebView2.OpenDevToolsWindow();
            }
        }

        public async Task<string> ExecuteScriptAsync(string script) {
            if (isInitialized && webView != null && webView.CoreWebView2 != null) {
                return await webView.CoreWebView2.ExecuteScriptAsync(script);
            }
            return "Engine belum siap";
        }

        public void ClearCookies() {
            if (isInitialized && webView != null && webView.CoreWebView2 != null) {
                webView.CoreWebView2.CookieManager.DeleteAllCookies();
                MessageBox.Show(this, "Semua cookies untuk profil ini berhasil dibersihkan!", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        public async void ClearStorage() {
            if (isInitialized && webView != null && webView.CoreWebView2 != null) {
                await webView.CoreWebView2.ExecuteScriptAsync("localStorage.clear(); sessionStorage.clear();");
                MessageBox.Show(this, "LocalStorage & SessionStorage berhasil dibersihkan!", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        public void SetUserAgent(string userAgent) {
            if (isInitialized && webView != null && webView.CoreWebView2 != null) {
                webView.CoreWebView2.Settings.UserAgent = string.IsNullOrEmpty(userAgent) ? null : userAgent;
                webView.CoreWebView2.Reload();
            }
        }

        public async Task<string> GetPageHtmlAsync() {
            if (isInitialized && webView != null && webView.CoreWebView2 != null) {
                string html = await webView.CoreWebView2.ExecuteScriptAsync("document.documentElement.outerHTML");
                return System.Text.RegularExpressions.Regex.Unescape(html ?? "");
            }
            return "";
        }
    }
}
