# Laporan Investigasi: Multi-Profil Tak Terbatas & VPN (PC + Android)

Dokumen ini disusun berdasarkan inspeksi kode aktual di repositori NovaBrowser (versi `v1.6.2`). **Tidak ada kode yang diubah dalam investigasi ini.**

---

## 1. PC (C# WinForms): Profil Dinamis Tak Terbatas

### Kondisi Saat Ini
* **`src/ProfileManager.cs`**: Fondasi multi-profil dinamis sebenarnya sudah ada:
  * `ProfilesDirectory` menyimpan profil di `%LocalAppData%\NovaBrowser\profiles`.
  * `GetUserDataFolder()` otomatis membuat subdirektori sesuai `CurrentProfile`.
  * `ProfileManager.GetAvailableProfiles()` (baris 97–111) sudah membaca semua subdirektori di `ProfilesDirectory` secara dinamis.
* **`src/MainForm.cs`**: Bagian UI dan perpindahan profil masih *hardcoded*:
  * `BuildUI()` (baris 179): `cmbProfile.Items.AddRange(...)` hanya mengisi 4 item statis (`Default`, `Work`, `Pentest`, `Incognito`).
  * `SwitchProfile()` (baris 768–782): memetakan nama dengan `if (sel.Contains("Work")) ...` secara statis.
* **`src/BrowserTab.cs`**: `InitializeWebView()` (baris 55 & 68) sudah mengisolasi `CoreWebView2Environment` per `CurrentProfile + "_" + args` dengan `userDataFolder` masing-masing.
* **`src/BookmarkHistoryManager.cs`**: Sudah terisolasi per folder profil (`bookmarks.txt` dan `history.txt` di `CurrentProfileManager.GetUserDataFolder()`).

### Cara Implementasi Paling Bersih
1. **Validasi & Manajemen Profil di `ProfileManager.cs`**:
   * Pastikan `GetAvailableProfiles()` selalu memastikan folder `"Default"` ada dan mengurutkan daftar profil (dengan `"Default"` di urutan pertama).
   * Tambah metode statis `CreateProfile(string rawName)` untuk sanitasi nama (hapus karakter ilegal `Path.GetInvalidFileNameChars()`, tolak string kosong/duplikat) lalu membuat direktorinya di `ProfilesDirectory`.
   * *(Opsional)* Tambah `DeleteProfile(string name)` untuk menghapus profil selain `"Default"`.
2. **UI & Switcher Generik di `MainForm.cs`**:
   * Isi `cmbProfile` dari `ProfileManager.GetAvailableProfiles()` melalui helper `RefreshProfileComboBox(string activeProfile)`. Simpan nama profil asli (tanpa prefix `"Profil: "`, atau gunakan helper pembersih prefix agar tampilan tetap konsisten).
   * Tambahkan tombol kecil `+` (`btnAddProfile`) di sebelah `cmbProfile` pada `pnlTabs` untuk membuka dialog input nama profil baru (lebih bersih daripada menaruh item sentinel di dalam `ComboBox`).
   * Ubah `SwitchProfile()` menjadi generik: ambil nama profil langsung dari item terpilih, buat `CurrentProfileManager = new ProfileManager(profileName)`, muat ulang `BookmarkHistory`, panggil `UpdateOmniboxAutoComplete()` dan `UpdateMemoryStatus()`, lalu buka tab baru.

### File & Fungsi yang Disentuh (PC Profil)
* `src/ProfileManager.cs`: `GetAvailableProfiles()`, tambah `SanitizeProfileName()`, `CreateProfile()`.
* `src/MainForm.cs`: `BuildUI()` (inisialisasi `cmbProfile` dinamis + tombol `+`), `RebuildTabBar()` (ikut menyertakan tombol `+` di `pnlTabs`), `SwitchProfile()` (generik), tambah `ShowCreateProfileDialog()`.

---

## 2. Android (Java WebView): Multi-Profil Tak Terbatas

### Arsitektur WebView Saat Ini
* **`android/app/src/main/java/com/novalite/browser/MainActivity.java`**:
  * Menggunakan **multi-tab dengan banyak instance `WebView` dalam satu proses**: `List<TabModel> tabs` (baris 286), di mana `createNewTab()` membuat `new WebView(this)` (baris 400) dan menambahkannya ke `FrameLayout webViewContainer` (baris 441).
  * Belum ada konsep profil. Riwayat (`historyList`) disimpan global di `SharedPreferences` (`PREFS_NAME`, `KEY_HISTORY` di baris 311 & 341). Belum ada fitur bookmark.

### Batasan Teknis Android WebView
* `CookieManager.getInstance()` dan `WebStorage.getInstance()` di Android bersifat **singleton global per proses**.
* `WebView.setDataDirectorySuffix(String suffix)` hanya tersedia mulai **Android 9 (API 28)**, sedangkan `android/app/build.gradle` menetapkan `minSdk 21` (Android 5.0). Selain itu, `setDataDirectorySuffix()` **harus dipanggil sebelum `WebView` pertama dibuat di proses tersebut**—tidak bisa diganti di tengah jalan dalam proses yang sama.

