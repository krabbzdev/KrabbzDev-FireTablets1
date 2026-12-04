// Logic with no window code: tablet list, passwords, Fully Remote Admin calls, sync verdict, album link, network scan.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace FireTabletManager
{
    public class Tablet
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Ip { get; set; }
        public string Role { get; set; } // photos, tracker, other
        public override string ToString() { return Name + " (" + Ip + ")"; }
    }

    // The list of Tablet Options. Add a line here to offer a new one.
    public class TabletOption
    {
        public readonly string Key;   // saved in tablets.json; "photos" and "tracker" have extra behavior
        public readonly string Name;
        public readonly string Note;  // what else this option needs, shown when it is picked
        TabletOption(string key, string name, string note = "") { Key = key; Name = name; Note = note; }
        public override string ToString() { return Name; }

        public static readonly TabletOption[] All = {
            new TabletOption("photos", "Shared iCloud Photo Frame", "Needs this app on a Windows PC to do the sync."),
            new TabletOption("tracker", "Flight and Weather Tracker", "Requires a Raspberry Pi ADS-B receiver on your network."),
            new TabletOption("other", "Other")
        };
        public static int IndexOf(string key)
        {
            int i = Array.FindIndex(All, o => o.Key == key);
            return i >= 0 ? i : All.Length - 1;
        }
    }

    public static class Store
    {
        public static string Home { get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }
        public static string DataDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FireTabletManager"); } }
        static string TabletFile { get { return Path.Combine(DataDir, "tablets.json"); } }
        static string PasswordFile { get { return Path.Combine(Home, "photoframe-tablet-passwords.json"); } }

        public static List<Tablet> Defaults()
        {
            return new List<Tablet> {
                new Tablet { Id = "living", Name = "Living Room", Ip = "10.3.40.146", Role = "photos" },
                new Tablet { Id = "office", Name = "Office", Ip = "10.3.40.150", Role = "tracker" }
            };
        }

        public static List<Tablet> LoadTablets()
        {
            if (!File.Exists(TabletFile)) return Defaults();
            try { return new JavaScriptSerializer().Deserialize<List<Tablet>>(File.ReadAllText(TabletFile)) ?? Defaults(); }
            catch (Exception) { return Defaults(); }
        }

        public static void SaveTablets(List<Tablet> tablets)
        {
            Directory.CreateDirectory(DataDir);
            File.WriteAllText(TabletFile, new JavaScriptSerializer().Serialize(tablets));
        }

        static Dictionary<string, string> Passwords()
        {
            if (!File.Exists(PasswordFile)) return new Dictionary<string, string>();
            // A damaged file throws, so saving never silently replaces other tablets' passwords.
            return new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(File.ReadAllText(PasswordFile).TrimStart('﻿'));
        }

        public static string Password(string id)
        {
            try { string p; return Passwords().TryGetValue(id, out p) ? p : null; }
            catch (Exception) { return null; }
        }

        public static void SavePassword(string id, string password)
        {
            var all = Passwords();
            all[id] = password;
            File.WriteAllText(PasswordFile, new JavaScriptSerializer().Serialize(all));
        }

        public static string NewId(string name, IEnumerable<Tablet> existing)
        {
            string slug = Regex.Replace((name ?? "").ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            if (slug.Length == 0) slug = "tablet";
            string id = slug;
            for (int n = 2; existing.Any(t => t.Id == id); n++) id = slug + "-" + n;
            return id;
        }

        // Only home-network addresses, so a password can never be sent out to the internet.
        public static bool IsHomeAddress(string ip)
        {
            if (!Regex.IsMatch(ip ?? "", @"^\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}$")) return false;
            int[] p = ip.Split('.').Select(int.Parse).ToArray();
            if (p.Any(x => x > 255)) return false;
            return p[0] == 10 || (p[0] == 192 && p[1] == 168) || (p[0] == 172 && p[1] >= 16 && p[1] <= 31);
        }
    }

    public static class Fully
    {
        public static string Url(string ip, string cmd, string password, IDictionary<string, string> args)
        {
            var url = new StringBuilder("http://" + ip + ":2323/" + cmd + "?type=json");
            if (!string.IsNullOrEmpty(password)) url.Append("&password=" + Uri.EscapeDataString(password));
            if (args != null) foreach (var kv in args) url.Append("&" + kv.Key + "=" + Uri.EscapeDataString(kv.Value ?? ""));
            return url.ToString();
        }

        // Error messages never include the address that was called, because it carries the password.
        public static byte[] Bytes(Tablet t, string cmd, IDictionary<string, string> args)
        {
            if (!Store.IsHomeAddress(t.Ip)) throw new Exception("That is not a home network address.");
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(Url(t.Ip, cmd, Store.Password(t.Id), args));
                request.Proxy = null;
                request.Timeout = 10000;
                request.ReadWriteTimeout = 10000;
                request.AllowAutoRedirect = false;
                using (var response = request.GetResponse())
                using (var stream = response.GetResponseStream())
                using (var memory = new MemoryStream()) { stream.CopyTo(memory); return memory.ToArray(); }
            }
            catch (WebException) { throw new Exception("Cannot reach the tablet. Check that it is on and Remote Administration is on."); }
            catch (IOException) { throw new Exception("The tablet stopped answering."); }
        }

        public static Dictionary<string, object> Parse(string text)
        {
            Dictionary<string, object> o;
            try
            {
                var js = new JavaScriptSerializer { MaxJsonLength = 8000000 };
                o = js.Deserialize<Dictionary<string, object>>(text);
            }
            catch (Exception) { o = null; }
            if (o == null) throw new Exception("The tablet sent an answer this app does not understand. It may need a password.");
            object status;
            if (o.TryGetValue("status", out status) && "Error".Equals(status))
                throw new Exception("Tablet says: " + (o.ContainsKey("statustext") ? o["statustext"] : "error"));
            return o;
        }

        public static Dictionary<string, object> Json(Tablet t, string cmd, IDictionary<string, string> args)
        {
            return Parse(Encoding.UTF8.GetString(Bytes(t, cmd, args)));
        }

        public static string Describe(IDictionary<string, object> info)
        {
            var bits = new List<string>();
            object v;
            if (info.TryGetValue("batteryLevel", out v))
            {
                object plugged;
                bool charging = (info.TryGetValue("isPlugged", out plugged) || info.TryGetValue("plugged", out plugged)) && true.Equals(plugged);
                bits.Add("Battery " + v + "%" + (charging ? ", charging" : ""));
            }
            if (info.TryGetValue("isInScreensaver", out v)) bits.Add(true.Equals(v) ? "screen dark" : "screen showing");
            if ((info.TryGetValue("currentPage", out v) || info.TryGetValue("currentPageUrl", out v)) && v != null)
            {
                string page = v.ToString().Split('?')[0];
                bits.Add(page.Length > 60 ? page.Substring(0, 60) : page);
            }
            return string.Join("  |  ", bits.ToArray());
        }

        // Never listed or editable: secrets.
        public static bool IsSecret(string key) { return Regex.IsMatch(key, "password|passcode|passwd|pin$|secret|token|apikey|licen[cs]e|key$", RegexOptions.IgnoreCase); }
        // Listed but not editable: changing these would cut off this app's own access.
        public static bool IsLocked(string key) { return key.StartsWith("remoteAdmin", StringComparison.OrdinalIgnoreCase); }
    }

    public enum Light { None, Ok, Busy, Bad }

    public class JobInfo
    {
        public bool Readable = true;
        public bool Exists;
        public int State;       // Task Scheduler: 1 disabled, 3 ready, 4 running
        public int Result;      // 0 ok, 267009 running, 267011 never ran
        public DateTime Last;
        public DateTime Next;
    }

    public class ManualRun { public DateTime At { get; set; } public int Code { get; set; } public string Log { get; set; } }

    public class Verdict
    {
        public Light Light; public string Head; public string Detail;
        public Verdict(Light light, string head, string detail) { Light = light; Head = head; Detail = detail; }
    }

    public static class SyncJudge
    {
        const int StaleHours = 26;
        static string When(DateTime t) { return t.ToString("ddd MMM d, h:mm tt"); }

        public static Verdict Judge(JobInfo job, ManualRun manual, DateTime now)
        {
            if (!job.Readable) return new Verdict(Light.None, "Could not read the nightly job", "Windows did not answer.");
            if (!job.Exists)
            {
                if (manual != null) return new Verdict(manual.Code == 0 ? Light.Ok : Light.Bad,
                    manual.Code == 0 ? "Last manual sync worked" : "Last manual sync failed", When(manual.At) + ". No nightly job on this PC.");
                return new Verdict(Light.None, "No nightly job on this PC", "Use Set up nightly sync if this PC should run it.");
            }
            bool ran = job.Last.Year >= 2020 && job.Result != 267011;
            string next = job.Next.Year >= 2020 ? " Next run: " + When(job.Next) + "." : "";
            if (job.State == 4) return new Verdict(Light.Busy, "Nightly sync is running", "");
            if (job.State == 1) return new Verdict(Light.Bad, "Nightly job is turned off", "Press Set up nightly sync to turn it back on.");
            if (manual != null && (!ran || manual.At > job.Last))
            {
                if (manual.Code != 0) return new Verdict(Light.Bad, "Last sync failed", "Manual run, " + When(manual.At) + "." + next);
                if ((now - manual.At).TotalHours < StaleHours) return new Verdict(Light.Ok, "Photos are up to date", "Manual run, " + When(manual.At) + "." + next);
            }
            if (!ran) return new Verdict(Light.Busy, "Nightly sync has not run yet", next.Trim());
            if (job.Result != 0 && job.Result != 267009)
                return new Verdict(Light.Bad, "Last sync failed", "Nightly run, " + When(job.Last) + " (code " + job.Result + "). Press Sync now to see why.");
            int hours = (int)(now - job.Last).TotalHours;
            if (hours >= StaleHours) return new Verdict(Light.Bad, "No sync for " + hours + " hours", "The job only runs while someone is signed in to Windows.");
            return new Verdict(Light.Ok, "Photos are up to date", "Nightly run, " + When(job.Last) + "." + next);
        }
    }

    public static class Album
    {
        public static bool IsValid(string link)
        {
            return Regex.IsMatch((link ?? "").Trim(), @"^https://(www\.)?icloud\.com/sharedalbum/(?:[a-z-]+/)?#[A-Za-z0-9]{10,}$", RegexOptions.IgnoreCase);
        }
        public static string HideLinks(string text)
        {
            return Regex.Replace(text ?? "", @"https?://\S*(sharedalbum|sharedstreams|icloud)\S*", "[iCloud link hidden]", RegexOptions.IgnoreCase);
        }
    }

    public static class Scanner
    {
        // "10.3.40" from this PC's own address; a home-network adapter wins.
        public static List<string> LocalNetworks()
        {
            var found = new List<string>();
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var a in nic.GetIPProperties().UnicastAddresses)
                {
                    string ip = a.Address.ToString();
                    if (a.Address.AddressFamily == AddressFamily.InterNetwork && Store.IsHomeAddress(ip))
                    {
                        string net = ip.Substring(0, ip.LastIndexOf('.'));
                        if (!found.Contains(net)) found.Add(net);
                    }
                }
            }
            return found;
        }

        // Every address in the /24 that answers on Fully's Remote Administration port.
        public static List<string> Scan(string network, int port)
        {
            var tries = Enumerable.Range(1, 254).Select(i =>
            {
                var client = new TcpClient();
                string ip = network + "." + i;
                return new { Ip = ip, Client = client, Task = client.ConnectAsync(ip, port) };
            }).ToList();
            try { Task.WaitAll(tries.Select(x => (Task)x.Task).ToArray(), 3000); }
            catch (AggregateException) { /* most addresses refuse: expected */ }
            var hits = tries.Where(x => x.Task.Status == TaskStatus.RanToCompletion && x.Client.Connected).Select(x => x.Ip).ToList();
            foreach (var x in tries) x.Client.Close();
            return hits;
        }
    }
}
