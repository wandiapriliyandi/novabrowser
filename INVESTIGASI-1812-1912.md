# Investigasi Teknis NovaBrowser (v1.8.12 & v1.9.12)

Dokumen hasil investigasi kode (`src/MainForm.cs`, `src/BrowserTab.cs`, `src/ProfileManager.cs`, `build.bat`, `version.json`, `android/app/build.gradle`, `.github/workflows/build-apk.yml`, serta inspeksi `lib/Microsoft.Web.WebView2.Core.dll` v1.0.3856.49) tanpa mengubah file produksi apa pun.

---

## TUGAS 1 (v1.8.12): Split 50/50 Selalu Konsisten

### Kondisi Saat Ini (`src/MainForm.cs`)
- `BuildSplitLayout(int count)` (`:684-740`) membuat `SplitContainer` bersarang sebagai variabel lokal (`outer` dengan `Orientation.Vertical`; `count == 3` menambah `innerRight` dengan `Orientation.Horizontal` di `outer.Panel2`; `count == 4` menambah `innerLeft` dan `innerRight` dengan `Orientation.Horizontal` di `outer.Panel1` & `outer.Panel2`), semuanya `Dock = DockStyle.Fill` dan `SplitterWidth = 4`.
- `SplitterDistance` hanya di-set **satu kali** di `BuildSplitLayout`:
  - `outer.SplitterDistance = Math.Max(100, pnlBrowserHost.Width / 2);` (`:699, :711, :734`)
  - `innerRight.SplitterDistance = Math.Max(100, pnlBrowserHost.Height / 2);` (`:712, :736`)
  - `innerLeft.SplitterDistance = Math.Max(100, pnlBrowserHost.Height / 2);` (`:735`)
- Pemanggilan `BuildSplitLayout(count)` terjadi di dalam `EnterSplitMode(int count)` (`:625`) saat `pnlBrowserHost.SuspendLayout()` aktif, **sebelum** `pnlBrowserHost.Controls.Add(outer)` (`:739`) dan **sebelum** `pnlBrowserHost.ResumeLayout(true)` (`:640`).
- Referensi `outer`, `innerLeft`, `innerRight` tidak disimpan sebagai field kelas, dan tidak ada handler `SizeChanged`/`Resize` maupun `SplitterMoved`.

### Evaluasi Opsi
1. **(a) `FixedPanel` + `IsSplitterFixed = true`**
   - **Tidak cukup.** `IsSplitterFixed = true` hanya mengunci drag mouse oleh pengguna; properti ini tidak menjaga rasio 50/50 saat ukuran container berubah.
   - `FixedPanel` (`Panel1`/`Panel2`) justru mengunci ukuran piksel satu panel saat resize. Dengan `FixedPanel.None` (default), WinForms mencoba menskalakan `SplitterDistance` secara proporsional saat resize, tetapi jika `SplitterDistance` awal sudah meleset/ter-clamp sebelum layout final selesai, proporsi yang dipertahankan tetap salah (dan rawan drift pembulatan piksel).
2. **(b) Handler `SizeChanged`/`Resize` + `SplitterMoved` dengan guard reentrancy** *(Direkomendasikan)*
   - Paling deterministik di WinForms: setiap `SplitContainer` menghitung ulang `SplitterDistance` dari ukuran aktual dirinya sendiri (`(ClientSize.Width - SplitterWidth) / 2` untuk `Vertical`, atau `(ClientSize.Height - SplitterWidth) / 2` untuk `Horizontal`) begitu layout final berlaku dan setiap kali form/panel di-resize.
   - Menambahkan handler `SplitterMoved` dengan guard `bool isAdjustingSplitters` otomatis mengembalikan splitter ke 50% jika user menggesernya.
3. **(c) `Panel1MinSize` / `Panel2MinSize` & Jebakan WinForms**
   - Default `SplitContainer.Panel1MinSize` dan `Panel2MinSize` adalah `25` px.
   - **Jebakan 1 (Valid Range):** `SplitterDistance` wajib berada pada rentang `[Panel1MinSize, TotalSize - Panel2MinSize - SplitterWidth]`. Di luar rentang ini WinForms melempar `ArgumentOutOfRangeException` / `InvalidOperationException`.
   - **Jebakan 2 (Setting Sebelum Layout Final / Terlihat):** `SplitContainer` baru memiliki ukuran default kecil (`150x100`) sebelum ditambahkan ke parent dan `ResumeLayout(true)` dijalankan. Menetapkan `Math.Max(100, ...)` saat itu dapat ter-clamp atau memicu error jika ukuran sementara container lebih kecil dari nilai target.
   - **Jebakan 3 (Nested Container):** Ukuran `innerLeft` dan `innerRight` mengikuti ukuran `outer.Panel1` dan `outer.Panel2` **setelah** `outer.SplitterDistance` diterapkan. Karena itu tiap `SplitContainer` harus menghitung 50% dari dimensinya sendiri di event `SizeChanged`-nya sendiri, bukan dari `pnlBrowserHost.Height`/`Width`.
   - **Jebakan 4 (Minimize / Jendela Sangat Kecil):** Saat form di-minimize, ukuran container bisa menjadi `0`. Wajib ada guard `if (total <= sc.Panel1MinSize + sc.Panel2MinSize + sc.SplitterWidth) return;`.

