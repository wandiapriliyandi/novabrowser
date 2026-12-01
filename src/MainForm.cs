using System.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace NovaBrowser {
    public class MainForm : Form {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int SendMessage(IntPtr hWnd, int msg, int wParam, [MarshalAs(UnmanagedType.LPWStr)] string lParam);
        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("kernel32.dll", EntryPoint = "SetProcessWorkingSetSize")]
        private static extern bool SetProcessWorkingSetSize(IntPtr proc, int min, int max);

        public static void FlushMemory() {
            try {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced);
                GC.WaitForPendingFinalizers();
                if (Environment.OSVersion.Platform == PlatformID.Win32NT) {
                    SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, -1, -1);
                }
            } catch { }
        }

        public static void SetCueBanner(TextBox txt, string placeholder) {
            try {
                if (txt != null && txt.IsHandleCreated) {
                    SendMessage(txt.Handle, EM_SETCUEBANNER, 1, placeholder);
                } else if (txt != null) {
                    txt.HandleCreated += (s, e) => SendMessage(txt.Handle, EM_SETCUEBANNER, 1, placeholder);
                }
            } catch { }
        }
        // State
        public ProfileManager CurrentProfileManager { get; private set; }
        public BookmarkHistoryManager BookmarkHistory { get; private set; }
        private List<BrowserTab> tabs = new List<BrowserTab>();
        private int activeTabIndex = -1;
        private Size normalSize;

        // UI Top Controls
        private Panel pnlHeader;
        private FlowLayoutPanel pnlTabs;
        private Button btnNewTab;
        private ComboBox cmbProfile;
        private Button btnAddProfile;
        private Button btnRenameProfile;
        private Button btnDeleteProfile;
        private bool isUpdatingProfileCombo = false;
        private int dragTabIndex = -1;
        private Point dragStartPoint;
        private bool tabDragging = false;
        private int currentTabWidth = 160;

        // Nav Bar
        private Panel pnlNav;
        private Button btnBack;
        private Button btnForward;
        private Button btnReload;
        private Button btnHome;
        private Label lblSecurity;
        private TextBox txtOmnibox;
        private Button btnClearUrl;
        private Button btnGo;
        private Button btnBookmarks;
        private Button btnHistory;
        private Button btnInstallApp;
        private Button btnToggleDev;
        private Button btnTogglePentest;
        private Button btnOpenDevTools;
        private Button btnUpdateNav;
        public bool IsAppMode { get; private set; }

        // Toolbars
        private DevToolbar devToolbar;
        private PentestToolbar pentestToolbar;

        // Content & Status
        private Panel pnlBrowserHost;
        private Button btnSplit;
        private Button btnExtensions;
        private Button btnSidePanel;
        private Panel pnlSidePanel;
        private Splitter splitterSidePanel;
        private Panel pnlSidePanelHeader;
        private Label lblSidePanelTitle;
        private Button btnCloseSidePanel;
        private Panel pnlSidePanelBody;
        private Label lblSidePanelMessage;
        private WebView2 sidePanelWebView;
        private string sidePanelProfileName;
        private CoreWebView2Environment sidePanelEnv;
        private bool isSidePanelInitializing = false;
        private int splitCount = 1;
        private BrowserTab[] splitSlots = new BrowserTab[4];
        private int activeSplitSlot = 0;
        private Panel[] slotWrappers = new Panel[4];
        private Panel[] slotContentHosts = new Panel[4];
        private Label[] slotHeaderLabels = new Label[4];
        private StatusStrip statusStrip;
        private ToolStripStatusLabel statusLabel;
        private ToolStripStatusLabel statusRam;
        private ToolStripStatusLabel statusUpdate;

        public BrowserTab ActiveTab {
            get {
                if (activeTabIndex >= 0 && activeTabIndex < tabs.Count) {
                    return tabs[activeTabIndex];
                }
                return null;
            }
        }

        public string ActiveTabCurrentUrl {
            get {
                return ActiveTab != null ? ActiveTab.CurrentUrl : "";
            }
        }

        private SplitContainer splitOuter;
        private SplitContainer splitInnerLeft;
        private SplitContainer splitInnerRight;
        private bool isAdjustingSplitters = false;

        public const string APP_VERSION = "v1.10.14";

        public MainForm(string initialUrl = null, bool appMode = false) {
            this.IsAppMode = appMode;
            this.CurrentProfileManager = new ProfileManager(appMode ? "WebApps" : "Default");
            this.BookmarkHistory = new BookmarkHistoryManager(CurrentProfileManager.GetUserDataFolder());

            this.Text = "NovaBrowser " + APP_VERSION + " - Ultra Lightweight & Developer Edition";
            this.Size = new Size(1220, 780);
            this.MinimumSize = new Size(400, 300);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.WindowState = FormWindowState.Maximized;
            this.BackColor = Color.FromArgb(15, 23, 42);
            this.ForeColor = Color.White;
            this.Font = new Font("Segoe UI", 9f);
            this.KeyPreview = true;
            this.normalSize = this.Size;

            Homepage.SaveHomepageFile();

            try {
                string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.ico");
                if (File.Exists(icoPath)) {
                    this.Icon = new Icon(icoPath);
                } else {
                    this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                }
            } catch { }

            BuildUI();
            HookShortcuts();

            if (this.IsAppMode) {
                pnlTabs.Visible = false;
                cmbProfile.Visible = false;
            }

            // Buka tab pertama
            string startUrl = string.IsNullOrWhiteSpace(initialUrl) ? "novalite://newtab" : initialUrl;
            AddNewTab(startUrl, true);
            UpdateMemoryStatus(false);

            // Pemeriksaan update otomatis di latar belakang setelah startup
            Task.Delay(3500).ContinueWith(_ => CheckForUpdatesSilent());
        }

        private void BuildUI() {
            // Container Header
            pnlHeader = new Panel() {
                Dock = DockStyle.Top,
                AutoSize = true,
                BackColor = Color.FromArgb(15, 23, 42)
            };

            // 1. Tab Bar
            pnlTabs = new FlowLayoutPanel() {
                Dock = DockStyle.Top,
                Height = 36,
                BackColor = Color.FromArgb(15, 23, 42),
                WrapContents = false,
                AutoScroll = false,
                Padding = new Padding(6, 4, 6, 0)
            };
            pnlTabs.Resize += (s, e) => {
                if (tabs.Count > 0 && CalculateTabWidth() != currentTabWidth) {
                    RebuildTabBar();
                }
            };

            btnNewTab = new Button() {
                Text = "+",
                Width = 32,
                Height = 28,
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Margin = new Padding(2, 0, 8, 0)
            };
            btnNewTab.FlatAppearance.BorderSize = 0;
            btnNewTab.Click += (s, e) => AddNewTab("novalite://newtab", true);

            cmbProfile = new ComboBox() {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 140,
                Font = new Font("Segoe UI", 8.5f),
                Margin = new Padding(4, 3, 2, 0)
            };
            RefreshProfileComboBox(CurrentProfileManager.CurrentProfile);
            cmbProfile.SelectedIndexChanged += (s, e) => SwitchProfile();

            btnAddProfile = new Button() {
                Text = "+",
                Width = 26,
                Height = 22,
                BackColor = Color.FromArgb(51, 65, 85),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Margin = new Padding(0, 3, 4, 0)
            };
            btnAddProfile.FlatAppearance.BorderSize = 0;
            btnAddProfile.Click += (s, e) => ShowCreateProfileDialog();

            btnRenameProfile = new Button() {
                Text = "✎",
                Width = 26,
                Height = 22,
                BackColor = Color.FromArgb(51, 65, 85),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 3, 2, 0)
            };
            btnRenameProfile.FlatAppearance.BorderSize = 0;
            btnRenameProfile.Click += (s, e) => ShowRenameProfileDialog();

            btnDeleteProfile = new Button() {
                Text = "🗑",
                Width = 26,
                Height = 22,
                BackColor = Color.FromArgb(51, 65, 85),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f),
                Margin = new Padding(0, 3, 4, 0)
            };
            btnDeleteProfile.FlatAppearance.BorderSize = 0;
            btnDeleteProfile.Click += (s, e) => ShowDeleteProfileDialog();

            // 2. Navigation Bar
            pnlNav = new Panel() {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.FromArgb(30, 41, 59),
                Padding = new Padding(8, 6, 8, 6)
            };

            btnBack = CreateNavButton("◀", (s, e) => { if (ActiveTab != null) ActiveTab.GoBack(); });
            btnForward = CreateNavButton("▶", (s, e) => { if (ActiveTab != null) ActiveTab.GoForward(); });
            btnReload = CreateNavButton("↻", (s, e) => { if (ActiveTab != null) ActiveTab.Reload(); });
            btnHome = CreateNavButton("⌂", (s, e) => { if (ActiveTab != null) ActiveTab.NavigateToHomepage(); });

            lblSecurity = new Label() {
                Text = "⚡ Ready",
                AutoSize = true,
                ForeColor = Color.FromArgb(56, 189, 248),
                Padding = new Padding(6, 6, 4, 0),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };

            txtOmnibox = new TextBox() {
                Font = new Font("Segoe UI", 10.5f),
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                AutoCompleteMode = AutoCompleteMode.SuggestAppend,
                AutoCompleteSource = AutoCompleteSource.CustomSource
            };
            SetCueBanner(txtOmnibox, "Ketik URL (misal: localhost:3000) atau cari di sini...");
            txtOmnibox.KeyDown += (s, e) => {
                if (e.KeyCode == Keys.Enter) {
                    NavigateToOmnibox();
                    e.SuppressKeyPress = true;
                }
            };
            txtOmnibox.GotFocus += (s, e) => {
                txtOmnibox.SelectAll();
                UpdateClearButtonPosition();
            };
            txtOmnibox.TextChanged += (s, e) => UpdateClearButtonPosition();

            btnClearUrl = new Button() {
                Text = "✕",
                Size = new Size(20, 20),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.FromArgb(148, 163, 184),
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
                Visible = false
            };
            btnClearUrl.FlatAppearance.BorderSize = 0;
            btnClearUrl.FlatAppearance.MouseOverBackColor = Color.FromArgb(239, 68, 68);
            btnClearUrl.FlatAppearance.MouseDownBackColor = Color.FromArgb(185, 28, 28);
            btnClearUrl.Click += (s, e) => {
                txtOmnibox.Clear();
                txtOmnibox.Focus();
                UpdateClearButtonPosition();
            };

            pnlNav.Controls.Add(txtOmnibox);
            pnlNav.Controls.Add(btnClearUrl);
            btnClearUrl.BringToFront();

            btnGo = CreateNavButton("➔", (s, e) => NavigateToOmnibox());

            btnBookmarks = CreateNavButton("⭐", (s, e) => ShowBookmarkMenu());
            btnBookmarks.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);

            btnHistory = CreateNavButton("🕒", (s, e) => OpenHistoryDialog(0));
            btnHistory.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);

            btnInstallApp = CreateNavButton("📦 Install", (s, e) => ShowInstallAppDialog());
            btnInstallApp.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            btnInstallApp.BackColor = Color.FromArgb(5, 150, 105);

            btnToggleDev = CreateNavButton("🛠️ Dev", (s, e) => ToggleDevToolbar());
            btnToggleDev.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);

            btnTogglePentest = CreateNavButton("🛡️ Pentest", (s, e) => TogglePentestToolbar());
            btnTogglePentest.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            btnTogglePentest.ForeColor = Color.FromArgb(251, 113, 133);

            btnOpenDevTools = CreateNavButton("F12 DevTools", (s, e) => { if (ActiveTab != null) ActiveTab.OpenDevTools(); });
            btnOpenDevTools.BackColor = Color.FromArgb(14, 116, 144);
            btnOpenDevTools.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);

            btnUpdateNav = CreateNavButton("📥 Update", (s, e) => CheckForUpdatesManual());
            btnUpdateNav.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            btnUpdateNav.ForeColor = Color.FromArgb(52, 211, 153);
            btnUpdateNav.BackColor = Color.FromArgb(30, 41, 59);

            btnSplit = CreateNavButton("◫ Split", (s, e) => ShowSplitMenu());
            btnSplit.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            btnSplit.BackColor = Color.FromArgb(30, 41, 59);

            btnExtensions = CreateNavButton("🧩 Ext", (s, e) => OpenExtensionsManager());
            btnExtensions.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            btnExtensions.BackColor = Color.FromArgb(30, 41, 59);

            btnSidePanel = CreateNavButton("◨ Panel", (s, e) => ToggleSidePanel());
            btnSidePanel.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            btnSidePanel.BackColor = Color.FromArgb(30, 41, 59);

            // Susun Nav Bar secara absolut/docked
            pnlNav.Resize += (s, e) => LayoutNavBar();

            // 3. Toolbars
            devToolbar = new DevToolbar(this) { Visible = false };
            pentestToolbar = new PentestToolbar(this) { Visible = false };

            pnlHeader.Controls.Add(pentestToolbar);
            pnlHeader.Controls.Add(devToolbar);
            pnlHeader.Controls.Add(pnlNav);
            pnlHeader.Controls.Add(pnlTabs);

            // 4. Browser Host Container
            pnlBrowserHost = new Panel() {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(15, 23, 42)
            };

            // 5. Status Strip
            statusStrip = new StatusStrip() {
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.FromArgb(148, 163, 184),
                SizingGrip = false
            };
            statusLabel = new ToolStripStatusLabel("Siap") { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            statusRam = new ToolStripStatusLabel("RAM: Mengkalkulasi...") {
                TextAlign = ContentAlignment.MiddleRight,
                IsLink = true,
                LinkColor = Color.FromArgb(56, 189, 248),
                ActiveLinkColor = Color.FromArgb(129, 230, 217)
            };
            statusRam.Click += (s, e) => {
                UpdateMemoryStatus(true);
                MessageBox.Show(this, "Pembersihan memori berhasil dilakukan!\nMemori yang tidak aktif telah dilepaskan kembali ke Windows.", "Optimasi RAM", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            statusUpdate = new ToolStripStatusLabel("🔄 Cek Update") {
                TextAlign = ContentAlignment.MiddleRight,
                IsLink = true,
                LinkColor = Color.FromArgb(16, 185, 129),
                ActiveLinkColor = Color.FromArgb(52, 211, 153),
                Margin = new Padding(8, 0, 8, 0)
            };
            statusUpdate.Click += (s, e) => CheckForUpdatesManual();

            statusStrip.Items.Add(statusLabel);
            statusStrip.Items.Add(statusRam);
            statusStrip.Items.Add(statusUpdate);

            // 4b. Side Panel (kanan, di luar pnlBrowserHost)
            pnlSidePanel = new Panel() {
                Dock = DockStyle.Right,
                Width = 360,
                MinimumSize = new Size(220, 0),
                BackColor = Color.FromArgb(15, 23, 42),
                Visible = false
            };

            pnlSidePanelHeader = new Panel() {
                Dock = DockStyle.Top,
                Height = 30,
                BackColor = Color.FromArgb(30, 41, 59),
                Padding = new Padding(8, 0, 4, 0)
            };

            lblSidePanelTitle = new Label() {
                Text = "Side Panel",
                Dock = DockStyle.Fill,
                ForeColor = Color.FromArgb(241, 245, 249),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };

            btnCloseSidePanel = new Button() {
                Text = "✕",
                Dock = DockStyle.Right,
                Width = 28,
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.FromArgb(148, 163, 184),
                BackColor = Color.FromArgb(30, 41, 59),
                Cursor = Cursors.Hand
            };
            btnCloseSidePanel.FlatAppearance.BorderSize = 0;
            btnCloseSidePanel.Click += (s, e) => HideSidePanel();

            pnlSidePanelHeader.Controls.Add(lblSidePanelTitle);
            pnlSidePanelHeader.Controls.Add(btnCloseSidePanel);

            pnlSidePanelBody = new Panel() {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(15, 23, 42)
            };

            lblSidePanelMessage = new Label() {
                Text = "Pilih ekstensi lalu klik ▶ Run di menu 🧩 Ext untuk membuka halaman UI-nya di sini.",
                Dock = DockStyle.Fill,
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = new Font("Segoe UI", 9f),
                TextAlign = ContentAlignment.MiddleCenter,
                Padding = new Padding(16)
            };

            pnlSidePanelBody.Controls.Add(lblSidePanelMessage);
            pnlSidePanel.Controls.Add(pnlSidePanelBody);
            pnlSidePanel.Controls.Add(pnlSidePanelHeader);

            splitterSidePanel = new Splitter() {
                Dock = DockStyle.Right,
                Width = 5,
                MinExtra = 240,
                MinSize = 220,
                BackColor = Color.FromArgb(51, 65, 85),
                Visible = false
            };

            this.Controls.Add(pnlBrowserHost);
            this.Controls.Add(splitterSidePanel);
            this.Controls.Add(pnlSidePanel);
            this.Controls.Add(pnlHeader);
            this.Controls.Add(statusStrip);

            LayoutNavBar();
            UpdateOmniboxAutoComplete();
        }

        private void LayoutNavBar() {
            int left = 8;
            btnBack.Location = new Point(left, 7); left += btnBack.Width + 4;
            btnForward.Location = new Point(left, 7); left += btnForward.Width + 4;
            btnReload.Location = new Point(left, 7); left += btnReload.Width + 4;
            btnHome.Location = new Point(left, 7); left += btnHome.Width + 8;

            int right = pnlNav.Width - 8;
            btnOpenDevTools.Location = new Point(right - btnOpenDevTools.Width, 7); right -= btnOpenDevTools.Width + 5;
            btnUpdateNav.Location = new Point(right - btnUpdateNav.Width, 7); right -= btnUpdateNav.Width + 5;
            btnExtensions.Location = new Point(right - btnExtensions.Width, 7); right -= btnExtensions.Width + 5;
            btnSidePanel.Location = new Point(right - btnSidePanel.Width, 7); right -= btnSidePanel.Width + 5;
            btnSplit.Location = new Point(right - btnSplit.Width, 7); right -= btnSplit.Width + 5;
            btnTogglePentest.Location = new Point(right - btnTogglePentest.Width, 7); right -= btnTogglePentest.Width + 5;
            btnToggleDev.Location = new Point(right - btnToggleDev.Width, 7); right -= btnToggleDev.Width + 5;
            btnInstallApp.Location = new Point(right - btnInstallApp.Width, 7); right -= btnInstallApp.Width + 5;
            btnHistory.Location = new Point(right - btnHistory.Width, 7); right -= btnHistory.Width + 5;
            btnBookmarks.Location = new Point(right - btnBookmarks.Width, 7); right -= btnBookmarks.Width + 5;
            btnGo.Location = new Point(right - btnGo.Width, 7); right -= btnGo.Width + 5;

            txtOmnibox.Location = new Point(left, 7);
            txtOmnibox.Size = new Size(Math.Max(100, right - left), 28);
            UpdateClearButtonPosition();
        }

        private void UpdateClearButtonPosition() {
            if (btnClearUrl == null || txtOmnibox == null) return;
            btnClearUrl.Location = new Point(txtOmnibox.Right - btnClearUrl.Width - 4, txtOmnibox.Top + (txtOmnibox.Height - btnClearUrl.Height) / 2);
            btnClearUrl.BringToFront();
            btnClearUrl.Visible = !string.IsNullOrEmpty(txtOmnibox.Text);
        }

        private Button CreateNavButton(string text, EventHandler onClick) {
            Button btn = new Button() {
                Text = text,
                AutoSize = true,
                Height = 28,
                BackColor = Color.FromArgb(51, 65, 85),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f)
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += onClick;
            pnlNav.Controls.Add(btn);
            return btn;
        }

        public void AddNewTab(string url = "novalite://newtab", bool switchToNew = true, ProfileManager profileMgr = null) {
            var tab = new BrowserTab(this, profileMgr ?? CurrentProfileManager, url);
            RegisterTab(tab, switchToNew);
        }

        public BrowserTab AddPopupTab(ProfileManager profileMgr = null) {
            var tab = new BrowserTab(this, profileMgr ?? CurrentProfileManager, "", true);
            RegisterTab(tab, true);
            return tab;
        }

        private void RegisterTab(BrowserTab tab, bool switchToNew) {
            tabs.Add(tab);

            tab.TitleChanged += (sender, title) => {
                this.BeginInvoke(new Action(() => {
                    RebuildTabBar();
                    if (splitCount > 1) {
                        for (int i = 0; i < splitCount; i++) {
                            if (splitSlots[i] == sender && slotHeaderLabels[i] != null) {
                                slotHeaderLabels[i].Text = "[" + sender.ProfileName + "] " + title;
                            }
                        }
                    }
                    if (sender == ActiveTab) {
                        this.Text = title + " - NovaLite Browser " + APP_VERSION;
                    }
                }));
            };

            tab.UrlChanged += (sender, newUrl) => {
                this.BeginInvoke(new Action(() => {
                    if (sender == ActiveTab) {
                        txtOmnibox.Text = newUrl.Equals("novalite://newtab", StringComparison.OrdinalIgnoreCase) ? "" : newUrl;
                    }
                }));
            };

            tab.LoadingStateChanged += (sender, loading) => {
                this.BeginInvoke(new Action(() => {
                    if (sender == ActiveTab) {
                        statusLabel.Text = loading ? "Memuat halaman..." : "Selesai";
                        btnReload.Text = loading ? "✕" : "↻";
                        UpdateMemoryStatus();
                    }
                    if (!loading && sender != null) {
                        string curUrl = sender.CurrentUrl;
                        string curTitle = sender.PageTitle;
                        BookmarkHistory.AddHistory(curTitle, curUrl);
                        UpdateOmniboxAutoComplete();
                    }
                }));
            };

            tab.CloseRequested += (sender) => {
                this.BeginInvoke(new Action(() => {
                    int idx = tabs.IndexOf(sender);
                    if (idx >= 0) {
                        CloseTab(idx);
                    }
                }));
            };

            tab.PanelActivated += (sender) => {
                this.BeginInvoke(new Action(() => {
                    if (splitCount > 1) {
                        for (int i = 0; i < splitCount; i++) {
                            if (splitSlots[i] == sender) {
                                SetActiveSplitSlot(i);
                                break;
                            }
                        }
                    }
                }));
            };

            if (switchToNew) {
                if (splitCount > 1) {
                    int targetSlot = activeSplitSlot;
                    for (int i = 0; i < splitCount; i++) {
                        if (splitSlots[i] == null) {
                            targetSlot = i;
                            break;
                        }
                    }
                    AssignTabToSlot(targetSlot, tab);
                } else {
                    SwitchToTab(tabs.Count - 1);
                }
            } else {
                RebuildTabBar();
            }
        }

        public void CloseTab(int index) {
            if (index < 0 || index >= tabs.Count) return;

            var tabToClose = tabs[index];
            if (splitCount > 1) {
                for (int i = 0; i < splitCount; i++) {
                    if (splitSlots[i] == tabToClose) {
                        if (slotContentHosts[i] != null) {
                            slotContentHosts[i].Controls.Remove(tabToClose);
                        }
                        splitSlots[i] = null;
                        RenderSlotPlaceholder(i);
                    }
                }
            } else {
                pnlBrowserHost.Controls.Remove(tabToClose);
            }
            tabs.RemoveAt(index);
            tabToClose.Dispose();

            if (tabs.Count == 0) {
                this.Close();
                return;
            }

            if (activeTabIndex >= tabs.Count) {
                activeTabIndex = tabs.Count - 1;
            }
            if (splitCount > 1) {
                if (tabs.Count <= 1) {
                    ExitSplitMode();
                } else {
                    RebuildTabBar();
                }
                return;
            }
            SwitchToTab(activeTabIndex);
        }

        public void SwitchToTab(int index) {
            if (index < 0 || index >= tabs.Count) return;

            if (splitCount > 1) {
                var splitTab = tabs[index];
                for (int i = 0; i < splitCount; i++) {
                    if (splitSlots[i] == splitTab) {
                        SetActiveSplitSlot(i);
                        return;
                    }
                }
                AssignTabToSlot(activeSplitSlot, splitTab);
                return;
            }

            activeTabIndex = index;
            pnlBrowserHost.Controls.Clear();
            var tab = tabs[activeTabIndex];
            pnlBrowserHost.Controls.Add(tab);

            txtOmnibox.Text = tab.CurrentUrl.Equals("novalite://newtab", StringComparison.OrdinalIgnoreCase) ? "" : tab.CurrentUrl;
            this.Text = (string.IsNullOrEmpty(tab.PageTitle) ? "NovaLite Browser " + APP_VERSION : tab.PageTitle + " - NovaLite Browser " + APP_VERSION);

            RebuildTabBar();
            NotifySidePanelProfileChangedIfNeeded();
        }

        private async void OpenExtensionsManager() {
            var tab = ActiveTab;
            if (tab == null) {
                MessageBox.Show(this, "Tidak ada tab aktif.", "Ekstensi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var core = await tab.WaitForCoreWebView2Async();
            if (core == null) {
                MessageBox.Show(this, "WebView2 belum siap pada tab ini.", "Ekstensi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            using (var dlg = new ExtensionManagerForm(core.Profile, tab.GetUserDataFolder(), (title, url, err) => StartRunExtensionInSidePanel(title, url, err))) {
                dlg.ShowDialog(this);
            }
        }

        private async void StartRunExtensionInSidePanel(string title, string url, string errorMessage) {
            await RunExtensionInSidePanelAsync(title, url, errorMessage);
        }

        private void ToggleSidePanel() {
            bool show = !pnlSidePanel.Visible;
            pnlSidePanel.Visible = show;
            splitterSidePanel.Visible = show;
            if (show) {
                var ignored = SyncSidePanelToActiveProfileAsync();
            }
        }

        private void HideSidePanel() {
            pnlSidePanel.Visible = false;
            splitterSidePanel.Visible = false;
        }

        private void ShowSidePanelMessage(string title, string message) {
            if (IsDisposed || Disposing) return;
            pnlSidePanel.Visible = true;
            splitterSidePanel.Visible = true;
            if (!string.IsNullOrEmpty(title)) {
                lblSidePanelTitle.Text = title;
            }
            lblSidePanelMessage.Text = message ?? "";
            lblSidePanelMessage.Visible = true;
            lblSidePanelMessage.BringToFront();
        }

        private async Task<CoreWebView2> EnsureSidePanelWebViewAsync() {
            if (isSidePanelInitializing) return null;
            var tab = ActiveTab;
            if (tab == null) {
                ShowSidePanelMessage("Side Panel", "Tidak ada tab aktif untuk menentukan profil side panel.");
                return null;
            }

            isSidePanelInitializing = true;
            try {
                var tabCore = await tab.WaitForCoreWebView2Async();
                if (IsDisposed || Disposing) return null;
                if (tabCore == null || tab.Environment == null) {
                    return null;
                }

                string targetProfile = tab.ProfileName;
                CoreWebView2Environment targetEnv = tab.Environment;

                if (sidePanelWebView != null &&
                    !sidePanelWebView.IsDisposed &&
                    sidePanelWebView.CoreWebView2 != null &&
                    string.Equals(sidePanelProfileName, targetProfile, StringComparison.OrdinalIgnoreCase) &&
                    object.ReferenceEquals(sidePanelEnv, targetEnv)) {
                    return sidePanelWebView.CoreWebView2;
                }

                if (sidePanelWebView != null) {
                    pnlSidePanelBody.Controls.Remove(sidePanelWebView);
                    sidePanelWebView.Dispose();
                    sidePanelWebView = null;
                }

                sidePanelProfileName = null;
                sidePanelEnv = null;

                var newWebView = new WebView2() {
                    Dock = DockStyle.Fill
                };
                pnlSidePanelBody.Controls.Add(newWebView);
                await newWebView.EnsureCoreWebView2Async(targetEnv);
                if (IsDisposed || Disposing || newWebView.IsDisposed) {
                    return null;
                }

                HookSidePanelFrameRewrite(newWebView.CoreWebView2, targetEnv);

                sidePanelWebView = newWebView;
                sidePanelProfileName = targetProfile;
                sidePanelEnv = targetEnv;
                return sidePanelWebView.CoreWebView2;
            } finally {
                isSidePanelInitializing = false;
            }
        }

        // Diagnosis CDP (2 Des 2026): iframe https://muse.ai/?surface=chrome_side_panel di dalam
        // halaman panel ekstensi diblokir browser karena respons muse.ai membawa CSP
        // frame-ancestors 'self' (Network.loadingFailed ERR_BLOCKED_BY_RESPONSE), sehingga
        // panel berhenti di "Connecting to Muse...". Khusus WebView side panel ini, dokumen
        // muse.ai / auth.muse.ai diambil ulang dari sisi host dan disajikan kembali dengan
        // HANYA arahan frame-ancestors yang dibuang (sisa CSP & header lain utuh).
        private void HookSidePanelFrameRewrite(CoreWebView2 core, CoreWebView2Environment env) {
            if (core == null || env == null) return;
            try {
                core.AddWebResourceRequestedFilter("https://muse.ai/*", CoreWebView2WebResourceContext.Document);
                core.AddWebResourceRequestedFilter("https://auth.muse.ai/*", CoreWebView2WebResourceContext.Document);
                core.WebResourceRequested += async (s, e) => {
                    await RewriteFramedDocumentAsync(core, env, e);
                };
            } catch { }
        }

        private async Task RewriteFramedDocumentAsync(CoreWebView2 core, CoreWebView2Environment env, CoreWebView2WebResourceRequestedEventArgs e) {
            var deferral = e.GetDeferral();
            try {
                if (e.Request == null || !string.Equals(e.Request.Method, "GET", StringComparison.OrdinalIgnoreCase)) return;
                string uri = e.Request.Uri;
                if (string.IsNullOrEmpty(uri)) return;

                string cookieHeader = "";
                try {
                    var cookies = await core.CookieManager.GetCookiesAsync(uri);
                    var csb = new StringBuilder();
                    foreach (var c in cookies) {
                        if (csb.Length > 0) csb.Append("; ");
                        csb.Append(c.Name);
                        csb.Append("=");
                        csb.Append(c.Value);
                    }
                    cookieHeader = csb.ToString();
                } catch { }

                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.Method = "GET";
                request.AllowAutoRedirect = true;
                request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Safari/537.36 Edg/158.0.0.0";
                if (!string.IsNullOrEmpty(cookieHeader)) {
                    request.Headers["Cookie"] = cookieHeader;
                }

                using (var response = (HttpWebResponse)await request.GetResponseAsync()) {
                    var ms = new MemoryStream();
                    using (var rs = response.GetResponseStream()) {
                        if (rs != null) await rs.CopyToAsync(ms);
                    }
                    ms.Position = 0;

                    var hb = new StringBuilder();
                    foreach (string key in response.Headers.AllKeys) {
                        string lower = key.ToLowerInvariant();
                        if (lower == "x-frame-options" || lower == "content-length" ||
                            lower == "content-encoding" || lower == "transfer-encoding") {
                            continue;
                        }
                        string value = response.Headers[key];
                        if (lower == "content-security-policy") {
                            value = StripFrameAncestorsDirective(value);
                            if (string.IsNullOrEmpty(value)) continue;
                        }
                        hb.Append(key);
                        hb.Append(": ");
                        hb.Append(value);
                        hb.Append("\r\n");
                    }

                    e.Response = env.CreateWebResourceResponse(ms, (int)response.StatusCode, response.StatusDescription, hb.ToString());
                }
            } catch {
                // Gagal mengambil ulang: jangan set e.Response, muatan asli berjalan apa adanya.
            } finally {
                deferral.Complete();
            }
        }

        private static string StripFrameAncestorsDirective(string csp) {
            if (string.IsNullOrEmpty(csp)) return csp;
            var kept = new List<string>();
            string[] parts = csp.Split(';');
            foreach (string part in parts) {
                string seg = part.Trim();
                if (seg.Length == 0) continue;
                if (seg.StartsWith("frame-ancestors", StringComparison.OrdinalIgnoreCase)) continue;
                kept.Add(seg);
            }
            return string.Join("; ", kept.ToArray());
        }

        private async Task RunExtensionInSidePanelAsync(string title, string url, string errorMessage) {
            if (IsDisposed || Disposing) return;
            pnlSidePanel.Visible = true;
            splitterSidePanel.Visible = true;

            if (!string.IsNullOrEmpty(errorMessage)) {
                ShowSidePanelMessage(title, errorMessage);
                return;
            }

            try {
                var core = await EnsureSidePanelWebViewAsync();
                if (IsDisposed || Disposing) return;
                if (core == null) {
                    ShowSidePanelMessage(title, "WebView2 side panel belum siap (tab aktif belum selesai dimuat).");
                    return;
                }
                lblSidePanelMessage.Visible = false;
                lblSidePanelTitle.Text = string.IsNullOrEmpty(title) ? "Side Panel" : title;
                core.Navigate(url);
            } catch (Exception ex) {
                ShowSidePanelMessage(title, "Gagal memuat halaman ekstensi di side panel: " + ex.Message);
            }
        }

        private async Task SyncSidePanelToActiveProfileAsync() {
            if (IsDisposed || Disposing || !pnlSidePanel.Visible) return;
            var tab = ActiveTab;
            if (tab == null) return;
            try {
                var core = await EnsureSidePanelWebViewAsync();
                if (IsDisposed || Disposing || core == null) return;
                ShowSidePanelMessage("Side Panel", "Side panel kini memakai profil " + tab.ProfileName + ".");
            } catch (Exception ex) {
                ShowSidePanelMessage("Side Panel", "Gagal menyinkronkan profil side panel: " + ex.Message);
            }
        }

        private void NotifySidePanelProfileChangedIfNeeded() {
            if (pnlSidePanel != null && pnlSidePanel.Visible && ActiveTab != null &&
                !string.Equals(ActiveTab.ProfileName, sidePanelProfileName, StringComparison.OrdinalIgnoreCase)) {
                var ignored = SyncSidePanelToActiveProfileAsync();
            }
        }

        private void ShowSplitMenu() {
            var menu = new ContextMenuStrip();
            var item1 = new ToolStripMenuItem("Mode Tunggal (1)") { Checked = (splitCount == 1) };
            item1.Click += (s, e) => ExitSplitMode();
            menu.Items.Add(item1);

            for (int c = 2; c <= 4; c++) {
                int count = c;
                var item = new ToolStripMenuItem("Split " + count + " Panel") { Checked = (splitCount == count) };
                item.Click += (s, e) => EnterSplitMode(count);
                menu.Items.Add(item);
            }
            menu.Show(btnSplit, new Point(0, btnSplit.Height));
        }

        public void EnterSplitMode(int count) {
            if (count < 2 || count > 4) return;
            BrowserTab currentActive = ActiveTab;

            DetachAllSplitTabs();
            DisposeSplitContainers();
            pnlBrowserHost.SuspendLayout();
            pnlBrowserHost.Controls.Clear();

            splitCount = count;
            BuildSplitLayout(count);

            for (int i = 0; i < count; i++) {
                splitSlots[i] = null;
            }
            if (currentActive != null) {
                AssignTabToSlot(0, currentActive);
            } else {
                RenderSlotPlaceholder(0);
            }
            for (int i = 1; i < count; i++) {
                RenderSlotPlaceholder(i);
            }

            SetActiveSplitSlot(0);
            pnlBrowserHost.ResumeLayout(true);
            CenterAllSplitters();
            if (this.IsHandleCreated) {
                this.BeginInvoke(new Action(CenterAllSplitters));
            }
            btnSplit.Text = "◫ Split (" + count + ")";
        }

        public void ExitSplitMode() {
            if (splitCount <= 1) return;
            BrowserTab targetTab = (activeSplitSlot >= 0 && activeSplitSlot < 4 && splitSlots[activeSplitSlot] != null)
                ? splitSlots[activeSplitSlot]
                : ActiveTab;

            DetachAllSplitTabs();
            DisposeSplitContainers();
            pnlBrowserHost.SuspendLayout();
            pnlBrowserHost.Controls.Clear();

            splitCount = 1;
            for (int i = 0; i < 4; i++) {
                splitSlots[i] = null;
                slotWrappers[i] = null;
                slotContentHosts[i] = null;
                slotHeaderLabels[i] = null;
            }
            activeSplitSlot = 0;

            pnlBrowserHost.ResumeLayout(true);
            btnSplit.Text = "◫ Split";

            int idx = targetTab != null ? tabs.IndexOf(targetTab) : activeTabIndex;
            if (idx < 0 && tabs.Count > 0) idx = 0;
            SwitchToTab(idx);
        }

        private void DetachAllSplitTabs() {
            for (int i = 0; i < 4; i++) {
                if (slotContentHosts[i] != null) {
                    foreach (Control c in slotContentHosts[i].Controls.Cast<Control>().ToArray()) {
                        if (c is BrowserTab) {
                            slotContentHosts[i].Controls.Remove(c);
                        }
                    }
                    slotContentHosts[i].Controls.Clear();
                }
            }
        }

        private void CenterSplitter(SplitContainer sc) {
            if (sc == null || sc.IsDisposed || isAdjustingSplitters) return;
            int total = (sc.Orientation == Orientation.Vertical) ? sc.Width : sc.Height;
            int minTotal = sc.Panel1MinSize + sc.Panel2MinSize + sc.SplitterWidth;
            if (total <= minTotal) return;

            int target = (total - sc.SplitterWidth) / 2;
            int maxDist = total - sc.SplitterWidth - sc.Panel2MinSize;
            target = Math.Max(sc.Panel1MinSize, Math.Min(maxDist, target));

            if (sc.SplitterDistance == target) return;
            isAdjustingSplitters = true;
            try {
                sc.SplitterDistance = target;
            } finally {
                isAdjustingSplitters = false;
            }
        }

        private void CenterAllSplitters() {
            CenterSplitter(splitOuter);
            CenterSplitter(splitInnerLeft);
            CenterSplitter(splitInnerRight);
        }

        private void OnSplitContainerSizeChanged(object sender, EventArgs e) {
            CenterSplitter(sender as SplitContainer);
        }

        private void OnSplitContainerMoved(object sender, SplitterEventArgs e) {
            var sc = sender as SplitContainer;
            if (sc == null || isAdjustingSplitters) return;
            if (sc.IsHandleCreated) {
                sc.BeginInvoke(new Action(() => CenterSplitter(sc)));
            }
        }

        private void DisposeSplitContainers() {
            SplitContainer[] containers = new SplitContainer[] { splitInnerLeft, splitInnerRight, splitOuter };
            splitInnerLeft = null;
            splitInnerRight = null;
            splitOuter = null;
            foreach (var sc in containers) {
                if (sc != null) {
                    sc.SizeChanged -= OnSplitContainerSizeChanged;
                    sc.SplitterMoved -= OnSplitContainerMoved;
                    if (!sc.IsDisposed) {
                        sc.Dispose();
                    }
                }
            }
        }

        private void BuildSplitLayout(int count) {
            for (int i = 0; i < count; i++) {
                CreateSlotWrapper(i);
            }

            var outer = new SplitContainer() {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                SplitterWidth = 4,
                BackColor = Color.FromArgb(30, 41, 59)
            };
            splitOuter = outer;
            outer.SizeChanged += OnSplitContainerSizeChanged;
            outer.SplitterMoved += OnSplitContainerMoved;

            if (count == 2) {
                outer.Panel1.Controls.Add(slotWrappers[0]);
                outer.Panel2.Controls.Add(slotWrappers[1]);
                outer.SplitterDistance = Math.Max(100, pnlBrowserHost.Width / 2);
            } else if (count == 3) {
                outer.Panel1.Controls.Add(slotWrappers[0]);
                var innerRight = new SplitContainer() {
                    Dock = DockStyle.Fill,
                    Orientation = Orientation.Horizontal,
                    SplitterWidth = 4,
                    BackColor = Color.FromArgb(30, 41, 59)
                };
                splitInnerRight = innerRight;
                innerRight.SizeChanged += OnSplitContainerSizeChanged;
                innerRight.SplitterMoved += OnSplitContainerMoved;
                innerRight.Panel1.Controls.Add(slotWrappers[1]);
                innerRight.Panel2.Controls.Add(slotWrappers[2]);
                outer.Panel2.Controls.Add(innerRight);
                outer.SplitterDistance = Math.Max(100, pnlBrowserHost.Width / 2);
                innerRight.SplitterDistance = Math.Max(100, pnlBrowserHost.Height / 2);
            } else if (count == 4) {
                var innerLeft = new SplitContainer() {
                    Dock = DockStyle.Fill,
                    Orientation = Orientation.Horizontal,
                    SplitterWidth = 4,
                    BackColor = Color.FromArgb(30, 41, 59)
                };
                splitInnerLeft = innerLeft;
                innerLeft.SizeChanged += OnSplitContainerSizeChanged;
                innerLeft.SplitterMoved += OnSplitContainerMoved;
                innerLeft.Panel1.Controls.Add(slotWrappers[0]);
                innerLeft.Panel2.Controls.Add(slotWrappers[2]);

                var innerRight = new SplitContainer() {
                    Dock = DockStyle.Fill,
                    Orientation = Orientation.Horizontal,
                    SplitterWidth = 4,
                    BackColor = Color.FromArgb(30, 41, 59)
                };
                splitInnerRight = innerRight;
                innerRight.SizeChanged += OnSplitContainerSizeChanged;
                innerRight.SplitterMoved += OnSplitContainerMoved;
                innerRight.Panel1.Controls.Add(slotWrappers[1]);
                innerRight.Panel2.Controls.Add(slotWrappers[3]);

                outer.Panel1.Controls.Add(innerLeft);
                outer.Panel2.Controls.Add(innerRight);
                outer.SplitterDistance = Math.Max(100, pnlBrowserHost.Width / 2);
                innerLeft.SplitterDistance = Math.Max(100, pnlBrowserHost.Height / 2);
                innerRight.SplitterDistance = Math.Max(100, pnlBrowserHost.Height / 2);
            }

            pnlBrowserHost.Controls.Add(outer);
        }

        private void CreateSlotWrapper(int slotIdx) {
            var wrapper = new Panel() {
                Dock = DockStyle.Fill,
                Padding = new Padding(2),
                BackColor = Color.FromArgb(51, 65, 85)
            };

            var header = new Panel() {
                Dock = DockStyle.Top,
                Height = 22,
                BackColor = Color.FromArgb(30, 41, 59)
            };

            var lbl = new Label() {
                Dock = DockStyle.Fill,
                ForeColor = Color.FromArgb(203, 213, 225),
                Font = new Font("Segoe UI", 8f),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(4, 0, 0, 0),
                Text = "Panel " + (slotIdx + 1),
                Cursor = Cursors.Hand
            };
            int idx = slotIdx;
            lbl.Click += (s, e) => {
                SetActiveSplitSlot(idx);
                if (splitSlots[idx] == null) {
                    ShowSlotTabPicker(idx, lbl);
                }
            };

            var contentHost = new Panel() {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(15, 23, 42)
            };

            header.Controls.Add(lbl);
            wrapper.Controls.Add(contentHost);
            wrapper.Controls.Add(header);

            slotWrappers[slotIdx] = wrapper;
            slotHeaderLabels[slotIdx] = lbl;
            slotContentHosts[slotIdx] = contentHost;
        }

        public void AssignTabToSlot(int slotIdx, BrowserTab tab) {
            if (slotIdx < 0 || slotIdx >= splitCount || tab == null) return;

            for (int k = 0; k < splitCount; k++) {
                if (k != slotIdx && splitSlots[k] == tab) {
                    if (slotContentHosts[k] != null) {
                        slotContentHosts[k].Controls.Remove(tab);
                    }
                    splitSlots[k] = null;
                    RenderSlotPlaceholder(k);
                }
            }

            if (tab.Parent != null) {
                tab.Parent.Controls.Remove(tab);
            }

            if (slotContentHosts[slotIdx] != null) {
                foreach (Control c in slotContentHosts[slotIdx].Controls.Cast<Control>().ToArray()) {
                    if (c is BrowserTab) {
                        slotContentHosts[slotIdx].Controls.Remove(c);
                    }
                }
                slotContentHosts[slotIdx].Controls.Clear();
                tab.Dock = DockStyle.Fill;
                slotContentHosts[slotIdx].Controls.Add(tab);
            }

            splitSlots[slotIdx] = tab;
            if (slotHeaderLabels[slotIdx] != null) {
                slotHeaderLabels[slotIdx].Text = "[" + tab.ProfileName + "] " + tab.PageTitle;
            }
            SetActiveSplitSlot(slotIdx);
        }

        private void RenderSlotPlaceholder(int slotIdx) {
            if (slotContentHosts[slotIdx] == null) return;
            slotContentHosts[slotIdx].Controls.Clear();
            if (slotHeaderLabels[slotIdx] != null) {
                slotHeaderLabels[slotIdx].Text = "Panel " + (slotIdx + 1) + " (Kosong)";
            }

            var lbl = new Label() {
                Dock = DockStyle.Fill,
                Text = "Klik untuk pilih tab",
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = new Font("Segoe UI", 10f),
                Cursor = Cursors.Hand
            };
            int idx = slotIdx;
            lbl.Click += (s, e) => {
                SetActiveSplitSlot(idx);
                ShowSlotTabPicker(idx, lbl);
            };
            slotContentHosts[slotIdx].Controls.Add(lbl);
        }

        private void ShowSlotTabPicker(int slotIdx, Control anchor) {
            var menu = new ContextMenuStrip();
            for (int i = 0; i < tabs.Count; i++) {
                BrowserTab t = tabs[i];
                string title = string.IsNullOrEmpty(t.PageTitle) ? "Tab Baru" : t.PageTitle;
                var item = new ToolStripMenuItem((i + 1) + ". [" + t.ProfileName + "] " + title);
                item.Click += (s, e) => AssignTabToSlot(slotIdx, t);
                menu.Items.Add(item);
            }
            menu.Items.Add(new ToolStripSeparator());
            var newItem = new ToolStripMenuItem("+ Tab Baru");
            newItem.Click += (s, e) => {
                AddNewTab("novalite://newtab", false);
                if (tabs.Count > 0) {
                    AssignTabToSlot(slotIdx, tabs[tabs.Count - 1]);
                }
            };
            menu.Items.Add(newItem);
            menu.Show(anchor, new Point(anchor.Width / 2, anchor.Height / 2));
        }

        public void SetActiveSplitSlot(int slotIdx) {
            if (slotIdx < 0 || slotIdx >= splitCount) return;
            activeSplitSlot = slotIdx;

            for (int i = 0; i < splitCount; i++) {
                if (slotWrappers[i] != null) {
                    slotWrappers[i].BackColor = (i == activeSplitSlot)
                        ? Color.FromArgb(56, 189, 248)
                        : Color.FromArgb(51, 65, 85);
                }
            }

            BrowserTab tab = splitSlots[activeSplitSlot];
            if (tab != null) {
                int idx = tabs.IndexOf(tab);
                if (idx >= 0) {
                    activeTabIndex = idx;
                }
                txtOmnibox.Text = tab.CurrentUrl.Equals("novalite://newtab", StringComparison.OrdinalIgnoreCase) ? "" : tab.CurrentUrl;
                this.Text = (string.IsNullOrEmpty(tab.PageTitle) ? "NovaLite Browser " + APP_VERSION : tab.PageTitle + " - NovaLite Browser " + APP_VERSION);
                statusLabel.Text = "Panel " + (activeSplitSlot + 1) + " [" + tab.ProfileName + "]";
                RebuildTabBar();
                NotifySidePanelProfileChangedIfNeeded();
            }
        }

        private int CalculateTabWidth() {
            int fixedControlsWidth = pnlTabs.Padding.Horizontal;
            Control[] fixedControls = new Control[] {
                btnNewTab, cmbProfile, btnAddProfile, btnRenameProfile, btnDeleteProfile
            };
            foreach (Control c in fixedControls) {
                if (c != null) {
                    fixedControlsWidth += c.Width + c.Margin.Horizontal;
                }
            }
            int available = Math.Max(0, pnlTabs.ClientSize.Width - fixedControlsWidth);
            int tabWidth = (available / Math.Max(1, tabs.Count)) - 3;
            return Math.Max(60, Math.Min(200, tabWidth));
        }

        private void RebuildTabBar() {
            int tabWidth = CalculateTabWidth();
            currentTabWidth = tabWidth;
            pnlTabs.SuspendLayout();
            pnlTabs.Controls.Clear();

            for (int i = 0; i < tabs.Count; i++) {
                int tabIdx = i;
                var tab = tabs[i];
                bool isActive = (i == activeTabIndex);
                string tabProfile = tab.ProfileName;
                bool isDefaultProfile = string.Equals(tabProfile, "Default", StringComparison.OrdinalIgnoreCase);
                Color profColor = ProfileManager.GetProfileColor(tabProfile);
                Color baseDark = Color.FromArgb(15, 23, 42);
                Color tabBackColor = isDefaultProfile
                    ? (isActive ? Color.FromArgb(30, 41, 59) : baseDark)
                    : ProfileManager.BlendColor(baseDark, profColor, isActive ? 0.42 : 0.18);

                Panel tabBtn = new Panel() {
                    Height = 28,
                    Width = tabWidth,
                    BackColor = tabBackColor,
                    Margin = new Padding(0, 0, 3, 0),
                    Padding = new Padding(8, 5, 4, 0)
                };

                if (!isDefaultProfile) {
                    Panel accentStrip = new Panel() {
                        Dock = DockStyle.Left,
                        Width = 4,
                        BackColor = profColor
                    };
                    accentStrip.Click += (s, e) => SwitchToTab(tabIdx);
                    AttachTabDragHandlers(accentStrip, tabIdx);
                    tabBtn.Controls.Add(accentStrip);
                }

                string title = string.IsNullOrEmpty(tab.PageTitle) ? "Tab Baru" : tab.PageTitle;

                int textX = isDefaultProfile ? 8 : 16;
                Label lblTab = new Label() {
                    Text = title,
                    AutoSize = false,
                    AutoEllipsis = true,
                    Location = new Point(textX, 4),
                    Width = Math.Max(10, tabWidth - textX - 24),
                    Height = 20,
                    ForeColor = isActive ? Color.White : (isDefaultProfile ? Color.FromArgb(148, 163, 184) : Color.FromArgb(226, 232, 240)),
                    Font = new Font("Segoe UI", 8.5f, isActive ? FontStyle.Bold : FontStyle.Regular),
                    Cursor = Cursors.Hand
                };
                lblTab.Click += (s, e) => SwitchToTab(tabIdx);
                tabBtn.Click += (s, e) => SwitchToTab(tabIdx);
                AttachTabDragHandlers(lblTab, tabIdx);
                AttachTabDragHandlers(tabBtn, tabIdx);

                Button btnClose = new Button() {
                    Text = "✕",
                    Width = 18,
                    Height = 18,
                    Location = new Point(tabWidth - 22, 5),
                    BackColor = Color.Transparent,
                    ForeColor = Color.FromArgb(148, 163, 184),
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 7f)
                };
                btnClose.FlatAppearance.BorderSize = 0;
                btnClose.Click += (s, e) => CloseTab(tabIdx);

                tabBtn.Controls.Add(lblTab);
                tabBtn.Controls.Add(btnClose);
                pnlTabs.Controls.Add(tabBtn);
            }

            pnlTabs.Controls.Add(btnNewTab);
            pnlTabs.Controls.Add(cmbProfile);
            pnlTabs.Controls.Add(btnAddProfile);
            pnlTabs.Controls.Add(btnRenameProfile);
            pnlTabs.Controls.Add(btnDeleteProfile);
            pnlTabs.ResumeLayout();
        }

        private void AttachTabDragHandlers(Control ctrl, int tabIdx) {
            ctrl.MouseDown += (s, e) => {
                if (e.Button != MouseButtons.Left) return;
                dragTabIndex = tabIdx;
                dragStartPoint = Cursor.Position;
                tabDragging = false;
            };
            ctrl.MouseMove += (s, e) => {
                if (dragTabIndex < 0 || e.Button != MouseButtons.Left) return;
                Point cur = Cursor.Position;
                if (!tabDragging) {
                    if (Math.Abs(cur.X - dragStartPoint.X) <= 5 && Math.Abs(cur.Y - dragStartPoint.Y) <= 5) return;
                    tabDragging = true;
                }
                int contentX = pnlTabs.PointToClient(cur).X - pnlTabs.Padding.Left;
                int slotWidth = Math.Max(1, currentTabWidth + 3);
                int target = contentX / slotWidth;
                if (target < 0) target = 0;
                if (target >= tabs.Count) target = tabs.Count - 1;
                if (target != dragTabIndex) {
                    BrowserTab activeRef = ActiveTab;
                    var moving = tabs[dragTabIndex];
                    tabs.RemoveAt(dragTabIndex);
                    tabs.Insert(target, moving);
                    activeTabIndex = activeRef != null ? tabs.IndexOf(activeRef) : target;
                    dragTabIndex = target;
                    RebuildTabBar();
                }
            };
            ctrl.MouseUp += (s, e) => {
                if (tabDragging) {
                    tabDragging = false;
                    dragTabIndex = -1;
                    RebuildTabBar();
                }
            };
        }

        private void NavigateToOmnibox() {
            if (ActiveTab != null) {
                ActiveTab.Navigate(txtOmnibox.Text);
            }
        }

        private void ToggleDevToolbar() {
            devToolbar.Visible = !devToolbar.Visible;
            btnToggleDev.BackColor = devToolbar.Visible ? Color.FromArgb(14, 116, 144) : Color.FromArgb(51, 65, 85);
        }

        private void TogglePentestToolbar() {
            pentestToolbar.Visible = !pentestToolbar.Visible;
            btnTogglePentest.BackColor = pentestToolbar.Visible ? Color.FromArgb(159, 18, 57) : Color.FromArgb(51, 65, 85);
        }

        public void ActiveTabHardReload() {
            if (ActiveTab != null) ActiveTab.HardReload();
        }

        public void ActiveTabClearCookies() {
            if (ActiveTab != null) ActiveTab.ClearCookies();
        }

        public void ActiveTabClearStorage() {
            if (ActiveTab != null) ActiveTab.ClearStorage();
        }

        public async void ActiveTabViewSource() {
            if (ActiveTab != null) {
                string html = await ActiveTab.GetPageHtmlAsync();
                Form frmSource = new Form() {
                    Text = "📄 Source Code: " + ActiveTabCurrentUrl,
                    Size = new Size(800, 600),
                    StartPosition = FormStartPosition.CenterParent,
                    BackColor = Color.FromArgb(15, 23, 42)
                };
                TextBox txtSrc = new TextBox() {
                    Multiline = true,
                    ScrollBars = ScrollBars.Both,
                    Dock = DockStyle.Fill,
                    BackColor = Color.FromArgb(15, 23, 42),
                    ForeColor = Color.FromArgb(226, 232, 240),
                    Font = new Font("Consolas", 9.5f),
                    Text = html,
                    ReadOnly = true
                };
                frmSource.Controls.Add(txtSrc);
                frmSource.Show(this);
            }
        }

        public async Task<string> ActiveTabExecuteScriptAsync(string script) {
            if (ActiveTab != null) {
                return await ActiveTab.ExecuteScriptAsync(script);
            }
            return "";
        }

        public void ActiveTabSetUserAgent(string ua) {
            if (ActiveTab != null) {
                ActiveTab.SetUserAgent(ua);
            }
        }

        public void SetBrowserViewport(int width, int height) {
            this.WindowState = FormWindowState.Normal;
            this.Size = new Size(width + 16, height + pnlHeader.Height + statusStrip.Height + 40);
        }

        public void ResetBrowserViewport() {
            this.WindowState = FormWindowState.Normal;
            this.Size = normalSize;
        }

        public void ToggleViewportOrientation() {
            int w = this.Width;
            int h = this.Height;
            this.Size = new Size(h, w);
        }

        public void SetProxy(string proxyServer) {
            CurrentProfileManager.ProxyServer = proxyServer;
            MessageBox.Show(this, "Setelan proxy diperbarui: " + (string.IsNullOrEmpty(proxyServer) ? "Direct (OFF)" : proxyServer) + "\n\nTab baru akan menggunakan koneksi proxy ini.", "Info Proxy", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public void ToggleDisableWebSecurity() {
            CurrentProfileManager.DisableWebSecurity = !CurrentProfileManager.DisableWebSecurity;
        }

        private bool isKioskFullScreen = false;
        private FormBorderStyle previousBorderStyle = FormBorderStyle.Sizable;

        public void ToggleFullScreen() {
            if (!isKioskFullScreen) {
                previousBorderStyle = this.FormBorderStyle;
                this.FormBorderStyle = FormBorderStyle.None;
                this.WindowState = FormWindowState.Normal;
                this.WindowState = FormWindowState.Maximized;
                isKioskFullScreen = true;
            } else {
                this.FormBorderStyle = previousBorderStyle;
                this.WindowState = FormWindowState.Maximized;
                isKioskFullScreen = false;
            }
        }

        public void ShowInstallAppDialog() {
            if (ActiveTab != null) {
                string url = ActiveTab.CurrentUrl;
                string title = ActiveTab.PageTitle;
                if (string.IsNullOrEmpty(url) || url.StartsWith("about:") || url.StartsWith("novalite://")) {
                    MessageBox.Show(this, "Buka website terlebih dahulu sebelum memasangnya sebagai aplikasi.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                var dlg = new InstallAppDialog(title, url);
                dlg.ShowDialog(this);
            }
        }

        public async void CheckForUpdatesManual() {
            statusUpdate.Text = "Memeriksa...";
            var info = await UpdateManager.CheckForUpdatesAsync(APP_VERSION);
            if (info != null && info.HasUpdate) {
                statusUpdate.Text = "🎉 Update v" + info.Version;
                PromptUserUpdate(info);
            } else if (info != null) {
                statusUpdate.Text = "✅ v" + APP_VERSION + " Terbaru";
                MessageBox.Show(this, "NovaLite Browser sudah dalam versi paling baru (" + APP_VERSION + ").", "Cek Pembaruan", MessageBoxButtons.OK, MessageBoxIcon.Information);
            } else {
                statusUpdate.Text = "🔄 Cek Update";
                string errorDetail = !string.IsNullOrEmpty(UpdateManager.LastError) ? "\n\nDetail Error: " + UpdateManager.LastError : "";
                MessageBox.Show(this, "Tidak dapat terhubung ke server pembaruan GitHub." + errorDetail + "\n\nPastikan koneksi internet aktif atau coba beberapa saat lagi.", "Info Pembaruan", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public async void CheckForUpdatesSilent() {
            var info = await UpdateManager.CheckForUpdatesAsync(APP_VERSION);
            if (info != null && info.HasUpdate) {
                this.BeginInvoke(new Action(() => {
                    statusUpdate.Text = "🎉 Update v" + info.Version;
                    PromptUserUpdate(info);
                }));
            }
        }

        private void PromptUserUpdate(UpdateInfo info) {
            var dlg = new UpdateDialog(APP_VERSION, info.Version, info.Changelog);
            dlg.ShowDialog(this);
            if (dlg.ShouldUpdate) {
                UpdateManager.ApplyUpdate(this, info.DownloadUrl, info.Version);
            }
        }

        public void BookmarkCurrentTab() {
            if (ActiveTab != null) {
                string url = ActiveTab.CurrentUrl;
                string title = ActiveTab.PageTitle;
                if (!string.IsNullOrEmpty(url) && !url.StartsWith("about:") && !url.StartsWith("novalite://")) {
                    BookmarkHistory.AddBookmark(title, url);
                    UpdateOmniboxAutoComplete();
                    MessageBox.Show(this, "Halaman berhasil ditambahkan ke Bookmark:\n" + title, "Bookmark Disimpan", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        public void UpdateOmniboxAutoComplete() {
            try {
                var source = new AutoCompleteStringCollection();
                var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                string[] defaults = new string[] {
                    "http://localhost:80",
                    "http://localhost:3000",
                    "http://localhost:5173",
                    "http://localhost:8000",
                    "http://localhost:8080",
                    "localhost:80",
                    "localhost:3000",
                    "localhost:5173",
                    "localhost:8000",
                    "localhost:8080",
                    "127.0.0.1:8000",
                    "127.0.0.1:3000",
                    "https://google.com",
                    "https://github.com",
                    "https://developer.mozilla.org",
                    "https://stackoverflow.com"
                };
                foreach (string d in defaults) {
                    if (added.Add(d)) source.Add(d);
                }

                if (BookmarkHistory != null) {
                    foreach (var b in BookmarkHistory.Bookmarks) {
                        if (!string.IsNullOrEmpty(b.Url) && added.Add(b.Url)) {
                            source.Add(b.Url);
                        }
                    }
                    foreach (var h in BookmarkHistory.History) {
                        if (!string.IsNullOrEmpty(h.Url) && added.Add(h.Url)) {
                            source.Add(h.Url);
                        }
                    }
                }

                if (txtOmnibox.InvokeRequired) {
                    txtOmnibox.BeginInvoke(new Action(() => txtOmnibox.AutoCompleteCustomSource = source));
                } else {
                    txtOmnibox.AutoCompleteCustomSource = source;
                }
            } catch { }
        }

        public void OpenHistoryDialog(int initialTab = 0) {
            var form = new HistoryForm(this, BookmarkHistory, initialTab);
            form.Show(this);
        }

        private void ShowBookmarkMenu() {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.BackColor = Color.FromArgb(30, 41, 59);
            menu.ForeColor = Color.White;
            menu.Font = new Font("Segoe UI", 9f);

            var itemAdd = new ToolStripMenuItem("⭐ Tambahkan Halaman Ini ke Bookmark (Ctrl+D)");
            itemAdd.Click += (s, e) => BookmarkCurrentTab();
            menu.Items.Add(itemAdd);

            var itemManage = new ToolStripMenuItem("📂 Buka Pengelola Bookmark...");
            itemManage.Click += (s, e) => OpenHistoryDialog(1);
            menu.Items.Add(itemManage);

            menu.Items.Add(new ToolStripSeparator());

            var bookmarks = BookmarkHistory.Bookmarks;
            int count = Math.Min(15, bookmarks.Count);
            if (count == 0) {
                var empty = new ToolStripMenuItem("(Belum ada bookmark tersimpan)") { Enabled = false };
                menu.Items.Add(empty);
            } else {
                for (int i = 0; i < count; i++) {
                    var b = bookmarks[i];
                    string title = b.Title;
                    if (title.Length > 28) title = title.Substring(0, 25) + "...";
                    var itemBm = new ToolStripMenuItem("🔖 " + title);
                    string targetUrl = b.Url;
                    itemBm.ToolTipText = targetUrl;
                    itemBm.Click += (s, e) => {
                        if (ActiveTab != null) ActiveTab.Navigate(targetUrl);
                    };
                    menu.Items.Add(itemBm);
                }
            }

            menu.Show(btnBookmarks, new Point(0, btnBookmarks.Height));
        }

        private void RefreshProfileComboBox(string activeProfile) {
            isUpdatingProfileCombo = true;
            try {
                cmbProfile.Items.Clear();
                string[] profiles = ProfileManager.GetAvailableProfiles();
                for (int i = 0; i < profiles.Length; i++) {
                    cmbProfile.Items.Add(profiles[i]);
                }
                int idx = cmbProfile.Items.IndexOf(activeProfile);
                cmbProfile.SelectedIndex = idx >= 0 ? idx : 0;
                UpdateProfileAccent(activeProfile);
            } finally {
                isUpdatingProfileCombo = false;
            }
        }

        private void ShowCreateProfileDialog() {
            using (Form dlg = new Form()) {
                dlg.Text = "Buat Profil Baru";
                dlg.Width = 340;
                dlg.Height = 145;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = Color.FromArgb(30, 41, 59);
                dlg.ForeColor = Color.White;

                Label lbl = new Label() {
                    Text = "Nama profil baru:",
                    Left = 14,
                    Top = 14,
                    Width = 290,
                    Font = new Font("Segoe UI", 9f)
                };
                TextBox txt = new TextBox() {
                    Left = 14,
                    Top = 38,
                    Width = 296,
                    Font = new Font("Segoe UI", 9.5f)
                };
                Button btnOk = new Button() {
                    Text = "Buat",
                    Left = 150,
                    Top = 72,
                    Width = 75,
                    DialogResult = DialogResult.OK,
                    BackColor = Color.FromArgb(14, 116, 144),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                Button btnCancel = new Button() {
                    Text = "Batal",
                    Left = 235,
                    Top = 72,
                    Width = 75,
                    DialogResult = DialogResult.Cancel,
                    BackColor = Color.FromArgb(51, 65, 85),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };

                dlg.Controls.Add(lbl);
                dlg.Controls.Add(txt);
                dlg.Controls.Add(btnOk);
                dlg.Controls.Add(btnCancel);
                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancel;

                if (dlg.ShowDialog(this) == DialogResult.OK) {
                    string createdName;
                    string err;
                    if (!ProfileManager.CreateProfile(txt.Text, out createdName, out err)) {
                        MessageBox.Show(this, err, "Profil Baru", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    RefreshProfileComboBox(createdName);
                    SwitchProfile();
                }
            }
        }

        private void ShowRenameProfileDialog() {
            if (cmbProfile == null || cmbProfile.SelectedItem == null) return;
            string oldName = cmbProfile.SelectedItem.ToString();
            if (string.IsNullOrWhiteSpace(oldName) ||
                string.Equals(oldName.Trim(), "Default", StringComparison.OrdinalIgnoreCase)) {
                MessageBox.Show(this, "Profil Default tidak dapat diubah namanya.", "Ganti Nama Profil", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            bool hasOpenTabs = tabs.Any(t => string.Equals(t.ProfileName, oldName, StringComparison.OrdinalIgnoreCase));
            if (hasOpenTabs) {
                MessageBox.Show(this, "Profil '" + oldName + "' sedang digunakan oleh tab terbuka. Harap tutup tab profil ini terlebih dahulu sebelum mengubah nama profil.", "Ganti Nama Profil", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (Form dlg = new Form()) {
                dlg.Text = "Ganti Nama Profil";
                dlg.Width = 340;
                dlg.Height = 145;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = Color.FromArgb(30, 41, 59);
                dlg.ForeColor = Color.White;

                Label lbl = new Label() {
                    Text = "Nama baru untuk profil '" + oldName + "':",
                    Left = 14,
                    Top = 14,
                    Width = 290,
                    Font = new Font("Segoe UI", 9f)
                };
                TextBox txt = new TextBox() {
                    Left = 14,
                    Top = 38,
                    Width = 296,
                    Font = new Font("Segoe UI", 9.5f),
                    Text = oldName
                };
                txt.SelectAll();
                Button btnOk = new Button() {
                    Text = "Simpan",
                    Left = 150,
                    Top = 72,
                    Width = 75,
                    DialogResult = DialogResult.OK,
                    BackColor = Color.FromArgb(14, 116, 144),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                Button btnCancel = new Button() {
                    Text = "Batal",
                    Left = 235,
                    Top = 72,
                    Width = 75,
                    DialogResult = DialogResult.Cancel,
                    BackColor = Color.FromArgb(51, 65, 85),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };

                dlg.Controls.Add(lbl);
                dlg.Controls.Add(txt);
                dlg.Controls.Add(btnOk);
                dlg.Controls.Add(btnCancel);
                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancel;

                if (dlg.ShowDialog(this) == DialogResult.OK) {
                    string newName;
                    string err;
                    if (!ProfileManager.RenameProfile(oldName, txt.Text, out newName, out err)) {
                        MessageBox.Show(this, err, "Ganti Nama Profil", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (string.Equals(CurrentProfileManager.CurrentProfile, oldName, StringComparison.OrdinalIgnoreCase)) {
                        CurrentProfileManager = new ProfileManager(newName);
                        BookmarkHistory = new BookmarkHistoryManager(CurrentProfileManager.GetUserDataFolder());
                    }
                    BrowserTab.RenameProfileEnvCache(oldName, newName);
                    RefreshProfileComboBox(newName);
                    UpdateProfileAccent(newName);
                    RebuildTabBar();
                }
            }
        }

        private void ShowDeleteProfileDialog() {
            if (cmbProfile == null || cmbProfile.SelectedItem == null) return;
            string targetName = cmbProfile.SelectedItem.ToString();
            if (string.IsNullOrWhiteSpace(targetName) ||
                string.Equals(targetName.Trim(), "Default", StringComparison.OrdinalIgnoreCase)) {
                MessageBox.Show(this, "Profil Default tidak dapat dihapus.", "Hapus Profil", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (string.Equals(CurrentProfileManager.CurrentProfile, targetName, StringComparison.OrdinalIgnoreCase)) {
                MessageBox.Show(this, "Tidak dapat menghapus profil yang sedang aktif. Beralih ke profil lain terlebih dahulu.", "Hapus Profil", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            bool hasOpenTabs = tabs.Any(t => string.Equals(t.ProfileName, targetName, StringComparison.OrdinalIgnoreCase));
            if (hasOpenTabs) {
                MessageBox.Show(this, "Profil '" + targetName + "' sedang digunakan oleh tab terbuka. Harap tutup tab profil ini terlebih dahulu sebelum menghapus profil.", "Hapus Profil", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult confirm = MessageBox.Show(
                this,
                "Hapus profil '" + targetName + "' beserta seluruh data dan riwayatnya?",
                "Konfirmasi Hapus Profil",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;

            string err;
            if (!ProfileManager.DeleteProfile(targetName, out err)) {
                MessageBox.Show(this, err, "Hapus Profil", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            RefreshProfileComboBox(CurrentProfileManager.CurrentProfile);
        }

        private void SwitchProfile() {
            if (isUpdatingProfileCombo || cmbProfile.SelectedItem == null) return;
            string profileName = cmbProfile.SelectedItem.ToString();

            if (string.Equals(profileName, CurrentProfileManager.CurrentProfile, StringComparison.OrdinalIgnoreCase)) return;

            CurrentProfileManager = new ProfileManager(profileName);
            UpdateProfileAccent(profileName);
            BookmarkHistory = new BookmarkHistoryManager(CurrentProfileManager.GetUserDataFolder());
            UpdateOmniboxAutoComplete();
            UpdateMemoryStatus();
            MessageBox.Show(this, "Beralih ke profil: " + profileName + ".\nTab baru akan menggunakan direktori profil & cookies terpisah di folder profiles/" + profileName, "Ganti Profil", MessageBoxButtons.OK, MessageBoxIcon.Information);
            AddNewTab("novalite://newtab", true);
            NotifySidePanelProfileChangedIfNeeded();
        }

        private void UpdateProfileAccent(string profileName) {
            if (cmbProfile == null) return;
            bool isDefault = string.IsNullOrWhiteSpace(profileName) ||
                             string.Equals(profileName.Trim(), "Default", StringComparison.OrdinalIgnoreCase);
            Color profColor = ProfileManager.GetProfileColor(profileName);
            if (isDefault) {
                cmbProfile.BackColor = SystemColors.Window;
                cmbProfile.ForeColor = SystemColors.WindowText;
                if (btnAddProfile != null) btnAddProfile.BackColor = Color.FromArgb(51, 65, 85);
            } else {
                cmbProfile.BackColor = ProfileManager.BlendColor(Color.FromArgb(15, 23, 42), profColor, 0.35);
                cmbProfile.ForeColor = Color.White;
                if (btnAddProfile != null) btnAddProfile.BackColor = ProfileManager.BlendColor(Color.FromArgb(30, 41, 59), profColor, 0.65);
            }
        }

        private void UpdateMemoryStatus(bool forceTrim = false) {
            if (forceTrim) {
                FlushMemory();
            }
            try {
                using (Process proc = Process.GetCurrentProcess()) {
                    long ramBytes = proc.WorkingSet64;
                    double ramMb = ramBytes / (1024.0 * 1024.0);
                    statusRam.Text = string.Format("Profil: {0} | ⚡ RAM: {1:0.0} MB (Klik utk Pangkas)", CurrentProfileManager.CurrentProfile, ramMb);
                }
            } catch {
                statusRam.Text = "Profil: " + CurrentProfileManager.CurrentProfile;
            }
        }

        private void HookShortcuts() {
            this.KeyDown += (s, e) => {
                if (e.KeyCode == Keys.F12) {
                    if (ActiveTab != null) ActiveTab.OpenDevTools();
                    e.Handled = true;
                } else if (e.KeyCode == Keys.F11) {
                    ToggleFullScreen();
                    e.Handled = true;
                } else if (e.Control && e.KeyCode == Keys.D) {
                    BookmarkCurrentTab();
                    e.Handled = true;
                } else if (e.Control && e.KeyCode == Keys.H) {
                    OpenHistoryDialog(0);
                    e.Handled = true;
                } else if (e.Control && e.KeyCode == Keys.T) {
                    AddNewTab("novalite://newtab", true);
                    e.Handled = true;
                } else if (e.Control && e.KeyCode == Keys.W) {
                    CloseTab(activeTabIndex);
                    e.Handled = true;
                } else if (e.Control && e.Shift && e.KeyCode == Keys.R) {
                    ActiveTabHardReload();
                    e.Handled = true;
                } else if (e.Control && e.KeyCode == Keys.R || e.KeyCode == Keys.F5) {
                    if (ActiveTab != null) ActiveTab.Reload();
                    e.Handled = true;
                } else if (e.Control && e.KeyCode == Keys.L || (e.Alt && e.KeyCode == Keys.D)) {
                    txtOmnibox.Focus();
                    txtOmnibox.SelectAll();
                    e.Handled = true;
                } else if (e.Alt && e.KeyCode == Keys.Left) {
                    if (ActiveTab != null) ActiveTab.GoBack();
                    e.Handled = true;
                } else if (e.Alt && e.KeyCode == Keys.Right) {
                    if (ActiveTab != null) ActiveTab.GoForward();
                    e.Handled = true;
                } else if (e.Alt && e.KeyCode == Keys.Home) {
                    if (ActiveTab != null) ActiveTab.NavigateToHomepage();
                    e.Handled = true;
                }
            };
        }
    }
}

