# Investigasi Teknis NovaBrowser (v1.7.9 -> v1.7.10 / v1.7.11 / v1.8.11)

Dokumen hasil investigasi kode saat ini (`src/MainForm.cs`, `src/BrowserTab.cs`) tanpa mengubah kode produksi.

---

## TUGAS 1 (v1.7.10): Tab Bar Tanpa Scrollbar Horizontal + Lebar Tab Dinamis

### Kondisi Saat Ini
- `src/MainForm.cs:48, 159-167`: `pnlTabs` adalah `FlowLayoutPanel` dengan `WrapContents = false`, `AutoScroll = true`, `Height = 36`, `Padding = new Padding(6, 4, 6, 0)`, serta event `pnlTabs.MouseWheel += PnlTabs_MouseWheel` (`:167`).
- `src/MainForm.cs:502-581`: `RebuildTabBar()` membuat setiap `tabBtn` dengan lebar tetap `Width = 160` (`:520`), `Margin = new Padding(0, 0, 3, 0)` (`:522`), pemotongan judul manual `if (title.Length > 16) title = title.Substring(0, 14) + ".."` (`:538`), `lblTab.Width = 136 - textX - 4` (`:545`), `btnClose.Location = new Point(136, 5)` (`:560`), lalu memanggil `HookTabWheel(pnlTabs)` (`:580`).
- `src/MainForm.cs:583-603`: `PnlTabs_MouseWheel` dan `HookTabWheel` menangani scroll horizontal via roda mouse.
- `src/MainForm.cs:605-640`: `AttachTabDragHandlers` menghitung posisi drag dengan `AutoScrollPosition.X` (`:619`) dan lebar slot statis `163` (`:620`: `int target = contentX / 163;`).

### Perubahan yang Diusulkan
1. **Hapus Scroll & MouseWheel**:
   - `src/MainForm.cs:164`: Ubah `AutoScroll = false`.
   - `src/MainForm.cs:167`: Hapus `pnlTabs.MouseWheel += PnlTabs_MouseWheel;`.
   - `src/MainForm.cs:580`: Hapus pemanggilan `HookTabWheel(pnlTabs);`.
   - `src/MainForm.cs:583-603`: Hapus method `PnlTabs_MouseWheel` dan `HookTabWheel`.
2. **Hitung Lebar Tab Dinamis (`src/MainForm.cs`)**:
   - Tambah field `private int currentTabWidth = 160;` untuk dipakai bersama antara `RebuildTabBar()` dan `AttachTabDragHandlers()`.
   - Di `BuildUI()` (`:166`): tambahkan `pnlTabs.Resize += (s, e) => { if (tabs.Count > 0) RebuildTabBar(); };` (opsional: cek jika lebar baru sama dengan `currentTabWidth` untuk menghindari rebuild berulang saat resize).
   - Di `RebuildTabBar()` (`:502`):
     - Hitung lebar kontrol kanan yang selalu tampil (`btnNewTab`, `cmbProfile`, `btnAddProfile`, `btnRenameProfile`, `btnDeleteProfile` beserta `Margin.Horizontal` masing-masing, total ~276px + `pnlTabs.Padding.Horizontal` 12px).
     - `int available = Math.Max(0, pnlTabs.ClientSize.Width - fixedControlsWidth);`
     - `int tabWidth = (available / Math.Max(1, tabs.Count)) - 3;` (3px = `Margin.Right` tab).
     - Clamp: `tabWidth = Math.Max(60, Math.Min(200, tabWidth));` dan simpan ke `currentTabWidth = tabWidth;`.
   - Terapkan `tabWidth` ke komponen tab:
     - `tabBtn.Width = tabWidth;` (`:520`).
     - `btnClose.Location = new Point(tabWidth - 22, 5);` (`:560`).
     - Hapus pemotongan string manual `:538` (`Substring(0, 14)`).
     - `lblTab`: set `Width = Math.Max(10, tabWidth - textX - 24)` (`:545`) dan tambahkan `AutoEllipsis = true` agar WinForms memotong teks rapi (`...`) sesuai lebar piksel aktual.
