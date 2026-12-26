// 1.0.8: built-in default GitHub Releases source (putaojun-boom/VineDock), standalone one-click update button.
// Source URL is stored in dock.txt as "@update-url = <url>". Two response formats are accepted:
//   1) GitHub Releases API: https://api.github.com/repos/OWNER/REPO/releases/latest
//   2) Generic update.json: {"version":"1.0.4","notes":"...","url":"https://.../VineDockSetup-1.0.4.exe","sha256":"..."}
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
    static class OnlineUpdate
    {
        public const string ConfigKey = "update-url";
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

        public static string GetSourceUrl()
        {
            string s = SetCfg.Get(ConfigKey);
            if (string.IsNullOrEmpty(s)) return null;
            s = s.Trim();
            return s.Length == 0 ? null : s;
        }

        public static string ResolveSourceUrl()
        {
            string s = GetSourceUrl();
            return string.IsNullOrEmpty(s) ? DefaultSourceUrl : s;
        }

        public static string SourceKind(string url)
        {
            Uri u;
            if (Uri.TryCreate(url, UriKind.Absolute, out u) &&
                u.Host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase) &&
                u.AbsolutePath.IndexOf("/releases", StringComparison.OrdinalIgnoreCase) >= 0)
                return "GitHub Releases API";
            return "update.json";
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
                string fallbackExe = null, fallbackSha = null;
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
                        if (name.StartsWith("VineDockSetup", StringComparison.OrdinalIgnoreCase) &&
                            name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            info.Url = dl; info.Sha256 = sha; break;
                        }
                        if (fallbackExe == null && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        { fallbackExe = dl; fallbackSha = sha; }
                    }
                }
                if (string.IsNullOrEmpty(info.Url))
                {
                    info.Url = fallbackExe ?? "";
                    info.Sha256 = fallbackSha ?? "";
                }
                if (string.IsNullOrEmpty(info.Url))
                    throw new FormatException("该 GitHub 发布中没有可用的 VineDockSetup-*.exe 安装包附件");
            }
            // Validate version and download URL.
            int dummy;
            ParseNumbers(info.Version, out dummy);
            info.Version = CleanVersion(info.Version);
            if (!IsHttpUrl(info.Url)) throw new FormatException("安装包下载地址无效（仅支持 HTTP/HTTPS）");
            if (!string.IsNullOrEmpty(info.Sha256))
            {
                string sh = info.Sha256.Trim();
                if (sh.Length != 64) throw new FormatException("sha256 字段应为 64 位十六进制字符串");
                for (int i = 0; i < sh.Length; i++)
                    if (!Uri.IsHexDigit(sh[i])) throw new FormatException("sha256 字段应为 64 位十六进制字符串");
            }
            return info;
        }

        static string FetchText(string url, int timeoutMs)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.UserAgent = "VineDock/" + CurrentVersion();
            req.Accept = "application/vnd.github+json, application/json, text/plain, */*";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.AllowAutoRedirect = true;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (WebResponse resp = req.GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (var r = new StreamReader(s, Encoding.UTF8))
                return r.ReadToEnd();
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
            if (ex is FormatException || ex is IOException) return ex.Message;
            return "检查更新失败：" + ex.Message;
        }

        // Non-blocking check. Callback always fires once, from a worker thread.
        public static void CheckAsync(string sourceUrl, Action<CheckResult> done)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                var res = new CheckResult { CurrentVersion = CurrentVersion() };
                try
                {
                    string norm, err;
                    if (!TryNormalizeSourceUrl(sourceUrl, out norm, out err)) throw new FormatException(err);
                    string json = FetchText(norm, CheckTimeoutMs);
                    ReleaseInfo r = ParseRelease(json, norm);
                    res.LatestVersion = r.Version;
                    int cmp = CompareVersions(r.Version, res.CurrentVersion);
                    res.Release = cmp > 0 ? r : null;
                    res.Ok = true;
                }
                catch (Exception ex) { res.Ok = false; res.Error = DescribeNetworkError(ex); }
                try { if (done != null) done(res); } catch { }
            });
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

        // Downloads to %TEMP%\VineDockUpdate, verifies sha256 when supplied. Callback fires once.
        public static void DownloadAsync(ReleaseInfo r, Action<string, string> done)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string path = null, error = null, part = null;
                try
                {
                    if (r == null || !IsHttpUrl(r.Url)) throw new InvalidDataException("没有可用的安装包下载地址。");
                    string dir = UpdateFolder();
                    Directory.CreateDirectory(dir);
                    string safeVer = (r.Version ?? "update");
                    foreach (char ch in Path.GetInvalidFileNameChars()) safeVer = safeVer.Replace(ch, '_');
                    string final = Path.Combine(dir, "VineDockSetup-" + safeVer + ".exe");
                    part = final + ".part";
                    try { if (File.Exists(part)) File.Delete(part); } catch { }

                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(r.Url);
                    req.Method = "GET";
                    req.UserAgent = "VineDock/" + CurrentVersion();
                    req.Timeout = DownloadTimeoutMs;
                    req.ReadWriteTimeout = DownloadTimeoutMs;
                    req.AllowAutoRedirect = true;
                    req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                    using (WebResponse resp = req.GetResponse())
                    using (Stream input = resp.GetResponseStream())
                    using (var output = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        var buf = new byte[65536];
                        int n;
                        while ((n = input.Read(buf, 0, buf.Length)) > 0) output.Write(buf, 0, n);
                    }
                    long len = new FileInfo(part).Length;
                    if (len < 4096) throw new IOException("下载的安装包无效（文件过小）。");
                    if (!string.IsNullOrEmpty(r.Sha256))
                    {
                        string got = ComputeSha256(part);
                        if (!string.Equals(got, r.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                            throw new IOException("安装包 SHA-256 校验失败，已删除下载文件。");
                    }
                    if (File.Exists(final)) File.Delete(final);
                    File.Move(part, final);
                    part = null;
                    path = final;
                }
                catch (Exception ex)
                {
                    error = DescribeNetworkError(ex);
                    if (ex is IOException && ex.Message.StartsWith("安装包", StringComparison.Ordinal)) error = ex.Message;
                    try { if (part != null && File.Exists(part)) File.Delete(part); } catch { }
                }
                try { if (done != null) done(path, error); } catch { }
            });
        }

        // Starts the downloaded installer silently with /S /D=<current install dir> and exits VineDock.
        // Returns false (with a message) when the installer could not be started; the caller stays open.
        public static bool LaunchInstallerAndExit(string installerPath, out string error)
        {
            error = null;
            try
            {
                if (string.IsNullOrEmpty(installerPath) || !File.Exists(installerPath))
                { error = "下载的安装包不存在，请重新检查更新并下载。"; return false; }
                string dir = Path.GetDirectoryName(Application.ExecutablePath);
                if (string.IsNullOrEmpty(dir)) { error = "无法确定当前安装目录。"; return false; }
                dir = dir.TrimEnd('\\');
                string arg = "/S /D=" + (dir.IndexOf(' ') >= 0 ? "\"" + dir + "\"" : dir);
                Process.Start(new ProcessStartInfo(installerPath, arg)
                {
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(installerPath)
                });
            }
            catch (Exception ex) { error = "无法启动安装程序：" + ex.Message; return false; }
            try { Program.QuitRequested = true; Application.Exit(); } catch { }
            return true;
        }
    }
}