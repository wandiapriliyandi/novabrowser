# Perbaikan Crash NovaCef — Hasil Bisect (2 Des 2026)

Perintah Wandi 12:02 WIB: "gas perbaiki crash". Kerja bisect 12:03–±14:00 WIB.
Metode: satu variabel per varian → build CI branch `cef` → pasang ke PC →
buka via tugas terjadwal Session 1 → ukur hidup T+6/30/60 + APPCRASH Event Log.

## Putusan akhir

**Biang crash BUKAN kode NovaCef.** Ketiga tersangka M2 terbukti BERSIH.
Yang terbukti: sejak ±11:56 WIB, **setiap** proses CefSharp `CefRuntimeStyle.Chrome`
baru yang dibuka di PC ini mati dalam hitungan detik di titik libcef yang sama —
termasuk build prototipe murni (ProtoB). Satu-satunya yang kebal adalah prototipe
asli (pid 7752) yang dibuka 11:33:28, SEBELUM keadaan PC berubah. Perbaikan kode
tidak mungkin menyembuhkan ini; langkah penentu berikutnya adalah **reboot PC**
lalu membuka NovaCef lebih dulu (keputusan & tindakan Wandi).

## Tanda crash (tetap di semua varian)

- APPCRASH: `libcef.dll` 156.0.30.0, exception `0x80000003` (STATUS_BREAKPOINT,
  khas CHECK/Chromium fatal), fault offset `0x000000000228305b` — IDENTIK di
  12+ kali crash. `cef-debug.log` bersih dari pesan fatal (crash native).
- Baris log terakhir sebelum mati selalu WARNING signin
  `account_consistency_mode_manager.cc:75` dari proses browser, lalu proses GPU
  menulis ERROR DirectComposition (AMD) ±1 detik sesudahnya — urutan yang sama
  juga muncul di log prototipe yang SEHAT, jadi keduanya bukan penyebab langsung.
- Pola proses saat crash: exe menelurkan twin exe yang sama (stub 0,1 MB) —
  pola ini juga muncul di ProtoB; prototipe sehat TIDAK punya twin (anaknya
  semua `CefSharp.BrowserSubprocess.exe`).

## Matriks varian (semua crash offset sama, kecuali dinyatakan lain)

| Varian | Perubahan (satu variabel) | Commit | Hasil di PC |
|---|---|---|---|
| M1 asli | semua fitur (RequestContext per-profil + load-extension + LifeSpanHandler) | 848fa3c2 | crash 11:56:58 & 11:57:50 (M2) |
| V1 | RequestContext kustom OFF (konteks global) | a4e818bb | crash 12:10:41 |
| V2 | + --load-extension otomatis OFF | 51eb61f8 | crash 12:22:05 |
| V3 | + LifeSpanHandler OFF, tab pertama di konstruktor | 093bf09d | crash 12:30:55 |
| V4-A | + --root-cache override, cache BARU C:\NovaCefTest\CacheFresh | c4b62d1d | crash 12:40:39 |
| V5 | + renderer-process-limit dibuang (settings ≡ prototipe) | 26c3297b | crash 12:54:04 |
| V6 | MainForm diganti form minimal ≡ prototipe | 0d2e6e0b | crash 13:05:46 |
| P3 | binary V6 disalin ke C:\NovaCefTest\app + cache baru | — | crash 13:08:11 |
| P4 | exe diganti nama NovaCefTest.exe + cache baru | — | crash 13:09:20 |
| V7 | Program.cs ditulis ulang ≡ prototipe (cache NovaBrowserCef\GlobalCache lama) | 233f1977 | crash 13:26:25 |
| V7 + cache segar | folder GlobalCache diganti nama → app membuat cache baru | — | crash 13:39:24 |
| **ProtoB** | **kode prototipe SEHAT persis, folder data sendiri** | d2214726 | hidup ±2–3 mnt lalu **crash 13:38:40**, offset sama |
| **ProtoB OMEGA** | relaunch ProtoB, ukur CIM +5/+20/+40 dtk | — | +5 dtk hidup (61,4 MB), **+20 dtk mati** |
| Kontrol | NovaCefProto asli pid 7752 (start 11:33:28) | — | **HIDUP terus** (WS ±72 MB, anak subprocess normal) |

Pemeriksaan pendukung: daftar file artefak prototipe vs NovaCef identik
(245 entri); `.exe.config` identik; csproj identik selain nama; TIDAK ada
entri IFEO/AppCompat Layers untuk NovaCef.exe; ekstensi eksternal registry
(IDM .crx hilang sejak lama; TeraBox .crx mtime 2024) tidak berubah dalam
jendela 11:33–11:56.

