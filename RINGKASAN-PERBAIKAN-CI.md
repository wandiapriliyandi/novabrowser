# Ringkasan Perbaikan CI Build Android (`v1.7.2`)

## Masalah (CI Run `46123639720`)
Build Android di GitHub Actions gagal karena 6 error kompilasi `javac` pada `android/app/src/main/java/com/novalite/browser/MainActivity.java`:
1. Duplikasi method `onResume()` (baris 385 dan 1064).
2. Class `EditText` tidak ditemukan (kurang `import android.widget.EditText;`).
3. Variable `CookieManager` tidak ditemukan (kurang `import android.webkit.CookieManager;`).
4. Variable `WebStorage` tidak ditemukan (kurang `import android.webkit.WebStorage;`).

## Perbaikan yang Dilakukan
- **`android/app/src/main/java/com/novalite/browser/MainActivity.java`**:
  - Menambahkan import `android.webkit.CookieManager`, `android.webkit.WebStorage`, dan `android.widget.EditText`.
  - Menggabungkan kedua method `onResume()` menjadi satu `onResume()` dengan satu panggilan `super.onResume()`, lalu menjalankan `updateVpnIndicator()` serta `wv.onResume()` dan `wv.resumeTimers()` bila `getActiveWebView()` tidak `null`.
- **Kenaikan Versi (PATCH `1.7.1` -> `1.7.2`)**:
  - `src/MainForm.cs`: `APP_VERSION = "v1.7.2"`.
  - `android/app/build.gradle`: `versionName "1.7.2"`, `versionCode 30`.
  - `version.json`: `version` `"1.7.2"`, `apkVersionCode` `30`, `releaseDate` `"2026-11-28"`, serta catatan perbaikan build Android pada `changelog`.
  - `README.md`: Pembaruan badge/judul ke `v1.7.2` dan penambahan catatan rilis `v1.7.2`.
