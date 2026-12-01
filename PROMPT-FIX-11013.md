Kerjakan HANYA v1.10.13 NovaBrowser di folder ini. Jangan push/git. Basis v1.10.12 (versionCode 43). Baca dulu src/ExtensionManager.cs, src/ProfileManager.cs, src/BrowserTab.cs (baris ~145), src/MainForm.cs (baris ~713). Kode harus kompatibel C# 5 (csc .NET Framework 4): TANPA string interpolation, TANPA null-conditional ?., TANPA out var, TANPA expression-bodied member, TANPA nameof.

FITUR: Ekstensi GLOBAL untuk semua profil (PC saja). Sekarang ekstensi per profil (extensions.json + folder extensions di userDataFolder tiap profil). Ubah menjadi SATU registry global di level aplikasi.

RANCANGAN WAJIB:
1. ProfileManager.cs — tambah properti statis:
   - AppDataRoot: folder induk ProfilesDirectory (Path.GetDirectoryName dari ProfilesDirectory), fallback ke ProfilesDirectory bila null.
   - GlobalExtensionsDirectory = Path.Combine(AppDataRoot, "extensions")
   - GlobalExtensionsRegistryPath = Path.Combine(AppDataRoot, "extensions.json")
   - GlobalExtensionsStatePath = Path.Combine(AppDataRoot, "extensions-state.json")
   Folder global berada di root data NovaBrowser (%LocalAppData%\NovaBrowser), DI LUAR folder profiles, supaya tidak dianggap profil oleh GetAvailableProfiles.

2. ExtensionManager.cs:
   - GetRegistryPath(userDataFolder) SEKARANG mengembalikan registry GLOBAL (ProfileManager.GlobalExtensionsRegistryPath). GetExtensionsRoot(userDataFolder) mengembalikan folder GLOBAL. Tambah GetGlobalRegistryPath() dan GetGlobalExtensionsRoot() tanpa parameter.
   - LoadRegistry(userDataFolder): jalankan MIGRASI dulu (sekali per proses cukup, pakai flag statis + lock), lalu baca registry global. MIGRASI: gabungkan (a) isi registry global yang sudah ada, (b) registry per profil LAMA dari SEMUA profil di ProfileManager.ProfilesDirectory (tiap <profil>\extensions.json), (c) folder berisi manifest.json yang ditemukan di <profil>\extensions\* walau tidak terdaftar. Untuk entri lama yang foldernya di dalam folder extensions milik profil: SALIN foldernya ke folder global (CopyDirectoryRecursive yang sudah ada) dengan nama basename yang sama; bila basename itu SUDAH ada di folder global, anggap ekstensi yang sama — JANGAN dobel, cukup pakai folder global yang ada. Entri yang sudah berupa path global dipakai apa adanya. Hasil akhir disimpan ke registry global (SaveRegistry versi global), tanpa dobel (perbandingan OrdinalIgnoreCase). File per profil lama JANGAN dihapus (fallback baca-saja). Migrasi tidak boleh melempar exception keluar (bungkus try/catch).
   - SaveRegistry(userDataFolder, folders): tulis ke registry GLOBAL.
   - Keadaan enable/disable GLOBAL: file extensions-state.json global berisi objek JSON {"<path folder>": true/false}. Tambah GetGlobalEnabled(folder, defaultValue) dan SetGlobalEnabled(folder, enabled) dengan parser/serializer JSON sederhana sekelas helper yang sudah ada (tanpa library eksternal). 
   - EnsureProfileExtensionsLoadedAsync: tetap dipanggil per environment profil dengan folder GLOBAL yang sama (AddBrowserExtensionAsync per profil seperti biasa). Sesudah ekstensi berhasil ditambah (atau sudah ada secara persisten di profil itu), terapkan keadaan enable global via EnableAsync bila berbeda.
   - InstallFromFolderAsync: salin ke folder GLOBAL, simpan ke registry GLOBAL, keadaan awal enabled=true dicatat di state global. Ekstensi yang dipasang dari profil mana pun langsung terdaftar global (profil lain memuatnya saat environment-nya start / tab baru dibuat).
   - RemoveAsync: bila folderPath null/kosong, tentukan folder lewat ResolveExtensionFolder(ext, userDataFolder). Hapus dari registry GLOBAL, hapus entri state-nya, hapus folder globalnya, bersihkan loadedInProcess untuk SEMUA userDataFolder, lalu ext.RemoveAsync() untuk profil saat ini.
   - ExtensionManagerForm: judul menjadi "Ekstensi Chrome (Global — Semua Profil)"; teks lblNote ditambah kalimat bahwa ekstensi berlaku untuk SEMUA profil; dialog konfirmasi hapus menyebut "dari semua profil"; handler Toggle selain SetEnabledAsync juga SetGlobalEnabled(folder hasil ResolveExtensionFolder, keadaan baru). Tombol Run dan logika side panel TIDAK berubah perilakunya.

3. JANGAN ubah BrowserTab.cs / MainForm.cs selain yang mutlak perlu (seharusnya tidak perlu: keduanya meneruskan userDataFolder dan ExtensionManager yang menyelesaikan path global). Android TIDAK diubah selain gradle versi.

4. Bump versi v1.10.13 (PATCH, angka lain tidak reset; versionCode 43 -> 44):
   - src/MainForm.cs: APP_VERSION = "v1.10.13"
   - version.json: version "1.10.13", apkVersionCode 44, releaseDate "2026-12-02", changelog DIAWALI entri: "1.10.13: Ekstensi Chrome kini GLOBAL untuk semua profil (PC) — satu registry bersama di root data NovaBrowser di luar folder profil; pasang dari profil mana pun langsung terdaftar & berjalan di semua profil yang ada, profil baru otomatis ikut memuat; enable/disable & hapus dari profil mana pun berlaku untuk semua profil (satu daftar, satu keadaan enable yang tersimpan global); migrasi otomatis menggabungkan ekstensi per profil lama (termasuk Muse from Meta di profil Default) ke registry global tanpa dobel, file per profil lama ditinggal sebagai fallback baca-saja; side panel + tombol Run tetap bekerja dari profil mana pun; sesi/data ekstensi per WebView2 environment tetap terpisah per profil seperti biasa. Android tidak berubah selain nomor versi." Riwayat changelog lama dipertahankan persis.
   - android/app/build.gradle: versionCode 44, versionName "1.10.13"
   - README.md: judul & badge -> v1.10.13, bagian changelog baru "Versi v1.10.13 (Rilis Saat Ini)" berisi fitur global di atas; label "(Rilis Saat Ini)" di v1.10.12 dicabut; di bagian v1.9.12 kata "per profil" untuk registry boleh diberi catatan singkat bahwa sejak v1.10.13 menjadi global.

5. Tulis RINGKASAN-11013.md: perubahan per file, cara migrasi bekerja, batas jujur (profil lain yang sedang berjalan memuat ekstensi baru saat environment/tab barunya start; enable/disable profil lain diterapkan saat ekstensi dimuat di profil itu).

Selesai: laporkan ringkas file yang diubah. Jangan menjalankan git, jangan push.
