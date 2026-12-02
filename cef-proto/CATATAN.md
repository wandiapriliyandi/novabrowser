# CATATAN — Prototipe Tahap 1: CefSharp Chrome Runtime

Dibuat: Rabu, 2 Des 2026, mulai 11:18 WIB (perintah Wandi "gas prototipe dulu").
Status folder ini: PROTOTIPE TERPISAH. Bukan bagian build Nova utama, bukan rilis.
Nova utama (src/, build.bat, version.json) TIDAK diubah sama sekali.

Tujuan: membuktikan CefSharp WinForms mode **Chrome runtime style** bisa menjalankan
ekstensi "Muse from Meta" (ID `jnakhhjmpmoohbjgfccbccfoifnmbdjd`, v2.1.23) —
sesuatu yang mentok di WebView2 (handshake pairing tidak pernah selesai,
storage ekstensi cuma ±300 byte; lihat RINGKASAN-11016.md).

---

## 1. Hasil riset (2 Des 2026)

### Versi yang dipakai
- **CefSharp.WinForms 156.0.300** (NuGet, terbit 17 Nov 2026) — Chromium 156,
  target .NET Framework 4.6.2 s.d. 4.8.1 (prototipe pakai net48, sama dengan Nova PC).
  Paket .NET Core-nya (`CefSharp.WinForms.NETCore` 156.0.300, net6–net10-windows) ada,
  tapi rasa .NET Framework dipilih supaya identik dengan basis Nova sekarang.
- Syarat target PC: **Visual C++ 2022 Redistributable x64** (wajib sejak CefSharp 138).

### Cara mengaktifkan "Chrome runtime" — ADA DUA LAPISAN, jangan tertukar
1. **Chrome bootstrap (proses)**: dulu diaktifkan lewat `CefSettings.ChromeRuntime = true`.
   Properti itu sendiri menulis di dokumentasinya: *"will be removed in version 127
   (as the Chrome Bootstrap will be used in all cases)"*. CEF lalu benar-benar menghapus
   bootstrap Alloy (commit CEF `a461a89728` "Delete Alloy bootstrap", fixes #3685,
   1 Jul 2024). **Kesimpulan: sejak CefSharp 128, Chrome bootstrap SELALU dipakai —
   tidak ada lagi properti yang perlu diset.**
2. **Runtime STYLE (per browser/jendela)** — ini yang menentukan fungsi Chrome jalan
   atau tidak: enum CEF `cef_runtime_style_t` = DEFAULT / **CHROME** / ALLOY.
   Dokumentasi CEF: *"Chrome style provides the full Chrome UI and browser
   functionality whereas Alloy style provides less default browser functionality"*.
   Di CefSharp WinForms, `ChromiumWebBrowser.CreateBrowserWindowInfo` mengisi
   `windowInfo.RuntimeStyle = CefSharpSettings.RuntimeStyle ?? CefRuntimeStyle.Alloy`
   — jadi bawaannya **Alloy**. Mengaktifkan mode Chrome =
   **`CefSharpSettings.RuntimeStyle = CefRuntimeStyle.Chrome;`** sebelum kontrol
   browser dibuat. Itulah yang dilakukan `Program.cs` prototipe ini.

### Cara memuat ekstensi unpacked di mode ini
- CefSharp **kehilangan .NET API ekstensi di v128** (CEF membuang API itu):
  tidak ada lagi `RequestContext.LoadExtension(...)` dari kode, dan kode tidak bisa
  me-list/menghapus/mengontrol ekstensi.
- Sisa **dua jalur**, keduanya dipakai prototipe:
  1. **Halaman `chrome://extensions`** (hanya tersedia di kontrol WinForms /
     Wpf.HwndHost yang opt-in Chrome runtime style): Developer mode → *Load unpacked*
     → pilih folder ekstensi. Persis alur Chrome asli, dan **persisten di profil**
     (folder profil prototipe: `%LocalAppData%\NovaCefProto\UserData`).
  2. **Switch Chromium `--load-extension=<folder>`** lewat
     `CefSettings.CefCommandLineArgs` — prototipe menerimanya bila dijalankan
     dengan argumen `NovaCefProto.exe --ext <folder-unpacked>`. Dimuat saat start;
     tidak bisa dikontrol kode/UI. Jalur cadangan saja.
- Folder unpacked Muse from Meta **tidak ada di workspace** ini; yang ada di
  PC Wandi: `%LocalAppData%\NovaBrowser\extensions\muse-from-meta`
  (hasil pekerjaan v1.10.13–v1.10.15). Folder itu yang dipilih saat *Load unpacked*.

### Penilaian jalur
- **PASTI**: cara mengaktifkan Chrome bootstrap + Chrome style di CefSharp 156
  (mekanismenya terbaca langsung di kode sumber CefSharp master, bukan tebakan).
- **RAGU (memang itu yang diuji)**: apakah API yang dibutuhkan Muse —
  `chrome.sidePanel`, `chrome.runtime.onConnectExternal` dari muse.ai,
  `chrome.debugger`, dan handshake pairing Noise/WebSocket-nya — benar-benar
  jalan di CEF Chrome style. Tidak ada dokumentasi yang menjaminnya; CEF bukan
  Chrome utuh. Karena itu gerbangnya adalah uji PC di bawah, BUKAN klaim.
- Alternatif berbayar **DotNetBrowser** (TeamDev) mengklaim dukungan ekstensi
  penuh (install CRX / Chrome Web Store) — hanya dicatat, tidak dipakai.

