using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace ArkProfileEditor
{
    // Asks GitHub for the latest release once per launch. Sends nothing except a generic User-Agent.
    static class UpdateChecker
    {
        const string Api = "https://api.github.com/repos/Exotic209093/ark-profile-editor/releases/latest";

        public static Version Current
        {
            get
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
            }
        }

        public static void CheckAsync(Control owner, Action<string, string> onNewer)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
                    var req = (HttpWebRequest)WebRequest.Create(Api);
                    req.UserAgent = "ark-profile-editor";
                    req.Accept = "application/vnd.github+json";
                    req.Timeout = 8000;
                    string json;
                    using (WebResponse resp = req.GetResponse())
                    using (var reader = new StreamReader(resp.GetResponseStream()))
                        json = reader.ReadToEnd();

                    Match tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9][0-9.]*)\"");
                    Match url = Regex.Match(json, "\"html_url\"\\s*:\\s*\"([^\"]+/releases/tag/[^\"]+)\"");
                    Version latest;
                    if (!tag.Success || !Version.TryParse(tag.Groups[1].Value.TrimEnd('.'), out latest)) return;
                    latest = new Version(latest.Major, latest.Minor, Math.Max(0, latest.Build));
                    if (latest <= Current || !owner.IsHandleCreated) return;
                    string link = url.Success ? url.Groups[1].Value : "https://github.com/Exotic209093/ark-profile-editor/releases/latest";
                    owner.BeginInvoke((Action)(() => onNewer(latest.ToString(), link)));
                }
                catch { }
            });
        }
    }
}