## Kesimpulan bukti

- Tersangka (1) RequestContext per-profil: BERSIH (V1).
- Tersangka (2) --load-extension otomatis: BERSIH (V2).
- Tersangka (3) urutan kontrol + LifeSpanHandler: BERSIH (V3, V6).
- Folder instalasi, nama exe, cache kotor, CefSettings: BERSIH (P3, P4, V4-A, V5, V7+cache segar).
- Kode prototipe yang terbukti sehat pada 11:33 ikut crash pada 13:38 & 13:43
  → penyebabnya keadaan PC yang berubah antara 11:33–11:56 (kandidat yang
  tercatat di jendela itu: ekstensi Muse dimuat ke prototipe 11:41:19,
  sesi agen/debugging aktif, login Meta; penyebab persisnya di level OS/libcef
  tidak bisa ditunjuk dari bukti yang ada — tidak dikarang).

## Perbaikan yang diterapkan

- **Tidak ada fitur yang dikorbankan.** Karena kode terbukti bukan penyebab,
  `cef/Program.cs` + `cef/MainForm.cs` DIPULIHKAN ke versi M1 utuh (commit
  848fa3c2) sebagai keadaan resmi branch `cef`; pengorbanan selama bisect
  (V1–V7) hanya sementara di riwayat commit.
- Build final dari kode M1 yang dipulihkan dipasang ulang ke
  `%LocalAppData%\NovaBrowserCef\app\` agar siap untuk uji pasca-reboot.
- Sisa data uji di PC: `NovaCefProtoB` (milik tim, mati), `C:\NovaCefTest\`,
  `NovaBrowserCef\GlobalCache_bak_m1poison` (cache era M1), cache segar di
  `GlobalCache` (dibuat run V7 terakhir, tetap crash).

## Bukti final & langkah berikutnya

- Bukti hidup ≥60 detik TIDAK bisa diberikan hari ini: bukan karena kode,
  melainkan karena PC menolak semua proses CEF baru (dibuktikan kontrol ProtoB).
- Langkah penentu (Wandi): reboot PC → buka NovaCef lebih dulu → ukur
  T+6/30/60. Bila hidup: teori keadaan-PC terkonfirmasi, lanjut uji gerbang (c)
  pairing ekstensi Muse di NovaCef. Bila tetap crash pasca-reboot: eskalasi
  dengan dump WER (ReportArchive AppCrash_NovaCef.exe) untuk analisis stack.
- Status ekstensi di NovaCef: belum terdaftar (app tidak pernah hidup cukup
  lama); baseline storage ekstensi prototipe tetap 563 byte — gerbang (c)
  tetap utang verifikasi, tidak diklaim lolos.

## Perkembangan terakhir (2 Des, ±13:51–13:58 WIB) — KEADAAN PC BERUBAH LAGI

- **13:51:08 NovaCef (build V7) dibuka (bukan oleh tim bisect; ppid explorer)
  dan HIDUP**: pid 8544, Session 1, WS 150,3 MB, 8 subprocess sehat
  (gpu/network/storage/4 renderer/on_device_model), TANPA twin exe.
  Terukur hidup kontinu 13:51:08 → 13:57:49 = **6 menit 41 detik** (masih
  berjalan saat pemeriksaan terakhir) — jauh melewati ambang bukti 60 detik.
  Profil `GlobalCache\Default` terbentuk penuh (Secure Preferences 46.212 byte).
- Artinya jendela "racun" yang membunuh semua proses CEF baru berlangsung
  kira-kira **11:56–antara 13:44 s.d. 13:51**, lalu tertutup sendiri. Ini
  menguatkan putusan: biang = keadaan PC sesaat, bukan kode NovaCef.
- Insiden terkait: pemasangan build final M1 pada 13:58 GAGAL di tengah
  (file terkunci oleh instans yang sedang hidup) dan sempat menghapus 44 dari
  245 file di folder `app` (yang terkunci/terpakai aman; proses berjalan tidak
  terganggu). Perbaikan sudah disiapkan: build M1 utuh ter-stage di
  `NovaBrowserCef\app_m1` (245 file, exe 24.064 byte) + skrip
  `%LocalAppData%\Temp\pc_swap_m1.ps1` yang menukar folder & membuka ulang
  NovaCef — dijalankan SETELAH NovaCef yang sekarang ditutup (skrip menolak
  jalan selama NovaCef hidup).
- Status ekstensi Muse di NovaCef: belum terdaftar (build V7 tidak memuat
  ekstensi; `Local Extension Settings` belum ada di profil). Uji pairing
  (gerbang c) menunggu build M1 hasil swap berjalan.
