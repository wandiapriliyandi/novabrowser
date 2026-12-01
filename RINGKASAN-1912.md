# Ringkasan Implementasi v1.9.12 (Ekstensi Chrome WebView2 PC)

## Perubahan Utama
1. **`src/ExtensionManager.cs` (baru)**:
   - Registry per profil di `<userDataFolder>/extensions.json` (array JSON sederhana tanpa library eksternal).
   - `EnsureProfileExtensionsLoadedAsync`: memuat ulang ekstensi terdaftar saat profil/tab diinisialisasi dengan guard `HashSet` per proses + `try/catch` per ekstensi agar kegagalan ekstensi tidak mengganggu tab.
   - `InstallFromFolderAsync`: validasi `manifest.json` di root folder sumber, menyalin rekursif ke `<userDataFolder>/extensions/<nama>`, memanggil `Profile.AddBrowserExtensionAsync`, dan menyimpan ke `extensions.json`.
   - `SetEnabledAsync` & `RemoveAsync`: toggle aktif/nonaktif (`ext.EnableAsync`) dan hapus (`ext.RemoveAsync` + bersihkan registry & folder salinan).
   - `ExtensionManagerForm`: dialog WinForms tema gelap (`#0F172A`) dengan daftar ekstensi, tombol `+ Tambah dari Folder`, `Aktifkan/Nonaktifkan`, `Hapus`, dan `Tutup`.
2. **`src/BrowserTab.cs`**:
   - Mengaktifkan `envOptions.AreBrowserExtensionsEnabled = true` saat `CreateAsync` (termasuk pada fallback `CoreWebView2EnvironmentOptions` sebelum fallback `null`).
   - Menambahkan properti `Core` dan method `GetUserDataFolder()`.
   - Memanggil `ExtensionManager.EnsureProfileExtensionsLoadedAsync` setelah `EnsureCoreWebView2Async`.
3. **`src/MainForm.cs` & `build.bat`**:
   - Menambahkan tombol `🧩 Ext` (`btnExtensions`) di sebelah `btnSplit` pada nav bar dan `LayoutNavBar()`.
   - Menambahkan `src\ExtensionManager.cs` ke `build.bat`.
4. **Bump Versi `v1.9.12`**:
   - `MainForm.cs` (`APP_VERSION = "v1.9.12"`), `version.json` (`1.9.12`, `apkVersionCode: 42`), `android/app/build.gradle` (`versionCode 42`, `versionName "1.9.12"`), dan `README.md`.

## Penghalang Spesifik *Muse for Chrome* di WebView2
1. **Distribusi Chrome Web Store / `.crx`**: WebView2 tidak mendukung instalasi langsung dari Chrome Web Store maupun file `.crx`; ekstensi harus berupa folder unpacked dengan `manifest.json` di root.
2. **`chrome.sidePanel`**: Tidak tersedia di host WebView2.
3. **`chrome.nativeMessaging`**: WebView2 tidak otomatis membaca registrasi Native Messaging Host milik Google Chrome di Registry.
4. **`chrome.identity`**: Tidak didukung di WebView2 karena tidak ada integrasi akun login browser Google Chrome.
