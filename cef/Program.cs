using System;
using System.IO;
using System.Windows.Forms;
using CefSharp;
using CefSharp.WinForms;

namespace NovaCef
{
    internal static class Program
    {
        // Ambang tab tidur (menit) — bisa ditimpa dengan argumen: --sleep-min <menit>
        public static int SleepThresholdMinutes = 5;

        [STAThread]
        private static int Main(string[] args)
        {
            // === Sama dengan prototipe cef-proto yang terverifikasi di PC Wandi ===
            // Bawaan CefSharp WinForms adalah CefRuntimeStyle.Alloy (dukungan
            // ekstensi minimal). Mode Chrome memberi lapisan fungsi Chrome penuh
            // (chrome://extensions, side panel). Wajib diset SEBELUM Cef.Initialize
            // dan sebelum kontrol browser apa pun dibuat. Lihat RENCANA.md §3.
            CefSharpSettings.RuntimeStyle = CefRuntimeStyle.Chrome;

            Directory.CreateDirectory(ProfileStore.RootDir);
            Directory.CreateDirectory(ProfileStore.ProfilesDir);

            int sleepMin;
            string sleepArg = GetArgValue(args, "--sleep-min");
            if (!string.IsNullOrEmpty(sleepArg) && int.TryParse(sleepArg, out sleepMin)
                && sleepMin >= 1 && sleepMin <= 120)
            {
                SleepThresholdMinutes = sleepMin;
            }

            // BISECT V4 (PERBAIKAN-CRASH): RootCachePath bisa ditimpa lewat
            // argumen --root-cache <path> untuk menguji tersangka keadaan
            // cache lama (GlobalCache dipakai ulang semua run crash).
            string rootCache = GetArgValue(args, "--root-cache");
            if (string.IsNullOrEmpty(rootCache))
            {
                rootCache = Path.Combine(ProfileStore.RootDir, "GlobalCache");
            }

            var settings = new CefSettings
            {
                // Cache global proses; cache SESI per profil diatur lewat
                // RequestContext per tab (ProfileStore.ProfileDir).
                RootCachePath = rootCache,
                LogSeverity = LogSeverity.Info,
                LogFile = Path.Combine(ProfileStore.RootDir, "cef-debug.log"),
            };

            // Ekstensi global: Muse from Meta dari folder global Nova lama,
            // dimuat untuk SEMUA profil (meniru ekstensi global v1.10.13).
            // Jalur utama pengelolaan tetap chrome://extensions per profil;
            // --load-extension ini jaring pengaman supaya ekstensinya selalu ada.
            // Ditimpa dengan: NovaCef.exe --ext <folder-unpacked-lain>
            // BISECT V2 (PERBAIKAN-CRASH): muat ekstensi otomatis DIMATIKAN —
            // --load-extension hanya bila diminta eksplisit lewat argumen --ext.
            // Tersangka #2: load-extension sejak start. (V1 sendiri tidak
            // mengubah crash: offset tetap 0x228305b, jadi tersangka #1 gugur.)
            string extPath = GetArgValue(args, "--ext");
            if (!string.IsNullOrEmpty(extPath) && Directory.Exists(extPath)
                && File.Exists(Path.Combine(extPath, "manifest.json")))
            {
                settings.CefCommandLineArgs.Add("load-extension", extPath);
            }

            // BISECT V5 (PERBAIKAN-CRASH): renderer-process-limit DICABUT —
            // ini beda CefSettings terakhir dari prototipe. (Pagar RAM awal
            // ini dikorbankan sementara; tab tidur adalah penghemat utamanya.
            // V1-V4 membuktikan RequestContext, load-extension, LifeSpanHandler/
            // urutan pembuatan, dan keadaan cache BUKAN biang crash: offset
            // APPCRASH tetap 0x228305b di semua varian.)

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
