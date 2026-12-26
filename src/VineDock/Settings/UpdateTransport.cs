using System;
using System.IO;

namespace VineDock
{
    static partial class OnlineUpdate
    {
        static bool IsOfficialHost(string host)
        {
            string h = (host ?? "").ToLowerInvariant();
            return h == "api.github.com" || h == "github.com" || h == "objects.githubusercontent.com" ||
                h == "release-assets.githubusercontent.com" || h == "github-releases.githubusercontent.com";
        }

        static bool IsRedirectStatus(int code)
        {
            return code == 301 || code == 302 || code == 303 || code == 307 || code == 308;
        }

        // 官方下载地址只接受 GitHub Releases 的 HTTPS 直链或 GitHub 文件分发域，
        // 并且地址必须指向本次版本的安装包文件名。
        static bool IsTrustedOfficialDownload(Uri u, string expectedName)
        {
            if (u == null || !u.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(u.Host)) return false;
            if (!string.IsNullOrEmpty(u.UserInfo)) return false;
            string host = u.Host.ToLowerInvariant();
            if (!IsOfficialHost(host) || host == "api.github.com") return false;
            if (host == "github.com")
            {
                if (!u.AbsolutePath.StartsWith("/putaojun-boom/VineDock/releases/download/", StringComparison.OrdinalIgnoreCase)) return false;
                return string.Equals(System.IO.Path.GetFileName(Uri.UnescapeDataString(u.AbsolutePath)), expectedName, StringComparison.OrdinalIgnoreCase);
            }
            string hay = Uri.UnescapeDataString(u.PathAndQuery);
            return hay.IndexOf(expectedName, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // A 3xx is a normal GetResponse result on .NET Framework with redirects off.
        // Keep the response alive until the final reader returns, even on cancellation.
        internal sealed class Reply : IDisposable
        {
            internal int Status;
            internal string Location;
            internal long Length;
            internal Func<Stream> Body;
            internal Action Release;
            public void Dispose() { if (Release != null) Release(); }
        }

        internal static T ReadResponse<T>(string url, string installer, Func<Uri, Reply> send, Func<Reply,T> read)
        {
            for (int i = 0; i < 6; i++)
            {
                Uri uri;
                if (!Uri.TryCreate(url, UriKind.Absolute, out uri) || uri.Scheme != Uri.UriSchemeHttps ||
                    !uri.IsDefaultPort || uri.UserInfo.Length != 0 || !IsOfficialHost(uri.Host) ||
                    (installer != null && !IsTrustedOfficialDownload(uri, installer)))
                    throw new InvalidDataException("更新地址不在可信的 HTTPS 发布来源内。");
                using (Reply reply = send(uri))
                {
                    if (reply.Status == 200) return read(reply);
                    Uri next;
                    if (!IsRedirectStatus(reply.Status) || string.IsNullOrWhiteSpace(reply.Location) ||
                        !Uri.TryCreate(uri, reply.Location, out next))
                        throw new InvalidDataException("更新服务器响应无效，HTTP " + reply.Status);
                    url = next.AbsoluteUri;
                }
            }
            throw new InvalidDataException("更新服务器跳转次数过多。");
        }

        internal static long CopyBounded(Stream input, Stream output, long limit, Action<long> progress)
        {
            var buf = new byte[65536];
            long count = 0;
            int n;
            while ((n = input.Read(buf, 0, buf.Length)) != 0)
            {
                if (n > limit - count) throw new InvalidDataException("更新内容超过允许大小。");
                output.Write(buf, 0, n);
                count += n;
                if (progress != null) progress(count);
            }
            return count;
        }

    }
}