3. **Pertahankan Drag Tab Reorder (`src/MainForm.cs:619-620`)**:
   - Ubah `:619`: `int contentX = pnlTabs.PointToClient(cur).X - pnlTabs.Padding.Left;` (tidak lagi memakai `pnlTabs.AutoScrollPosition.X`).
   - Ubah `:620`: `int slotWidth = Math.Max(1, currentTabWidth + 3); int target = contentX / slotWidth;`.

### Risiko & Mitigasi
- **Kontrol kanan terpotong saat tab sangat banyak**: Jika tab > ~20 di layar sempit, `tabs.Count * 63 + fixedControlsWidth > pnlTabs.ClientSize.Width`. Karena `AutoScroll = false`, `btnNewTab` dan `cmbProfile` bisa terdorong keluar layar. *Mitigasi*: Pisahkan kontrol kanan (`btnNewTab`, `cmbProfile`, tombol profil) ke panel `Dock = DockStyle.Right` tersendiri di dalam baris tab, dan biarkan `pnlTabs` (`Dock = DockStyle.Fill`) khusus menampung tombol tab.
- **Flicker saat resize jendela**: Memanggil `RebuildTabBar()` di setiap event `Resize` bisa berkedip. *Mitigasi*: Hitung dulu `newTabWidth` di handler `Resize`; panggil `RebuildTabBar()` hanya jika `newTabWidth != currentTabWidth`.

---

## TUGAS 2 (v1.7.11): Perbaikan Popup "Sign in with Google" Blank

### Analisis Akar Masalah
1. **Handler saat ini (`src/BrowserTab.cs:178-181`)**:
   ```csharp
   webView.CoreWebView2.NewWindowRequested += (s, e) => {
       e.Handled = true;
       mainForm.AddNewTab(e.Uri, true, this.profileManager);
   };
   ```
   - `e.Handled = true` memang diset, tetapi `e.NewWindow` **tidak pernah diisi** dengan objek `CoreWebView2` baru.
   - Alur OAuth seperti "Sign in with Google" bergantung pada `window.opener` dan `window.postMessage` (atau popup yang dibuka dengan `window.open("", ...)` lalu dinavigasi oleh script). Karena `e.NewWindow` diabaikan dan hanya membuka tab terpisah via `AddNewTab(e.Uri, ...)`, hubungan `window.opener` putus dan script popup tidak terpasang ke WebView mana pun.
2. **Masalah `e.Uri` kosong / `about:blank` & navigasi awal (`src/BrowserTab.cs:64, 114-118`)**:
   - Jika popup dibuka via script (`window.open('', '_blank')`), `e.Uri` bisa kosong atau `"about:blank"`.
   - Di `BrowserTab` constructor (`:64`), `initialUrl` kosong diubah menjadi `"about:blank"`, lalu `InitializeWebView()` (`:114-118`) memanggil `NavigateToHomepage()` untuk `"about:blank"`, menimpa konten popup.
   - Untuk popup `NewWindowRequested`, WebView2 sendiri yang akan menavigasi `e.NewWindow` setelah `deferral.Complete()`. Jika `BrowserTab` ikut memanggil `Navigate(pendingUrl)` atau `NavigateToHomepage()`, terjadi race yang merusak navigasi OAuth.
3. **Operasi Async tanpa `e.GetDeferral()`**:
   - `EnsureCoreWebView2Async(environment)` bersifat `async`. Tanpa `var deferral = e.GetDeferral();`, event `NewWindowRequested` langsung selesai sebelum `e.NewWindow` sempat diisi.
