# Ringkasan Implementasi v1.8.11 — Split View (Tugas 3)

## Perubahan Kode
1. **`src/BrowserTab.cs`**:
   - Menambahkan event `public event Action<BrowserTab> PanelActivated;`.
   - Menghubungkan `this.Enter` dan `webView.GotFocus` untuk memicu `PanelActivated(this)` sehingga klik di dalam area halaman web panel mana pun otomatis mengaktifkan panel tersebut.

2. **`src/MainForm.cs`**:
   - Menambahkan state split view: `splitCount`, `splitSlots[4]`, `activeSplitSlot`, `slotWrappers[4]`, `slotContentHosts[4]`, `slotHeaderLabels[4]`.
   - Menambahkan tombol `btnSplit` (`◫ Split`) di `pnlNav` dan `LayoutNavBar()` dengan menu pilihan `Mode Tunggal (1)`, `Split 2 Panel`, `Split 3 Panel`, dan `Split 4 Panel`.
   - Mengimplementasikan `EnterSplitMode(int)`, `ExitSplitMode()`, `DetachAllSplitTabs()`, `BuildSplitLayout(int)`, `CreateSlotWrapper(int)`, `AssignTabToSlot(int, BrowserTab)`, `RenderSlotPlaceholder(int)`, `ShowSlotTabPicker(int, Control)`, dan `SetActiveSplitSlot(int)`.
   - Layout `SplitContainer` bersarang:
     - 2 panel: `[1 | 2]`
     - 3 panel: `[1 | 2/3]`
     - 4 panel: grid 2x2 (`0`=kiri-atas, `1`=kanan-atas, `2`=kiri-bawah, `3`=kanan-bawah)
   - Memperbarui `RegisterTab`, `SwitchToTab`, dan `CloseTab` agar sinkron dengan mode split, termasuk me-reparent `BrowserTab` tanpa mendispose, mengosongkan slot saat tab ditutup, keluar dari split bila sisa tab `<= 1`, dan memanggil `DetachAllSplitTabs()` sebelum membuang container split.

## Bump Versi ke `1.8.11`
- `src/MainForm.cs`: `APP_VERSION = "v1.8.11"`
- `version.json`: `"version": "1.8.11"`, `"apkVersionCode": 40`, `"releaseDate": "2026-12-02"`, changelog `1.8.11` ditambahkan di awal.
- `android/app/build.gradle`: `versionCode 40`, `versionName "1.8.11"`
- `README.md`: judul & badge diperbarui ke `v1.8.11`, bagian `### Versi v1.8.11 (Rilis Saat Ini)` ditambahkan di atas `### Versi v1.7.11`.

## Validasi
- `version.json` tervalidasi sebagai JSON valid (`version: 1.8.11`, `apkVersionCode: 40`).
- Keseimbangan kurung kurawal `{}` dan kurung `()` pada `src/MainForm.cs` dan `src/BrowserTab.cs` terverifikasi seimbang.