### Rekomendasi Implementasi Konkret (`src/MainForm.cs`)
- **Field yang disimpan di `MainForm`:**
  ```csharp
  private SplitContainer splitOuter;
  private SplitContainer splitInnerLeft;
  private SplitContainer splitInnerRight;
  private bool isAdjustingSplitters = false;
  ```
- **Helper terpusat:**
  ```csharp
  private void CenterSplitter(SplitContainer sc) {
      if (sc == null || sc.IsDisposed || isAdjustingSplitters) return;
      int total = (sc.Orientation == Orientation.Vertical) ? sc.ClientSize.Width : sc.ClientSize.Height;
      int minTotal = sc.Panel1MinSize + sc.Panel2MinSize + sc.SplitterWidth;
      if (total <= minTotal) return;

      int target = (total - sc.SplitterWidth) / 2;
      int maxDist = total - sc.Panel2MinSize - sc.SplitterWidth;
      target = Math.Max(sc.Panel1MinSize, Math.Min(maxDist, target));

      if (sc.SplitterDistance == target) return;
      isAdjustingSplitters = true;
      try {
          sc.SplitterDistance = target;
      } finally {
          isAdjustingSplitters = false;
      }
  }

  private void OnSplitContainerSizeChanged(object sender, EventArgs e) {
      CenterSplitter(sender as SplitContainer);
  }

  private void OnSplitContainerMoved(object sender, SplitterEventArgs e) {
      var sc = sender as SplitContainer;
      if (sc == null || isAdjustingSplitters) return;
      // BeginInvoke mencegah konflik internal WinForms saat mouse-up drag selesai
      if (sc.IsHandleCreated) {
          sc.BeginInvoke(new Action(() => CenterSplitter(sc)));
      }
  }
  ```
- **Event yang di-hook:**
  - Di `BuildSplitLayout(int count)`: simpan `splitOuter`, `splitInnerLeft` (jika `count == 4`), `splitInnerRight` (jika `count >= 3`), lalu hook `SizeChanged += OnSplitContainerSizeChanged` dan `SplitterMoved += OnSplitContainerMoved` pada **masing-masing `SplitContainer`**. (Tidak perlu hook `Form.Resize` atau `pnlBrowserHost.Resize` terpisah karena `Dock = DockStyle.Fill` otomatis memicu `SizeChanged` berjenjang dari `splitOuter` ke `splitInnerLeft`/`splitInnerRight`).
  - Di akhir `EnterSplitMode(int count)`, setelah `pnlBrowserHost.ResumeLayout(true);`, panggil `CenterSplitter(splitOuter); CenterSplitter(splitInnerLeft); CenterSplitter(splitInnerRight);` (atau via `BeginInvoke`) agar posisi awal langsung presisi 50/50.
- **Detach saat `ExitSplitMode()` (dan sebelum rebuild di `EnterSplitMode()`):**
  - Buat helper `DisposeSplitContainers()` untuk melepas `SizeChanged -= OnSplitContainerSizeChanged` dan `SplitterMoved -= OnSplitContainerMoved` dari `splitOuter`, `splitInnerLeft`, `splitInnerRight`, memanggil `Dispose()`, lalu menyetel ketiganya ke `null` sebelum/sesudah `pnlBrowserHost.Controls.Clear()`.

---

## TUGAS 2 (v1.9.12): Ekstensi Chrome WebView2 PC

### Kondisi Saat Ini (`src/BrowserTab.cs` & `src/ProfileManager.cs`)
- `envCache` (`src/BrowserTab.cs:11`): `Dictionary<string, CoreWebView2Environment>` dengan kunci `envKey = profileManager.CurrentProfile + "_" + args` (`:91`).
- `userDataFolder` (`:89`): diambil dari `profileManager.GetUserDataFolder()` (`src/ProfileManager.cs:53-67`), yaitu `%LocalAppData%\NovaBrowser\profiles\<CurrentProfile>`.
- `InitializeWebView()` (`src/BrowserTab.cs:81-137`): membuat `envOptions = new CoreWebView2EnvironmentOptions(args)` (`:103`), memanggil `CoreWebView2Environment.CreateAsync(null, userDataFolder, envOptions)` (`:104`), lalu `await webView.EnsureCoreWebView2Async(environment);` (`:118`).
- **Akses `Profile`:** `webView.CoreWebView2.Profile` baru valid dan dapat diakses **setelah** `await webView.EnsureCoreWebView2Async(environment);` selesai (di sekitar `ConfigureSettings()` / `HookEvents()` pada `:120-124`).