4. **Urutan Attach di `AddNewTab` (`src/MainForm.cs:425-467`)**:
   - `AddNewTab` membuat `new BrowserTab(...)` (yang langsung memanggil `InitializeWebView()` secara `async void` di constructor `:68`), baru kemudian memanggil `SwitchToTab(tabs.Count - 1)` (`:463`) untuk menambahkan `BrowserTab` ke `pnlBrowserHost`.
   - Untuk popup, `BrowserTab` harus sudah di-attach ke `pnlBrowserHost` (`switchToNew = true`) dan `EnsureCoreWebView2Async(environment)` harus selesai dengan `CoreWebView2Environment` profil yang **sama** (`envCache` di `src/BrowserTab.cs:11, 80-105`) sebelum `e.NewWindow` diset dan `deferral.Complete()` dipanggil.

### Perubahan yang Diusulkan
1. **`src/BrowserTab.cs`**:
   - Tambah field `private bool isPopupMode = false;` dan `private TaskCompletionSource<CoreWebView2> coreReadyTcs = new TaskCompletionSource<CoreWebView2>();`.
   - Tambah constructor/parameter opsional `bool isPopup = false` (`:60`): set `this.isPopupMode = isPopup;`.
   - Di `InitializeWebView()` (`:107-121`):
     - Setelah `await webView.EnsureCoreWebView2Async(environment);`, `ConfigureSettings();`, `HookEvents();`, `isInitialized = true;`:
     - Bungkus navigasi awal (`:114-118`) dengan `if (!isPopupMode) { ... }` agar tab popup tidak menimpa navigasi WebView2 dengan `NavigateToHomepage()`.
     - Panggil `coreReadyTcs.TrySetResult(webView.CoreWebView2);` (dan di blok `catch`: `coreReadyTcs.TrySetResult(null);`).
   - Tambah method `public Task<CoreWebView2> WaitForCoreWebView2Async() => coreReadyTcs.Task;`.
   - Tambah event `public event Action<BrowserTab> CloseRequested;` dan hook `webView.CoreWebView2.WindowCloseRequested += (s, e) => CloseRequested?.Invoke(this);` di `HookEvents()` agar `window.close()` setelah OAuth selesai menutup tab popup.
   - Ubah `NewWindowRequested` (`:178-181`) menjadi `async`:
     ```csharp
     webView.CoreWebView2.NewWindowRequested += async (s, e) => {
         var deferral = e.GetDeferral();
         try {
             BrowserTab popupTab = mainForm.AddPopupTab(this.profileManager);
             CoreWebView2 popupCore = await popupTab.WaitForCoreWebView2Async();
             if (popupCore != null) {
                 e.NewWindow = popupCore;
                 e.Handled = true;
             }
         } finally {
             deferral.Complete();
         }
     };
     ```
2. **`src/MainForm.cs`**:
   - Tambah `public BrowserTab AddPopupTab(ProfileManager profileMgr)` (atau refactor inti `AddNewTab` ke helper bersama `CreateAndRegisterTab(url, switchToNew, profileMgr, isPopup)`):
     - Membuat `new BrowserTab(this, profileMgr ?? CurrentProfileManager, "", isPopup: true)`.
     - Hook `TitleChanged`, `UrlChanged`, `LoadingStateChanged`, dan `tab.CloseRequested += (s, _) => BeginInvoke(new Action(() => CloseTab(tabs.IndexOf(tab))));`.
     - Tambahkan ke `tabs` dan langsung panggil `SwitchToTab(tabs.Count - 1)` agar `BrowserTab` & `WebView2` langsung punya parent handle di `pnlBrowserHost`.
     - Kembalikan instance `tab`.

### Cara Uji Manual
1. Buka halaman yang menyediakan login Google OAuth (misal StackOverflow, Vercel, Figma, atau halaman test OAuth).
2. Klik **"Sign in with Google"** -> pastikan tab baru terbuka dan langsung memuat `accounts.google.com/v3/signin/...` (tidak blank).
3. Login sampai selesai -> pastikan redirect/`postMessage` kembali ke tab asal berhasil dan tab popup menutup otomatis saat `window.close()` dipanggil.
4. Uji ulang menggunakan profil non-`Default` untuk memastikan session/cookie tetap terisolasi per profil (`envCache` sama).
5. Uji di DevTools Console tab mana pun: `const w = window.open('', '_blank'); w.document.write('<h1>Popup OK</h1>');` -> pastikan teks tampil (kasus `e.Uri` kosong/`about:blank`).

