# ⚡ NovaBrowser `v1.10.15` (Desktop Installer & Android Edition)

> **Peramban Desktop Super Cepat, Ringan & Modern dengan Setup Installer 1-Klik (`NovaBrowserSetup.exe`), Berbasis Windows Native WebView2 (Chromium Core), dengan Dukungan Penuh Mode Developer, Alat Pentest/Keamanan, Simpan Sandi, Multi-Tab Android, URL Autocomplete di HP, dan Sistem Pembaruan Otomatis Cerdas.**

[![Version](https://img.shields.io/badge/version-1.10.15-blue.svg)](README.md)
[![Platform](https://img.shields.io/badge/platform-Windows%20%7C%20Android-green.svg)](README.md)
[![License](https://img.shields.io/badge/license-MIT-purple.svg)](README.md)

---

## 📝 Catatan Rilis (Changelog)

### Versi `v1.10.15` (Rilis Saat Ini)
- **Perbaikan Tombol ▶ Run Ekstensi di Profil Non-Asal (PC)**:
  - Jalur Run kini menyelesaikan folder ekstensi dari **registry GLOBAL** NovaBrowser: entri global berpath absolut dipakai langsung; entri yang hanya menyimpan nama folder diselesaikan terhadap folder `extensions` global di root data NovaBrowser. Folder daftar per profil aktif **tidak lagi** menentukan hasil.
  - Akar bug (foto Wandi, 2 Des 2026): di profil **"91"**, klik ▶ Run pada *Muse from Meta* selalu memunculkan pesan folder tidak dapat dipastikan — begitu juga di profil lain selain tempat ekstensi awal terpasang — padahal ekstensinya hanya terdaftar global.
  - `ResolveExtensionFolder` ditulis ulang: bukti terkuat = **ID resmi dari field `key` manifest** yang cocok dengan ID ekstensi (Muse from Meta = `jnakhhjmpmoohbjgfccbccfoifnmbdjd`), lalu nama manifest/`_locales`, lalu nama folder. Kandidat seri (salinan dobel lama) dipecahkan dengan mengutamakan folder ber-ID key cocok + punya halaman UI (`side_panel`/`popup`/`options`) dan bukan folder cadangan `.bak`; kandidat juga dipindai langsung dari folder `extensions` global sebagai jaring pengaman registry basi.
  - Pesan gagal hanya muncul bila folder global benar-benar tidak ada/rusak, dan kini **menyebut folder yang dicari** (folder `extensions` global + registry global).
  - Kesimpulan koneksi **tidak berubah**: native host `com.meta.muse.endo` tetap tidak ada di PC — perbaikan ini hanya membuat panel UI terbuka dari profil mana pun, bukan mengklaim Muse jadi terhubung.

### Versi `v1.10.14`
- **Ekstensi GLOBAL untuk Semua Profil (PC)**:
  - Daftar ekstensi menjadi **satu registry bersama** di root data NovaBrowser (`extensions.json` + folder `extensions` + `extensions-state.json` di `%LocalAppData%\NovaBrowser`, **di luar** folder `profiles`), dikelola dari panel **🧩 Ext** profil mana pun.
  - Pasang ekstensi dari profil mana pun -> langsung terdaftar & berjalan di **semua profil yang ada**; **profil baru** yang dibuat sesudahnya otomatis ikut memuat daftar global saat pertama start.
  - **Enable/disable & hapus** dari profil mana pun berlaku untuk semua profil (satu daftar, satu keadaan — keadaan enable tersimpan global dan diterapkan saat ekstensi dimuat di tiap profil).
  - **Migrasi otomatis**: ekstensi per profil lama (termasuk *Muse from Meta* di profil Default, folder `extensions\muse-from-meta`) digabungkan ke registry global **tanpa dobel**; file per profil lama ditinggal sebagai fallback baca-saja, tidak dihapus.
  - Side panel + tombol **▶ Run** (v1.10.12) tetap bekerja dari profil mana pun untuk ekstensi global.
  - Keadaan ekstensi per `WebView2` environment tetap dimuat per profil seperti biasa (`AddBrowserExtension` dipanggil untuk tiap environment profil dengan folder yang sama) — sesi/data ekstensi per profil tetap terpisah; yang global adalah daftar & pemasangannya.

### Versi `v1.10.12`
- **Side Panel & Tombol `▶ Run` Ekstensi (PC)**:
  - Side Panel di sisi kanan jendela (lebar awal 360px, dapat digeser dengan splitter, tombol **◨ Panel** di bar navigasi).
  - `WebView2` side panel memakai `CoreWebView2Environment` profil aktif dan otomatis mengikuti pergantian profil/tab/slot split tanpa mengganggu Split View.
  - Tombol **▶ Run** di panel Ekstensi (**🧩 Ext**) membuka halaman UI ekstensi (`side_panel` > `action.default_popup` > `browser_action.default_popup` > `options_ui.page` > `options_page`) di side panel, atau menampilkan pesan jelas di panel bila ekstensi tidak memiliki halaman UI.
  - **Diagnosis "Connecting to Muse…" (CDP, 2 Des 2026)**: halaman panel Muse terbukti termuat dalam konteks ekstensi (chrome.runtime.id cocok, service worker terdaftar), tetapi iframe `https://muse.ai/?surface=chrome_side_panel` diblokir browser — `ERR_BLOCKED_BY_RESPONSE` karena CSP `frame-ancestors 'self'` dari muse.ai — sehingga pesan `panel.ready` tidak pernah tiba. Side panel kini menyajikan ulang dokumen `muse.ai`/`auth.muse.ai` dari sisi host dengan HANYA arahan `frame-ancestors` yang dibuang (sisa CSP & header lain utuh, khusus WebView side panel); di harness PC, dokumen iframe sesudah itu termuat penuh (200, ±82 KB, JS jalan). Sesudah gerbang ini, status koneksi bergantung pada login muse.ai di profil tersebut dan pada native messaging host `com.meta.muse.endo` (terbukti tidak terpasang di PC — `connectNative` berakhir "Specified native messaging host not found") yang tidak disediakan WebView2.
  - **Batas Kejujuran**: Side panel ini adalah wadah tampilan `WebView2`, **bukan** implementasi `chrome.sidePanel` API. Ekstensi yang bergantung pada `chrome.sidePanel` / `nativeMessaging` / `identity` (misalnya *Muse from Meta*) mungkin tetap berhenti di status koneksi; hal tersebut hanya dapat terbukti atau terbantah lewat uji klik **▶ Run** langsung di PC.

### Versi `v1.9.12`
- **Ekstensi Chrome (PC / WebView2)**: Panel **🧩 Ext** per profil untuk menambah ekstensi dari folder unpacked (`manifest.json` di root), melihat daftar, mengaktifkan/menonaktifkan, dan menghapus ekstensi secara persisten per profil.
  - **Batasan**: Instal langsung dari Chrome Web Store dan file `.crx` tidak didukung (harus diunduh/ekstrak ke folder unpacked terlebih dahulu). Ekstensi yang membutuhkan API khusus Chrome (`chrome.sidePanel`, `chrome.nativeMessaging`, `chrome.identity` — misalnya *Muse for Chrome*) dapat gagal di WebView2. Android tidak mendukung ekstensi.

### Versi `v1.8.12`
- **Split View 50/50 Konsisten (PC)**: Pembagian panel Split View (2, 3, dan 4 panel) kini selalu terkunci tepat 50/50 pada lebar/tinggi masing-masing container, otomatis menyesuaikan saat jendela di-resize, dan kembali ke 50% jika splitter digeser.

### Versi `v1.8.11`
- **Split View (PC)**: Tampilkan maksimal 4 tab bersamaan dalam 1 jendela, boleh beda profil (sesi tiap panel terisolasi per profil tab-nya).
- **Pilihan Layout**: 2 panel kanan-kiri (`[1|2]`), 3 panel (1 kiri penuh + 2 kanan atas-bawah `[1 | 2/3]`), dan 4 panel grid 2x2 (`[1|2 ; 3|4]`).
- **Navigasi & Sinkronisasi**: Tombol `Split` di bar navigasi untuk memilih jumlah panel; klik panel kosong untuk memilih tab atau membuat tab baru; panel terakhir diklik menjadi panel aktif (address bar, judul jendela, dan status mengikuti); keluar mode split mengembalikan semua tab ke tampilan tunggal tanpa menutup tab apa pun.

### Versi `v1.7.11`
- **Perbaikan Popup "Sign in with Google" Blank**:
  - Handler `NewWindowRequested` kini menggunakan `e.GetDeferral()`, membuat tab popup WebView2 (`isPopup: true`) dengan `CoreWebView2Environment` profil yang sama, dan mengisi `e.NewWindow` sehingga hubungan `window.opener` / `postMessage` terjaga dan navigasi popup tidak ditimpa homepage.
  - Tab popup menutup otomatis saat `window.close()` (`WindowCloseRequested`) dipanggil oleh halaman OAuth.

### Versi `v1.7.10`
- **Perbaikan Bar Tab PC (Tanpa Scrollbar Horizontal & Lebar Dinamis)**:
  - Scrollbar horizontal dan scroll roda mouse di bar tab dihilangkan (`AutoScroll = false`).
  - Lebar tab kini dinamis menyesuaikan jumlah tab (maks `200px`, min `60px`) dengan judul terpotong rapi menggunakan ellipsis (`AutoEllipsis = true`), dan drag tab untuk mengatur urutan tetap dipertahankan.

### Versi `v1.7.9`
* **Rename & Hapus Profil (PC & Android)**: kini pengguna dapat mengganti nama profil dan menghapus profil non-aktif di PC maupun Android, dengan warna profil tetap stabil setelah rename (`profile.meta` di PC, berbasis `id` di Android).

### Versi `v1.7.8`
* **Perbaikan Tab Popup PC**: tab baru yang dibuka melalui `window.open` / `target="_blank"` kini mewarisi profil tab induknya (sesi login & cookie sama), bukan profil yang sedang terpilih.

### Versi `v1.7.7`
* **Scroll & Seret Tab PC**: baris tab kini bisa digeser horizontal dengan roda mouse di area tab (tanpa menyeret scrollbar), dan tab bisa diseret (drag) untuk mengatur urutan/letaknya mengikuti indeks panel.

### Versi `v1.7.6`
* **Perbaikan Tampilan Tab PC**: garis warna profil (accent strip) di tepi kiri tab tidak lagi menimpa huruf pertama judul tab — label judul kini diposisikan eksplisit setelah garis warna (x=16 untuk profil berwarna, x=8 untuk Default) dan lebarnya disesuaikan agar tidak menabrak tombol tutup ✕.

### Versi `v1.7.5`
* **Perbaikan Build Android (CI)**:
  - Menambahkan import yang hilang (`android.widget.EditText`, `android.webkit.CookieManager`, `android.webkit.WebStorage`) di `MainActivity.java`.
  - Menggabungkan duplikasi method `onResume()` di `MainActivity.java` menjadi satu method yang menjalankan `updateVpnIndicator()` dan `WebView.onResume()` / `resumeTimers()`.

### Versi `v1.7.1`
* **Penyelesaian Masalah Pemasangan Sekali Jalan di PC Windows**:
  - Mengeliminasi dobel event handler pada tombol `btnInstall` yang sebelumnya menyebabkan installer menjalankan ulang proses instalasi dan membunuh proses browser yang baru dibuka.
  - Sekarang pemasangan 100% sekali jalan: klik *Pasang Sekarang* -> berkas diekstrak -> klik *Selesai (Buka Browser)* langsung membuka browser dan installer keluar dengan bersih.
* **Pencegahan Browser Tertutup Sendiri (Anti-Silent Crash)**:
  - Menyalin file `WebView2Loader.dll` native loader langsung ke samping `NovaBrowser.exe` dan menyalin subfolder `runtimes/`.
  - Mendaftarkan folder `lib/` ke Windows native search path dengan `SetDllDirectory` saat startup.
  - Memperbaiki event handler `ProcessFailed` pada `BrowserTab.cs` agar tidak memicu reload fatal saat browser process telah keluar.

### Versi `v1.6.1`
* **Perbaikan Koneksi Server Pembaruan di Windows PC (Fix SSL/TLS Handshake Error)**:
  - Mengatasi masalah pesan *"Tidak dapat terhubung ke server pembaruan"* saat mengklik tombol update di PC.
  - **Dukungan Wajib TLS 1.2 / TLS 1.3**: Mengaktifkan `ServicePointManager.SecurityProtocol` protokol keamanan modern secara eksplisit sehingga koneksi HTTPS ke GitHub Releases API (`api.github.com`) dan raw GitHub berhasil 100% tanpa ditolak server.
  - **Pesan Diagnostik Jelas**: Menampilkan rincian penyebab error jika terjadi gangguan jaringan atau pembatasan kuota API.

### Versi `v1.6.0`
* **Sistem Catatan Rilis Dinamis di HP Android**:
  - Mengatasi masalah catatan rilis yang statis / "itu-itu saja" saat notifikasi update muncul di HP.
  - **Sinkronisasi Langsung ke `version.json`**: Dialog update di HP kini membaca changelog terbaru yang spesifik dan akurat langsung dari sumber rilis tanpa terhambat batas kuota (*rate-limit*) GitHub API.
  - **Pembersihan Konten Otomatis (`cleanChangelog`)**: Menyaring dan memotong teks template desktop yang tidak relevan sehingga pengguna HP hanya membaca apa yang benar-benar baru di versi tersebut.
  - **Otomasi Rilis GitHub CI Dinamis**: Memperbarui workflow GitHub Actions agar body rilis GitHub Releases otomatis mengambil catatan rilis versi terkait secara dinamis.

### Versi `v1.5.9`
* **Omnibox URL Autocomplete Cerdas di HP Android**:
  - Menggantikan kolom input biasa dengan `AutoCompleteTextView` bertema gelap modern (`#1E293B`).
  - **Saran Riwayat Kunjungan Otomatis**: Secara otomatis mengingat dan menyarankan URL website yang pernah dikunjungi pengguna dengan prioritas teratas.
  - **Katalog Domain Populer & Localhost**: Menyarankan langsung situs top dunia (Google, YouTube, GitHub, Wikipedia, ChatGPT, dll) serta alamat pengembangan lokal (`localhost:80`, `localhost:3000`, `localhost:5173`, `localhost:8080`, `localhost:8000`, `127.0.0.1`).
  - **Live Google Search Suggestion**: Menampilkan rekomendasi kata kunci pencarian Google secara instan saat mengetik.
  - **Navigasi 1-Ketukan Cepat**: Mengetuk saran langsung memuat halaman, menutup keyboard virtual, dan menyembunyikan dropdown secara mulus.

### Versi `v1.5.8`
* **Safe-Extract Installer (Anti File Lock Error)**: Menambahkan mekanisme retry cerdas dan fallback *move to `.old`* pada installer setup Windows jika file lama sedang terkunci oleh proses yang berjalan, memastikan proses install 100% selalu berhasil.
* **Dual-Engine Desktop Shortcut Creator**: Menyediakan fallback ganda otomatis (WScript.Shell COM + PowerShell) untuk pembuatan pintasan di Desktop.

### Versi `v1.5.7`
* **Tombol Cek Pembaruan Cepat di Toolbar Atas (`📥 Update`)**: Menambahkan tombol update resmi di navigasi atas Windows desktop agar pengguna dapat mengecek dan memasang pembaruan instan dalam 1 kali klik.
* **Auto-Update Fleksibel Windows**: Sistem update kini otomatis mengenali paket `NovaBrowserSetup.exe` (langsung mengeksekusi installer baru) maupun `NovaBrowser.exe` (in-place background replace).

### Versi `v1.5.6`
* **Desain Omnibox Minimalis & Bersih**: Menghilangkan badge teks protokol/dokumen di samping URL sehingga kolom alamat menjadi lebih lebar, lega, dan rapi persis seperti peramban modern.

### Versi `v1.5.5`
* **Pencegahan Installer Auto-Close**: Installer Windows tidak lagi menutup dirinya sendiri secara otomatis saat instalasi selesai; melainkan menunggu klik tombol *"Selesai (Buka Browser)"* dari pengguna.
* **Pemulihan Otomatis Subproses WebView2 (`ProcessFailed`)**: Tab browser kini menangani event kegagalan proses native secara mandiri sehingga browser tidak crash.
* **Stabilitas Chromium & WebView Android**: Menghapus flag eksperimental yang memicu abort proses dan mengamankan pemuatan homepage lokal di Android.

### Versi `v1.5.4`
* **Penyelesaian Crash Izin Profil di Windows**: Memindahkan penyimpanan profil pengguna ke `%LocalAppData%\NovaBrowser\profiles` yang terisolasi dan memiliki izin write penuh, mencegah silent crash saat membuka aplikasi.
* **Sertifikat APK Permanen (Bebas Bentrok Paket)**: Menanamkan kembali sertifikat penandatanganan rilis resmi tetap (`novabrowser.jks`) sehingga pembaruan APK di HP Android tidak akan pernah bentrok lagi.
* **Setup Installer Windows Cerdas**: Memperbaiki `WorkingDirectory` dan penanganan proses berjalan pada `NovaBrowserSetup.exe`.

### Versi `v1.5.3`
* **Perbaikan Kompilasi Build CI Android**: Memperbaiki `cannot find symbol: class TextView` pada `MainActivity.java` dengan menambahkan import `android.widget.TextView` yang hilang.

### Versi `v1.5.2`
* **Kestabilan Penuh Kompilasi CI**: Memulihkan konfigurasi build Android murni yang terbukti 100% sukses di runner Ubuntu GitHub Actions dan mempublikasikan file **`NovaBrowser-Setup-v1.5.3-Windows`** serta **`NovaBrowser-v1.5.3-Android-APK`** langsung ke tab Artifacts.

### Versi `v1.5.0`
* **Pemasangan Mudah dengan Setup Installer Resmi Windows (`NovaBrowserSetup.exe`)**:
  - Menyediakan file instalasi mandiri ringkas (~500 KB) yang secara otomatis memasang browser ke komputer pengguna dengan aman.
  - **Pintasan Otomatis**: Otomatis membuat pintasan resmi di Desktop dan Start Menu Windows lengkap dengan ikon resolusi tinggi.
  - **Uninstaller Terintegrasi**: Terdaftar rapi di Windows *Settings / Apps & Features* sehingga dapat dihapus dengan bersih kapan saja.
  - **Tidak Ada Lagi Masalah Berkas Terpisah**: Mengeliminasi kebutuhan penyalinan folder `lib/` manual dan mencegah error berkas hilang.
* **Pembaruan Rilis GitHub**: File rilis utama desktop kini menggunakan **`NovaBrowserSetup.exe`**.

### Versi `v1.4.1`
* **Desain Kartu Multi-Tab Modern di HP**:
  - Tampilan pengalih tab kini berbentuk **Kartu Interaktif (Tab Cards)** yang bersih dan jelas dengan nomor urut, judul halaman tebal, dan alamat domain.
  - **Badge Indikator "AKTIF"**: Menandai tab yang sedang aktif dengan warna hijau terang.
  - **1-Sentuhan Langsung Pindah Tab**: Menyentuh kartu tab langsung mengalihkan halaman seketika tanpa popup konfirmasi.
  - **Tombol Hapus Cepat (`✕`)**: Tombol silang merah pada setiap kartu untuk langsung menutup tab tanpa langkah tambahan.

### Versi `v1.4.0`
* **Dukungan Multi-Tab Lengkap di Android**:
  - **Tombol Tambah Tab Cepat (`+`)**: Buka tab baru instan dalam 1 kali sentuh di toolbar atas HP.
  - **Penghitung & Pengalih Tab (`[ 1 ]`)**: Menampilkan jumlah tab yang aktif dan membuka menu pengalih tab (*Tab Switcher*) untuk berpindah atau menutup tab tertentu.
  - **Otomatis Tab Baru untuk Pop-Up**: Tautan website dengan `target="_blank"` atau jendela baru otomatis membuka tab mandiri tanpa menutup halaman sebelumnya.
  - **Navigasi Cerdas Tombol Kembali**: Menutup tab aktif saat tombol Back ditekan jika halaman sudah di riwayat awal.

### Versi `v1.3.2`
* **Pencegahan Force-Close & Resolusi Assembly Otomatis**: Menambahkan `AssemblyResolve` otomatis dan pre-flight check pada startup Windows sehingga aplikasi tidak akan lagi force-close diam-diam jika pengguna memindahkan file executable ke direktori baru tanpa menyertakan folder `lib/`.
* **Paket Rilis Lengkap Windows ZIP**: Menyediakan file paket `NovaBrowser-Windows-Portable-v1.3.2.zip` pada GitHub Releases yang langsung berisi seluruh dependensi (`NovaBrowser.exe`, `lib/`, `config`, dan ikon) sehingga siap pakai tanpa konfigurasi manual.

### Versi `v1.3.1`
* **Sertifikat Penandatanganan APK Tetap (Stable Keystore Signing)**: Menyematkan keystore sertifikat resmi permanen (`novabrowser.jks`) sehingga setiap pembaruan APK di HP Android ditandatangani dengan tanda tangan kriptografi yang identik. Tidak ada lagi error *"Aplikasi tidak terpasang karena paket bentrok dengan yang sudah ada"*, dan aplikasi bisa langsung ditimpa (*in-place update*) tanpa kehilangan data.

### Versi `v1.3.0`
* **Integrasi GitHub Releases Resmi (Auto-Updater)**: Sistem update otomatis (baik pada Windows Desktop maupun Android) kini langsung terhubung ke **GitHub Releases API** (`releases/latest`).
  - Pembaruan binary Windows (`NovaBrowser.exe`) dan Android (`NovaBrowser-v1.3.0.apk`) diunduh langsung dari server CDN resmi GitHub Release berkecepatan tinggi.
  - Memiliki fitur *Dual-Fallback*: Jika API GitHub mencapai batas kuota request, aplikasi otomatis beralih ke `version.json` raw repository sehingga pembaruan tidak akan pernah gagal.
* **Otomatisasi Rilis GitHub via Actions**: Setiap kali ada pembaruan kode di branch `main`, GitHub Actions secara otomatis mempublikasikan GitHub Release baru lengkap dengan lampiran file binary Windows dan APK Android siap pakai.

### Versi `v1.2.5`
* **Perbaikan Kompilasi APK CI GitHub**: Memperbaiki proses build CI pada runner Ubuntu GitHub Actions untuk menghasilkan file versi resmi `NovaBrowser-v1.3.0.apk`.

### Versi `v1.2.4`
* **Pembaruan APK Otomatis di HP (In-App APK Updater)**: Menambahkan pendeteksian otomatis pembaruan APK saat aplikasi dibuka di Android dan tombol manual `[📥]` di toolbar untuk memeriksa rilis APK baru serta mengunduh file versi terbaru langsung dari HP.
* **Tampilan Bersih di HP (Hapus Mode Dev)**: Menghapus toolbar developer dan floating console di HP Android agar peramban menjadi sangat bersih, ringan, dan nyaman untuk pengguna mobile.
* **Tombol Cepat Hapus URL di HP (`✕`)**: Menambahkan tombol `✕` instan di samping kolom URL HP untuk menghapus alamat dalam 1 kali sentuhan.

### Versi `v1.2.3`
* **Pembeda File Unduhan Versi Baru vs Lama**: File download APK Android otomatis diberi nama versi rilis lengkap (`NovaBrowser-v1.2.4.apk`) dan artifact GitHub Actions `NovaBrowser-v1.2.4-APK` agar pengguna dapat membedakan file terupdate dengan mudah.
* **Nama Aplikasi Tetap Bersih**: Nama aplikasi saat terpasang di perangkat Android tetap bersih sebagai **NovaBrowser**.

### Versi `v1.2.1`
* **Fitur Tombol Cepat Hapus URL (Clear Omnibox '✕')**: Saat form URL diklik atau terdapat teks, muncul tombol `✕` di ujung kanan kolom alamat untuk menghapus URL seketika dengan 1 klik tanpa perlu menekan tombol delete atau backspace.
* **Auto-Focus & Smart Visibility**: Tombol `✕` otomatis muncul saat ada teks URL dan otomatis sembunyi saat URL kosong, serta kursor langsung siap mengetik setelah diklik.

### Versi `v1.2.0`
* **Fitur Utama: Sistem Update Otomatis (In-App Auto-Updater)**: Browser dapat mendeteksi versi terbaru secara senyap saat startup dan memperbarui file executable portabel dalam 1 klik langsung dari dalam aplikasi tanpa perlu repot membuka GitHub atau download ulang manual.
* **Tombol Cek Pembaruan Manual**: Tersedia tombol `[🔄 Cek Update]` di bilah status bawah untuk memeriksa rilis baru kapan saja.

### Versi `v1.1.2`
* **Optimasi Efisiensi Baterai (Android Lifecycle)**: Menambahkan `pauseTimers()` dan `onPause()` otomatis saat layar mati atau aplikasi di-minimize untuk membekukan proses JS latar belakang (0% CPU background).
* **Update Versi SemVer**: Otomatis dinaikkan ke `v1.1.2` sesuai skill lokal `.agents/skills/app-versioning/`.

### Versi `v1.1.1`
* **Perbaikan Build Android CI**: Memperbaiki workflow GitHub Actions untuk build APK menggunakan Android SDK bawaan runner Ubuntu dan `gradle/actions/setup-gradle@v4` yang stabil.

### Versi `v1.1.0`
* **Skill Portabel Melekat**: Menyertakan `.agents/skills/app-versioning/` agar tata kelola versi tetap permanen saat proyek di-clone/pindah ke komputer lain.
* **Fitur Pasang Halaman Web (Install Page / PWA)**: Tombol `[📦 Install]` untuk memasang website apapun ke Desktop sebagai aplikasi mandiri.
* **Omnibox Autocomplete**: Saran otomatis instan dari riwayat penjelajahan, bookmark, dan port developer (`localhost:3000`, `vite:5173`, dll).
* **Bookmark & History Manager**: Pengelola bookmark dan riwayat penjelajahan portabel (`Ctrl+D`, `Ctrl+H`).
* **Mode Layar Penuh**: Otomatis maximized saat dibuka dan toggle Full Screen Kiosk via `F11`.
* **Desain Ikon Baru**: Ikon neon orbital futuristik tertanam langsung di executable `.exe` dan shortcut desktop.
* **Stabilitas Tinggi**: Menghilangkan siklus restart GPU watchdog saat startup awal dengan shared singleton environment.
* **Dukungan Android APK**: Proyek native Android lengkap dan otomatisasi build APK via GitHub Actions.

---

## 🚀 Keunggulan Utama

* **Ultra Ringan & Cepat**: Konsumsi RAM idle hanya **~39 MB** (jauh lebih irit dan responsif daripada browser berbasis Electron).
* **Pemasangan Mudah (1-Klik Installer)**: Cukup unduh `NovaBrowserSetup.exe` (~500 KB), klik sekali, dan aplikasi langsung siap digunakan lengkap dengan shortcut Desktop dan Start Menu.
* **Engine Chromium Modern**: Menggunakan Microsoft Edge WebView2 Evergreen bawaan Windows 10 & 11 yang selalu terupdate, aman, dan mendukung akselerasi GPU.
* **Simpan Sandi Otomatis (Password Manager & Autofill)**: Menyimpan sandi login secara aman dan mengisi otomatis (autofill).
* **Multi-Profil Cerdas**: Semua riwayat, cookies, sesi login, dan sandi tersimpan rapi dan terisolasi.
* **Pasang Halaman Web sebagai Aplikasi (Install Page / PWA)**: Pasang website apapun (misal YouTube, WhatsApp Web, ChatGPT, atau Dashboard Localhost) langsung ke Desktop Windows sebagai aplikasi mandiri (*standalone web app window*).

---

## 🛠️ Fitur Mode Developer (Dev Mode)

1. **Chromium DevTools Lengkap (`F12` / Inspect Element)**:
   * Tekan tombol `F12` atau klik kanan halaman lalu pilih **Inspect / Periksa Elemen**.
   * Panel lengkap: Elements (HTML/CSS live editor), Console JS, Network Waterfall & HTTP Header Inspector, Sources Debugger, Application Storage (Cookies, LocalStorage, IndexedDB), Memory & Performance Profiler, dan Lighthouse Audit.
2. **Quick JS Console Runner**:
   * Jalankan ekspresi JavaScript langsung dari toolbar ke halaman aktif tanpa harus membuka jendela DevTools besar.
3. **Responsive Viewport Simulator**:
   * Uji tampilan responsif web dalam 1 klik:
     * Mobile: iPhone 14/15 (393 x 852)
     * Mobile: Android Pixel (412 x 915)
     * Tablet: iPad Mini/Air (768 x 1024)
     * Laptop: HD (1366 x 768)
     * Desktop: Full HD (1920 x 1080)
   * Tombol **Putar / Rotate** untuk simulasi orientasi Landscape vs Portrait.
4. **User-Agent Switcher**:
   * Ganti identitas peramban: Desktop Chrome, iPhone Safari iOS, Android Chrome, Googlebot Crawler.
5. **One-Click Cache & Storage Controller**:
   * **Hard Reload** (`Ctrl+Shift+R`): Muat ulang halaman dengan mengabaikan cache.
   * **Hapus Cookies**: Hapus semua cookie sesi domain aktif.
   * **Hapus Storage**: Bersihkan LocalStorage dan SessionStorage dalam 1 klik.
   * **View Source**: Buka kode sumber mentah HTML halaman aktif.

---

## 🛡️ Fitur Security & Ethical Hacking (Pentest Mode)

Klik tombol **`[🛡️ Pentest]`** di bar navigasi untuk mengaktifkan:
1. **1-Klik Burp Suite / OWASP ZAP Proxy**:
   * Mengarahkan koneksi browser langsung ke proxy lokal `127.0.0.1:8080` hanya untuk browser ini saja, tanpa mengubah pengaturan proxy sistem Windows.
2. **Tor / SOCKS5 Proxy Mode**:
   * Mengarahkan lalu lintas ke port Tor `127.0.0.1:9050` untuk pengujian anonimitas.
3. **Bypass CORS / Web Security Toggle**:
   * Opsi untuk menonaktifkan Same-Origin Policy dan CSP saat menguji integrasi REST API lintas domain.
4. **Security & Pentest Toolkit Pop-up**:
   * **Encoder / Decoder**: URL, Base64, Hex, HTML Entities, Hash MD5/SHA256, dan JWT Token Decoder (Header & Payload Claims).
   * **Vulnerability Payload Cheat Sheet**: Daftar payload pengujian untuk XSS, SQL Injection, Path Traversal / LFI, SSTI, dan Open Redirect dengan tombol salin cepat.
   * **Security Headers Inspector**: Analisis instan keamanan header website (`CSP`, `HSTS`, `X-Frame-Options`, `X-Content-Type-Options`, dll).

---

## ⌨️ Pintasan Keyboard (Shortcuts)

| Pintasan | Fungsi |
| :--- | :--- |
| **`F12`** | Buka Chromium DevTools (Inspect, Console, Network) |
| **`F11`** | Mode Layar Penuh (Toggle Full Screen) |
| **`Ctrl + T`** | Buka Tab Baru |
| **`Ctrl + W`** | Tutup Tab Aktif |
| **`Ctrl + D`** | Tambahkan Halaman Aktif ke Bookmark |
| **`Ctrl + H`** | Buka Jendela Riwayat Penjelajahan (History) & Bookmark |
| **`Ctrl + R`** atau **`F5`** | Muat Ulang Halaman (Reload) |
| **`Ctrl + Shift + R`** | Muat Ulang Keras / Bypass Cache (Hard Reload) |
| **`Ctrl + L`** atau **`Alt + D`** | Fokus ke Address Bar / Omnibox |
| **`Alt + Left`** | Kembali ke Halaman Sebelumnya (Back) |
| **`Alt + Right`** | Maju ke Halaman Berikutnya (Forward) |
| **`Alt + Home`** | Buka Beranda Pengembang (Developer Homepage) |

---

## 📁 Struktur Folder Aplikasi

```
c:\xampp\htdocs\browser\
├── NovaBrowser.exe                    <-- File eksekusi utama (Klik 2x untuk membuka)
├── NovaBrowser.exe.config             <-- Konfigurasi runtime portabel (.NET 4.8)
├── build.bat                          <-- Skrip build / compile otomatis menggunakan csc.exe
├── run.bat                            <-- Skrip peluncur cepat
├── homepage.html                      <-- Beranda dark mode offline
├── README.md                          <-- Dokumentasi lengkap ini
├── profiles/                          <-- Data profil portabel (Cookies, Sandi, Riwayat)
│   ├── Default/                       <-- Profil Utama
│   ├── Work/                          <-- Profil Kerja
│   └── Pentest/                       <-- Profil Keamanan
├── lib/                               <-- Assembly Microsoft Edge WebView2
│   ├── Microsoft.Web.WebView2.WinForms.dll
│   ├── Microsoft.Web.WebView2.Core.dll
│   └── runtimes/ (win-x64 & win-x86)
└── src/                               <-- Kode sumber C# terstruktur
    ├── Program.cs
    ├── MainForm.cs
    ├── BrowserTab.cs
    ├── DevToolbar.cs
    ├── PentestToolbar.cs
    ├── SecurityToolsForm.cs
    ├── ProfileManager.cs
    ├── OmniboxHelper.cs
    └── Homepage.cs
```

---

## 🔨 Cara Membangun Ulang (Recompile)

Jika Anda memodifikasi kode sumber di folder `src/`, cukup jalankan:
```cmd
build.bat
```
Skrip ini otomatis memanggil compiler C# bawaan Windows (`csc.exe`) tanpa perlu menginstal Visual Studio atau SDK tambahan.