### Verifikasi API WebView2 SDK `1.0.3856.49` (`lib/Microsoft.Web.WebView2.Core.dll`)
Berdasarkan inspeksi simbol pada `lib/Microsoft.Web.WebView2.Core.dll` versi `1.0.3856.49`:
- **`CoreWebView2Profile`** memiliki:
  - `AddBrowserExtensionAsync(string extensionFolderPath)` (`Task<CoreWebView2BrowserExtension>`)
  - `GetBrowserExtensionsAsync()` (`Task<IReadOnlyList<CoreWebView2BrowserExtension>>`)
- **`CoreWebView2BrowserExtension`** memiliki:
  - Properti: `Id` (`string`), `Name` (`string`), `IsEnabled` (`bool`)
  - Method: `EnableAsync(bool isEnabled)` (`Task`), `RemoveAsync()` (`Task`)
- **`CoreWebView2EnvironmentOptions`** memiliki:
  - Properti: `AreBrowserExtensionsEnabled` (`bool`)
- **Syarat folder ekstensi:** Harus berupa folder **unpacked** dengan file `manifest.json` berada langsung di **root folder** tersebut.
- **Dukungan CRX langsung:** **TIDAK.** File `.crx` tidak didukung langsung oleh `AddBrowserExtensionAsync`; harus diekstrak menjadi folder unpacked dengan `manifest.json` di root terlebih dahulu.

### Konfigurasi `AreBrowserExtensionsEnabled` tanpa Merusak `args`
- Ya, `AreBrowserExtensionsEnabled = true` **wajib** diset pada `CoreWebView2EnvironmentOptions` saat `CreateAsync`.
- `args` saat ini dari `profileManager.BuildCommandLineArguments()` (`src/ProfileManager.cs:69-96`) berisi:
  - Opsional: `--proxy-server="..."`, `--disable-web-security --allow-running-insecure-content --ignore-certificate-errors`, `--enable-features=DnsOverHttps --dns-over-https-templates="..."`.
  - Selalu ada: `--disable-background-networking --disable-component-update --disable-default-apps --disable-domain-reliability --disable-sync --disable-speech-api`.
- Cara aman di `src/BrowserTab.cs:103` tanpa merusak `args`:
  ```csharp
  var envOptions = new CoreWebView2EnvironmentOptions(args);
  envOptions.AreBrowserExtensionsEnabled = true;
  environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder, envOptions);
  ```
  (Pada blok fallback `:109-111`, jika `CreateAsync` dengan `args` gagal, buat `new CoreWebView2EnvironmentOptions() { AreBrowserExtensionsEnabled = true }` terlebih dahulu sebelum fallback `null`).

### Muse for Chrome — Penghalang Spesifik di WebView2
1. **Distribusi Chrome Web Store:** WebView2 tidak memiliki mekanisme install/update otomatis dari Chrome Web Store maupun `.crx`; `AddBrowserExtensionAsync` hanya menerima folder lokal unpacked.
2. **`chrome.sidePanel`:** Tidak tersedia pada host WebView2 (WebView2 tidak memiliki UI Side Panel bawaan Chrome), sehingga pemanggilan API `chrome.sidePanel.*` akan gagal/`undefined`.
3. **`chrome.nativeMessaging` (native host `com.anthropic...` / Claude):** WebView2 tidak otomatis membaca registrasi Native Messaging Host milik Google Chrome di Registry (`HKCU\Software\Google\Chrome\NativeMessagingHosts\...`); host harus terdaftar khusus untuk Edge/WebView2 dan dukungan native messaging di WebView2 terbatas/terisolasi.
4. **`chrome.identity`:** Tidak didukung di WebView2 karena tidak ada integrasi akun login browser Google Chrome (`getAuthToken` tidak memiliki konteks akun Chrome).

