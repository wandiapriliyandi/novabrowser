# RENCANA-M3 — Milestone Lanjutan NovaCef (Side Panel, Multi-Profil 1 Jendela, Split Beda Profil, Login Google Web, Ikon)

Perintah Wandi: 2 Des 2026 13:55 WIB ("plan kan dlu" + "gas"), tambahan spek ikon
13:56 WIB. Dokumen ini RENCANA SAJA — belum ada kode yang diubah, belum ada build,
belum ada pemasangan baru. Basis: branch `cef`, kode M1 utuh commit `848fa3c2`
(dipulihkan sesudah bisect crash, lihat `PERBAIKAN-CRASH.md`).

## Status kini (jujur, per 2 Des 2026 ±13:56 WIB)

- Build M1 yang dipulihkan sudah terpasang di `%LocalAppData%\NovaBrowserCef\app\`
  di PC Wandi; shortcut Desktop **"NovaCef"** sudah dibuat dan dipakai Wandi.
- Bisect crash selesai: 12 varian crash identik (offset `0x228305b`), ketiga
  tersangka M2 terbukti BERSIH, kesimpulan bisect = keadaan PC berubah antara
  11:33–11:56 dan membunuh semua proses CefSharp Chrome-style baru.
- **Perkembangan sesudah bisect:** 13:51 WIB Wandi membuka NovaCef dari shortcut
  dan aplikasi **HIDUP normal** (>1 menit, pid 8544 saat dicek 13:52 WIB) —
  crash tampaknya sudah lewat / keadaan PC pulih sendiri, TANPA reboot.
  Bukti hidup pasca-bisect ini baru **1× jalan manual oleh Wandi**; uji ukur
  formal T+6/30/60 pada build M1 yang terpasang **belum diulang** sejak bisect.
  Itu sebabnya tahap pertama rencana ini adalah verifikasi dasar ulang (M3.0),
  bukan langsung fitur.
- **Utang verifikasi lama tetap terbuka:** gerbang (c) pairing ekstensi Muse
  BELUM lolos — storage ekstensi di profil prototipe 563 byte (tidak tumbuh;
  patokan berhasil Chrome asli 940.010 byte). Tidak diklaim lolos di dokumen ini.
- Yang sudah ada di M1 dan jadi fondasi rencana ini: `CefRuntimeStyle.Chrome`
  per kontrol, `RequestContext` per profil dengan `CachePath` terpisah
  (`ProfileStore`), `--load-extension` ekstensi Muse, LifeSpanHandler yang
  mengubah popup menjadi tab baru seprofil, tab tidur sederhana.
  Yang belum ada (ditunda di M1): side panel, split view, UI kelola profil
  penuh, warna profil, bookmark/riwayat UI.

## Prinsip pengerjaan

- Milestone kecil-kecil; tiap tahap punya hasil terukur yang membuktikan lolos
  sebelum lanjut. Build CI hanya bukti kompilasi — bukti lolos = uji di PC.
- Tidak mengklaim dukungan API Chromium/CEF yang belum dibuktikan di spike.
- Tidak ada login sebagai Wandi oleh Muse; semua uji login dilakukan Wandi
  sendiri, Muse mengukur dari luar (proses, folder, log, storage).

---

## Fitur 1 — Side panel ekstensi Muse tampil di NovaCef

**Tujuan.** Ekstensi Muse from Meta sudah termuat (`--load-extension`), tapi
panelnya tidak tampil di jendela NovaCef (Wandi: "side panelnya g ad?").
Pengguna harus bisa membuka panel Muse dari dalam NovaCef, menjalankan agen
dari panel itu, dan panel mengikuti profil tab aktif.

**Konteks teknis jujur.** Di prototipe, side panel Muse TERBUKA dan berfungsi
(foto Wandi 11:38, gerbang a/b/d) — tapi prototipe dan NovaCef sama-sama host
WinForms + kontrol Chrome-style, jadi *mengapa* panel tidak muncul di NovaCef
belum diketahui pasti. API `chrome.sidePanel` adalah API ekstensi yang
dijalankan mesin Chromium; apakah CefSharp 156 mengekspos permukaan UI-nya
(tombol aksi ekstensi, permukaan panel) di kontrol tertanam BELUM terbukti —
ini hal pertama yang harus dibuktikan spike, bukan diasumsikan.

**Opsi:**

- **(a) Panel host WinForms yang me-render halaman ekstensi.** Panel dock kanan
  milik Nova (pola Nova lama: ±360px + splitter geser) berisi kontrol
  `ChromiumWebBrowser` kedua dengan `RequestContext` profil tab aktif, memuat
  URL halaman panel ekstensi (`chrome-extension://<id>/<halaman panel dari
  manifest>`).
  Pro: kendali penuh di host (tombol Nova, lebar, tampil/sembunyi), cocok dengan
  bingkai Nova, tidak bergantung permukaan UI Chrome yang mungkin tidak ada.
  Kontra: halaman ekstensi mungkin mengharapkan konteks sidePanel resmi
  (perilaku `sidePanel.open()` dari ekstensi tidak akan menggerakkan panel
  host); ID ekstensi dari `--load-extension` harus ditemukan dari manifest;
  harus dibuktikan halaman panel berfungsi penuh (login + agen jalan) di
  kontrol kedua ini.
- **(b) Mengandalkan UI Chrome bawaan runtime.** Memakai permukaan side panel
  asli Chromium apa adanya.
  Pro: bila ada, itu jalur "resmi" — API sidePanel berperilaku penuh.
  Kontra: kontrol tertanam tidak punya toolbar Chrome (di situlah tombol
  ekstensi & panel asli tinggal); belum ada bukti permukaan ini bisa dipanggil
  dari CefSharp; prototipe pun belum jelas panelnya terbuka lewat jalur mana.
  Kemungkinan besar opsi ini mentok — spike yang membuktikan, bukan tebakan.
- **(c) Panel web kustom Nova.** Panel Nova sendiri (HTML lokal) yang menjadi
  wadah UI ekstensi, meniru pola side panel WebView2 Nova lama.
  Pro: tampilan menyatu dengan Nova. Kontra: lapisan tambahan di atas (a)
  tanpa keuntungan fungsi; risiko batasan lintas-origin; perawatan ganda.

**Rekomendasi: spike dulu, lalu (a).** Spike kecil berbatas waktu menjawab tiga
hal: (1) jalur apa yang membuka panel di prototipe; (2) apakah halaman panel
ekstensi mau jalan di kontrol kedua dengan `RequestContext` yang sama;
(3) apakah `chrome.sidePanel` punya efek apa pun di build CEF ini.
Sesudah spike, bangun (a) sebagai jalur resmi; (b) hanya dipakai bila spike
membuktikan ia benar-benar tersedia.

**Risiko.** Halaman panel menolak jalan di luar konteks sidePanel resmi;
ekstensi memperbarui diri dan ID/halaman panel berubah; panel jalan tapi
pairing tetap gagal (itu gerbang c — diuji sekalian di tahap ini).

**Verifikasi konkret di PC.** Tombol panel Nova → panel Muse tampil; status
login sama dengan profil tab aktif; Wandi menjalankan agen DARI panel NovaCef;
sesudahnya storage ekstensi di profil NovaCef diukur — lolos gerbang (c) bila
storage tumbuh jauh dari baseline 563 byte dan pairing selesai (agen mengontrol
tab), bukan sekadar panel terlihat.

## Fitur 2 — Satu jendela, banyak profil

**Tujuan.** Satu jendela NovaCef menampung banyak profil sekaligus; pindah
profil terjadi di dalam jendela yang sama (tab membawa profilnya), bukan
membuka jendela baru per profil.

**Pendekatan.** Fondasi M1 sudah ke arah ini: tiap tab dibuat dengan
`RequestContext` profilnya, dan ada pemilih profil untuk tab baru. Yang kurang
adalah konsep profil aktif yang jelas di UI. Opsi:

- **(i) Profil-per-tab + pemilih profil di toolbar (REKOMENDASI).** Tab diberi
  lencana nama/warna profil (port logika warna deterministik ProfileManager
  Nova lama); pemilih profil menentukan profil tab baru; semua profil hidup
  berdampingan dalam satu strip tab. Pro: sesuai arsitektur M1, isolasi sesi
  nyata per `RequestContext`. Kontra: strip tab bisa ramai — diatasi lencana
  warna + filter "tampilkan profil ini saja" bila perlu nanti.
- **(ii) Profil-per-jendela.** Ditolak — bertentangan langsung dengan spek.
- **(iii) Jendela profil bawaan Chromium.** Tidak tersedia untuk host tertanam;
  bukan opsi nyata.

**Risiko.** Kebingungan pengguna soal tab ini milik profil mana (diatasi
lencana warna); `RequestContext` yang menumpuk menghabiskan RAM (diatasi
pembuatan malas + dispose konteks tak terpakai, bersinergi tab tidur).

**Verifikasi konkret di PC.** Dalam SATU jendela: profil A login akun X di
sebuah situs, profil B login akun Y di situs yang sama, bersamaan, tanpa
saling menimpa; tutup-buka NovaCef → kedua sesi tetap login.

## Fitur 3 — Jumlah profil tanpa batas

**Tujuan.** Tidak ada batas keras jumlah profil; buat/hapus/ganti nama profil
dari UI, dinamis, tanpa restart.

**Pendekatan.** `ProfileStore` M1 sudah memindai folder
`%LocalAppData%\NovaBrowserCef\profiles\` (Default selalu ada, profil tambahan
dibuat dari UI dengan nama tersanitasi) — tidak ditemukan batas jumlah di kode.
Pekerjaannya: UI kelola profil lengkap (buat, ganti nama, hapus + konfirmasi,
meta nama/warna persisten seperti `profile.meta` Nova lama), pembuatan
`RequestContext` secara malas (konteks baru dibuat saat profil pertama dipakai,
di-dispose saat profil dihapus), dan pagar sumber daya: tab tidur M1 tetap
jalan untuk semua profil.

**Risiko.** "Tanpa batas" secara UI tetap dibatasi fisik disk & RAM — dicatat
apa adanya, bukan dijanjikan tak terbatas secara harfiah. Hapus profil harus
menghapus folder cache-nya dengan aman (gagal hapus folder terkunci harus
dilaporkan, bukan diam-diam sukses).

**Verifikasi konkret di PC.** Buat 10 profil baru dari UI, semuanya bisa dibuka
dan dipakai browsing; ganti nama satu profil → warna/lencana stabil; hapus
satu profil → foldernya hilang dan profil lain tidak terganggu; restart app →
daftar profil persis seperti sebelum restart.

## Fitur 4 — Split view beda profil

**Tujuan.** Layar terbagi dua dalam satu jendela; sisi kiri dan kanan bisa
profil BERBEDA secara bersamaan — sesi login terpisah sungguhan per sisi,
bukan sekadar dua tab.

**Pendekatan.** Host memakai `SplitContainer` WinForms berisi dua kontrol
`ChromiumWebBrowser`, masing-masing dengan `RequestContext` profil pilihannya
sendiri — arsitektur M1 memang sudah per-kontrol, jadi ini perluasan alami
dari fondasi yang ada (di Nova WebView2 lama fitur ini ada: split maks 4 panel
terkunci 50/50, beda profil per panel). Keputusan desain di dalam tahap ini:
tiap sisi menampung tab aktif dari kelompok profilnya (bukan browser lepas
kedua), popup dari satu sisi tetap lahir sebagai tab di kelompok sisi itu
(LifeSpanHandler per konteks), fokus & keyboard mengikuti sisi yang diklik.

**Risiko.** Dua renderer aktif = RAM ±2× sisi yang tampil; rute fokus/keyboard
WinForms-CEF kadang rewel (ketikan masuk ke sisi yang salah); tab tidur tidak
boleh menidurkan sisi yang sedang tampil.

**Verifikasi konkret di PC.** Kiri: Gmail akun A (profil X). Kanan: Gmail akun
B (profil Y). Keduanya tampil bersamaan dan tetap login setelah navigasi di
kedua sisi; popup login dari sisi kanan lahir di kelompok kanan dengan profil
Y; tidak ada cookie yang menyeberang sisi.

## Fitur 5 — Halaman web bisa login pakai Google

**Tujuan (sesuai klarifikasi Wandi).** BUKAN login profil Chrome pakai akun
Google, dan BUKAN Chrome Sync — keduanya di luar cakupan. Yang harus bisa:
halaman web di NovaCef bisa login pakai Google — tombol "Masuk dengan Google"
di situs berfungsi ujung-ke-ujung. Konteks Wandi: "kadang ad tab kebuka minta
login google kn kyk kmrn" — kadang ada tab/popup yang terbuka meminta login
Google seperti kemarin; alur itu harus mulus dan hasil login kembali ke tab
asal.

**Pendekatan.** Fondasi M1: LifeSpanHandler mengubah popup OAuth menjadi tab
baru **seprofil** (pola yang sama dengan perbaikan Nova lama v1.7.8/v1.7.11 —
popup mewarisi profil induk). Yang harus dipastikan bekerja sebagai satu
rantai: situs → klik "Masuk dengan Google" → tab login Google lahir di profil
yang sama → Wandi login → tab login menutup/redirect → tab asal menerima hasil
login (cookie sesi + hubungan opener tidak putus) → tab asal tampil sudah
login. Bila rantai putus di hubungan opener/`postMessage`, perbaikannya di
handler popup (pertahankan opener, jangan perlakukan sebagai tab bebas).

**Risiko dikenal — blokir Google.** Google kadang menolak login dari browser
tanam dengan pesan "This browser or app may not be secure". Ini kebijakan
Google, bukan bug NovaCef, dan **belum diketahui** apakah menimpa NovaCef —
wajib diuji, bukan ditebak. Jalur cadangan bila diblokir, berurutan:
1. Samakan User-Agent dengan UA Chrome standar (UA bawaan CEF bisa memuat
   penanda yang memicu penolakan; mengganti UA adalah perbaikan pertama yang
   lazim dan murah).
2. Buka alur login di jendela Chrome-style tingkat atas (bukan kontrol
   tertanam) untuk sesi autentikasi saja, sesi tetap di profil yang sama.
3. Bila tetap diblokir: catat sebagai batas platform apa adanya — login
   dilakukan di Chrome asli Wandi; JANGAN mengarang solusi (mis. mematikan
   pemeriksaan keamanan Google) yang tidak ada.

**Verifikasi konkret di PC (matriks uji, login dilakukan Wandi sendiri).**
(a) Login Gmail langsung (mail.google.com) di profil uji; (b) satu situs
pihak ketiga dengan tombol "Masuk dengan Google" — hasil login kembali ke tab
asal dan tab asal tampil terlogin; (c) login muse.ai (jalur yang dipakai
gerbang b); (d) sesudah restart NovaCef, sesi-sesi itu masih login. Lolos =
(a) dan (b) berhasil tanpa pesan blokir; bila ada blokir, jalur cadangan di
atas dijalankan dan hasilnya dicatat apa adanya.

## Fitur 6 — Ganti ikon aplikasi

**Tujuan.** NovaCef sekarang masih berikon bawaan (default), diganti ikon
kustom Nova supaya dikenali di exe, shortcut Desktop, taskbar, dan Alt-Tab.

**Sumber desain — SUDAH ADA di repo.** Repo NovaBrowser memiliki `app.ico`
di root: logo Nova yang dipakai build Nova WebView2 (`/win32icon:app.ico` di
`build.bat`, dan `IconLocation` di `create_desktop_shortcut.bat`). Isinya
.ico multi-ukuran PNG: 16, 32, 48, 64, 256 px (5 entri). NovaCef belum
memakainya — `cef/NovaCef.csproj` baris `<ApplicationIcon />` masih kosong
dan form utama belum memasang `Icon`. Jadi pekerjaan ini terutama
*pemasangan*, bukan desain baru — KECUALI Wandi ingin ikon yang berbeda dari
Nova WebView2 (lihat pertanyaan terbuka).

**Pendekatan.** Set `ApplicationIcon` ke `app.ico` di `NovaCef.csproj`; muat
ikon yang sama sebagai `Icon` form utama; shortcut Desktop "NovaCef" diberi
`IconLocation` menunjuk ikon itu. Bila Wandi memilih ikon pembeda untuk lini
Chromium, sumbernya berkas .ico baru dengan set ukuran yang sama.
Penyempurnaan opsional: tambah ukuran 20/24/40 px yang belum ada di `app.ico`
saat ini, supaya ikon tajam di taskbar skala kecil — hanya bila dikerjakan
dari sumber gambar asli beresolusi tinggi, bukan upscale.

**Verifikasi konkret di PC.** Sesudah build terpasang: ikon exe di Explorer,
ikon shortcut Desktop, ikon taskbar saat app jalan, dan ikon Alt-Tab semuanya
menampilkan ikon Nova (bukan ikon default CefSharp/Windows), tajam di ukuran
kecil maupun besar.

---

## Urutan pengerjaan (milestone kecil)

| Tahap | Isi | Hasil terukur yang membuktikan lolos | Perkiraan* |
|---|---|---|---|
| **M3.0** | Verifikasi dasar ulang build M1 terpasang: ukur hidup formal T+6/30/60, inventaris keadaan ekstensi (`chrome://extensions`, folder profil) | NovaCef hidup ≥60 dtk pada pengukuran formal; keadaan ekstensi tercatat (terdaftar/belum, ukuran storage awal) | ±½ sesi |
| **M3.1** | Spike side panel (berbatas waktu): jawab 3 pertanyaan spike Fitur 1, tulis putusan opsi di dokumen pendek | Putusan tertulis berbasis bukti: opsi (a)/(b) yang dipakai dan alasannya | ±1 sesi |
| **M3.2** | Bangun side panel (opsi hasil spike) + uji gerbang (c) | Panel tampil dari tombol Nova; agen dijalankan Wandi dari panel; storage ekstensi terukur — gerbang (c) dinyatakan lolos/gagal dari angka, bukan kesan | ±1–2 sesi |
| **M3.3** | Profil: lencana/pemilih profil per tab + UI kelola profil (buat/ganti nama/hapus) tanpa batas keras | Uji 2 profil 1 jendela lolos (Fitur 2) + uji 10 profil lolos (Fitur 3) | ±1–2 sesi |
| **M3.4** | Split view beda profil | Uji Gmail dua akun dua sisi lolos tanpa kebocoran cookie (Fitur 4) | ±1–2 sesi |
| **M3.5** | Login Google web: matriks uji + perbaikan rantai popup/opener + (bila perlu) UA/jalur cadangan | Matriks (a)–(d) Fitur 5 tercatat hasilnya satu per satu; blokir Google — bila muncul — ditangani jalur cadangan dan dicatat | ±1 sesi (uji bisa mulai sejak M3.0) |
| **M3.6** | Ikon aplikasi (boleh diselipkan bersama build M3.2) | Ikon Nova tampil di exe/shortcut/taskbar/Alt-Tab di PC | ±¼ sesi |

