# Ringkasan Implementasi Warna Tab per Profil (v1.7.1)

Implementasi ini menambahkan **warna khas deterministik per profil** pada **PC (C# WinForms)** dan **Android (Java WebView)**, serta menaikkan versi aplikasi dari `v1.7.0` ke `v1.7.1`.

---

## 1. File yang Diubah
- **PC**:
  - `src/ProfileManager.cs` — Menambah `GetProfileColor(string profileName)` dengan palet 12 warna pastel/jelas dan `BlendColor()`.
  - `src/BrowserTab.cs` — Menambah properti `ProfileName` agar setiap tab mengingat profil asalnya.
  - `src/MainForm.cs` — Mewarnai tab di `RebuildTabBar()` (strip aksen kiri 4px + latar belakang ter-tint lebih kuat untuk tab aktif, teks tetap kontras), memberi aksen warna pada `cmbProfile` & `btnAddProfile` lewat `UpdateProfileAccent()`, serta menaikkan `APP_VERSION` ke `"v1.7.1"`.
- **Android**:
  - `android/app/src/main/java/com/novalite/browser/ProfileManager.java` — Menambah `getProfileColor(String profileId)` (12 warna hex `int` setara PC) dan `blendColor()`.
  - `android/app/src/main/res/layout/item_tab_card.xml` — Menambah `viewProfileStrip` (strip aksen 3dp di atas kartu tab).
  - `android/app/src/main/java/com/novalite/browser/MainActivity.java` — Memberi aksen warna profil aktif pada `btnProfile` di toolbar dan pada kartu tab (`viewProfileStrip`, `txtTabBadge`, dan latar kartu lebih kuat untuk tab aktif) di `showTabSwitcher()`.
  - `android/app/build.gradle` — Menaikkan `versionName` ke `"1.7.1"` dan `versionCode` ke `29`.
- **Metadata & Dokumentasi**:
  - `version.json` — Memperbarui `version` (`"1.7.1"`), `apkVersionCode` (`29`), `releaseDate` (`"2026-11-28"`), dan `changelog` gabungan.
  - `README.md` — Memperbarui referensi versi ke `1.7.1`.

---

## 2. Cara Warna Dipilih
- Profil `"Default"` (atau kosong) menggunakan warna netral bawaan tema (`#334155`).
- Profil lainnya di-hash secara deterministik menggunakan algoritma **FNV-1a 32-bit** pada nama/ID profil (lowercase, trimmed) sehingga selalu menghasilkan indeks yang sama di setiap sesi/proses pada palet 12 warna (Sky Blue, Emerald, Orange, Violet, Pink, Yellow, Teal, Coral Red, Indigo, Lime, Fuchsia, Cyan).

---

## 3. Di Mana Warna Tampil
- **PC**: Strip aksen kiri dan latar belakang masing-masing tab di `pnlTabs` (tab aktif lebih pekat), serta latar `cmbProfile` dan `btnAddProfile` sesuai profil aktif.
- **Android**: Latar tombol `btnProfile` di toolbar atas, serta strip atas, badge nomor tab, dan latar kartu di tab switcher (`item_tab_card.xml`).
