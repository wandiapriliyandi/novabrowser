# RENCANA — Nova Chromium (Tahap 2, basis CefSharp Chrome-runtime)

Mulai: Rabu 2 Des 2026 11:44 WIB (perintah Wandi: "lanjut kembangkan nova").
Basis: branch `cef` dari main (v1.10.15, versionCode 46). Folder ini (`cef/`) =
pengembangan Nova Chromium. `src/` (WebView2) TIDAK disentuh; rilis tetap dari main.
Target rilis Chromium pertama (nanti, bukan milestone ini): **v1.11.15, versionCode 47**
(aturan Wandi: fitur besar naik MINOR, komponen belakang tidak reset).

## Utang verifikasi (WAJIB dicatat, jangan diklaim lolos)

Prototipe `cef-proto/` (CefSharp.WinForms 156.0.300, RuntimeStyle=Chrome) terpasang di
PC Wandi dan dari foto Wandi 11:38 WIB gerbang **(a) side panel kebuka LOLOS,
(b) login muse.ai terbaca LOLOS, (d) kontrol tab LOLOS FUNGSI**. Gerbang
**(c) handshake pairing/storage BELUM LOLOS**: storage ekstensi di profil prototipe
cuma 563 byte (log 123 byte, tidak tumbuh saat diukur ulang; patokan gagal WebView2
±301 byte, patokan berhasil Chrome asli 940.010 byte) — lihat `cef-proto/VERIFIKASI.md`.
Wandi memutuskan lanjut kembangkan Nova **dengan utang ini terbuka**. Penentu yang
masih harus dilakukan di PC: jalankan agen dari panel instans Chromium itu sendiri,
lalu ukur ulang storage ekstensinya.

## 1. Audit fitur Nova PC v1.10.15 (dari kode `src/`, bukan tebakan)

Terhitung **21 kelompok fitur** PC (MainForm.cs 1.989 baris, ExtensionManager.cs 1.283,
BrowserTab.cs 342, ProfileManager.cs 331, SecurityToolsForm.cs 496, dll.):

1. Multi-tab: tambah/tutup/pindah tab (`AddNewTab`/`CloseTab`/`SwitchToTab`/`RegisterTab`)
2. Drag reorder tab (`AttachTabDragHandlers`)
3. Lebar tab dinamis 60–200px + ellipsis (`RebuildTabBar`)
4. Bar tab tanpa scrollbar horizontal (v1.7.7–v1.7.10)
5. Multi-profil tak terbatas, isolasi data/cookie per profil (ProfileManager +
   environment WebView2 per folder profil di BrowserTab)
6. Rename & hapus profil, warna profil deterministik stabil sesudah rename
   (palet 12 warna + `profile.meta`, `ComputeProfileColorIndex`/`GetProfileColor`)
7. Aksen warna profil di tab & UI (`UpdateProfileAccent`)
8. Split View maks 4 panel, terkunci 50/50, beda profil per panel
   (`EnterSplitMode`/`BuildSplitLayout`/`AssignTabToSlot`)
9. Side panel kanan Nova (360px, splitter geser) sebagai wadah WebView2 profil aktif
   (`ToggleSidePanel`)
10. Ekstensi global semua profil + panel Ext: tambah dari folder unpacked, daftar,
    enable/disable, hapus, tombol ▶ Run membuka UI ekstensi di side panel
    (ExtensionManager; registry global sejak v1.10.13)
11. Popup OAuth/"Sign in with Google" sebagai tab popup yang mewarisi profil induk
    (perbaikan v1.7.8 + v1.7.11; `AddPopupTab`, NewWindowRequested di BrowserTab)
12. Halaman awal kustom `novalite://newtab` (Homepage.cs)
13. Bookmark + menu bookmark (BookmarkHistoryManager, `BookmarkCurrentTab`)
14. Riwayat visual (HistoryForm, `OpenHistoryDialog`)
15. Autocomplete omnibox dari bookmark+riwayat (OmniboxHelper, `UpdateOmniboxAutoComplete`)
16. Dev toolbar: hard reload, clear cookies/storage, view source, execute script,
    ganti User-Agent, tombol F12 DevTools (DevToolbar + method ActiveTab*)
17. Pentest toolbar + Security Tools (PentestToolbar, SecurityToolsForm)
18. VPN Manager: impor & koneksi WireGuard/OpenVPN + proxy/DoH per profil
    (VpnManager; `ProxyServer`/`UseDoH` di ProfileManager)
19. Update checker senyap + manual (UpdateManager, UpdateDialog, version.json)
20. Pasang halaman sebagai aplikasi desktop/PWA (InstallAppDialog, mode `--app`)
21. Status memori + trim berkala (`UpdateMemoryStatus`)

