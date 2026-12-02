# VERIFIKASI M2 — NovaCef terpasang di PC, runtime CRASH deterministik

Milestone 2 (perintah Wandi 2 Des 2026 11:49 WIB: "gas milestone 2").
Waktu: mulai 11:49 WIB, selesai 11:58 WIB (2 Des 2026) — durasi ±9 menit
(termasuk unduh artefak ±8 dtk + salin 200 MB via scp 6 mnt 7 dtk).
Hasil akhir: **pemasangan SUKSES, runtime GAGAL — NovaCef.exe crash di
libcef.dll dalam hitungan detik, dua kali berturut-turut, pola identik.**
Tidak ada perbaikan kode di milestone ini; temuan ini untuk milestone
perbaikan berikutnya. Nova WebView2, Chrome, dan NovaCefProto di PC tidak
disentuh dan tidak ada aplikasi yang ditutup paksa.

## Pemasangan (sukses)

- Artefak: run CI 46812288837 (branch `cef`), zip 200.018.681 byte,
  245 entri — terverifikasi berisi NovaCef.exe + libcef.dll.
- Lokasi PC: `C:\Users\Wandi Apriliyandi\AppData\Local\NovaBrowserCef\app\`
  (folder baru; tidak menimpa apa pun).
- File terverifikasi di PC (persis ukuran CI): NovaCef.exe 21.504 byte,
  libcef.dll 294.738.432 byte, CefSharp.WinForms.dll 54.784 byte.
- Dibuka lewat tugas terjadwal Interactive (principal
  `desktop-sfdnii1\wandi apriliyandi`, Session 1); tugas dihapus sesudahnya.

## Uji runtime dari SSH (baca-saja)

### (a) Proses — MATI, crash deterministik
- Percobaan 1: start 11:56:58 → APPCRASH. Percobaan 2: start 11:57:50 →
  APPCRASH lagi. Keduanya: modul `libcef.dll` 156.0.30.0, exception
  `0x80000003`, fault offset `0x000000000228305b` — offset & kode sama
  persis, jadi bukan kebetulan sesaat.
- Percobaan 2 diukur: T+6 dtk ada 2 proses NovaCef, T+16 dtk sudah 0.
- Pembanding sehat: NovaCefProto (pid 7752, basis CefSharp/libcef yang
  sama) tetap hidup normal di PC yang sama pada saat yang sama → crash
  ini spesifik kode NovaCef M1, bukan PC/libcef-nya.

### (b) Folder data profil — terbentuk tapi kosong
- `%LocalAppData%\NovaBrowserCef\` terbentuk 11:56:58: folder
  `profiles\` ADA tapi **kosong** (cache RequestContext per profil tidak
  sempat terbentuk), yang terbentuk justru `GlobalCache\Default\` milik
  konteks global CEF. Crash terjadi sebelum pembuatan browser/profil
  selesai.

### (c) Ekstensi Muse — belum terdaftar, baseline belum bisa diambil
- Di seluruh pohon `NovaBrowserCef\`: **tidak ada** `Secure Preferences`
  dan **tidak ada** folder `Local Extension Settings\jnakhhjmpmoohbjgfccbccfoifnmbdjd`
  → ekstensi belum sempat terdaftar di profil NovaCef, jadi baseline
  storage gerbang (c) untuk NovaCef = belum terbentuk (bukan angka).
- Baseline gerbang (c) yang berlaku tetap milik prototipe: 563 byte
  (patokan gagal WebView2 ±301 byte; berhasil Chrome asli 940.010 byte)
  — lihat `cef-proto/VERIFIKASI.md`. Gerbang (c) tetap BELUM lolos dan
  belum bisa dikejar lewat NovaCef sampai crash ini diperbaiki.

### (d) cef-debug.log — bersih dari error ekstensi/fatal
- `NovaBrowserCef\cef-debug.log` hanya berisi 2 baris ringan:
  WARNING OAuth client ID/secret belum dikonfigurasi (signin), dan
  ERROR GPU AMD VideoProcessorGetOutputExtension 0x80004005 (sama seperti
  di prototipe yang sehat). Tidak ada baris error ekstensi/debugger/fatal
  sebelum crash — crash-nya di level native libcef (breakpoint
  0x80000003), bukan dari log aplikasi.

## Tersangka (BELUM terbukti — bahan milestone perbaikan)

Perbedaan NovaCef M1 dari prototipe yang sehat, urutan paling dicurigai:
1. `RequestContext` per profil dengan CachePath kustom di mode
   Chrome-style — kombinasi yang rapuh di CefSharp; folder profil yang
   kosong mengarah ke crash di sekitar pembuatan konteks/browser profil.
2. Muat ekstensi otomatis via `--load-extension` di CefSettings sejak
   start (prototipe: ekstensi dimuat manual/dari UI).
3. Urutan pembuatan banyak kontrol + LifeSpanHandler yang membuat tab
   baru untuk popup sejak awal start.

Cara membuktikan: bisect — matikan satu per satu (mulai dari #1: pakai
konteks global dulu), build CI, pasang ulang, ukur mana yang menghilangkan
crash. Itu pekerjaan milestone perbaikan terpisah, bukan M2 ini.

## Langkah manual Wandi (tersisa, SETELAH ada build perbaikan)

Belum bisa dilakukan sekarang karena NovaCef langsung crash. Setelah
build perbaikan terpasang & proses terbukti hidup dari SSH:
1. Buka beberapa tab, biarkan tab tak aktif >5 menit untuk merasakan
   tab tidur (tab ditandai "(tidur)", dibuat ulang saat diklik).
2. Uji popup OAuth, mis. "Sign in with Google" — harus jadi tab baru
   seprofil, bukan jendela lepas/hilang.
3. Login muse.ai di NovaCef, jalankan agen DARI panel Muse di NovaCef,
   lalu kabari parent agar storage ekstensi diukur ulang untuk
   menuntaskan gerbang (c).
