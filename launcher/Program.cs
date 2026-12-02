using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("Ngọc Rồng 2 Online Launcher")]
[assembly: AssemblyDescription("Trình khởi chạy và tự động cập nhật Ngọc Rồng 2 Online")]
[assembly: AssemblyProduct("Nro2Launcher")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace Nro2Launcher
{
    internal sealed class LauncherManifest
    {
        public string version { get; set; }
        public string download_url { get; set; }
        public string sha256 { get; set; }
        public string dll_sha256 { get; set; }
        public string exe_rel { get; set; }
        public string notes { get; set; }
        public string launcher_version { get; set; }
        public string launcher_url { get; set; }
        public string launcher_sha256 { get; set; }
    }

    internal static class LauncherCore
    {
        public const string CurrentLauncherVersion = "1.0.0";
        public static readonly string[] ManifestUrls = new[]
        {
            "https://raw.githubusercontent.com/huywashere/nro2-online/main/launcher-version.json",
            "https://github.com/huywashere/nro2-online/releases/latest/download/launcher-version.json"
        };

        private static readonly HashSet<string> TrustedHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "github.com",
            "raw.githubusercontent.com",
            "objects.githubusercontent.com",
            "release-assets.githubusercontent.com",
            "codeload.github.com"
        };

        public static void ConfigureTls()
        {
            ServicePointManager.SecurityProtocol =
                SecurityProtocolType.Tls12 |
                (SecurityProtocolType)3072 |
                (SecurityProtocolType)12288;
        }

        public static bool IsTrustedHttpsUrl(string url)
        {
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return false;
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
            return TrustedHosts.Contains(uri.Host);
        }

        public static bool IsValidSha256Hex(string value)
        {
            return !string.IsNullOrEmpty(value) && Regex.IsMatch(value, "^[0-9a-fA-F]{64}$");
        }

        public static string ResolveGameDirectory(string appDir)
        {
            string trimmed = appDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (File.Exists(Path.Combine(trimmed, "Nro2.online.exe")) ||
                string.Equals(Path.GetFileName(trimmed), "Ngọc Rồng 2", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed;
            }
            return Path.Combine(trimmed, "Ngọc Rồng 2");
        }

        public static string ReadLocalVersion(string gameDir)
        {
            string versionFile = Path.Combine(gameDir, ".client-version");
            if (!File.Exists(versionFile)) return string.Empty;
            return File.ReadAllText(versionFile, Encoding.UTF8).Trim();
        }

        public static void WriteLocalVersion(string gameDir, string version)
        {
            Directory.CreateDirectory(gameDir);
            File.WriteAllText(Path.Combine(gameDir, ".client-version"), (version ?? "").Trim(), Encoding.UTF8);
        }

        public static string ComputeSha256(string filePath)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(filePath))
            {
                byte[] hash = sha.ComputeHash(fs);
                var sb = new StringBuilder(64);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static LauncherManifest FetchManifest()
        {
            ConfigureTls();
            Exception lastErr = null;
            var serializer = new JavaScriptSerializer();
            foreach (string url in ManifestUrls)
            {
                try
                {
                    if (!IsTrustedHttpsUrl(url)) continue;
                    using (var client = CreateWebClient())
                    {
                        long ts = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
                        string bustUrl = url + (url.Contains("?") ? "&" : "?") + "t=" + ts;
                        string json = client.DownloadString(bustUrl);
                        var manifest = serializer.Deserialize<LauncherManifest>(json);
                        if (manifest == null || string.IsNullOrWhiteSpace(manifest.version))
                            throw new InvalidDataException("Manifest thiếu trường version.");
                        if (!IsTrustedHttpsUrl(manifest.download_url))
                            throw new InvalidDataException("download_url không hợp lệ hoặc không thuộc GitHub HTTPS.");
                        if (!IsValidSha256Hex(manifest.sha256))
                            throw new InvalidDataException("sha256 trong manifest không hợp lệ.");
                        return manifest;
                    }
                }
                catch (Exception ex)
                {
                    lastErr = ex;
                }
            }
            throw new InvalidOperationException("Không tải được thông tin phiên bản mới.", lastErr);
        }

        public static WebClient CreateWebClient()
        {
            var wc = new WebClient();
            wc.Encoding = Encoding.UTF8;
            wc.Headers[HttpRequestHeader.UserAgent] = "Nro2Launcher/" + CurrentLauncherVersion;
            wc.Headers[HttpRequestHeader.CacheControl] = "no-cache";
            return wc;
        }

        public static bool IsClientUpToDate(string gameDir, LauncherManifest remote, out string detectedVersion)
        {
            string exeName = string.IsNullOrWhiteSpace(remote.exe_rel) ? "Nro2.online.exe" : remote.exe_rel;
            string exePath = Path.Combine(gameDir, exeName);
            detectedVersion = ReadLocalVersion(gameDir);
            if (!File.Exists(exePath)) return false;

            if (!string.IsNullOrEmpty(detectedVersion) &&
                string.Equals(detectedVersion, remote.version, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string dllPath = Path.Combine(gameDir, "Nro2.online_Data", "Managed", "Assembly-CSharp.dll");
            if (IsValidSha256Hex(remote.dll_sha256) && File.Exists(dllPath))
            {
                string localDllHash = ComputeSha256(dllPath);
                if (string.Equals(localDllHash, remote.dll_sha256, StringComparison.OrdinalIgnoreCase))
                {
                    WriteLocalVersion(gameDir, remote.version);
                    detectedVersion = remote.version;
                    return true;
                }
            }
            return false;
        }

        public static List<Process> FindRunningGameProcesses(string gameDir)
        {
            var list = new List<Process>();
            string fullGameDir = Path.GetFullPath(gameDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            foreach (Process p in Process.GetProcessesByName("Nro2.online"))
            {
                try
                {
                    string procPath = p.MainModule != null ? Path.GetFullPath(p.MainModule.FileName) : "";
                    if (string.IsNullOrEmpty(procPath) || procPath.StartsWith(fullGameDir, StringComparison.OrdinalIgnoreCase))
                    {
                        list.Add(p);
                    }
                    else
                    {
                        p.Dispose();
                    }
                }
                catch
                {
                    list.Add(p);
                }
            }
            return list;
        }

        public static void ExtractZipSafely(string zipPath, string extractRoot)
        {
            Directory.CreateDirectory(extractRoot);
            string normalizedRoot = Path.GetFullPath(extractRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            using (ZipArchive archive = ZipFile.Open(zipPath, ZipArchiveMode.Read, Encoding.UTF8))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string rel = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                    if (string.IsNullOrEmpty(rel)) continue;
                    string destPath = Path.GetFullPath(Path.Combine(extractRoot, rel));
                    if (!destPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException("Phát hiện đường dẫn không hợp lệ trong gói nén: " + entry.FullName);
                    }
                    if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
                    {
                        Directory.CreateDirectory(destPath);
                        continue;
                    }
                    string parent = Path.GetDirectoryName(destPath);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    entry.ExtractToFile(destPath, true);
                }
            }
        }

        public static void InstallExtractedClient(string appDir, string gameDir, string extractRoot, LauncherManifest remote, string selfExeName)
        {
            string exeName = string.IsNullOrWhiteSpace(remote.exe_rel) ? "Nro2.online.exe" : remote.exe_rel;
            string sourceRoot = extractRoot;
            string nested = Path.Combine(extractRoot, "Ngọc Rồng 2");
            if (Directory.Exists(nested) && File.Exists(Path.Combine(nested, exeName)))
            {
                sourceRoot = nested;
            }
            else if (!File.Exists(Path.Combine(sourceRoot, exeName)))
            {
                string[] found = Directory.GetFiles(extractRoot, exeName, SearchOption.AllDirectories);
                if (found.Length == 0) throw new InvalidDataException("Không tìm thấy " + exeName + " sau khi giải nén.");
                sourceRoot = Path.GetDirectoryName(found[0]);
            }

            bool launcherInsideGameDir = string.Equals(
                Path.GetFullPath(appDir).TrimEnd(Path.DirectorySeparatorChar),
                Path.GetFullPath(gameDir).TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase
            );

            if (!launcherInsideGameDir)
            {
                string parentDir = Path.GetDirectoryName(Path.GetFullPath(gameDir));
                string stageDir = Path.Combine(parentDir, "Ngọc Rồng 2.__staging_" + Guid.NewGuid().ToString("N").Substring(0, 8));
                string backupDir = Path.Combine(parentDir, "Ngọc Rồng 2.__backup_" + Guid.NewGuid().ToString("N").Substring(0, 8));
                CopyDirectory(sourceRoot, stageDir, null);
                WriteLocalVersion(stageDir, remote.version);

                bool movedOld = false;
                try
                {
                    if (Directory.Exists(gameDir))
                    {
                        Directory.Move(gameDir, backupDir);
                        movedOld = true;
                    }
                    Directory.Move(stageDir, gameDir);
                    if (movedOld && Directory.Exists(backupDir))
                    {
                        try { Directory.Delete(backupDir, true); } catch { }
                    }
                }
                catch
                {
                    if (movedOld && !Directory.Exists(gameDir) && Directory.Exists(backupDir))
                    {
                        try { Directory.Move(backupDir, gameDir); } catch { }
                    }
                    if (Directory.Exists(stageDir))
                    {
                        try { Directory.Delete(stageDir, true); } catch { }
                    }
                    throw;
                }
            }
            else
            {
                CopyDirectory(sourceRoot, gameDir, selfExeName);
                WriteLocalVersion(gameDir, remote.version);
            }
        }

        private static void CopyDirectory(string src, string dst, string skipFileNameInRoot)
        {
            Directory.CreateDirectory(dst);
            foreach (string file in Directory.GetFiles(src))
            {
                string name = Path.GetFileName(file);
                if (!string.IsNullOrEmpty(skipFileNameInRoot) &&
                    string.Equals(name, skipFileNameInRoot, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                File.Copy(file, Path.Combine(dst, name), true);
            }
            foreach (string dir in Directory.GetDirectories(src))
            {
                string name = Path.GetFileName(dir);
                CopyDirectory(dir, Path.Combine(dst, name), null);
            }
        }
    }

    internal sealed class LauncherForm : Form
    {
        private readonly string _appDir;
        private readonly string _gameDir;
        private readonly string _selfExeName;

        private Label _lblTitle;
        private Label _lblVersion;
        private Label _lblStatus;
        private ProgressBar _progress;
        private TextBox _txtNotes;
        private Button _btnPlay;
        private Button _btnUpdate;
        private CheckBox _chkAutoLaunch;
        private LinkLabel _lnkWeb;
        private LinkLabel _lnkRegister;
        private LinkLabel _lnkTopup;

        private LauncherManifest _manifest;
        private bool _busy;
        private bool _upToDate;

        public LauncherForm()
        {
            _appDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            _gameDir = LauncherCore.ResolveGameDirectory(_appDir);
            _selfExeName = Path.GetFileName(Assembly.GetExecutingAssembly().Location);

            InitializeUi();
            Shown += async (s, e) => await CheckAndSyncAsync(false);
        }

        private void InitializeUi()
        {
            Text = "Ngọc Rồng 2 Online — Launcher";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ClientSize = new Size(520, 340);
            BackColor = Color.FromArgb(255, 248, 238);
            Font = new Font("Segoe UI", 9.5f);
            try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { }

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 72,
                BackColor = Color.FromArgb(244, 81, 8)
            };
            _lblTitle = new Label
            {
                Text = "NGỌC RỒNG 2 ONLINE",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(20, 12)
            };
            _lblVersion = new Label
            {
                Text = "Đang kiểm tra phiên bản...",
                ForeColor = Color.FromArgb(255, 235, 214),
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Location = new Point(22, 44)
            };
            header.Controls.Add(_lblTitle);
            header.Controls.Add(_lblVersion);
            Controls.Add(header);

            _lblStatus = new Label
            {
                Text = "Đang kết nối máy chủ cập nhật...",
                ForeColor = Color.FromArgb(60, 27, 9),
                Location = new Point(20, 88),
                Size = new Size(480, 22)
            };
            Controls.Add(_lblStatus);

            _progress = new ProgressBar
            {
                Location = new Point(20, 114),
                Size = new Size(480, 22),
                Minimum = 0,
                Maximum = 100
            };
            Controls.Add(_progress);

            _txtNotes = new TextBox
            {
                Location = new Point(20, 148),
                Size = new Size(480, 88),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(60, 27, 9),
                Text = "Thông tin cập nhật sẽ hiển thị tại đây."
            };
            Controls.Add(_txtNotes);

            _chkAutoLaunch = new CheckBox
            {
                Text = "Tự mở game sau khi cập nhật xong",
                Checked = false,
                AutoSize = true,
                Location = new Point(20, 246),
                ForeColor = Color.FromArgb(90, 45, 18)
            };
            Controls.Add(_chkAutoLaunch);

            _btnPlay = new Button
            {
                Text = "VÀO GAME",
                Location = new Point(320, 248),
                Size = new Size(180, 44),
                BackColor = Color.FromArgb(22, 163, 74),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Enabled = false,
                Cursor = Cursors.Hand
            };
            _btnPlay.FlatAppearance.BorderSize = 0;
            _btnPlay.Click += (s, e) => LaunchGame();
            Controls.Add(_btnPlay);

            _btnUpdate = new Button
            {
                Text = "Kiểm tra lại",
                Location = new Point(195, 248),
                Size = new Size(116, 44),
                BackColor = Color.FromArgb(255, 237, 213),
                ForeColor = Color.FromArgb(154, 52, 18),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Enabled = false,
                Cursor = Cursors.Hand
            };
            _btnUpdate.FlatAppearance.BorderColor = Color.FromArgb(253, 186, 116);
            _btnUpdate.Click += async (s, e) => await CheckAndSyncAsync(true);
            Controls.Add(_btnUpdate);

            _lnkWeb = MakeLink("Trang chủ", 20, 306, "https://nro2.online/");
            _lnkRegister = MakeLink("Đăng ký tài khoản", 105, 306, "https://nro2.online/dang-ky.php");
            _lnkTopup = MakeLink("Nạp tiền", 238, 306, "https://nro2.online/nap-tien.php");
            Controls.Add(_lnkWeb);
            Controls.Add(_lnkRegister);
            Controls.Add(_lnkTopup);
        }

        private LinkLabel MakeLink(string text, int x, int y, string url)
        {
            var link = new LinkLabel
            {
                Text = text,
                AutoSize = true,
                Location = new Point(x, y),
                LinkColor = Color.FromArgb(180, 60, 8),
                ActiveLinkColor = Color.FromArgb(244, 81, 8)
            };
            link.LinkClicked += (s, e) =>
            {
                try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
            };
            return link;
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _btnUpdate.Enabled = !busy;
            string exeName = (_manifest != null && !string.IsNullOrWhiteSpace(_manifest.exe_rel))
                ? _manifest.exe_rel
                : "Nro2.online.exe";
            _btnPlay.Enabled = !busy && File.Exists(Path.Combine(_gameDir, exeName));
        }

        private async Task CheckAndSyncAsync(bool forceDownload)
        {
            if (_busy) return;
            SetBusy(true);
            _progress.Style = ProgressBarStyle.Marquee;
            _lblStatus.Text = "Đang kiểm tra phiên bản mới từ máy chủ...";

            try
            {
                _manifest = await Task.Run(() => LauncherCore.FetchManifest());
                string localVer = LauncherCore.ReadLocalVersion(_gameDir);
                _upToDate = !forceDownload && LauncherCore.IsClientUpToDate(_gameDir, _manifest, out localVer);

                string verLabel = string.IsNullOrEmpty(localVer) ? "Chưa cài đặt" : localVer;
                _lblVersion.Text = string.Format("Bản hiện tại: {0}  |  Bản mới nhất: {1}", verLabel, _manifest.version);
                _txtNotes.Text = string.IsNullOrWhiteSpace(_manifest.notes)
                    ? ("Phiên bản: " + _manifest.version)
                    : _manifest.notes;

                if (_upToDate)
                {
                    _progress.Style = ProgressBarStyle.Blocks;
                    _progress.Value = 100;
                    _lblStatus.Text = "Game đã ở phiên bản mới nhất (" + _manifest.version + "). Sẵn sàng vào game!";
                    _btnUpdate.Text = "Tải lại bản";
                }
                else
                {
                    await DownloadAndInstallAsync(_manifest);
                }
            }
            catch (Exception ex)
            {
                _progress.Style = ProgressBarStyle.Blocks;
                _progress.Value = 0;
                bool hasLocal = File.Exists(Path.Combine(_gameDir, "Nro2.online.exe"));
                _lblStatus.Text = hasLocal
                    ? "Không tải được cập nhật — vẫn có thể bấm VÀO GAME bằng bản hiện tại."
                    : "Lỗi cập nhật: " + ex.Message;
                _txtNotes.Text = "Chi tiết: " + ex.Message;
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async Task DownloadAndInstallAsync(LauncherManifest remote)
        {
            var running = LauncherCore.FindRunningGameProcesses(_gameDir);
            if (running.Count > 0)
            {
                var ans = MessageBox.Show(
                    "Game Ngọc Rồng 2 đang mở nên chưa thể thay thế file.\nBạn có muốn đóng game ngay để cập nhật lên bản " + remote.version + " không?",
                    "Đang mở game",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question
                );
                if (ans != DialogResult.Yes)
                {
                    foreach (var p in running) p.Dispose();
                    _progress.Style = ProgressBarStyle.Blocks;
                    _progress.Value = 0;
                    _lblStatus.Text = "Đã tạm hoãn cập nhật vì game đang chạy.";
                    return;
                }
                foreach (var p in running)
                {
                    try { p.Kill(); p.WaitForExit(5000); } catch { }
                    p.Dispose();
                }
            }

            string id = Guid.NewGuid().ToString("N").Substring(0, 8);
            string zipPath = Path.Combine(Path.GetTempPath(), "nro2_update_" + id + ".zip");
            string extractDir = Path.Combine(Path.GetTempPath(), "nro2_extract_" + id);

            try
            {
                _progress.Style = ProgressBarStyle.Blocks;
                _progress.Value = 0;
                _lblStatus.Text = "Đang tải bản cập nhật " + remote.version + "...";

                using (var wc = LauncherCore.CreateWebClient())
                {
                    wc.DownloadProgressChanged += (s, ev) =>
                    {
                        if (InvokeRequired)
                        {
                            BeginInvoke((Action)(() => UpdateDownloadProgress(ev)));
                        }
                        else
                        {
                            UpdateDownloadProgress(ev);
                        }
                    };
                    await wc.DownloadFileTaskAsync(new Uri(remote.download_url), zipPath);
                }

                _progress.Style = ProgressBarStyle.Marquee;
                _lblStatus.Text = "Đang kiểm tra toàn vẹn SHA-256...";
                string actualHash = await Task.Run(() => LauncherCore.ComputeSha256(zipPath));
                if (!string.Equals(actualHash, remote.sha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("Mã SHA-256 không khớp (file tải bị lỗi hoặc không hợp lệ).");
                }

                _lblStatus.Text = "Đang giải nén và cài đặt bản " + remote.version + "...";
                await Task.Run(() =>
                {
                    LauncherCore.ExtractZipSafely(zipPath, extractDir);
                    LauncherCore.InstallExtractedClient(_appDir, _gameDir, extractDir, remote, _selfExeName);
                });

                _progress.Style = ProgressBarStyle.Blocks;
                _progress.Value = 100;
                _lblVersion.Text = string.Format("Bản hiện tại: {0}  |  Bản mới nhất: {0}", remote.version);
                _lblStatus.Text = "Cập nhật thành công lên bản " + remote.version + "!";
                _btnUpdate.Text = "Tải lại bản";

                if (_chkAutoLaunch.Checked)
                {
                    LaunchGame();
                }
            }
            finally
            {
                if (File.Exists(zipPath)) { try { File.Delete(zipPath); } catch { } }
                if (Directory.Exists(extractDir)) { try { Directory.Delete(extractDir, true); } catch { } }
            }
        }

        private void UpdateDownloadProgress(DownloadProgressChangedEventArgs ev)
        {
            int pct = Math.Max(0, Math.Min(100, ev.ProgressPercentage));
            _progress.Value = pct;
            double gotMb = ev.BytesReceived / (1024.0 * 1024.0);
            if (ev.TotalBytesToReceive > 0)
            {
                double totMb = ev.TotalBytesToReceive / (1024.0 * 1024.0);
                _lblStatus.Text = string.Format("Đang tải bản cập nhật: {0:0.0} / {1:0.0} MB ({2}%)", gotMb, totMb, pct);
            }
            else
            {
                _lblStatus.Text = string.Format("Đang tải bản cập nhật: {0:0.0} MB...", gotMb);
            }
        }

        private void LaunchGame()
        {
            string exeName = (_manifest != null && !string.IsNullOrWhiteSpace(_manifest.exe_rel))
                ? _manifest.exe_rel
                : "Nro2.online.exe";
            string exePath = Path.Combine(_gameDir, exeName);
            if (!File.Exists(exePath))
            {
                MessageBox.Show("Không tìm thấy file game: " + exePath, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Process.Start(new ProcessStartInfo(exePath)
            {
                WorkingDirectory = _gameDir,
                UseShellExecute = true
            });
            Close();
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args != null && args.Length > 0 && string.Equals(args[0], "--verify", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    string targetDir = args.Length > 1 ? Path.GetFullPath(args[1]) : AppDomain.CurrentDomain.BaseDirectory;
                    string gameDir = LauncherCore.ResolveGameDirectory(targetDir);
                    LauncherManifest m = LauncherCore.FetchManifest();
                    string localVer;
                    bool upToDate = LauncherCore.IsClientUpToDate(gameDir, m, out localVer);
                    Console.WriteLine("VERIFY_OK version=" + m.version + " sha256=" + m.sha256 + " upToDate=" + upToDate + " localVer=" + localVer);
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("VERIFY_FAIL " + ex);
                    return 1;
                }
            }
            if (args != null && args.Length >= 3 && string.Equals(args[0], "--test-zip", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    string zipPath = Path.GetFullPath(args[1]);
                    string destRoot = Path.GetFullPath(args[2]);
                    string gameDir = LauncherCore.ResolveGameDirectory(destRoot);
                    string extractDir = Path.Combine(Path.GetTempPath(), "nro2_ziptest_" + Guid.NewGuid().ToString("N").Substring(0, 8));
                    try
                    {
                        var remote = new LauncherManifest { version = "2026.12.02", exe_rel = "Nro2.online.exe" };
                        LauncherCore.ExtractZipSafely(zipPath, extractDir);
                        LauncherCore.InstallExtractedClient(destRoot, gameDir, extractDir, remote, "Nro2Launcher.exe");
                        string ver;
                        bool ok = LauncherCore.IsClientUpToDate(gameDir, remote, out ver);
                        Console.WriteLine("ZIP_TEST_OK upToDate=" + ok + " ver=" + ver + " exeExists=" + File.Exists(Path.Combine(gameDir, "Nro2.online.exe")));
                    }
                    finally
                    {
                        if (Directory.Exists(extractDir)) { try { Directory.Delete(extractDir, true); } catch { } }
                    }
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("ZIP_TEST_FAIL " + ex);
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new LauncherForm());
            return 0;
        }
    }
}
