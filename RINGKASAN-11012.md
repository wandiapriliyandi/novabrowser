# Ringkasan Implementasi NovaBrowser v1.10.12

## Perubahan yang Dilakukan
1. **`src/BrowserTab.cs`**:
   - Menambahkan field `activeEnvironment` dan properti publik `Environment` untuk mengekspos `CoreWebView2Environment` yang dipakai tab aktif agar `WebView2` side panel dapat berbagi environment profil yang sama.
2. **`src/ExtensionManager.cs`**:
   - Menambahkan scanner/parser `manifest.json` tanpa library eksternal (`ExtractTopLevelObjectBlock`, `ExtractStringProperty`) yang melewati literal string saat menghitung kedalaman `{}`.
   - Menambahkan `GetExtensionUiPath` (prioritas: `side_panel.default_path` > `action.default_popup` > `browser_action.default_popup` > `options_ui.page` > `options_page`) dan `ResolveExtensionFolder` (pencocokan nama mentah, resolusi `__MSG_...__` via `_locales`, nama folder, serta fallback tunggal).
   - Menambahkan tombol **▶ Run** di `ExtensionManagerForm` dengan callback `onRunExtension(title, url, errorMessage)`.
3. **`src/MainForm.cs`**:
   - Menambahkan Side Panel di sisi kanan jendela (`pnlSidePanel` lebar awal 360px, `splitterSidePanel`, header + tombol tutup `✕`, `lblSidePanelMessage`, dan `sidePanelWebView`) di luar `pnlBrowserHost` sehingga tidak mengganggu Split View.
   - Menambahkan tombol **◨ Panel** di bar navigasi (`LayoutNavBar`), `EnsureSidePanelWebViewAsync()`, `RunExtensionInSidePanelAsync()`, serta sinkronisasi profil pada `SwitchProfile()`, `SwitchToTab()`, dan `SetActiveSplitSlot()`.
4. **Bump Versi `v1.10.12`**:
   - `MainForm.APP_VERSION = "v1.10.12"`, `version.json` (`version: "1.10.12"`, `apkVersionCode: 43`), `android/app/build.gradle` (`versionCode 43`, `versionName "1.10.12"`), dan `README.md`.

## Diagnosis "Connecting to Muse..." (CDP di PC, 2 Des 2026)
- Panel ekstensi termuat dalam konteks ekstensi yang benar: `chrome.runtime.id` = id ekstensi, `chrome.runtime.connect` tersedia, target service worker `background.js` terdaftar di `Target.getTargets`.
- Akar masalah terbukti: iframe `https://muse.ai/?surface=chrome_side_panel` gagal dengan `Network.loadingFailed net::ERR_BLOCKED_BY_RESPONSE` dan Log security "Framing 'https://muse.ai/' violates ... frame-ancestors 'self'" — iframe tidak pernah termuat, jadi pesan `panel.ready` tidak pernah sampai dan panel berhenti di "Connecting to Muse..." lalu "taking a while".
- Server muse.ai mengirim `frame-ancestors 'self'` untuk semua varian Referer (diuji dari PC: id resmi Chrome Web Store, id unpacked, tanpa Referer) — bukan masalah id ekstensi.
- Perbaikan sisi Nova (bagian ini ditulis langsung oleh Muse karena kuota agy akun aktif habis, RESOURCE_EXHAUSTED): `MainForm.HookSidePanelFrameRewrite` + `RewriteFramedDocumentAsync` — khusus WebView side panel, dokumen GET `muse.ai`/`auth.muse.ai` diambil ulang via HttpWebRequest (cookie profil diteruskan) dan disajikan kembali dengan HANYA segmen `frame-ancestors` dibuang dari CSP dan header `X-Frame-Options` dilewati; kegagalan ambil ulang tidak mengubah muatan asli. `Program.cs` menyetel TLS 1.2 untuk HttpWebRequest.
- Bukti harness (VerifyPanel4, profil uji di PC): sesudah penyajian ulang, dokumen iframe termuat 200 (±82 KB) dan JS muse.ai jalan (iframe pixel termuat); `data-ready` tetap false di profil uji karena profil itu TIDAK login muse.ai (halaman muse.ai top-level menampilkan layar login) — gerbang tersisa: (c) login muse.ai di profil, dan (d) native messaging host `com.meta.muse.endo` terbukti tidak ada (`connectNative` → lastError "Specified native messaging host not found") untuk tautan agen Endo.

## Batas Kejujuran
- Side panel ini adalah wadah tampilan `WebView2`, **bukan** implementasi `chrome.sidePanel` API.
- Ekstensi yang bergantung pada `chrome.sidePanel`, `chrome.nativeMessaging`, atau `chrome.identity` (misalnya *Muse from Meta*) mungkin tetap berhenti di status koneksi saat dibuka.

## Catatan Uji di PC (Wandi)
1. Kompilasi di Windows menggunakan `build.bat` (pastikan tidak ada error kompilasi `csc.exe` v4 / C# 5).
2. Uji tombol **◨ Panel** saat mode tunggal dan Split View (pastikan layout Split View tidak terganggu).
3. Uji **🧩 Ext** -> pilih *Muse from Meta* -> klik **▶ Run** -> amati apakah `panel/index.html` termuat di side panel dan apakah fitur/status koneksinya berjalan atau tertahan di API Chrome.
4. Uji ganti profil / pindah tab berbeda profil saat side panel terbuka (pastikan side panel berpindah ke profil aktif).