### Rancangan Panel Ekstensi Per Profil (Minimal & Konsisten)
- **File baru `src/ExtensionManager.cs`** (tambahkan ke `build.bat`):
  - **Penyimpanan per profil:**
    - Folder salinan ekstensi: `Path.Combine(userDataFolder, "extensions", <id/nama_aman>)` (disalin ke bawah `userDataFolder` profil agar isolasi profil terjaga dan tidak rusak jika folder sumber di `Downloads` dihapus).
    - Registry JSON per profil: `Path.Combine(userDataFolder, "extensions.json")` berisi daftar path folder ekstensi terdaftar per profil (diparsing dengan helper ringan/`Regex` seperti di `UpdateManager.cs` agar `build.bat` tidak perlu menambah referensi DLL baru).
  - **Method utama:**
    - `EnsureProfileExtensionsLoadedAsync(CoreWebView2Profile profile, string userDataFolder)`: dipanggil di `BrowserTab.InitializeWebView()` setelah `await webView.EnsureCoreWebView2Async(environment);`. Memanggil `await profile.GetBrowserExtensionsAsync()` terlebih dahulu untuk mengecek ekstensi yang sudah aktif di `Profile` (karena `envCache` berbagi `CoreWebView2Environment` antar tab dalam profil yang sama), lalu hanya memanggil `AddBrowserExtensionAsync` untuk folder di `extensions.json` yang belum terpasang.
    - `InstallFromFolderAsync(CoreWebView2Profile profile, string userDataFolder, string sourceFolder)`: validasi `manifest.json`, salin ke `userDataFolder\extensions\...`, panggil `AddBrowserExtensionAsync`, simpan ke `extensions.json`.
    - `ToggleExtensionAsync(CoreWebView2BrowserExtension ext, bool enable)`: `await ext.EnableAsync(enable)`.
    - `RemoveExtensionAsync(CoreWebView2BrowserExtension ext, string userDataFolder)`: `await ext.RemoveAsync()`, hapus entri dari `extensions.json` dan bersihkan folder salinannya.
  - **UI (`ExtensionManagerForm` di `src/ExtensionManager.cs`):** Form WinForms bertema gelap (`#0F172A`, konsisten dengan `HistoryForm.cs`) berisi daftar ekstensi dari `GetBrowserExtensionsAsync()` (`Name`, `Id`, status `Aktif`/`Nonaktif`) + tombol `+ Tambah Folder` (`FolderBrowserDialog`), `Aktifkan/Nonaktifkan`, `Hapus`, dan `Tutup`.
- **Integrasi di `src/MainForm.cs`:**
  - Tambah tombol `private Button btnExtensions;` (`"🧩 Ext"`) di `pnlNav` tepat di sebelah `btnSplit` pada `LayoutNavBar()` (`src/MainForm.cs:406`), sehingga tidak mempersempit ruang tab dinamis di `pnlTabs`.
  - Klik `btnExtensions` mengambil `ActiveTab` (atau tab slot split aktif), memastikan `await tab.WaitForCoreWebView2Async()` siap, lalu membuka `ExtensionManagerForm` untuk `CoreWebView2.Profile` dan `CurrentProfileManager.GetUserDataFolder()` profil tab tersebut.
- **Risiko & Penanganan:**
  - `AddBrowserExtensionAsync` melempar exception (`COMException` / `ArgumentException`) bila ekstensi dengan `Id`/path sama sudah terpasang di `Profile`, atau bila `manifest.json` tidak ada / tidak valid.
  - **Mitigasi:** (1) Cek `File.Exists(Path.Combine(folder, "manifest.json"))` sebelum instalasi; (2) Selalu cek `GetBrowserExtensionsAsync()` sebelum memanggil `AddBrowserExtensionAsync` saat startup/tab baru; (3) Bungkus `AddBrowserExtensionAsync` dengan `try/catch` dan tampilkan pesan error yang jelas di UI tanpa membuat `InitializeWebView()` gagal memuat halaman.

---

## `version.json` & `apkVersionCode` (v1.8.12 & v1.9.12)
- Saat ini `version.json` berisi `"version": "1.8.11"`, `"apkVersionCode": 40`, dan `android/app/build.gradle` berisi `versionCode 40`, `versionName "1.8.11"`.
- Pada `.github/workflows/build-apk.yml` (`:41, :114, :130`), CI membaca `VERSION` dari `versionName` di `android/app/build.gradle`, membangun APK Android + EXE/Setup Windows sekaligus, lalu menerbitkan GitHub Release dengan tag `v${VERSION}`.
- **Rekomendasi eksplisit:** **Naikkan** `apkVersionCode` (`40` -> **`41`** untuk `v1.8.12`, lalu **`42`** untuk `v1.9.12`) di `version.json` **dan** `versionCode` + `versionName` di `android/app/build.gradle`. Alasannya, setiap rilis GitHub di CI selalu mengemas APK baru; menaikkan `versionCode` memastikan rilis GitHub segar dan APK baru tetap dapat diinstal/di-upgrade di atas versi sebelumnya tanpa konflik `versionCode` yang sama.