### Opsi Realistis & Rekomendasi
1. **Opsi A — Single-Process + Isolasi `SharedPreferences` + Clear Cookie/Storage saat Ganti Profil**:
   * Setiap profil punya `SharedPreferences` sendiri (`novalite_profile_<id>`) untuk history, bookmark, dan daftar tab.
   * Saat beralih profil: tutup tab yang ada, panggil `CookieManager.getInstance().removeAllCookies(null)` dan `WebStorage.getInstance().deleteAllData()`, lalu muat tab profil baru.
   * **Kelemahan**: Sesi login/cookie tidak tersimpan terpisah antar-profil (reset setiap pindah profil).
2. **Opsi B — Multi-Proses / Restart Activity per Profil dengan `setDataDirectorySuffix` (API 28+)**:
   * Isolasi cookie, localStorage, IndexedDB, dan cache benar-benar terpisah per profil seperti browser desktop.
   * **Kelemahan**: Memerlukan arsitektur proses terpisah atau restart proses aplikasi saat ganti profil, dan pada Android 5.0–8.1 (API 21–27) tetap tidak didukung oleh API standar WebView.

**Rekomendasi yang Benar-Benar Bisa Diimplementasikan di Kode Ini:**
* Buat class `ProfileManager` (Java) dengan daftar profil tak terbatas disimpan di `SharedPreferences` (`profiles_list`, `active_profile_id`).
* **Pemisahan data aplikasi per profil**: Pisahkan `history` (dan bookmark bila ditambahkan) ke `SharedPreferences` per profil (`PREFS_PROFILE_<id>`).
* **Isolasi WebView**:
  * Pada **API 28+ (Android 9 ke atas)**: Panggil `WebView.setDataDirectorySuffix(activeProfileId)` di `MainActivity.onCreate()` *sebelum* `createNewTab()` dipanggil. Saat user memilih ganti profil, simpan `active_profile_id` lalu lakukan restart aplikasi/proses (`Process.killProcess` / `Intent` restart) agar proses baru memuat direktori data WebView profil tersebut. Ini memberikan **isolasi cookie & storage sejati** tanpa mengubah arsitektur multi-tab.
  * Pada **API 21–27** (fallback): Karena `setDataDirectorySuffix` belum ada, tampilkan informasi singkat dan lakukan clear `CookieManager` + `WebStorage` saat beralih profil.

---

## 3. VPN di PC (WinForms/C#)

### Perbedaan Proxy vs VPN
* **`src/PentestToolbar.cs`** saat ini hanya mengatur **proxy per-aplikasi** (`--proxy-server` pada WebView2 untuk Burp Suite `127.0.0.1:8080` dan Tor `socks5://127.0.0.1:9050`).
* Proxy hanya mengarahkan trafik HTTP/HTTPS/SOCKS dari engine WebView2. **VPN** bekerja di level sistem operasi (virtual network adapter TUN/TAP) sehingga mengenkapsulasi seluruh trafik jaringan, termasuk DNS dan protokol non-HTTP.

### Opsi Realistis & Rekomendasi Minimal yang Berfungsi
* Mengimplementasikan protokol VPN (WireGuard/OpenVPN) langsung dari nol di C# .NET Framework 4.0 tidak realistis (membutuhkan kernel driver TUN/Wintun dan implementasi kriptografi penuh).
* **Rekomendasi Minimal (Wrapper CLI Eksternal)**:
  * Buat `src/VpnManager.cs` yang mendukung file konfigurasi `.conf` (WireGuard) atau `.ovpn` (OpenVPN) yang dipilih/diimpor user (disimpan di `%LocalAppData%\NovaBrowser\vpn`).
  * Deteksi binary resmi jika terpasang di sistem (`C:\Program Files\WireGuard\wireguard.exe` atau `C:\Program Files\OpenVPN\bin\openvpn.exe`).
  * Jalankan koneksi lewat `Process.Start`:
    * WireGuard: `wireguard.exe /installtunnelservice "<path_conf>"` (disconnect: `/uninstalltunnelservice "<nama_tunnel>"`).
    * OpenVPN: `openvpn.exe --config "<path_ovpn>"` (disconnect: hentikan proses).
  * Tambahkan tombol **VPN (Connect/Disconnect + Pilih Config)** serta label status di `PentestToolbar.cs` (atau bar navigasi).
  * **Batasan jujur**: Memerlukan aplikasi WireGuard/OpenVPN terpasang di Windows dan hak Administrator (UAC) untuk membuat/menghapus interface tunnel jaringan.

---

## 4. VPN di Android

