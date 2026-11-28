# Ringkasan Perbaikan Profil Android (v1.7.4)

## Daftar File yang Diubah

1. **`android/app/src/main/java/com/novalite/browser/ProfileManager.java`**
   - Mengganti `.apply()` menjadi `.commit()` pada `setActiveProfile(...)` dan `saveProfiles(...)` untuk memastikan penulisan `SharedPreferences` (`novalite_profiles`) tersimpan secara sinkron sebelum proses aplikasi dimatikan oleh `Process.killProcess()`.
   - Menambahkan method publik `getActiveProfileName(Context context)` yang mencari nama profil aktif dari `getProfiles(context)` berdasarkan `getActiveProfileId(context)`, dengan fallback `"Default"`.

2. **`android/app/src/main/java/com/novalite/browser/MainActivity.java`**
   - Mengatur teks tombol `btnProfile` di `initViews()` menjadi `"👤 " + ProfileManager.getActiveProfileName(this)` sambil mempertahankan pewarnaan latar untuk profil non-Default.
   - Mengatur `txtTabProfile` pada setiap kartu tab (`item_tab_card`) dengan teks `"Profil: " + activeProfileName` dan warna teks sesuai `profColor`.

3. **`android/app/src/main/res/layout/activity_main.xml`**
   - Mengubah `android:layout_width` pada `btnProfile` dari `"30dp"` menjadi `"wrap_content"`, serta menambahkan `android:minWidth="30dp"`, `android:paddingStart="6dp"`, dan `android:paddingEnd="6dp"`.

4. **`android/app/src/main/res/layout/item_tab_card.xml`**
   - Menambahkan `TextView` baru dengan id `@+id/txtTabProfile` setelah `txtTabUrl` untuk menampilkan nama profil aktif pada kartu tab.

5. **`src/MainForm.cs`**, **`android/app/build.gradle`**, **`version.json`**, **`README.md`**
   - Menaikkan versi aplikasi dari `1.7.3` ke `1.7.4` (`apkVersionCode` dari `31` ke `32` di `android/app/build.gradle` dan `version.json`), serta menambahkan entri changelog `1.7.4` di `version.json`.
