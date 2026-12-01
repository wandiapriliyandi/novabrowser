# Ringkasan Tugas 1 — NovaBrowser v1.8.12

## Perubahan Utama (`src/MainForm.cs`)
- **Referensi SplitContainer & Guard**: Menambahkan field `splitOuter`, `splitInnerLeft`, `splitInnerRight`, serta `isAdjustingSplitters` untuk mencegah rekursi saat pembaruan `SplitterDistance`.
- **Helper Pemusatan 50/50**:
  - `CenterSplitter(SplitContainer sc)`: menghitung target `(sc.Width - sc.SplitterWidth) / 2` untuk orientasi vertikal atau `(sc.Height - sc.SplitterWidth) / 2` untuk orientasi horizontal, melakukan clamp ke rentang valid `[Panel1MinSize, total - SplitterWidth - Panel2MinSize]`, dan memperbarui `SplitterDistance` hanya jika berbeda.
  - `CenterAllSplitters()`: memusatkan semua `SplitContainer` aktif (`splitOuter`, `splitInnerLeft`, `splitInnerRight`).
- **Event Hook & Layout Awal**:
  - Setiap `SplitContainer` di `BuildSplitLayout` di-hook ke `SizeChanged` (`OnSplitContainerSizeChanged`) dan `SplitterMoved` (`OnSplitContainerMoved` via `BeginInvoke`) agar rasio tetap 50/50 saat resize maupun jika user menggeser splitter.
  - `EnterSplitMode` memanggil `CenterAllSplitters()` setelah `pnlBrowserHost.ResumeLayout(true)` dan menjadwalkan `BeginInvoke(new Action(CenterAllSplitters))`.
- **Cleanup Aman**: `DisposeSplitContainers()` melepas handler `SizeChanged` dan `SplitterMoved`, men-null-kan field, dan men-dispose container sebelum `pnlBrowserHost.Controls.Clear()` pada `EnterSplitMode` dan `ExitSplitMode` tanpa men-dispose `BrowserTab`.

## Bump Versi `v1.8.12`
- `src/MainForm.cs`: `APP_VERSION = "v1.8.12"`
- `version.json`: `version` `"1.8.12"`, `apkVersionCode` `41`, `releaseDate` `"2026-12-02"`, entri changelog `1.8.12` ditambahkan di awal.
- `android/app/build.gradle`: `versionCode 41`, `versionName "1.8.12"`
- `README.md`: judul, badge, dan bagian `Versi v1.8.12 (Rilis Saat Ini)` diperbarui.
