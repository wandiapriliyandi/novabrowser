# Ringkasan NovaBrowser v1.10.15 (2 Des 2026)

## Tugas
Perbaiki tombol ▶ Run ekstensi di profil non-asal. Bukti foto Wandi 03:20 WIB: di profil "91", klik ▶ Run pada "Muse from Meta" di side panel menampilkan "Folder ekstensi tidak dapat dipastikan dari daftar profil ini, jadi halaman UI-nya tidak dapat dibuka otomatis." — kata Wandi "begini semua" (semua profil selain tempat ekstensi awal terpasang). Perintah "gas" 03:21 WIB. agy kuota habis — ditulis langsung Muse.

## Akar
- Tombol Run dibuat v1.10.12: `ResolveExtensionFolder` menyelesaikan folder dari daftar ekstensi profil aktif, dengan skor nama saja (3/2), tanpa bukti ID, dan menyerah (null) bila kandidat seri >1, jumlah folder != 1, dan folder ber-UI != 1.
- Sejak v1.10.13 ekstensi bersifat GLOBAL (registry bersama di root data NovaBrowser), dan v1.10.14 mempertahankan key manifest (ID resmi Muse from Meta = jnakhhjmpmoohbjgfccbccfoifnmbdjd) — tetapi jalur Run tidak pernah memakai bukti ID itu dan tidak menormalisasi entri registry global.
- Uji cermin logika (Python, meniru persis algoritma lama vs baru) membuktikan logika LAMA mengembalikan null pada tiga keadaan yang cocok dengan laporan: (B) entri registry hanya nama folder relatif → tidak ditemukan dari profil lain; (C) salinan dobel lama seri (nama + UI sama, satu folder .bak basi) → seri tanpa pemecah; (F) entri registry menunjuk folder yang sudah tidak ada padahal folder global nyata ada → tidak ada pindai folder global.

## Perbaikan (src/ExtensionManager.cs)
1. Jalur Run kini menyelesaikan folder dari registry GLOBAL saja: `CollectGlobalCandidateFolders()` = entri registry global yang dinormalisasi (`NormalizeGlobalRegistryEntry`: path absolut dipakai langsung; nama folder saja diselesaikan terhadap folder extensions global di root data NovaBrowser) + pindai langsung folder extensions global sebagai jaring pengaman. Parameter userDataFolder dipertahankan untuk kompatibilitas tetapi sengaja tidak menentukan hasil — profil aktif ("91" atau profil mana pun) tidak lagi berpengaruh.
2. `ResolveExtensionFolder` ditulis ulang: skor bukti terkuat = ID resmi dari "key" manifest (`ComputeExtensionId`) cocok dengan ext.Id (100), lalu nama manifest/_locales (50), lalu nama folder/saling memuat (20). Seri dipecahkan `PickBestFolder`: utamakan ID key cocok + punya halaman UI (side_panel/popup/options), bukan folder .bak, path terpendek. Fallback tetap: satu-satunya folder global / satu-satunya folder ber-UI. Null hanya bila folder global benar-benar tidak ada/tidak cocok.
3. Pesan gagal baru hanya untuk keadaan itu dan MENYEBUT folder yang dicari: folder extensions global + registry global (`DescribeGlobalRunSearch`), termasuk nama & ID ekstensi. Pesan ambigu lama dihapus dari kode.
4. `RunExtensionInSidePanelAsync` (MainForm) tidak berubah perilakunya — ia menampilkan URL/pesan dari form; resolusi foldernya kini global lewat form + manager di atas. Toggle/Remove/EnsureProfileExtensionsLoaded yang memakai resolver yang sama ikut membaik.

## Uji logika (kasus persis foto)
- Profil aktif "91", Muse from Meta hanya terdaftar global, ada ekstensi global lain ber-UI: logika baru → folder muse-from-meta terpilih, UI path = panel/index.html → URL chrome-extension://<ID>/panel/index.html terbuka di side panel. PASS.
- Kasus B/C/D/E/F di atas: semua PASS (lama gagal di B/C/F, baru berhasil; E tetap null secara jujur).

## Batas kejujuran
- Kesimpulan koneksi TIDAK berubah: native host com.meta.muse.endo memang tidak ada di PC (investigasi 03:08–03:19 WIB) — v1.10.15 hanya memperbaiki resolusi folder Run agar panel UI terbuka dari profil mana pun, BUKAN mengklaim Muse jadi terhubung.
- Kompilasi final dibuktikan CI windows-latest (tidak ada kompiler C# di VM Muse); uji klik Run langsung di PC tetap langkah Wandi sesudah update.

## Versi
- PATCH v1.10.15, versionCode 46 (komponen lain tidak reset). Berkas: src/ExtensionManager.cs, src/MainForm.cs (APP_VERSION), version.json, android/app/build.gradle, README.md, RINGKASAN-11015.md.
