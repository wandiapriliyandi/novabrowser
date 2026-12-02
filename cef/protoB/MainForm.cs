using System;
using System.Windows.Forms;
using CefSharp;
using CefSharp.WinForms;

namespace NovaCefProtoB
{
    // Jendela prototipe MINIMAL: 1 kontrol browser CefSharp (Chrome runtime style),
    // 1 address bar, tombol Go, tombol langsung ke chrome://extensions, tombol muse.ai.
    public class MainForm : Form
    {
        private readonly ChromiumWebBrowser browser;
        private readonly TextBox addressBox;
        private readonly Label statusLabel;

        public MainForm()
        {
            Text = "NovaCefProtoB — CefSharp Chrome Runtime (prototipe, BUKAN Nova)";
            Width = 1280;
            Height = 860;
            StartPosition = FormStartPosition.CenterScreen;

            var topBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 34,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(4, 4, 4, 0),
            };

            addressBox = new TextBox { Width = 640, Text = "https://muse.ai" };
            addressBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    Navigate(addressBox.Text);
                }
            };

            var goButton = new Button { Text = "Go", Width = 50 };
            goButton.Click += (s, e) => Navigate(addressBox.Text);

            var extButton = new Button { Text = "chrome://extensions", Width = 150 };
            extButton.Click += (s, e) => Navigate("chrome://extensions");

            var museButton = new Button { Text = "muse.ai", Width = 70 };
            museButton.Click += (s, e) => Navigate("https://muse.ai");

            statusLabel = new Label { Text = "memuat…", AutoSize = true, Padding = new Padding(8, 6, 0, 0) };

            topBar.Controls.Add(addressBox);
            topBar.Controls.Add(goButton);
            topBar.Controls.Add(extButton);
            topBar.Controls.Add(museButton);
            topBar.Controls.Add(statusLabel);

            browser = new ChromiumWebBrowser("https://muse.ai")
            {
                Dock = DockStyle.Fill,
            };
            browser.AddressChanged += (s, e) =>
            {
                BeginInvoke((Action)(() =>
                {
                    if (!addressBox.Focused)
                    {
                        addressBox.Text = e.Address;
                    }
                }));
            };
            browser.LoadingStateChanged += (s, e) =>
            {
                BeginInvoke((Action)(() =>
                {
                    statusLabel.Text = e.IsLoading ? "memuat…" : "siap";
                }));
            };
            browser.TitleChanged += (s, e) =>
            {
                BeginInvoke((Action)(() => Text = "NovaCefProtoB — " + e.Title));
            };

            Controls.Add(browser);
            Controls.Add(topBar);

            FormClosing += (s, e) =>
            {
                browser.Dispose();
            };
        }

        private void Navigate(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }
            url = url.Trim();
            // chrome:// dan URL lengkap dipakai apa adanya; teks polos dianggap URL https.
            if (!url.Contains("://") && !url.StartsWith("about:"))
            {
                url = "https://" + url;
            }
            browser.Load(url);
        }
    }
}
