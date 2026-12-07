using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace ArkProfileEditor
{
    class ReleaseInfo
    {
        public Version Version;
        public string PageUrl;
        public string ExeUrl;
        public string SigUrl;
    }

    // Self-update from GitHub releases. A download is installed only when its RSA-SHA256 signature verifies
    // against UpdateKey.PublicKeyXml and its file version matches the release tag. Sends only a generic User-Agent.
    static class Updater
    {
        const string Repo = "Exotic209093/ark-profile-editor";
        const string Api = "https://api.github.com/repos/" + Repo + "/releases/latest";
        const string DownloadPrefix = "https://github.com/" + Repo + "/releases/download/";
        public const string AssetName = "ARK-Profile-Editor.exe";
        const int MaxExeBytes = 20 * 1024 * 1024;

        public static Version Current
        {
            get { return Normalize(Assembly.GetExecutingAssembly().GetName().Version); }
        }

        static Version Normalize(Version v)
        {
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        }

        public static ReleaseInfo FetchLatest()
        {
            string json = Encoding.UTF8.GetString(Download(Api, 1024 * 1024, "application/vnd.github+json"));
            Match tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9][0-9.]*)\"");
            Version v;
            if (!tag.Success || !Version.TryParse(tag.Groups[1].Value.TrimEnd('.'), out v)) return null;
            Match page = Regex.Match(json, "\"html_url\"\\s*:\\s*\"(https://github\\.com/[^\"]+/releases/tag/[^\"]+)\"");
            string assetPattern = "\"browser_download_url\"\\s*:\\s*\"(" + Regex.Escape(DownloadPrefix) + "[^\"/]+/" + Regex.Escape(AssetName) + "{0})\"";
            Match exe = Regex.Match(json, string.Format(assetPattern, ""));
            Match sig = Regex.Match(json, string.Format(assetPattern, "\\.sig"));
            return new ReleaseInfo
            {
                Version = Normalize(v),
                PageUrl = page.Success ? page.Groups[1].Value : "https://github.com/" + Repo + "/releases/latest",
                ExeUrl = exe.Success ? exe.Groups[1].Value : null,
                SigUrl = sig.Success ? sig.Groups[1].Value : null,
            };
        }

        public static void CheckAsync(Control owner, Action<ReleaseInfo> onNewer)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    ReleaseInfo r = FetchLatest();
                    if (r == null || r.Version <= Current || !owner.IsHandleCreated) return;
                    owner.BeginInvoke((Action)(() => onNewer(r)));
                }
                catch { }
            });
        }

        // Downloads, verifies and swaps in the new exe at target. Blocking; run off the UI thread.
        public static void DownloadAndInstall(ReleaseInfo r, string target)
        {
            if (r.ExeUrl == null || r.SigUrl == null)
                throw new InvalidOperationException("This release has no signed download, so it can't be installed automatically.");
            byte[] exe = Download(r.ExeUrl, MaxExeBytes, null);
            byte[] sig = Download(r.SigUrl, 64 * 1024, null);
            Install(exe, sig, r.Version, target);
        }

        public static void Install(byte[] exe, byte[] sigFile, Version expected, string target)
        {
            if (!VerifySignature(exe, sigFile))
                throw new InvalidDataException("The download's signature didn't match, so it wasn't installed.");
            Version got = FileVersionOf(exe);
            if (expected != null && got != expected)
                throw new InvalidDataException("The download is version " + got + ", not " + expected + ", so it wasn't installed.");

            string newPath = target + ".new";
            string oldPath = target + ".old";
            File.WriteAllBytes(newPath, exe);
            if (File.Exists(oldPath)) File.Delete(oldPath);
            File.Move(target, oldPath); // a running exe can be renamed
            try { File.Move(newPath, target); }
            catch
            {
                File.Move(oldPath, target);
                throw;
            }
        }

        public static bool VerifySignature(byte[] data, byte[] sigFile)
        {
            try
            {
                byte[] sig = Convert.FromBase64String(Encoding.ASCII.GetString(sigFile).Trim());
                using (var rsa = new RSACryptoServiceProvider(new CspParameters(24)))
                {
                    rsa.PersistKeyInCsp = false;
                    rsa.FromXmlString(UpdateKey.PublicKeyXml);
                    using (var sha = new SHA256CryptoServiceProvider())
                        return rsa.VerifyData(data, sha, sig);
                }
            }
            catch { return false; }
        }

        static Version FileVersionOf(byte[] exe)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "arkpe-" + Guid.NewGuid().ToString("N") + ".exe");
            try
            {
                File.WriteAllBytes(tmp, exe);
                FileVersionInfo info = FileVersionInfo.GetVersionInfo(tmp);
                return new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart);
            }
            finally { try { File.Delete(tmp); } catch { } }
        }

        // Removes the previous exe left behind by an update. Returns true when nothing is left.
        public static bool CleanupOld(string target)
        {
            bool clean = true;
            foreach (string p in new[] { target + ".old", target + ".new" })
            {
                try { if (File.Exists(p)) File.Delete(p); }
                catch { clean = false; }
            }
            return clean;
        }

        static byte[] Download(string url, int maxBytes, string accept)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "ark-profile-editor";
            if (accept != null) req.Accept = accept;
            req.Timeout = 20000;
            req.ReadWriteTimeout = 20000;
            using (WebResponse resp = req.GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (var ms = new MemoryStream())
            {
                var buffer = new byte[81920];
                int n;
                while ((n = s.Read(buffer, 0, buffer.Length)) > 0)
                {
                    ms.Write(buffer, 0, n);
                    if (ms.Length > maxBytes) throw new InvalidDataException("Download is larger than expected.");
                }
                return ms.ToArray();
            }
        }
    }
}