### Sumber
- NuGet CefSharp.WinForms 156.0.300 — https://www.nuget.org/packages/CefSharp.WinForms/
- Kode CefSharp (master), ChromiumWebBrowser.cs baris CreateBrowserWindowInfo —
  https://github.com/cefsharp/CefSharp/blob/master/CefSharp.WinForms/ChromiumWebBrowser.cs
- Dokumentasi CEF `cef_runtime_style_t` —
  https://cef-builds.spotifycdn.com/docs/156.0/cef__types__runtime_8h.html
- Commit CEF penghapusan Alloy bootstrap (fixes #3685) —
  https://github.com/chromiumembedded/cef/issues/3685
- Perbandingan TeamDev (CefSharp vs DotNetBrowser, bagian "Chrome extensions") —
  https://teamdev.com/dotnetbrowser/blog/dotnetbrowser-or-cefsharp/

---

## 2. Isi prototipe

| File | Isi |
|---|---|
| `CefProto.csproj` | SDK-style, net48, x64, PackageReference CefSharp.WinForms 156.0.300 |
| `Program.cs` | Set `CefSharpSettings.RuntimeStyle = Chrome`, profil persisten di `%LocalAppData%\NovaCefProto\UserData`, log ke `cef-debug.log` di folder itu, dukungan `--ext <folder>` → `--load-extension` |
| `MainForm.cs` | 1 jendela: address bar + tombol Go, tombol `chrome://extensions`, tombol muse.ai, 1 kontrol ChromiumWebBrowser |
| `.github/workflows/cef-proto.yml` (di root repo, hanya di branch `cef-proto`) | Build di windows-latest → artefak `NovaCefProto-win-x64` (BUKAN rilis) |

Build lokal tidak dilakukan (VM ini Linux, tidak ada toolchain Windows/.NET) —
build & verifikasi lewat CI windows-latest, jalur yang sama dengan rilis Nova.

**Hasil build (2 Des 2026, 11:18–11:23 WIB): SUKSES pada run pertama.**
- Branch `cef-proto`, commit awal `7395b4c3`; Actions run `46809198495` — conclusion **success** (semua step: restore, build, verify, upload).
- Step verify membuktikan `NovaCefProto.exe` + `libcef.dll` + `CefSharp.WinForms.dll` ada di output.
- Artefak **NovaCefProto-win-x64** = 200.010.817 byte (±200 MB — sesuai perkiraan ukuran bundel Chromium), kedaluwarsa 2 Mar 2027.
- Link run: https://github.com/wandiapriliyandi/novabrowser/actions/runs/46809198495

---

## 3. LANGKAH UJI DI PC WANDI (belum dijalankan — butuh sesi interaktif + login Wandi)

Persiapan:
1. Buka GitHub repo `wandiapriliyandi/novabrowser` → Actions → run workflow
   "Build CefProto" di branch `cef-proto` → unduh artefak **NovaCefProto-win-x64**, ekstrak.
2. Pastikan **VC++ 2022 Redistributable x64** terpasang di PC (syarat CefSharp ≥138).
3. Jalankan `NovaCefProto.exe` dari sesi desktop interaktif (bukan sesi SSH 0).

Uji ekstensi:
4. Klik tombol **chrome://extensions** di prototipe.
   - Halaman extensions Chrome harus tampil (ini sendiri bukti Chrome style aktif;
     di Alloy halaman ini tidak ada).
5. Aktifkan **Developer mode** (kanan atas) → **Load unpacked** →
   pilih folder `%LocalAppData%\NovaBrowser\extensions\muse-from-meta`.
6. Cek kartu ekstensi "Muse from Meta" muncul, tanpa error merah, dan ID-nya
   **jnakhhjmpmoohbjgfccbccfoifnmbdjd** (ID resmi store — folder itu sudah membawa
   field `key` sejak perbaikan v1.10.14).
7. Klik tombol **muse.ai** di prototipe, **login dengan akun Wandi** di tab itu
   (langkah login ini hanya bisa dilakukan Wandi).
8. Buka panel Muse dari ikon ekstensi (side panel).

Empat gerbang lulus/gagal (catat satu-satu):
- **(a) Side panel kebuka** — panel Muse tampil di sisi jendela, bukan berhenti
  sebagai halaman tab biasa / "Connecting to Muse…" selamanya.
- **(b) Login muse.ai jalan** — sesi di tab terbaca oleh panel (panel masuk ke
  keadaan terhubung, bukan menyuruh login berulang).
- **(c) Handshake pairing jalan** — bukti kerasnya di disk: ukuran folder
  `%LocalAppData%\NovaCefProto\UserData\Default\Local Extension Settings\jnakhhjmpmoohbjgfccbccfoifnmbdjd`
  tumbuh **jauh di atas ±300 byte** (patokan gagal WebView2 = 301 byte;
  patokan berhasil Chrome Default = 940.010 byte).
- **(d) Banner debugger muncul** — saat agen Muse bekerja di tab, banner
  "Muse from Meta started debugging this browser" tampil, dan agen bisa
  menulis di tab (target foto Wandi: "Ronnie is working in 1 tab").

Jalur cadangan bila Load unpacked gagal di langkah 5:
9. Tutup prototipe, jalankan ulang dari terminal:
   `NovaCefProto.exe --ext "%LocalAppData%\NovaBrowser\extensions\muse-from-meta"`
   lalu ulangi langkah 7–8 dan gerbang (a)–(d).

Keputusan sesudah uji:
- 4 gerbang lulus → Tahap 2 (migrasi fitur Nova ke basis ini) layak di-gas.
- Ada gerbang gagal → catat gerbang mana + pesan error persisnya; JANGAN migrasi
  dulu. Bahan evaluasi jalur lain (DotNetBrowser berbayar / fork Chromium penuh).
