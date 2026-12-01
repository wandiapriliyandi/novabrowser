# Ringkasan Perubahan v1.7.10 (Tugas 1)

## Perubahan Kode (`src/MainForm.cs`)
1. **Hapus Scrollbar Horizontal & Scroll Roda Mouse di Bar Tab**:
   - Mengubah `pnlTabs.AutoScroll = false`.
   - Menghapus pendaftaran `pnlTabs.MouseWheel += PnlTabs_MouseWheel;` serta method `PnlTabs_MouseWheel` dan `HookTabWheel` beserta pemanggilannya.
2. **Lebar Tab Dinamis**:
   - Menambahkan field `currentTabWidth` (default `160`) dan helper `CalculateTabWidth()`.
   - Menghitung lebar tersedia (`pnlTabs.ClientSize.Width - fixedControlsWidth`), dibagi jumlah tab, dikurangi `3px` margin kanan, lalu di-clamp antara `60px` (min) dan `200px` (maks).
   - Menerapkan `tabWidth` ke `tabBtn.Width`, posisi `btnClose` (`tabWidth - 22`), serta `lblTab.Width` (`Math.Max(10, tabWidth - textX - 24)`) dengan `AutoEllipsis = true`.
   - Menghapus pemotongan judul manual `Substring(0, 14) + ".."`.
3. **Resize Tanpa Flicker**:
   - Menambahkan handler `pnlTabs.Resize` yang hanya memanggil `RebuildTabBar()` jika `CalculateTabWidth() != currentTabWidth`.
4. **Drag Tab Reorder Dipertahankan**:
   - Memperbarui `AttachTabDragHandlers`: `contentX` dihitung menggunakan `pnlTabs.Padding.Left` (tanpa `AutoScrollPosition.X`), dan `slotWidth = Math.Max(1, currentTabWidth + 3)`.

## Bump Versi ke `v1.7.10`
- `src/MainForm.cs`: `APP_VERSION = "v1.7.10"`
- `version.json`: `"version": "1.7.10"`, `"apkVersionCode": 38`, `"releaseDate": "2026-12-02"`, dan entri changelog `1.7.10` di awal.
- `android/app/build.gradle`: `versionCode 38`, `versionName "1.7.10"`.
- `README.md`: badge & judul ke `v1.7.10`, menambah bagian `### Versi v1.7.10 (Rilis Saat Ini)` di atas `v1.7.9`.