### Risiko & Mitigasi
- **Deadlock / `deferral` tidak pernah selesai**: Jika `EnsureCoreWebView2Async` gagal atau form ditutup saat proses init, `deferral.Complete()` wajib ada di blok `finally` dan `coreReadyTcs.TrySetResult(null)` wajib dipanggil di blok `catch`.
- **Popup dibuka dari tab non-aktif / background**: `SwitchToTab` langsung memindahkan fokus ke tab popup sehingga `WebView2` memiliki handle aktif; aman untuk `EnsureCoreWebView2Async`.

---

## TUGAS 3 (v1.8.11): Split View (Maks 4 Tab Bersamaan, Lintas Profil)

### Analisis Arsitektur Saat Ini
- **Host tunggal (`src/MainForm.cs:83, 336-339, 372`)**: `pnlBrowserHost` (`Panel`, `Dock = DockStyle.Fill`) menampung satu `BrowserTab` aktif.
- **Perpindahan tab (`src/MainForm.cs:488-500`)**: `SwitchToTab(int index)` melakukan `pnlBrowserHost.Controls.Clear();` lalu `pnlBrowserHost.Controls.Add(tab);`, kemudian sinkronisasi `txtOmnibox.Text`, `this.Text`, dan `RebuildTabBar()`.
- **Penutupan tab (`src/MainForm.cs:469-486`)**: `CloseTab(int index)` menghapus `tabToClose` dari `pnlBrowserHost.Controls`, menghapus dari `tabs`, lalu `Dispose()`.
- **Sinkronisasi Toolbar (`src/MainForm.cs:429-460`)**: Event `TitleChanged`, `UrlChanged`, `LoadingStateChanged` mengecek `if (sender == ActiveTab)` sebelum memperbarui `this.Text`, `txtOmnibox`, `statusLabel`, dan `btnReload`. Tombol navigasi (`:238-241, 314, 642`) juga mengarah ke `ActiveTab`.
- **Isolasi Profil (`src/BrowserTab.cs:10, 33, 60-87`)**: Setiap `BrowserTab` adalah `UserControl` yang sudah membawa `WebView2` dan `ProfileManager`-nya sendiri. Jadi split view cukup me-reparent `BrowserTab` yang sudah ada ke slot panel masing-masing.

### Desain yang Diusulkan
1. **State & Model Split View (`src/MainForm.cs`)**:
   - `private int splitCount = 1;` (`1` = mode normal/tunggal, `2` / `3` / `4` = mode split).
   - `private BrowserTab[] splitSlots = new BrowserTab[4];` (tab yang terpasang di slot 0..3; `null` = slot kosong).
   - `private int activeSplitSlot = 0;` (indeks slot terakhir diklik/aktif).
   - `private Panel[] slotWrappers = new Panel[4];` dan `private Panel[] slotContentHosts = new Panel[4];` (tiap `slotWrapper` punya `Padding = new Padding(2)` untuk border biru penanda panel aktif, header tipis opsional untuk label profil + tombol ganti/lepas slot, dan `slotContentHosts[i]` `Dock = DockStyle.Fill` sebagai parent `BrowserTab`).
