# Ringkasan Implementasi NovaBrowser v1.7.0

Implementasi ini menambahkan dukungan **Multi-Profil Tak Terbatas** dan **Integrasi VPN** pada versi **PC (C# WinForms)** dan **Android (Java WebView)**, serta menaikkan versi aplikasi dari `v1.6.2` ke `v1.7.0`.

---

## 1. Daftar File yang Diubah & Ditambah

### PC (C# WinForms .NET 4.0 / C# 5)
* **Diubah**: `src/ProfileManager.cs` — Menambah `SanitizeProfileName()`, `CreateProfile()`, dan memperbarui `GetAvailableProfiles()` agar selalu memastikan `"Default"` ada dan mengurutkan daftar profil.
* **Diubah**: `src/MainForm.cs` — Mengisi `cmbProfile` secara dinamis dari `ProfileManager.GetAvailableProfiles()`, menambah tombol `+` (`btnAddProfile`) dan dialog `ShowCreateProfileDialog()`, mengubah `SwitchProfile()` menjadi generik, serta menaikkan `APP_VERSION` ke `"v1.7.0"`.
* **Ditambah**: `src/VpnManager.cs` — Deteksi `wireguard.exe` / `openvpn.exe`, impor config `.conf`/`.ovpn` ke `%LocalAppData%\NovaBrowser\vpn`, `Connect()` / `Disconnect()` via `Process.Start`, dan properti `Status`.
* **Diubah**: `src/PentestToolbar.cs` — Menambah tombol **Config VPN**, tombol **VPN: ON/OFF**, dan label status VPN.
* **Diubah**: `build.bat` — Mendaftarkan `src\VpnManager.cs` ke perintah kompilasi `csc.exe`.

### Android (Java WebView, minSdk 21)
* **Ditambah**: `android/app/src/main/java/com/novalite/browser/ProfileManager.java` — Manajemen daftar profil tak terbatas di `SharedPreferences` (`profiles_list`, `active_profile_id`), buat/hapus/ganti profil, serta nama prefs terpisah per profil (`novalite_profile_<id>`).
* **Ditambah**: `android/app/src/main/java/com/novalite/browser/VpnHelper.java` — Cek status VPN aktif OS (`ConnectivityManager` + `NetworkCapabilities.TRANSPORT_VPN` pada API 23+, fallback `TYPE_VPN` pada API 21–22) dan fungsi membuka aplikasi WireGuard/OpenVPN atau `Settings.ACTION_VPN_SETTINGS`.
* **Diubah**: `android/app/src/main/java/com/novalite/browser/MainActivity.java` — Memanggil `WebView.setDataDirectorySuffix(activeProfileId)` di `onCreate()` sebelum `WebView` pertama dibuat (API 28+), fallback clear `CookieManager` + `WebStorage` pada API 21–27, history per profil, dialog pemilih/pembuat profil, serta indikator & tombol VPN.
* **Diubah**: `android/app/src/main/res/layout/activity_main.xml` — Menambah tombol profil (`btnProfile`) dan tombol status VPN (`btnVpn`) di toolbar atas.
* **Diubah**: `android/app/build.gradle` — Menaikkan `versionName` menjadi `"1.7.0"`.

### Dokumentasi
* **Diubah**: `README.md` — Memperbarui referensi versi ke `v1.7.0`.
* **Ditambah**: `RINGKASAN-IMPLEMENTASI.md` — Dokumen ringkasan ini.

---

## 2. Cara Kerja Tiap Fitur

1. **PC — Profil Tak Terbatas**: `ProfileManager` membaca dan membuat subdirektori di `%LocalAppData%\NovaBrowser\profiles`. `MainForm` memuat daftar profil secara dinamis ke `cmbProfile`, menyediakan tombol `+` untuk membuat profil baru, dan langsung beralih ke folder data WebView2 + `BookmarkHistoryManager` profil tersebut.
2. **PC — VPN**: Pengguna memilih file `.conf` (WireGuard) atau `.ovpn` (OpenVPN) lewat tombol **Config VPN** di `PentestToolbar`. File disalin ke `%LocalAppData%\NovaBrowser\vpn`. Saat tombol **VPN** ditekan, `VpnManager` menjalankan `wireguard.exe /installtunnelservice` atau `openvpn.exe --config` dengan elevasi `runas`.
3. **Android — Multi-Profil**: Pada Android 9+ (API 28+), `MainActivity.onCreate()` memanggil `WebView.setDataDirectorySuffix(activeProfileId)` sebelum `WebView` pertama dibuat; mengganti profil akan menyimpan ID aktif dan me-restart proses aplikasi agar direktori data WebView terisolasi penuh. Pada Android 5–8 (API 21–27), pergantian profil membersihkan `CookieManager` dan `WebStorage`. Riwayat (`history`) dipisahkan per profil di `SharedPreferences`.
4. **Android — VPN**: `VpnHelper` mendeteksi apakah antarmuka VPN OS sedang aktif untuk memperbarui tombol indikator `VPN` / `VPN:ON`, dan mengetuk tombol tersebut akan membuka aplikasi WireGuard/OpenVPN (jika terpasang) atau pengaturan VPN Android.

---

## 3. Batasan Jujur VPN
* **PC**: NovaBrowser tidak mengimplementasikan protokol WireGuard/OpenVPN secara native. Fitur ini bergantung pada binary resmi `wireguard.exe` atau `openvpn.exe` yang sudah terpasang di Windows serta persetujuan hak Administrator (UAC) saat menghubungkan/memutus tunnel.
* **Android**: NovaBrowser Android tidak menjalankan `VpnService` atau tunnel VPN internal di dalam APK (agar tetap ringan tanpa native library NDK). Koneksi VPN dikelola oleh OS atau aplikasi WireGuard/OpenVPN eksternal, dan trafik `WebView` otomatis melewati tunnel tersebut.

---

## 4. Hal yang Belum Bisa Diuji di Linux
* **Build Windows (`build.bat` / `csc.exe`)**: Lingkungan saat ini adalah Linux sehingga kompilasi `NovaBrowser.exe` dan pengujian runtime WinForms/WebView2/WireGuard/OpenVPN di Windows belum dapat dijalankan.
* **Build APK Android (`./gradlew assembleRelease` / emulator)**: Build APK dan pengujian langsung di perangkat/emulator Android (API 21–27 vs API 28+) belum dijalankan di lingkungan ini.