### Kondisi Saat Ini
* `android/app/src/main/AndroidManifest.xml` hanya mendeklarasikan izin `INTERNET` dan `ACCESS_NETWORK_STATE`.
* `android/app/build.gradle` sengaja tanpa dependensi eksternal agar ukuran APK tetap ~2 MB.

### Opsi Realistis & Rekomendasi Minimal yang Berfungsi
* **Membangun `android.net.VpnService` mandiri**: Tidak realistis untuk skala ini. `VpnService` Android hanya menyediakan *file descriptor* interface TUN lokal; aplikasi tetap harus mengimplementasikan packet routing + protokol enkripsi (atau mem-bundle native library seperti `libwg-go.so` / `ics-openvpn` via NDK), yang akan membuat ukuran APK membengkak jauh di atas 2 MB dan menambah kompleksitas build secara signifikan.
* **Rekomendasi Minimal (Deteksi Status OS + Intent ke Aplikasi VPN)**:
  1. Cek status VPN aktif di sistem menggunakan `ConnectivityManager` + `NetworkCapabilities.TRANSPORT_VPN` (API 23+, dengan fallback cek `NetworkInfo`/`TYPE_VPN` di API 21–22) untuk menampilkan indikator status **VPN: ON/OFF** di UI `MainActivity`.
  2. Tambahkan tombol **VPN** yang membuka aplikasi klien VPN jika terpasang (mis. WireGuard `com.wireguard.android` atau OpenVPN `net.openvpn.openvpn`), atau langsung membuka pengaturan VPN bawaan Android (`android.provider.Settings.ACTION_VPN_SETTINGS`) sebagai fallback.
* **Batasan jujur**: NovaBrowser Android tidak menjalankan tunnel VPN internal di dalam APK; koneksi VPN dikelola oleh OS atau aplikasi WireGuard/OpenVPN eksternal, lalu seluruh trafik `WebView` otomatis melewati tunnel tersebut.

---

## 5. Daftar File yang Akan Diubah/Ditambah & Risiko Build

### Daftar File (Implementasi Nantinya)
**PC (`src/` & root):**
* *Ubah*: `src/ProfileManager.cs` (validasi, `CreateProfile`, daftar profil dinamis)
* *Ubah*: `src/MainForm.cs` (`cmbProfile` dinamis, tombol `+` profil baru, `SwitchProfile` generik)
* *Ubah*: `src/PentestToolbar.cs` (tombol & status VPN Connect/Disconnect + pilih config)
* *Tambah*: `src/VpnManager.cs` (deteksi `wireguard.exe`/`openvpn.exe`, eksekusi tunnel & status)
* *Ubah*: `build.bat` (wajib mendaftarkan `src\VpnManager.cs` ke perintah `csc.exe`)

**Android (`android/app/`):**
* *Tambah*: `android/app/src/main/java/com/novalite/browser/ProfileManager.java` (manajemen profil tak terbatas & `SharedPreferences` per profil)
* *Tambah*: `android/app/src/main/java/com/novalite/browser/VpnHelper.java` (cek `TRANSPORT_VPN` & buka `ACTION_VPN_SETTINGS` / app VPN)
* *Ubah*: `android/app/src/main/java/com/novalite/browser/MainActivity.java` (UI switcher profil, integrasi `setDataDirectorySuffix` API 28+ / fallback clear cookie, tombol/status VPN)
* *Ubah*: `android/app/src/main/res/layout/activity_main.xml` (dan/atau dialog layout baru untuk pemilih profil)

### Risiko & Hal yang Perlu Dicek Saat Build
1. **PC (`build.bat`)**:
   * `build.bat` mengompilasi menggunakan `csc.exe` (.NET Framework 4.0 / C# 5) dengan daftar file eksplisit. Setiap file `.cs` baru **harus ditambahkan ke `build.bat`**, dan kode tidak boleh memakai sintaks C# 6+ (seperti string interpolation `$"..."` atau null-conditional `?.`).
   * Integrasi `wireguard.exe` / `openvpn.exe` membutuhkan elevasi UAC/Administrator saat runtime di Windows; jika NovaBrowser berjalan sebagai user biasa, pemanggilan tunnel service perlu `Verb = "runas"` atau ditangani dengan pesan error yang jelas.
2. **Android (Gradle)**:
   * `minSdk 21`, `compileSdk 34`, tanpa dependensi eksternal (`dependencies {}` kosong).
   * Pemanggilan `WebView.setDataDirectorySuffix()` wajib dibungkus `if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.P)` agar tidak crash di Android 5–8, dan harus dijalankan sebelum `new WebView(...)` pertama kali dibuat dalam proses.
   * Pengecekan `NetworkCapabilities.TRANSPORT_VPN` membutuhkan guard versi API (`Build.VERSION_CODES.M` / API 23) agar tetap kompatibel dengan `minSdk 21`.