2. **Container Layout (`BuildSplitLayout(int count)`)**:
   - Gunakan `SplitContainer` bersarang di dalam `pnlBrowserHost` agar ukuran panel bisa di-resize user dan sesuai spesifikasi layout:
     - **2 panel `[1 | 2]`**: 1 `SplitContainer` (`Orientation = Vertical`, 50%/50%) -> `Panel1` = Slot 0, `Panel2` = Slot 1.
     - **3 panel `[1 | 2/3]`**: `outer` (`Orientation = Vertical`) -> `Panel1` = Slot 0 (full tinggi); `Panel2` berisi `innerRight` (`Orientation = Horizontal`) -> `Panel1` = Slot 1 (atas), `Panel2` = Slot 2 (bawah).
     - **4 panel (grid 2x2)**: `outer` (`Orientation = Vertical`) -> `Panel1` berisi `innerLeft` (`Horizontal`: Slot 0 atas, Slot 2 bawah); `Panel2` berisi `innerRight` (`Horizontal`: Slot 1 atas, Slot 3 bawah).
3. **Kontrol UI & Alur Pakai**:
   - Tambah tombol `btnSplit` di `pnlNav` (`LayoutNavBar` disesuaikan) yang membuka menu pilihan: `Mode Tunggal (1)`, `Split 2 Panel`, `Split 3 Panel`, `Split 4 Panel`.
   - Saat masuk mode split (misal pilih 2/3/4):
     - `splitSlots[0] = ActiveTab;` (tab aktif otomatis masuk slot pertama), slot lainnya `null` (menampilkan placeholder *"Klik untuk pilih tab..."* + daftar/menu tab dari `tabs` + opsi *"+ Tab Baru"*).
   - Klik slot kosong -> tampilkan `ContextMenuStrip` berisi daftar `tabs` yang ada (tampilkan judul + nama profil). Saat dipilih:
     - Jika tab tersebut sudah ada di slot lain `k`, kosongkan slot `k` dulu (karena 1 `BrowserTab` hanya boleh punya 1 parent).
     - Lepas dari parent lama (`if (tab.Parent != null) tab.Parent.Controls.Remove(tab);`) lalu `slotContentHosts[slotIdx].Controls.Add(tab);`.
     - Panggil `SetActiveSplitSlot(slotIdx)`.
   - **Panel Aktif & Sinkronisasi Toolbar**:
     - `SetActiveSplitSlot(int slotIdx)`: ubah warna border `slotWrappers`, jika `splitSlots[slotIdx] != null`, set `activeTabIndex = tabs.IndexOf(splitSlots[slotIdx])`, lalu sinkronkan `txtOmnibox.Text`, `this.Text`, `btnReload.Text`, `statusLabel.Text`, dan `RebuildTabBar()`.
     - Di `BrowserTab.cs`: tambah event `public event Action<BrowserTab> PanelActivated;` yang dipicu dari `webView.GotFocus` dan `this.Enter`, sehingga mengklik langsung ke dalam halaman web panel mana pun otomatis memanggil `SetActiveSplitSlot` untuk panel tersebut.
   - **Keluar Mode Split (`ExitSplitMode()`)**:
     - **PENTING**: Lepas semua `BrowserTab` dari `slotContentHosts[i].Controls.Clear()` **sebelum** `pnlBrowserHost.Controls.Clear()` / `Dispose()` `SplitContainer` agar `BrowserTab` tidak ikut ter-dispose.
     - Set `splitCount = 1;`, bersihkan array `splitSlots`, lalu panggil `SwitchToTab(activeTabIndex)` sehingga semua tab tetap utuh tanpa ada yang tertutup.
4. **Daftar Method Baru / Berubah**:
   - `BrowserTab.cs`: tambah event `PanelActivated` (hook ke `webView.GotFocus` dan `this.Enter`).
   - `MainForm.cs`:
     - Baru: `EnterSplitMode(int count)`, `ExitSplitMode()`, `BuildSplitLayout(int count)`, `AssignTabToSlot(int slotIdx, BrowserTab tab)`, `ShowSlotTabPicker(int slotIdx, Control anchor)`, `SetActiveSplitSlot(int slotIdx)`, `DetachAllSplitTabs()`.
     - Berubah: `BuildUI` & `LayoutNavBar` (tambah `btnSplit`), `SwitchToTab` (jika `splitCount > 1`, fokuskan/aktifkan slot jika tab sudah tampil di split atau ganti konten `activeSplitSlot`), `CloseTab` (kosongkan slot jika tab yang ditutup sedang tampil di split; keluar split jika `tabs.Count <= 1`).

