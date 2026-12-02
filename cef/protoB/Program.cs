using System;
using System.IO;
using System.Windows.Forms;
using CefSharp;
using CefSharp.WinForms;

namespace NovaCefProtoB
{
    internal static class Program
    {
        // Folder profil persisten prototipe (login muse.ai + ekstensi yang dimuat
        // lewat chrome://extensions harus bertahan antar run, sama seperti profil Chrome).
        public static string UserDataDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NovaCefProtoB", "UserData");
            }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            // === KUNCI PROTOTIPE: Chrome runtime STYLE ===
            // CefSharp WinForms secara bawaan memakai CefRuntimeStyle.Alloy
            // (lihat ChromiumWebBrowser.CreateBrowserWindowInfo:
            //  windowInfo.RuntimeStyle = CefSharpSettings.RuntimeStyle ?? CefRuntimeStyle.Alloy).
            // Mode Chrome memberi lapisan UI/fungsi Chrome penuh, termasuk
            // halaman chrome://extensions. Wajib diset SEBELUM browser dibuat.
            // Catatan: sejak CEF 128 bootstrap Alloy sudah dihapus — Chrome
            // bootstrap selalu dipakai; yang dipilih di sini adalah STYLE-nya.
            CefSharpSettings.RuntimeStyle = CefRuntimeStyle.Chrome;

            Directory.CreateDirectory(UserDataDir);

            var settings = new CefSettings
            {
                RootCachePath = UserDataDir,
                LogSeverity = LogSeverity.Info,
                LogFile = Path.Combine(UserDataDir, "cef-debug.log"),
            };

            // Jalur muat ekstensi #2 (cadangan): switch Chromium --load-extension.
            // Dipakai hanya bila prototipe dijalankan dengan argumen:  NovaCefProto.exe --ext <folder-unpacked>
            // Ekstensi yang dimuat cara ini TIDAK bisa dikontrol dari kode dan
            // tidak dikelola lewat UI; jalur utama tetap chrome://extensions
            // (Developer mode -> Load unpacked) seperti di Chrome asli.
            string extPath = GetArgValue(args, "--ext");
            if (!string.IsNullOrEmpty(extPath) && Directory.Exists(extPath))
            {
                settings.CefCommandLineArgs.Add("load-extension", extPath);
            }

            Cef.Initialize(settings, performDependencyCheck: true, browserProcessHandler: null);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());

            Cef.Shutdown();
            return 0;
        }

        private static string GetArgValue(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }
}
