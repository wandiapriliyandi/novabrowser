# Ringkasan Perubahan v1.7.11 (Tugas 2)

## Tujuan
Memperbaiki popup "Sign in with Google" (dan alur OAuth berbasis `window.open` / `window.opener` / `postMessage`) yang sebelumnya tampil blank pada NovaBrowser PC.

## Perubahan Kode
1. **`src/BrowserTab.cs`**:
   - Menambahkan field `isPopupMode` dan `coreReadyTcs` (`TaskCompletionSource<CoreWebView2>`).
   - Menambahkan parameter opsional `bool isPopup = false` pada konstruktor `BrowserTab`.
   - Pada `InitializeWebView()`:
     - Setelah `EnsureCoreWebView2Async(environment)`, `ConfigureSettings()`, `HookEvents()`, dan `isInitialized = true`, memanggil `coreReadyTcs.TrySetResult(webView.CoreWebView2)` (dan `TrySetResult(null)` di blok `catch`).
     - Melewati navigasi awal (`Navigate(pendingUrl)` / `NavigateToHomepage()`) saat `isPopupMode` bernilai `true` agar WebView2 menavigasi `e.NewWindow` sendiri.
   - Menambahkan `WaitForCoreWebView2Async()`.
   - Menambahkan event `CloseRequested` dan menghubungkan `CoreWebView2.WindowCloseRequested` agar `window.close()` dari halaman OAuth menutup tab popup.
   - Mengubah handler `NewWindowRequested` menjadi `async` dengan `e.GetDeferral()` (dan `deferral.Complete()` di `finally`): memanggil `mainForm.AddPopupTab(this.profileManager)`, menunggu `WaitForCoreWebView2Async()`, lalu menyetel `e.NewWindow = popupCore` dan `e.Handled = true` (dengan fallback `AddNewTab(e.Uri, true, this.profileManager)` bila `popupCore == null` dan `e.Uri` tidak kosong).

2. **`src/MainForm.cs`**:
   - Menambahkan `AddPopupTab(ProfileManager profileMgr = null)` yang membuat `BrowserTab` dengan `isPopup: true`, mendaftarkannya melalui helper `RegisterTab`, dan langsung melakukan `SwitchToTab` agar `WebView2` memiliki parent handle aktif.
   - Memfaktorkan pendaftaran event tab (`TitleChanged`, `UrlChanged`, `LoadingStateChanged`, dan `CloseRequested`) ke helper `RegisterTab(BrowserTab tab, bool switchToNew)` yang juga digunakan oleh `AddNewTab`.

## Bump Versi ke `v1.7.11`
- `src/MainForm.cs`: `APP_VERSION = "v1.7.11"`
- `version.json`: `"version": "1.7.11"`, `"apkVersionCode": 39`, `"releaseDate": "2026-12-02"`, changelog `1.7.11` di awal
- `android/app/build.gradle`: `versionCode 39`, `versionName "1.7.11"`
- `README.md`: judul/badge `v1.7.11` dan bagian `### Versi v1.7.11 (Rilis Saat Ini)` di atas `v1.7.10`

## Validasi
- `version.json` valid JSON (`version`: `1.7.11`, `apkVersionCode`: `39`).
- Keseimbangan kurung kurawal `{}` dan kurung biasa `()` pada `src/BrowserTab.cs` dan `src/MainForm.cs` terverifikasi seimbang.
