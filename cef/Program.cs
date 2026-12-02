using System;
using System.IO;
using System.Windows.Forms;
using CefSharp;
using CefSharp.WinForms;

namespace NovaCef
{
    internal static class Program
    {
        // BISECT V7 (PERBAIKAN-CRASH): Program.cs disamakan PERSIS dengan
        // prototipe cef-proto yang terbukti sehat — tanpa ProfileStore, tanpa
        // parsing argumen, tanpa load-extension, tanpa renderer-process-limit;
        // LogFile DI DALAM RootCachePath (di prototipe begitu; di NovaCef
        // sebelumnya LogFile di luar RootCachePath). RootCachePath tetap
        // folder NovaBrowserCef\GlobalCache supaya datanya terpisah dari
        // prototipe. V1-V6 membuktikan tersangka lain bukan biang (offset
        // APPCRASH selalu 0x228305b); bila V7 ini hidup, biang ada di salah
        // satu delta Program.cs lama dan akan di-bisect balik satu-satu.
        [STAThread]
        private static int Main(string[] args)
        {
            CefSharpSettings.RuntimeStyle = CefRuntimeStyle.Chrome;

            string rootCache = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NovaBrowserCef", "GlobalCache");
            Directory.CreateDirectory(rootCache);

            var settings = new CefSettings
            {
                RootCachePath = rootCache,
                LogSeverity = LogSeverity.Info,
                LogFile = Path.Combine(rootCache, "cef-debug.log"),
            };

            Cef.Initialize(settings, performDependencyCheck: true, browserProcessHandler: null);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());

            Cef.Shutdown();
            return 0;
        }
    }
}
