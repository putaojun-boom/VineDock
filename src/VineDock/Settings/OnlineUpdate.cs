// Built-in fixed GitHub Releases source (putaojun-boom/VineDock), standalone one-click update button.
// The source is always DefaultSourceUrl; no user-configurable update source is read or stored.
// Network work runs on the thread pool with explicit timeouts; nothing polls in the background.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace VineDock
{
    static partial class OnlineUpdate
    {
        public const string DefaultSourceUrl = "https://api.github.com/repos/putaojun-boom/VineDock/releases/latest";
        public const int CheckTimeoutMs = 12000;
        public const int DownloadTimeoutMs = 120000;

        public sealed class ReleaseInfo
        {
            public string Version;
            public string Notes;
            public string Url;
            public string Sha256;
            public string SourceKind;
            public long Size;
            public bool Official;
        }

        public sealed class CheckResult
        {
            public bool Ok;
            public string Error;
            public string CurrentVersion;
            public string LatestVersion;
            public ReleaseInfo Release; // non-null only when LatestVersion > CurrentVersion
        }

        public static string CurrentVersion()
        {
            Version v = typeof(OnlineUpdate).Assembly.GetName().Version;
            return v != null ? v.ToString(3) : "0.0.0";
        }

        // Adds https:// when omitted, then only accepts absolute http/https URLs.
        public static bool TryNormalizeSourceUrl(string raw, out string normalized, out string error)
        {
            normalized = null; error = null;
            string s = (raw ?? "").Trim();
            if (s.Length == 0) { error = "更新源地址不能为空。"; return false; }
            if (s.IndexOf("://", StringComparison.Ordinal) < 0) s = "https://" + s;
            Uri u;
            if (!Uri.TryCreate(s, UriKind.Absolute, out u) ||
                !(u.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) || u.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase)) ||
                string.IsNullOrEmpty(u.Host))
            {
                error = "请输入有效的 HTTP(S) 地址，例如 https://api.github.com/repos/OWNER/REPO/releases/latest";
                return false;
            }
            if (!string.IsNullOrEmpty(u.UserInfo)) { error = "更新源地址不能包含用户名或密码。"; return false; }
            normalized = s;
            return true;
        }

        static bool IsHttpUrl(string s)
        {
            Uri u;
            return Uri.TryCreate(s, UriKind.Absolute, out u) &&
                (u.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) || u.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase)) &&
                !string.IsNullOrEmpty(u.Host);
        }

        // 官方更新源：只能来自本仓库的 GitHub Releases API（HTTPS）。
        static bool IsOfficialSource(string sourceUrl)
        {
            Uri u;
            if (!Uri.TryCreate(sourceUrl ?? "", UriKind.Absolute, out u)) return false;
            return u.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(u.Host, "api.github.com", StringComparison.OrdinalIgnoreCase) &&
                u.AbsolutePath.StartsWith("/repos/putaojun-boom/VineDock/", StringComparison.OrdinalIgnoreCase) &&
                string.IsNullOrEmpty(u.UserInfo);
        }

        static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null) return "";
            string s = v as string;
            return s ?? Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        static string CleanVersion(string raw)
        {
            string s = (raw ?? "").Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            return s;
        }

        // Semantic version comparison. Accepts 1-4 numeric parts, optional -prerelease and +build.
        public static int CompareVersions(string left, string right)
        {
            int lpre, rpre;
            int[] a = ParseNumbers(left, out lpre);
            int[] b = ParseNumbers(right, out rpre);
            int n = Math.Max(a.Length, b.Length);
            for (int i = 0; i < n; i++)
            {
                int x = i < a.Length ? a[i] : 0, y = i < b.Length ? b[i] : 0;
                if (x != y) return x < y ? -1 : 1;
            }
            if (lpre == 0 && rpre != 0) return 1;
            if (lpre != 0 && rpre == 0) return -1;
            string lp = PrePart(left), rp = PrePart(right);
            return string.Compare(lp, rp, StringComparison.OrdinalIgnoreCase);
        }

        static string PrePart(string v)
        {
            string s = CleanVersion(v);
            int plus = s.IndexOf('+'); if (plus >= 0) s = s.Substring(0, plus);
            int dash = s.IndexOf('-'); return dash >= 0 ? s.Substring(dash + 1) : "";
        }

        static int[] ParseNumbers(string raw, out int hasPre)
        {
            string s = CleanVersion(raw);
            if (s.Length == 0) throw new FormatException("版本号为空");
            int plus = s.IndexOf('+'); if (plus >= 0) s = s.Substring(0, plus);
            int dash = s.IndexOf('-'); hasPre = dash >= 0 ? 1 : 0;
            string core = dash >= 0 ? s.Substring(0, dash) : s;
            string[] parts = core.Split('.');
            if (parts.Length < 1 || parts.Length > 4) throw new FormatException("版本号格式无效：" + raw);
            var nums = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                int n;
                if (parts[i].Length == 0 || !int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out n))
                    throw new FormatException("版本号格式无效：" + raw);
                nums[i] = n;
            }
            return nums;
        }

        // Parses either a generic update.json response or a GitHub Releases API response.
        public static ReleaseInfo ParseRelease(string json, string sourceUrl)
        {
            if (string.IsNullOrEmpty(json) || json.Trim().Length == 0) throw new FormatException("更新源返回了空内容");
            Dictionary<string, object> root;
            try { root = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>; }
            catch (Exception ex) { throw new FormatException("更新信息不是有效的 JSON：" + ex.Message); }
            if (root == null) throw new FormatException("更新信息必须是 JSON 对象");

            bool github = root.ContainsKey("tag_name");
            var info = new ReleaseInfo();
            info.Official = IsOfficialSource(sourceUrl);
            if (!github)
            {
                if (!root.ContainsKey("version")) throw new FormatException("更新信息缺少 version 字段");
                info.Version = CleanVersion(Str(root, "version"));
                info.Notes = Str(root, "notes");
                if (info.Notes.Length == 0) info.Notes = Str(root, "body");
                info.Url = Str(root, "url").Trim();
                info.Sha256 = Str(root, "sha256").Trim();
                info.SourceKind = "update.json";
                if (info.Url.Length == 0) throw new FormatException("更新信息缺少安装包下载地址 url");
            }
            else
            {
                info.SourceKind = "GitHub Releases API";
                object pre, dr;
                if ((root.TryGetValue("draft", out dr) && dr is bool && (bool)dr) ||
                    (root.TryGetValue("prerelease", out pre) && pre is bool && (bool)pre))
                    throw new FormatException("最新发布是草稿或预发布版本，已跳过");
                info.Version = CleanVersion(Str(root, "tag_name"));
                if (info.Version.Length == 0) info.Version = CleanVersion(Str(root, "name"));
                info.Notes = Str(root, "body");
                object assetsObj;
                object[] assets = null;
                if (root.TryGetValue("assets", out assetsObj)) assets = assetsObj as object[];
                string expected = "VineDockSetup-" + info.Version + ".exe";
                if (assets != null)
                {
                    foreach (object o in assets)
                    {
                        var a = o as Dictionary<string, object>;
                        if (a == null) continue;
                        string name = Str(a, "name");
                        string dl = Str(a, "browser_download_url").Trim();
                        if (!IsHttpUrl(dl)) continue;
                        string digest = Str(a, "digest").Trim();
                        string sha = "";
                        if (digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) sha = digest.Substring(7).Trim();
                        if (string.Equals(name, expected, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(System.IO.Path.GetFileName(new Uri(dl).AbsolutePath), expected, StringComparison.OrdinalIgnoreCase))
                        {
                            long size = 0;
                            object sizeObj;
                            if (a.TryGetValue("size", out sizeObj) && sizeObj != null)
                                long.TryParse(Convert.ToString(sizeObj, CultureInfo.InvariantCulture), NumberStyles.None, CultureInfo.InvariantCulture, out size);
                            info.Url = dl; info.Sha256 = sha; info.Size = size; break;
                        }
                    }
                }
                if (string.IsNullOrEmpty(info.Url))
                    throw new FormatException("该 GitHub 发布中没有可用的 VineDockSetup-*.exe 安装包附件");
            }
            // Validate version and download URL.
            int dummy;
            ParseNumbers(info.Version, out dummy);
            info.Version = CleanVersion(info.Version);
            Uri downloadUrl;
            if (string.IsNullOrEmpty(info.Url) || !Uri.TryCreate(info.Url, UriKind.Absolute, out downloadUrl) ||
                !downloadUrl.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(downloadUrl.Host))
                throw new FormatException("安装包下载地址无效（仅支持 HTTPS）");
            if (!string.IsNullOrEmpty(downloadUrl.UserInfo)) throw new FormatException("安装包下载地址不能包含用户名或密码");
            if (info.Official && !IsTrustedOfficialDownload(downloadUrl, "VineDockSetup-" + info.Version + ".exe"))
                throw new FormatException("安装包下载地址不是可信的官方发布来源");
            if (!string.IsNullOrEmpty(info.Sha256))
            {
                string sh = info.Sha256.Trim();
                if (sh.Length != 64) throw new FormatException("sha256 字段应为 64 位十六进制字符串");
                for (int i = 0; i < sh.Length; i++)
                    if (!Uri.IsHexDigit(sh[i])) throw new FormatException("sha256 字段应为 64 位十六进制字符串");
            }
            return info;
        }

        // .NET Framework 4.x defaults to Ssl3|Tls when the executable has no target-framework
        // configuration; GitHub API and release assets require TLS 1.2, so opt in explicitly.
        static void EnsureTls12()
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; }
            catch { }
        }

        static readonly object cancelLock = new object();
        static HttpWebRequest pendingRequest;
        static bool acceptingCancel;
        static Reply Send(Uri uri, int timeout, bool cancellable)
        {
            var request = (HttpWebRequest)WebRequest.Create(uri);
            request.AllowAutoRedirect = false;
            request.UserAgent = "VineDock/" + CurrentVersion();
            request.Timeout = request.ReadWriteTimeout = timeout;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            if (cancellable) lock (cancelLock)
            {
                if (dlCanceled) throw new OperationCanceledException(CanceledMessage);
                pendingRequest = request;
            }
            HttpWebResponse response;
            try { response = (HttpWebResponse)request.GetResponse(); }
            catch (WebException ex)
            {
                response = ex.Response as HttpWebResponse;
                if (response == null || !IsRedirectStatus((int)response.StatusCode))
                {
                    if (response != null) response.Close();
                    throw;
                }
            }
            return new Reply { Status = (int)response.StatusCode, Length = response.ContentLength,
                Location = response.Headers["Location"], Body = response.GetResponseStream,
                Release = response.Close };
        }

        static string FetchText(string url, int timeoutMs) { return FetchText(url, timeoutMs, false); }
        static string FetchText(string url, int timeoutMs, bool downloading)
        {
            EnsureTls12();
            return ReadResponse(url, null, u => Send(u, timeoutMs, downloading), reply =>
            {
                using (Stream input = reply.Body())
                using (var buffer = new MemoryStream())
                {
                    CopyBounded(input, buffer, 2 * 1024 * 1024, null);
                    return Encoding.UTF8.GetString(buffer.ToArray()).TrimStart('\uFEFF');
                }
            });
        }

        // Looks up the installer's SHA-256 in the official release SHA256SUMS.txt table.
        static string FetchChecksum(string version, string expectedName)
        {
            try
            {
                string url = "https://github.com/putaojun-boom/VineDock/releases/download/v" +
                    Uri.EscapeDataString(version ?? "") + "/SHA256SUMS.txt";
                string text = FetchText(url, CheckTimeoutMs, true);
                foreach (string raw in text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string line = raw.Trim();
                    int i = 0;
                    while (i < line.Length && Uri.IsHexDigit(line[i])) i++;
                    if (i != 64) continue;
                    string hash = line.Substring(0, 64);
                    string rest = line.Substring(64).TrimStart(' ', '\t', '*');
                    if (string.Equals(Path.GetFileName(rest.Replace('\\', '/')), expectedName, StringComparison.OrdinalIgnoreCase))
                        return hash;
                }
            }
            catch { }
            return "";
        }

        static bool LooksLikePe(string path)
        {
            try
            {
                using (var fs = File.OpenRead(path))
                {
                    if (fs.Length < 2) return false;
                    int a = fs.ReadByte(), b = fs.ReadByte();
                    return a == 'M' && b == 'Z';
                }
            }
            catch { return false; }
        }

        static string DescribeNetworkError(Exception ex)
        {
            var we = ex as WebException;
            if (we != null)
            {
                if (we.Status == WebExceptionStatus.Timeout) return "连接更新源超时，请检查网络或稍后重试。";
                if (we.Status == WebExceptionStatus.NameResolutionFailure) return "无法解析更新源域名，请检查网络或地址。";
                if (we.Status == WebExceptionStatus.ConnectFailure) return "无法连接更新源，请检查网络或地址。";
                if (we.Status == WebExceptionStatus.TrustFailure) return "更新源的 HTTPS 证书校验失败。";
                var hr = we.Response as HttpWebResponse;
                if (hr != null)
                {
                    int code = (int)hr.StatusCode;
                    if (code == 404) return "更新源返回 HTTP 404（地址不存在或没有发布版本）。";
                    if (code == 403) return "更新源返回 HTTP 403（访问被拒绝或 GitHub API 限流）。";
                    return "更新源返回 HTTP " + code + "。";
                }
            }
            if (ex is FormatException || ex is IOException || ex is InvalidDataException) return ex.Message;
            return "检查更新失败：" + ex.Message;
        }

        // Non-blocking check. Callback always fires once, from a worker thread.
        // 更新检查、下载、校验共用同一忙标记：同一时间只允许一个更新任务，
        // 临时文件使用本次任务独占的名字，收尾只清理本任务的临时文件。
        static int updateBusy;
        internal static bool UpdateBusy { get { return System.Threading.Volatile.Read(ref updateBusy) != 0; } }
        // A named handle, not an owned mutex. The callback can finish on another thread.
        static Mutex updateLease;
        internal static bool TryBeginUpdate()
        {
            if (Interlocked.CompareExchange(ref updateBusy, 1, 0) != 0) return false;
            try
            {
                bool created;
                var lease = new Mutex(false, @"Local\VineDock.ReleaseTransfer", out created);
                if (created) { updateLease = lease; return true; }
                lease.Dispose();
            }
            catch (UnauthorizedAccessException) { }
            catch (WaitHandleCannotBeOpenedException) { }
            Interlocked.Exchange(ref updateBusy, 0);
            return false;
        }

        internal static void EndUpdate()
        {
            var lease = Interlocked.Exchange(ref updateLease, null);
            if (lease != null) lease.Dispose();
            Interlocked.Exchange(ref updateBusy, 0);
        }

        // 1.0.17 B09: download progress and cancel/retry for the in-app update.
        // Length is reported only when the server or release info provides it (no fake percentage).
        public const string CanceledMessage = "已取消下载。";
        static long dlDone, dlTotal;
        static volatile bool dlCanceled;
        public static long DownloadDone { get { return System.Threading.Interlocked.Read(ref dlDone); } }
        public static long DownloadTotal { get { return System.Threading.Interlocked.Read(ref dlTotal); } }
        public static void RequestCancelDownload()
        {
            HttpWebRequest request;
            lock (cancelLock)
            {
                if (!acceptingCancel) return;
                dlCanceled = true;
                request = pendingRequest;
            }
            if (request != null) try { request.Abort(); } catch (ObjectDisposedException) { }
        }

        public static void CheckAsync(Action<CheckResult> done)
        {
            if (!TryBeginUpdate())
            {
                var busy = new CheckResult { CurrentVersion = CurrentVersion(), Ok = false, Error = "已有更新任务正在进行，请稍候。" };
                try { if (done != null) done(busy); } catch { }
                return;
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                var res = new CheckResult { CurrentVersion = CurrentVersion() };
                try
                {
                    string norm, err;
                    if (!TryNormalizeSourceUrl(DefaultSourceUrl, out norm, out err)) throw new FormatException(err);
                    string json = FetchText(norm, CheckTimeoutMs);
                    ReleaseInfo r = ParseRelease(json, norm);
                    res.LatestVersion = r.Version;
                    int cmp = CompareVersions(r.Version, res.CurrentVersion);
                    res.Release = cmp > 0 ? r : null;
                    res.Ok = true;
                }
                catch (Exception ex) { res.Ok = false; res.Error = DescribeNetworkError(ex); }
                EndUpdate();
                try { if (done != null) done(res); } catch { }
            });
        }

        static bool MatchesDigest(string path, string expected)
        {
            return expected != null && expected.Length == 64 &&
                string.Equals(ComputeSha256(path), expected, StringComparison.OrdinalIgnoreCase);
        }

        static string ComputeSha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(fs);
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        public static string UpdateFolder()
        {
            return Path.Combine(Path.GetTempPath(), "VineDockUpdate");
        }

        // Downloads to %TEMP%\VineDockUpdate. Official updates only follow HTTPS hops on trusted GitHub hosts,
        // verify file name, size, PE header and SHA-256 (falling back to the official SHA256SUMS.txt table).
        // Callback fires once.
        public static void DownloadAsync(ReleaseInfo r, Action<string, string> done)
        {
            DownloadAsync(r, null, done);
        }

        // Same download, with an optional progress callback (bytes done, total bytes or 0 when unknown).
        public static void DownloadAsync(ReleaseInfo r, Action<long, long> progress, Action<string, string> done)
        {
            if (!TryBeginUpdate())
            {
                try { if (done != null) done(null, "已有更新任务正在进行，请稍候。"); } catch { }
                return;
            }
            System.Threading.Interlocked.Exchange(ref dlDone, 0);
            System.Threading.Interlocked.Exchange(ref dlTotal, 0);
            lock (cancelLock) { dlCanceled = false; acceptingCancel = true; }
            ThreadPool.QueueUserWorkItem(delegate
            {
                string path = null, error = null, part = null;
                try
                {
                    if (r == null || string.IsNullOrEmpty(r.Url)) throw new InvalidDataException("没有可用的安装包下载地址。");
                    string dir = UpdateFolder();
                    Directory.CreateDirectory(dir);
                    string safeVer = (r.Version ?? "update");
                    foreach (char ch in Path.GetInvalidFileNameChars()) safeVer = safeVer.Replace(ch, '_');
                    string final = Path.Combine(dir, "VineDockSetup-" + safeVer + ".exe");
                    string expectedName = "VineDockSetup-" + (r.Version ?? "") + ".exe";
                    bool official = r.Official || r.SourceKind == "GitHub Releases API";
                    part = final + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".part";

                    string sha = (r.Sha256 ?? "").Trim();
                    if (sha.Length == 0 && official) sha = FetchChecksum(r.Version, expectedName);
                    if (sha.Length == 0)
                        throw new InvalidDataException("无法验证安装包完整性（缺少 SHA-256 摘要）。请前往发布页手动下载：https://github.com/putaojun-boom/VineDock/releases/tag/v" + r.Version);

                    EnsureTls12();
                    const long maxBytes = 512L * 1024 * 1024;
                    if (r.Size > maxBytes) throw new InvalidDataException("安装包超出大小限制。");
                    ReadResponse(r.Url, expectedName, u => Send(u, DownloadTimeoutMs, true), reply =>
                    {
                        long total = reply.Length > 0 ? reply.Length : Math.Max(0L, r.Size);
                        if (total > maxBytes || (r.Size > 0 && total != r.Size))
                            throw new InvalidDataException("安装包大小与发布信息不一致。");
                        Interlocked.Exchange(ref dlTotal, total);
                        using (Stream input = reply.Body())
                        using (var output = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            long received = CopyBounded(input, output, total > 0 ? total : maxBytes, n =>
                            {
                                if (dlCanceled) throw new OperationCanceledException(CanceledMessage);
                                Interlocked.Exchange(ref dlDone, n);
                                if (progress != null) try { progress(n, total); } catch { }
                            });
                            if (total > 0 && received != total) throw new IOException("安装包传输不完整。");
                            return received;
                        }
                    });
                    if (dlCanceled) throw new OperationCanceledException(CanceledMessage);
                    long len = new FileInfo(part).Length;
                    if (len < 4096) throw new IOException("安装包无效（下载文件过小）。");
                    if (r.Size > 0 && len != r.Size) throw new IOException("安装包大小与发布信息不一致，已取消。");
                    if (!LooksLikePe(part)) throw new IOException("安装包无效（下载内容不是 Windows 可执行文件）。");
                    if (!MatchesDigest(part, sha))
                        throw new IOException("安装包 SHA-256 校验失败，已删除下载文件。");
                    lock (cancelLock)
                    {
                        if (dlCanceled) throw new OperationCanceledException(CanceledMessage);
                        acceptingCancel = false;
                    }
                    if (File.Exists(final)) File.Replace(part, final, null);
                    else File.Move(part, final);
                    r.Sha256 = sha;
                    part = null;
                    path = final;
                }
                catch (OperationCanceledException)
                {
                    error = CanceledMessage;
                    try { if (part != null && File.Exists(part)) File.Delete(part); } catch { }
                }
                catch (Exception ex)
                {
                    error = DescribeNetworkError(ex);
                    if (ex is IOException && (ex.Message.StartsWith("安装包", StringComparison.Ordinal) || ex.Message.StartsWith("下载", StringComparison.Ordinal))) error = ex.Message;
                    try { if (part != null && File.Exists(part)) File.Delete(part); } catch { }
                }
                lock (cancelLock)
                {
                    if (dlCanceled) error = CanceledMessage;
                    acceptingCancel = false;
                    pendingRequest = null;
                    dlCanceled = false;
                }
                EndUpdate();
                try { if (done != null) done(path, error); } catch { }
            });
        }

        // Starts the downloaded installer silently with /S /LAUNCH /D=<current install dir> and exits VineDock.
        // Returns false (with a message) when the installer could not be started; the caller stays open.
        public static bool LaunchInstallerAndExit(string installerPath, ReleaseInfo release, out string error)
        {
            error = null;
            if (!TryBeginUpdate()) { error = "另一个更新任务正在运行，请稍后重试。"; return false; }
            try
            {
                if (string.IsNullOrEmpty(installerPath) || !File.Exists(installerPath))
                { error = "下载的安装包不存在，请重新检查更新并下载。"; return false; }
                if (release == null || string.IsNullOrEmpty(release.Sha256) ||
                    !string.Equals(Path.GetFileName(installerPath), "VineDockSetup-" + release.Version + ".exe", StringComparison.OrdinalIgnoreCase) ||
                    !MatchesDigest(installerPath, release.Sha256))
                { error = "待安装文件已改变或无法验证，请重新下载。"; return false; }
                string dir = Path.GetDirectoryName(Application.ExecutablePath);
                if (string.IsNullOrEmpty(dir)) { error = "无法确定当前安装目录。"; return false; }
                dir = dir.TrimEnd('\\');
                string arg = "/S /LAUNCH /D=" + (dir.IndexOf(' ') >= 0 ? "\"" + dir + "\"" : dir);
                Process.Start(new ProcessStartInfo(installerPath, arg)
                {
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(installerPath)
                });
            }
            catch (Exception ex) { error = "无法启动安装程序：" + ex.Message; return false; }
            finally { EndUpdate(); }
            try { Program.QuitRequested = true; Application.Exit(); } catch { }
            return true;
        }
    }
}