// Updates from this project's GitHub Releases: download the newest .msi, check it against GitHub's SHA-256, install it quietly.
// While the repo is private GitHub needs a read-only key; it is stored encrypted for this Windows account and only ever sent to api.github.com.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace FireTabletManager
{
    public class UpdateInfo { public string Version; public string MsiPath; }

    public static class Updater
    {
        public const string Repo = "krabbzdev/KrabbzDev-FireTablets1";
        public const string AppName = "KrabbzDev-FireTabletMonitor";
        public const string CoffeeUrl = "https://buymeacoffee.com/krabbzdev";
        public const string ProjectPage = "https://github.com/" + Repo;

        static string KeyFile { get { return Path.Combine(Store.DataDir, "update-key.bin"); } }
        static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FireTabletManager", "updates"); } }

        public static bool HasKey { get { return File.Exists(KeyFile); } }

        public static void SaveKey(string key)
        {
            if (string.IsNullOrEmpty(key)) { File.Delete(KeyFile); return; }
            Directory.CreateDirectory(Store.DataDir);
            File.WriteAllBytes(KeyFile, ProtectedData.Protect(Encoding.UTF8.GetBytes(key.Trim()), null, DataProtectionScope.CurrentUser));
        }

        static string Key()
        {
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(KeyFile), null, DataProtectionScope.CurrentUser)); }
            catch (Exception) { return null; }
        }

        // Null when this build is current.
        public static UpdateInfo DownloadIfNewer(string current)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            Dictionary<string, object> release;
            try
            {
                using (var reply = GetApi("https://api.github.com/repos/" + Repo + "/releases/latest"))
                using (var reader = new StreamReader(reply.GetResponseStream()))
                    release = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(reader.ReadToEnd());
            }
            catch (WebException e)
            {
                var status = e.Response is HttpWebResponse ? (int)((HttpWebResponse)e.Response).StatusCode : 0;
                if (status == 401) throw new Exception("GitHub did not accept the update key. Paste a new one in Settings.");
                if (status == 404) throw new Exception(HasKey ? "The update key cannot see the project." : "The project is private: add an update key in Settings.");
                throw new Exception("GitHub could not be reached.");
            }
            string tag = release["tag_name"] as string;
            if (!Releases.IsNewer(tag, current)) return null;
            foreach (Dictionary<string, object> asset in (IEnumerable)release["assets"])
                if (((string)asset["name"]).EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
                    return new UpdateInfo { Version = tag.TrimStart('v'), MsiPath = Download(asset) };
            throw new Exception("The newest release has no installer.");
        }

        // If the repo was renamed or moved, GitHub answers 301/302 with the new api.github.com address. Follow it (at most 3 hops),
        // but only to api.github.com over https, so the key never goes anywhere else.
        static HttpWebResponse GetApi(string url)
        {
            var reply = Get(url, "application/vnd.github+json");
            for (int hop = 0; hop < 3 && (int)reply.StatusCode >= 300 && (int)reply.StatusCode < 400; hop++)
            {
                string next = reply.Headers["Location"];
                reply.Close();
                if (next == null || !next.StartsWith("https://api.github.com/")) throw new Exception("GitHub sent the update check somewhere unexpected.");
                reply = Get(next, "application/vnd.github+json");
            }
            if ((int)reply.StatusCode >= 300 && (int)reply.StatusCode < 400) { reply.Close(); throw new Exception("GitHub kept redirecting the update check."); }
            return reply;
        }

        static HttpWebResponse Get(string url, string accept)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "FireTabletManager";
            request.Accept = accept;
            request.AllowAutoRedirect = false;
            string key = Key();
            if (key != null && request.RequestUri.Host == "api.github.com") request.Headers[HttpRequestHeader.Authorization] = "Bearer " + key;
            return (HttpWebResponse)request.GetResponse();
        }

        static string Download(Dictionary<string, object> asset)
        {
            object digest;
            string expected = asset.TryGetValue("digest", out digest) ? digest as string : null;
            if (expected == null || !expected.StartsWith("sha256:")) throw new Exception("The release has no SHA-256 to check against.");
            Directory.CreateDirectory(Dir);
            foreach (var old in Directory.GetFiles(Dir, "*.msi")) File.Delete(old);
            string path = Path.Combine(Dir, Path.GetFileName((string)asset["name"]));

            // GitHub answers with a one-time download address; Get() sends the key only to api.github.com, never there.
            var reply = Get((string)asset["url"], "application/octet-stream");
            for (int hop = 0; hop < 3 && (int)reply.StatusCode >= 300 && (int)reply.StatusCode < 400; hop++)
            {
                string next = reply.Headers["Location"];
                reply.Close();
                if (next == null || !next.StartsWith("https://")) throw new Exception("Unexpected download address.");
                reply = Get(next, "application/octet-stream");
            }
            using (reply)
            using (var from = reply.GetResponseStream())
            using (var to = File.Create(path))
                from.CopyTo(to);

            string actual;
            using (var sha = SHA256.Create())
            using (var file = File.OpenRead(path))
                actual = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
            if (!string.Equals(actual, expected.Substring(7), StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(path);
                throw new Exception("The download failed its SHA-256 check and was deleted.");
            }
            return path;
        }

        // A hidden helper waits for this copy to exit, installs, and starts the app again. Exit right after calling.
        public static void Install(UpdateInfo update)
        {
            Helper("start \"\" /wait msiexec.exe /i \"" + update.MsiPath + "\" /qn /l*v \"" + Path.Combine(Dir, "install.log") + "\" & ", "--tray --updated");
        }

        public static void Relaunch() { Helper("", "--updated"); }

        static void Helper(string first, string args)
        {
            Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & " + first + "start \"\" \"" + Application.ExecutablePath + "\" " + args)
            { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden });
        }
    }
}
