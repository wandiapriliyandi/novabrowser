using System;
using System.Diagnostics;
using System.IO;

namespace NovaBrowser {
    public enum VpnType {
        None,
        WireGuard,
        OpenVpn
    }

    public enum VpnStatus {
        Disconnected,
        Connecting,
        Connected,
        Error
    }

    public class VpnManager {
        private Process activeOpenVpnProcess = null;

        public VpnStatus Status { get; private set; }
        public VpnType ActiveVpnType { get; private set; }
        public string ActiveConfigPath { get; private set; }
        public string LastError { get; private set; }

        public VpnManager() {
            this.Status = VpnStatus.Disconnected;
            this.ActiveVpnType = VpnType.None;
            this.ActiveConfigPath = string.Empty;
            this.LastError = string.Empty;
        }

        public static string VpnDirectory {
            get {
                try {
                    string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    string dir = Path.Combine(localAppData, "NovaBrowser", "vpn");
                    if (!Directory.Exists(dir)) {
                        Directory.CreateDirectory(dir);
                    }
                    return dir;
                } catch {
                    string fallback = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "vpn");
                    if (!Directory.Exists(fallback)) {
                        Directory.CreateDirectory(fallback);
                    }
                    return fallback;
                }
            }
        }

        public static string FindWireGuardExe() {
            string[] candidates = new string[] {
                @"C:\Program Files\WireGuard\wireguard.exe",
                @"C:\Program Files (x86)\WireGuard\wireguard.exe"
            };
            for (int i = 0; i < candidates.Length; i++) {
                if (File.Exists(candidates[i])) {
                    return candidates[i];
                }
            }
            return string.Empty;
        }

        public static string FindOpenVpnExe() {
            string[] candidates = new string[] {
                @"C:\Program Files\OpenVPN\bin\openvpn.exe",
                @"C:\Program Files (x86)\OpenVPN\bin\openvpn.exe"
            };
            for (int i = 0; i < candidates.Length; i++) {
                if (File.Exists(candidates[i])) {
                    return candidates[i];
                }
            }
            return string.Empty;
        }

        public bool ImportConfig(string sourcePath, out string errorMessage) {
            errorMessage = string.Empty;
            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath)) {
                errorMessage = "File konfigurasi VPN tidak ditemukan.";
                return false;
            }

            string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
            VpnType detectedType = VpnType.None;
            if (ext == ".conf") {
                detectedType = VpnType.WireGuard;
            } else if (ext == ".ovpn") {
                detectedType = VpnType.OpenVpn;
            } else {
                errorMessage = "Format tidak didukung. Pilih file .conf (WireGuard) atau .ovpn (OpenVPN).";
                return false;
            }

            try {
                string fileName = Path.GetFileName(sourcePath);
                string destPath = Path.Combine(VpnDirectory, fileName);
                File.Copy(sourcePath, destPath, true);
                this.ActiveConfigPath = destPath;
                this.ActiveVpnType = detectedType;
                return true;
            } catch (Exception ex) {
                errorMessage = "Gagal mengimpor config VPN: " + ex.Message;
                return false;
            }
        }

        public bool Connect(out string errorMessage) {
            errorMessage = string.Empty;
            if (string.IsNullOrEmpty(this.ActiveConfigPath) || !File.Exists(this.ActiveConfigPath)) {
                errorMessage = "Pilih/impor file config VPN (.conf atau .ovpn) terlebih dahulu.";
                this.Status = VpnStatus.Error;
                this.LastError = errorMessage;
                return false;
            }

            this.Status = VpnStatus.Connecting;

            try {
                if (this.ActiveVpnType == VpnType.WireGuard) {
                    string wgExe = FindWireGuardExe();
                    if (string.IsNullOrEmpty(wgExe)) {
                        errorMessage = "WireGuard tidak ditemukan di Program Files. Silakan pasang WireGuard untuk Windows.";
                        this.Status = VpnStatus.Error;
                        this.LastError = errorMessage;
                        return false;
                    }

                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = wgExe;
                    psi.Arguments = "/installtunnelservice \"" + this.ActiveConfigPath + "\"";
                    psi.UseShellExecute = true;
                    psi.Verb = "runas";
                    psi.WindowStyle = ProcessWindowStyle.Hidden;

                    using (Process p = Process.Start(psi)) {
                        if (p != null) {
                            p.WaitForExit(15000);
                            if (p.ExitCode != 0) {
                                errorMessage = "WireGuard mengembalikan kode keluar " + p.ExitCode + ".";
                                this.Status = VpnStatus.Error;
                                this.LastError = errorMessage;
                                return false;
                            }
                        }
                    }

                    this.Status = VpnStatus.Connected;
                    this.LastError = string.Empty;
                    return true;
                } else if (this.ActiveVpnType == VpnType.OpenVpn) {
                    string ovpnExe = FindOpenVpnExe();
                    if (string.IsNullOrEmpty(ovpnExe)) {
                        errorMessage = "OpenVPN tidak ditemukan di Program Files. Silakan pasang OpenVPN untuk Windows.";
                        this.Status = VpnStatus.Error;
                        this.LastError = errorMessage;
                        return false;
                    }

                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = ovpnExe;
                    psi.Arguments = "--config \"" + this.ActiveConfigPath + "\"";
                    psi.UseShellExecute = true;
                    psi.Verb = "runas";
                    psi.WindowStyle = ProcessWindowStyle.Hidden;

                    this.activeOpenVpnProcess = Process.Start(psi);
                    this.Status = VpnStatus.Connected;
                    this.LastError = string.Empty;
                    return true;
                } else {
                    errorMessage = "Tipe konfigurasi VPN tidak dikenali.";
                    this.Status = VpnStatus.Error;
                    this.LastError = errorMessage;
                    return false;
                }
            } catch (Exception ex) {
                errorMessage = "Gagal menghubungkan VPN (pastikan izin Administrator disetujui): " + ex.Message;
                this.Status = VpnStatus.Error;
                this.LastError = errorMessage;
                return false;
            }
        }

        public bool Disconnect(out string errorMessage) {
            errorMessage = string.Empty;
            try {
                if (this.ActiveVpnType == VpnType.WireGuard) {
                    string wgExe = FindWireGuardExe();
                    if (!string.IsNullOrEmpty(wgExe) && !string.IsNullOrEmpty(this.ActiveConfigPath)) {
                        string tunnelName = Path.GetFileNameWithoutExtension(this.ActiveConfigPath);
                        ProcessStartInfo psi = new ProcessStartInfo();
                        psi.FileName = wgExe;
                        psi.Arguments = "/uninstalltunnelservice \"" + tunnelName + "\"";
                        psi.UseShellExecute = true;
                        psi.Verb = "runas";
                        psi.WindowStyle = ProcessWindowStyle.Hidden;
                        using (Process p = Process.Start(psi)) {
                            if (p != null) {
                                p.WaitForExit(15000);
                            }
                        }
                    }
                } else if (this.ActiveVpnType == VpnType.OpenVpn) {
                    if (this.activeOpenVpnProcess != null && !this.activeOpenVpnProcess.HasExited) {
                        this.activeOpenVpnProcess.Kill();
                        this.activeOpenVpnProcess.Dispose();
                        this.activeOpenVpnProcess = null;
                    }
                }

                this.Status = VpnStatus.Disconnected;
                this.LastError = string.Empty;
                return true;
            } catch (Exception ex) {
                errorMessage = "Gagal memutus VPN: " + ex.Message;
                this.Status = VpnStatus.Error;
                this.LastError = errorMessage;
                return false;
            }
        }
    }
}