### Risiko Terbesar & Mitigasi
1. **Reparenting `WebView2` / `BrowserTab` ter-dispose tidak sengaja**: Jika `SplitContainer` di-`Clear()`/`Dispose()` saat `BrowserTab` masih menjadi child-nya, WinForms akan ikut mendispose `BrowserTab` dan `WebView2`-nya. *Mitigasi*: Selalu panggil `DetachAllSplitTabs()` (`slotContentHosts[i].Controls.Clear()`) sebelum membuang container split.
2. **Deteksi Fokus Klik di Dalam WebView2**: `Panel.Click` tidak terpanggil saat user mengklik area halaman web karena HWND `WebView2` menangkap input mouse. *Mitigasi*: Wajib hook `webView.GotFocus` di `BrowserTab` untuk memicu `PanelActivated`.
3. **Resize & Performa Rendering**: Mengubah ukuran 2-4 `WebView2` bersamaan saat menggeser splitter atau resize jendela dapat menyebabkan lag/flicker. *Mitigasi*: Gunakan `SuspendLayout()` / `ResumeLayout()` saat membangun layout split, dan pastikan `BrowserTab.Dock = DockStyle.Fill` serta `webView.Dock = DockStyle.Fill`.

---

## Urutan Kerja yang Disarankan

### Tugas 1 (v1.7.10)
1. Refactor `pnlTabs` & kontrol kanan agar kontrol kanan tidak terpotong saat tab banyak (atau siapkan perhitungan `fixedControlsWidth`).
2. Hapus `AutoScroll = true`, `PnlTabs_MouseWheel`, dan `HookTabWheel` di `src/MainForm.cs`.
3. Implementasikan kalkulasi `currentTabWidth` dinamis (min 60px, max 200px) + `AutoEllipsis = true` di `RebuildTabBar()` dan event `Resize`.
4. Perbarui `AttachTabDragHandlers` agar menggunakan `currentTabWidth + 3` tanpa `AutoScrollPosition.X`.
5. Uji manual: buka 1, 5, 15, 25 tab; resize jendela; drag reorder tab ke kiri/kanan.

### Tugas 2 (v1.7.11)
1. Tambah `isPopupMode`, `coreReadyTcs`, `WaitForCoreWebView2Async()`, dan `CloseRequested` (`WindowCloseRequested`) di `src/BrowserTab.cs`.
2. Tambah `AddPopupTab(ProfileManager)` di `src/MainForm.cs` yang langsung men-attach tab ke `pnlBrowserHost`.
3. Ubah `NewWindowRequested` di `src/BrowserTab.cs` untuk memakai `e.GetDeferral()`, menunggu `WaitForCoreWebView2Async()`, lalu mengeset `e.NewWindow` dan `e.Handled = true`.
4. Uji manual dengan alur Sign in with Google (profil Default & non-Default) serta `window.open('', '_blank')`.

### Tugas 3 (v1.8.11)
1. Tambah event `PanelActivated` (`webView.GotFocus` & `this.Enter`) di `src/BrowserTab.cs`.
2. Tambah state split (`splitCount`, `splitSlots`, `slotWrappers`, `slotContentHosts`) dan tombol `btnSplit` di `src/MainForm.cs`.
3. Implementasikan `BuildSplitLayout(2/3/4)`, `DetachAllSplitTabs()`, `AssignTabToSlot`, dan `ShowSlotTabPicker`.
4. Sinkronkan `SetActiveSplitSlot`, `SwitchToTab`, dan `CloseTab` dengan `ActiveTab` & toolbar.
5. Uji manual: mode 2/3/4 panel, tab beda profil bersamaan, klik antar webview untuk cek address bar/judul, close tab saat split, dan keluar split tanpa kehilangan tab.