## 2. Pemetaan ke CefSharp Chrome-runtime

### (i) Ikut gratis dari Chrome runtime (±5 kelompok)
- **Ekstensi Chrome penuh** menggantikan #10: halaman `chrome://extensions`
  (Developer mode → Load unpacked, persisten per profil) + side panel API asli +
  menu ekstensi bawaan Chromium. Panel Ext kustom Nova & wadah side panel WebView2
  (#9) tidak perlu dipertahankan apa adanya — fungsi resminya ada di Chromium.
- **Popup OAuth (#11)**: Chromium menangani window.open/popup secara standar
  (tetap perlu LifeSpanHandler supaya popup jadi tab Nova, bukan jendela lepas).
- **DevTools (#16 sebagian)**: F12 DevTools bawaan Chromium per browser.
- **Bookmark/riwayat internal Chromium** (`chrome://bookmarks`, `chrome://history`)
  sebagai penyimpanan sesi per profil (UI Nova-nya tetap kategori ii).
- **PDF viewer, find-in-page (Ctrl+F), zoom, unduhan** bawaan mesin Chromium.

### (ii) Ditulis ulang di atas CEF (±13 kelompok)
- Tab bar kustom Nova (#1–#4): tab = kontrol `ChromiumWebBrowser` yang dikelola
  host WinForms (strip tab milik Nova, bukan milik Chrome).
- Profil (#5–#7): satu `RequestContext` per profil dengan `CachePath` terpisah;
  warna & meta profil dipindahkan dari ProfileManager lama (logika murni .NET).
- Split View (#8): beberapa kontrol browser dalam satu jendela + splitter host.
- Halaman awal (#12), bookmark & riwayat UI Nova (#13–#15): CEF tidak menyediakan
  API bookmark/history untuk host — simpan di store JSON Nova sendiri
  (BookmarkHistoryManager lama bisa di-port hampir utuh).
- Dev/Pentest toolbar (#16–#17): aksi lewat `EvaluateScriptAsync`, cookie/storage
  lewat API CEF per RequestContext, DevTools bawaan untuk inspeksi.
- VPN/proxy (#18): proses VPN tetap di level aplikasi (WireGuard/OpenVPN eksternal);
  proxy per profil diteruskan ke preferensi RequestContext / argumen Cef.
- Update checker (#19) & dialog pasang aplikasi (#20): logika .NET murni, port langsung.
- Tab tidur (baru, pengganti #21 yang pasif): lihat bagian 4.

### (iii) Terancam hilang / tabrak (±3 kelompok + risiko)
- **UI Chrome bawaan vs bingkai Nova**: lihat keputusan arsitektur di bawah —
  kesimpulannya TIDAK memaksa jendela Chrome penuh, tapi UI *di dalam* area web
  (side panel, halaman chrome://, prompt izin) adalah milik Chromium.
- **Popup lepas**: tanpa LifeSpanHandler, window.open di Chrome style bisa membuka
  jendela Chrome tersendiri di luar tab Nova (#11 terancam berantakan).
- **Prompt izin & dialog mesin** (mikrofon/kamera/lokasi, unduhan): di kontrol
  tertanam, sebagian UI bawaan Chrome tidak tampil seperti di jendela Chrome penuh;
  perlu handler host di milestone berikutnya.
- **Ekstensi yang butuh native messaging / identity**: tetap bergantung pada mesin,
  bukan host — inilah inti utang gerbang (c) di atas.

## 3. Keputusan arsitektur: host WinForms kustom + kontrol Chrome-style per tab

Temuan kunci: RuntimeStyle Chrome **tidak** memaksa aplikasi memakai jendela/UI
Chrome bawaan penuh. Bukti prototipe: jendela WinForms prototipe (address bar +
tombol milik sendiri) menampung kontrol `ChromiumWebBrowser` Chrome-style, dan di
dalam kontrol itulah halaman `chrome://extensions` tampil dan side panel Muse
kebuka (foto Wandi 11:38). Yang diambil Chrome style adalah *lapisan fungsi & UI
di dalam area browser* (halaman chrome://, side panel, ekstensi), sedangkan
bingkai jendela, tab strip, dan toolbar tetap milik host. Sejak CEF 128 bootstrap
Alloy pun sudah dihapus — Chrome bootstrap selalu dipakai; pilihan style per
browser inilah penentunya (bawaan CefSharp = Alloy, wajib diset eksplisit ke Chrome).

Pilihan: **UI Nova (host WinForms) + `CefRuntimeStyle.Chrome` per kontrol browser.**

Alasan:
1. Identitas & fitur pembeda Nova (tab kustom, warna profil, split, toolbar)
   tetap hidup karena bingkai milik host — bukan jadi Chrome polos.
2. Satu-satunya jalur yang memberi ekstensi penuh + side panel asli: mode Alloy
   (UI kustom total ala WebView) kehilangan API ekstensi — mengulang kegagalan
   WebView2 yang jadi alasan migrasi ini.
3. Prototipe sudah membuktikan kombinasi ini jalan di PC Wandi (gerbang a/b/d).

Konsekuensi yang diterima: kontrol per tab lebih berat daripada WebView2
(satu proses renderer per tab), UI di dalam area web mengikuti Chromium,
dan popup/dialog mesin perlu handler host tambahan.

## 4. Milestone 1 — yang dibangun di folder ini

- `Program.cs` — inisialisasi CEF sekali per proses: RuntimeStyle=Chrome,
  RootCachePath `%LocalAppData%\NovaBrowserCef\`, log `cef-debug.log`,
  muat ekstensi global Muse from Meta via `--load-extension` bila folder
  `%LocalAppData%\NovaBrowser\extensions\muse-from-meta` ada (folder global Nova
  lama), argumen `--ext <folder>` sebagai penimpa, `--sleep-min <menit>`,
  batas renderer `--renderer-process-limit=8` sebagai pagar RAM awal.
- `ProfileStore.cs` — daftar profil di `%LocalAppData%\NovaBrowserCef\profiles\`:
  profil **Default** selalu ada + profil tambahan bisa dibuat dari UI
  (nama disanitasi), satu folder cache per profil.
- `MainForm.cs` — jendela harian: toolbar (◀ ▶ ⟳ ⌂, address bar + Go, pemilih
  profil untuk tab baru, tombol +Profil, +Tab, Ekstensi), tab strip TabControl,
  tiap tab = `ChromiumWebBrowser` dengan `RequestContext` profilnya,
  LifeSpanHandler mengubah popup menjadi tab baru seprofil,
  **tab tidur sederhana**: tab tidak aktif lebih lama dari ambang (bawaan 5 menit,
  cek tiap 15 detik) → posisi scroll & URL ditangkap (best effort), kontrol browser
  di-dispose, tab ditandai `(tidur)`; saat tab diaktifkan lagi browser dibuat ulang
  dari RequestContext yang sama dan URL+scroll dipulihkan.

### Batas jujur Milestone 1
- Tab tidur versi host ini membuang *seluruh* state halaman (form, JS, media yang
  sedang main ikut berhenti) — CEF tidak punya API discard ala Chrome; tab yang
  sedang memuat tidak ditidurkan, tapi tab audio/video latar tidak dideteksi khusus.
- Build CI hanya membuktikan kompilasi + artefak lengkap; perilaku runtime
  multi-tab Chrome-style & tab tidur **belum diuji di PC** (tidak ada uji PC di
  milestone ini) — itu pekerjaan milestone berikutnya.
- Belum ada: split view, bookmark/riwayat UI Nova, toolbar Dev/Pentest, VPN,
  update checker, halaman awal kustom, warna tab per profil, restore sesi.
  Semua masuk daftar milestone lanjutan (lihat laporan parent).

## 5. Build

Workflow terpisah `.github/workflows/cef.yml` (hanya branch `cef`, pola sama
dengan cef-proto.yml): build `cef/NovaCef.csproj` di windows-latest →
artefak `NovaCef-win-x64` (BUKAN rilis). Verifikasi step: `NovaCef.exe` +
`libcef.dll` + `CefSharp.WinForms.dll` wajib ada di output.

## 6. Utang dari bisect crash (2 Des 2026 — lihat PERBAIKAN-CRASH.md)

- Bisect V1–V7 + ProtoB MEMBEBASKAN ketiga tersangka M2 (RequestContext per-profil,
  --load-extension otomatis, urutan kontrol/LifeSpanHandler): build prototipe murni
  (ProtoB) ikut crash dengan offset identik 0x228305b, sedangkan prototipe asli
  (pid 7752, start 11:33) tetap hidup. Biang = keadaan PC yang berubah antara
  11:33–11:56 dan membunuh SEMUA proses CefSharp Chrome-style baru; kode NovaCef
  bukan penyebabnya. Kode M1 dipulihkan utuh — tidak ada fitur yang dikorbankan permanen.
- Verifikasi tertunda (menunggu Wandi): reboot PC, lalu buka NovaCef SEBELUM aplikasi
  CEF lain — bila hidup, teori keadaan-PC terkonfirmasi dan gerbang (c) pairing
  bisa diuji di NovaCef.
