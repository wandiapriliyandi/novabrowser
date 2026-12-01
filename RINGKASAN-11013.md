# Ringkasan Implementasi NovaBrowser v1.10.13

## Perubahan yang Dilakukan
1. **`src/ProfileManager.cs`**:
   - Properti statis baru: `AppDataRoot` (induk `ProfilesDirectory`), `GlobalExtensionsDirectory` (`<root>\extensions`), `GlobalExtensionsRegistryPath` (`<root>\extensions.json`), `GlobalExtensionsStatePath` (`<root>\extensions-state.json`) — semua di root data NovaBrowser (`%LocalAppData%\NovaBrowser`), DI LUAR folder `profiles`, jadi tidak dianggap profil oleh `GetAvailableProfiles`.
2. **`src/ExtensionManager.cs`**:
   - `GetRegistryPath`/`GetExtensionsRoot` kini menyelesaikan ke lokasi GLOBAL; ditambah `GetGlobalRegistryPath()`/`GetGlobalExtensionsRoot()`.
   - **Migrasi otomatis** (`EnsureMigration`, sekali per proses, best-effort tanpa exception keluar): menggabungkan registry global yang ada + registry per profil lama dari SEMUA profil (`<profil>\extensions.json`) + folder bermanifest yang ditemukan di `<profil>\extensions\*`; folder lama disalin ke folder global dengan basename sama, basename yang sudah ada di global dianggap ekstensi yang sama (tanpa dobel — termasuk `muse-from-meta` milik profil Default); file per profil lama TIDAK dihapus (fallback baca-saja).
   - **Keadaan enable global**: `extensions-state.json` (`{"<folder>": true/false}`) lewat `GetGlobalEnabled`/`SetGlobalEnabled`/`RemoveGlobalEnabled`; diterapkan di `EnsureProfileExtensionsLoadedAsync` sesudah `AddBrowserExtensionAsync` per environment profil, dicatat saat install (true), toggle panel, dan Run.
   - `InstallFromFolderAsync`: salin ke folder GLOBAL + registry GLOBAL; folder sumber yang sudah di dalam folder global dipakai apa adanya tanpa salinan dobel.
   - `RemoveAsync`: folder ditentukan dari registry global bila tidak diberikan (`ResolveExtensionFolder`), lalu dihapus dari registry global + state + folder global + tanda loaded semua profil, dan `ext.RemoveAsync()` untuk profil saat ini. Perbaikan ikutannya: jalur hapus dari panel sebelumnya meneruskan folder null sehingga registry per profil tidak pernah dibersihkan — sekarang benar-benar dibersihkan (global).
   - `ExtensionManagerForm`: judul "Ekstensi Chrome (Global — Semua Profil)", catatan panel menyebut berlaku untuk SEMUA profil, konfirmasi hapus menyebut "dari SEMUA profil".
   - `BrowserTab.cs`/`MainForm.cs` tidak diubah selain versi: keduanya meneruskan `userDataFolder` dan `ExtensionManager` yang menyelesaikan path global; side panel + tombol Run bekerja apa adanya dari profil mana pun.
3. **Bump Versi `v1.10.13`** (PATCH, komponen lain tidak reset; versionCode 43 -> 44):
   - `MainForm.APP_VERSION = "v1.10.13"`, `version.json` (`version: "1.10.13"`, `apkVersionCode: 44`, `releaseDate: "2026-12-02"`, entri changelog 1.10.13 di awal), `android/app/build.gradle` (`versionCode 44`, `versionName "1.10.13"`), `README.md`.

## Cara Kerja Sesudah Perubahan
- Satu daftar global: pasang dari profil mana pun -> folder tersalin ke folder global + tercatat di registry global -> profil lain memuatnya saat environment-nya start / tab baru dibuat (panggilan `EnsureProfileExtensionsLoadedAsync` yang sudah ada per tab); profil BARU otomatis ikut karena registry dibaca dari lokasi global.
- `AddBrowserExtension` tetap dipanggil untuk tiap environment profil dengan folder yang sama; sesi/data ekstensi per profil tetap terpisah seperti biasa.

## Batas Jujur
- Profil yang environment-nya SUDAH berjalan tidak memuat ekstensi yang baru dipasang dari profil lain sampai tab/environment baru dibuat atau aplikasi dimulai ulang; enable/disable di profil lain diterapkan saat ekstensi dimuat di profil itu (keadaan globalnya tersimpan dan pasti diterapkan pada muatan berikutnya).
- Penghapusan memanggil `RemoveAsync` pada profil yang sedang membuka panel; profil lain berhenti memuat ekstensi itu pada start berikutnya karena folder global + entri registry-nya sudah hilang.

## Catatan Produksi
- agy dicek dulu sesuai perintah: tes Low singkat sempat menjawab, tetapi run tugas nyata langsung `RESOURCE_EXHAUSTED` (reset ±156 jam, ±8 Des) — sesuai aturan, implementasi ditulis langsung oleh Muse (seperti bagian frame-ancestors v1.10.12), tanpa High.