\*Perkiraan kasar jumlah sesi kerja, BUKAN janji waktu — diberi label perkiraan
sesuai aturan: angka pasti hanya dari pengukuran nyata.

Catatan urutan: M3.5 pengujian bisa berjalan lebih awal (matriks ujinya tidak
menunggu fitur lain), tapi perbaikannya mengandalkan handler popup yang juga
disentuh M3.4 — urutan tabel di atas yang resmi. M3.6 sengaja bisa diselipkan
di build mana pun karena kecil dan tidak menyentuh logika.

## Pertanyaan / keputusan untuk Wandi

1. **Ikon:** pakai logo Nova yang sudah ada (`app.ico`, sama persis dengan
   Nova WebView2) — rekomendasi, identitas konsisten — ATAU ikon pembeda
   khusus lini Chromium supaya kedua Nova mudah dibedakan selama masa transisi?
   Bila pembeda: desainnya dari Wandi atau dibuatkan dulu untuk dipilih?
2. **Split view:** rasio boleh digeser bebas (splitter seret) atau dikunci
   50/50 seperti Nova lama?
3. **Side panel:** panel mengikuti profil tab yang sedang aktif (satu panel
   berganti isi mengikuti tab) — asumsi rencana ini — atau panel harus bisa
   dikunci ke satu profil tertentu?
4. **Uji login Google:** situs pihak ketiga apa yang paling penting buat Wandi
   untuk matriks uji Fitur 5(b)? (Gmail & muse.ai sudah masuk daftar; satu
   nama situs dari Wandi membuat ujinya tepat sasaran.)
5. **Bila spike side panel membuktikan opsi (b) mati dan opsi (a) yang jalan:**
   apakah panel host (a) diterima sebagai jalur resmi permanen, atau Wandi
   ingin berhenti dulu dan meninjau ulang arahnya pada titik itu?
