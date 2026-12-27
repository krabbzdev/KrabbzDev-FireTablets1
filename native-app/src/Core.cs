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
        public string Model { get; set; } // type of tablet, filled in the first time it answers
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

    // The choices made in Settings. Saved in settings.json next to the tablet list.
    public class AppSettings
    {
        public string Appearance { get; set; }      // windows, light, dark
        public bool OpenAtSignIn { get; set; }
        public bool NoStartWithWindows { get; set; } // remembered so an update does not switch it back on
        public bool NotifyOnFail { get; set; }
        public bool AutoUpdate { get; set; }
        public int CheckHours { get; set; }
        public int DarkFrom { get; set; }           // photo frame: screen off from this hour...
        public int DarkUntil { get; set; }          // ...until this one. The same hour twice = never off.
        public int PhotoSeconds { get; set; }
        public int DarkAgainSeconds { get; set; }   // after a touch in the off hours
        public int SyncEveryHours { get; set; }     // 0 = once a day, else repeat every this many hours
        public static readonly int[] RepeatChoices = { 0, 12, 6, 4, 2 };
        public string TrackerPlace { get; set; }    // shown on the tracker, such as "Tampa, FL"
        public string TrackerTz { get; set; }
        public double? WeatherLat { get; set; }
        public double? WeatherLon { get; set; }
        public double? MapLat { get; set; }
        public double? MapLon { get; set; }
        public string TrackerHide { get; set; }     // parts of the tracker screen switched off, such as "route,forecast"
        public static readonly string[] TrackerParts = { "weather", "forecast", "cards", "airline", "type", "route", "altspeed", "rings", "overhead", "ovAirline", "ovRoute", "ovProgress", "ovType", "ovReg", "ovStats", "ovPhoto", "airports" };
        public bool Hides(string part) { return Array.IndexOf((TrackerHide ?? "").Split(','), part) >= 0; }
        public string MapLabel { get; set; }        // the address the map is centred on, as found
        public string PiAddress { get; set; }       // the ADS-B receiver, such as 192.168.1.20:8080

        // Runs again through the day: the extra lines for the PowerShell that registers the job.
        public string RepeatScript()
        {
            if (SyncEveryHours <= 0) return "";
            string at = SyncHour.ToString("00") + ":" + SyncMinute.ToString("00");
            return "$t.Repetition = (New-ScheduledTaskTrigger -Once -At '" + at + "' -RepetitionInterval (New-TimeSpan -Hours " + SyncEveryHours + ") -RepetitionDuration (New-TimeSpan -Hours 23 -Minutes 59)).Repetition\n";
        }

        public string AdsbSource { get; set; }      // tracker planes: "" = Raspberry Pi, flyitaly, adsbfi, opensky
        public static readonly string[] AdsbSources = { "", "flyitaly", "adsbfi", "opensky" };
        public bool HideLabels { get; set; }        // place, date and caption on each photo
        public bool HideTimer { get; set; }         // the seconds countdown
        public bool NoTransitions { get; set; }     // plain fade only
        public int SyncHour { get; set; }           // when the photo sync job runs on this PC
        public int SyncMinute { get; set; }
        public string SyncDays { get; set; }        // "" = every day, else "Mon,Wed,Fri"
        public static readonly string[] DayNames = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
        static readonly string[] LongDays = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };

        public bool[] Days()
        {
            var on = new bool[7];
            var picked = (SyncDays ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < 7; i++) on[i] = picked.Length == 0 || Array.IndexOf(picked, DayNames[i]) >= 0;
            return on;
        }

        // The longest wait between two runs, in hours: how long without a sync is still normal.
        public int LongestGapHours()
        {
            var on = Days(); int longest = 1, gap = 0;
            for (int i = 0; i < 14; i++) { gap++; if (on[i % 7]) { if (gap > longest && i >= 7) longest = gap; gap = 0; } }
            return SyncEveryHours > 0 ? (longest - 1) * 24 + SyncEveryHours : longest * 24;
        }

        // The trigger part of the PowerShell that registers the job. Built only from numbers and fixed day names.
        public string TriggerScript()
        {
            string at = SyncHour.ToString("00") + ":" + SyncMinute.ToString("00");
            var on = Days(); var names = new List<string>();
            for (int i = 0; i < 7; i++) if (on[i]) names.Add(LongDays[i]);
            return names.Count == 7 ? "New-ScheduledTaskTrigger -Daily -At '" + at + "'" : "New-ScheduledTaskTrigger -Weekly -DaysOfWeek " + string.Join(",", names.ToArray()) + " -At '" + at + "'";
        }

        public string ScheduleText()
        {
            var time = new DateTime(2000, 1, 1, SyncHour, SyncMinute, 0).ToString("h:mm tt");
            string days = string.IsNullOrEmpty(SyncDays) ? "every day" : "on " + SyncDays.Replace(",", ", ");
            return SyncEveryHours > 0 ? "every " + SyncEveryHours + " hours " + days + ", starting at " + time : days + " at " + time;
        }

        public AppSettings()
        {
            Appearance = "windows"; NotifyOnFail = true; AutoUpdate = true; CheckHours = 24;
            DarkFrom = 21; DarkUntil = 8; PhotoSeconds = 12; DarkAgainSeconds = 60; SyncHour = 3; SyncDays = ""; SyncEveryHours = 4;
        }

        public static string DefaultFile { get { return Path.Combine(Store.DataDir, "settings.json"); } }

        public AppSettings Clean()
        {
            if (Appearance != "light" && Appearance != "dark") Appearance = "windows";
            if (CheckHours < 1 || CheckHours > 168) CheckHours = 24;
            if (DarkFrom < 0 || DarkFrom > 23) DarkFrom = 21;
            if (DarkUntil < 0 || DarkUntil > 23) DarkUntil = 8;
            if (PhotoSeconds < 5 || PhotoSeconds > 3600) PhotoSeconds = 12;
            if (DarkAgainSeconds < 10 || DarkAgainSeconds > 3600) DarkAgainSeconds = 60;
            if (Array.IndexOf(AdsbSources, AdsbSource ?? "") < 0) AdsbSource = "";
            AdsbSource = AdsbSource ?? "";
            if (Array.IndexOf(RepeatChoices, SyncEveryHours) < 0) SyncEveryHours = 0;
            TrackerPlace = Regex.Replace(TrackerPlace ?? "", @"[^\p{L}\p{N} ,.'-]", "").Trim();
            if (TrackerPlace.Length > 40) TrackerPlace = TrackerPlace.Substring(0, 40);
            MapLabel = Regex.Replace(MapLabel ?? "", @"[^\p{L}\p{N} ,.'#/-]", "").Trim();
            var hidden = new List<string>();
            foreach (var part in TrackerParts) if (Hides(part)) hidden.Add(part);
            TrackerHide = string.Join(",", hidden.ToArray());
            if (MapLabel.Length > 120) MapLabel = MapLabel.Substring(0, 120);
            if (!Regex.IsMatch(TrackerTz ?? "", @"^[A-Za-z_/+-]{1,40}$")) TrackerTz = "";
            if (!Regex.IsMatch(PiAddress ?? "", @"^[A-Za-z0-9.-]{1,60}(:\d{1,5})?(/[A-Za-z0-9_-]{1,20})?$")) PiAddress = "";
            if (WeatherLat == null || WeatherLon == null || Math.Abs(WeatherLat.Value) > 90 || Math.Abs(WeatherLon.Value) > 180) WeatherLat = WeatherLon = null;
            if (MapLat == null || MapLon == null || Math.Abs(MapLat.Value) > 90 || Math.Abs(MapLon.Value) > 180) MapLat = MapLon = null;
            if (SyncHour < 0 || SyncHour > 23) SyncHour = 3;
            if (SyncMinute < 0 || SyncMinute > 59) SyncMinute = 0;
            var kept = new List<string>();
            foreach (var d in DayNames) if (Array.IndexOf((SyncDays ?? "").Split(','), d) >= 0) kept.Add(d);
            SyncDays = kept.Count == 7 ? "" : string.Join(",", kept.ToArray());
            return this;
        }

        public static AppSettings Load(string file = null)
        {
            try { return (new JavaScriptSerializer().Deserialize<AppSettings>(File.ReadAllText(file ?? DefaultFile)) ?? new AppSettings()).Clean(); }
            catch (Exception) { return new AppSettings(); }
        }

        public void Save(string file = null)
        {
            file = file ?? DefaultFile;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, new JavaScriptSerializer().Serialize(Clean()));
        }

        static string Num(double v) { return Math.Round(v, 5).ToString(System.Globalization.CultureInfo.InvariantCulture); }

        // What sync.js reads (frame-settings.json).
        public string FrameJson()
        {
            Clean();
            return "{\"offStart\":" + DarkFrom + ",\"offEnd\":" + DarkUntil + ",\"seconds\":" + PhotoSeconds + ",\"darkAgain\":" + DarkAgainSeconds +
                ",\"labels\":" + (HideLabels ? "false" : "true") + ",\"timer\":" + (HideTimer ? "false" : "true") + ",\"transitions\":" + (NoTransitions ? "false" : "true") + "}";
        }

        // What the tracker page reads (tracker-settings.js).
        // The plane data actually used: with no receiver address to ask, adsb.fi stands in (it needs no key and no hardware).
        public string Feed { get { return (AdsbSource ?? "").Length == 0 && (PiAddress ?? "").Length == 0 ? "adsbfi" : AdsbSource ?? ""; } }

        // Where the tracker's map is centred: the chosen address, else the chosen town, else the City of Tampa.
        public double CentreLat { get { return MapLat ?? WeatherLat ?? 27.9506; } }
        public double CentreLon { get { return MapLon ?? WeatherLon ?? -82.4572; } }

        public string TrackerScript(string airports = "")
        {
            Clean();
            return "window.TRACKER_LOCAL = {\"offStart\":" + DarkFrom + ",\"offEnd\":" + DarkUntil + ",\"darkAgain\":" + DarkAgainSeconds + (Feed.Length > 0 ? ",\"adsb\":\"" + Feed + "\"" : "") +
                (TrackerPlace.Length > 0 ? ",\"place\":\"" + TrackerPlace.Replace("'", "\\u0027") + "\"" : "") + (TrackerTz.Length > 0 ? ",\"tz\":\"" + TrackerTz + "\"" : "") +
                (PiAddress.Length > 0 ? ",\"pi\":\"" + PiAddress + "\"" : "") +
                (airports.Length > 0 ? ",\"airports\":" + airports : "") +
                (TrackerHide.Length > 0 ? ",\"show\":{\"" + TrackerHide.Replace(",", "\":false,\"") + "\":false}" : "") +
                (WeatherLat != null ? ",\"lat\":" + Num(WeatherLat.Value) + ",\"lon\":" + Num(WeatherLon.Value) : "") +
                (MapLat != null ? ",\"mapLat\":" + Num(MapLat.Value) + ",\"mapLon\":" + Num(MapLon.Value)
                    : WeatherLat != null ? ",\"mapLat\":" + Num(WeatherLat.Value) + ",\"mapLon\":" + Num(WeatherLon.Value) : "") + "};\n"; // no map address: centre on the weather town
        }
    }

    public static class Releases
    {
        // True when the release tag (like v1.0.7) is newer than the running version (like 1.0.5).
        public static bool IsNewer(string tag, string current)
        {
            Version latest, mine;
            return Version.TryParse((tag ?? "").TrimStart('v', 'V'), out latest) && Version.TryParse(current, out mine) && latest > mine;
        }
    }

    public static class Store
    {
        public static string Home { get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }
        public static string DataDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FireTabletManager"); } }
        public static string TabletFile { get { return Path.Combine(DataDir, "tablets.json"); } }
        public static string PasswordFile { get { return Path.Combine(Home, "photoframe-tablet-passwords.json"); } }

        public static List<Tablet> Defaults()
        {
            return new List<Tablet>(); // a new install starts empty; the setup wizard adds the first tablet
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
        public static bool NeedsLogin(string message) { return (message ?? "").IndexOf("login", StringComparison.OrdinalIgnoreCase) >= 0; }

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

        // The type of tablet, from the model code it reports (Amazon's "Identify Fire Tablet Devices" list).
        public static string TabletType(IDictionary<string, object> info)
        {
            object v;
            if (!info.TryGetValue("deviceModel", out v) && !info.TryGetValue("model", out v)) return null;
            string code = (v ?? "").ToString().Trim();
            if (code.Length == 0) return null;
            string name;
            return Models.TryGetValue(code.ToUpperInvariant(), out name) ? name : code;
        }

        static readonly Dictionary<string, string> Models = new Dictionary<string, string> {
            { "KFSNWI", "Fire Max 11 (2023)" },
            { "KFTUWI", "Fire HD 10 (2023)" }, { "KFTRWI", "Fire HD 10 (2021)" }, { "KFTRPWI", "Fire HD 10 Plus (2021)" },
            { "KFMAWI", "Fire HD 10 (2019)" }, { "KFSUWI", "Fire HD 10 (2017, 7th gen)" },
            { "KFRASWI", "Fire HD 8" }, { "KFRAPWI", "Fire HD 8" }, { "KFRAWI", "Fire HD 8 (2022)" }, { "KFONWI", "Fire HD 8 (2020)" },
            { "KFKAWI", "Fire HD 8 (2018)" }, { "KFDOWI", "Fire HD 8 (2017)" }, { "KFGIWI", "Fire HD 8 (2016)" },
            { "KFQUWI", "Fire 7 (2022)" }, { "KFMUWI", "Fire 7 (2019)" }, { "KFAUWI", "Fire 7 (2017)" }
        };

        // Room on the tablet's internal storage, in bytes. False when the tablet does not report it.
        public static bool Storage(IDictionary<string, object> info, out double free, out double total)
        {
            free = total = 0;
            object f, t;
            if (!info.TryGetValue("internalStorageFreeSpace", out f) || !info.TryGetValue("internalStorageTotalSpace", out t) || f == null || t == null) return false;
            if (!double.TryParse(Convert.ToString(f, System.Globalization.CultureInfo.InvariantCulture), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out free)) return false;
            if (!double.TryParse(Convert.ToString(t, System.Globalization.CultureInfo.InvariantCulture), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out total)) return false;
            return free >= 0 && total > 0 && free <= total;
        }

        public static string Gigabytes(double bytes)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            double gb = bytes / (1024d * 1024 * 1024);
            return gb >= 1 ? gb.ToString(gb >= 100 ? "0" : "0.#", inv) + " GB" : (bytes / (1024d * 1024)).ToString("0", inv) + " MB";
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
        public bool Headless = true; // false: the job still starts Node.js directly, which opens a console window on every run
    }

    // Finds a town's position and time zone by name (Open-Meteo's free place search).
    public class Place { public string Name, Detail; public double Lat, Lon; public string Tz; public override string ToString() { return Detail ?? Name; } }
    public static class Places
    {
        public static string Url(string name) { return "https://geocoding-api.open-meteo.com/v1/search?count=8&language=en&format=json&name=" + Uri.EscapeDataString(name.Trim()); }
        public static string AddressUrl(string address) { return "https://nominatim.openstreetmap.org/search?format=jsonv2&limit=6&q=" + Uri.EscapeDataString(address.Trim()); }

        static string Get(string url)
        {
            System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
            using (var web = new System.Net.WebClient { Encoding = System.Text.Encoding.UTF8 })
            {
                web.Headers["User-Agent"] = "AlexaTabletManagement (github.com/krabbzdev/KrabbzDev-FireTablets1)";
                return web.DownloadString(url);
            }
        }

        // Cities and towns by name (Open-Meteo). "Tampa, FL" searches for "Tampa".
        public static List<Place> Cities(string typed) { return ReadCities(Get(Url(typed.Split(',')[0]))); }
        // Street addresses (OpenStreetMap Nominatim).
        public static List<Place> Addresses(string typed) { return ReadAddresses(Get(AddressUrl(typed))); }

        public static List<Place> ReadCities(string json)
        {
            var found = new List<Place>();
            var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            object list;
            if (d == null || !d.TryGetValue("results", out list) || !(list is System.Collections.ArrayList)) return found;
            foreach (Dictionary<string, object> r in (System.Collections.ArrayList)list)
            {
                object v;
                string region = r.TryGetValue("admin1", out v) && v != null ? ", " + v : "";
                string country = r.TryGetValue("country_code", out v) && v != null ? " (" + v + ")" : "";
                found.Add(new Place { Name = r["name"] + region, Detail = r["name"] + region + country, Lat = Convert.ToDouble(r["latitude"]), Lon = Convert.ToDouble(r["longitude"]), Tz = r.TryGetValue("timezone", out v) && v != null ? v.ToString() : "" });
            }
            return found;
        }

        public static List<Place> ReadAddresses(string json)
        {
            var found = new List<Place>();
            var list = new JavaScriptSerializer().Deserialize<List<Dictionary<string, object>>>(json);
            if (list == null) return found;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var r in list)
            {
                string name = Convert.ToString(r["display_name"]);
                found.Add(new Place { Name = name, Detail = name, Lat = Convert.ToDouble(r["lat"], inv), Lon = Convert.ToDouble(r["lon"], inv), Tz = "" });
            }
            return found;
        }
    }

    // The backup file itself: one JSON file holding the setup's files by name.
    public static class BackupFile
    {
        const string App = "Alexa Tablet Management";
        const string OldApp = "KrabbzDev-FireTabletMonitor"; // backups made before the rename still restore
        static readonly string[] Known = { "tablets.json", "settings.json", "passwords.json", "album.txt" };

        public static string Pack(Dictionary<string, string> files, DateTime made)
        {
            return new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "app", App }, { "backup", 1 }, { "made", made.ToString("yyyy-MM-dd HH:mm") }, { "files", files } });
        }

        // Only this app's backups, and only the files it knows. Throws with a plain message otherwise.
        public static Dictionary<string, string> Unpack(string json)
        {
            Dictionary<string, object> d;
            try { d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json); }
            catch (Exception) { throw new Exception("That file is not a backup from this app."); }
            object app, files;
            if (d == null || !d.TryGetValue("app", out app) || !(App.Equals(app) || OldApp.Equals(app)) || !d.TryGetValue("files", out files) || !(files is Dictionary<string, object>))
                throw new Exception("That file is not a backup from this app.");
            var found = new Dictionary<string, string>();
            foreach (var pair in (Dictionary<string, object>)files)
                if (Array.IndexOf(Known, pair.Key) >= 0 && pair.Value is string) found[pair.Key] = (string)pair.Value;
            if (found.Count == 0) throw new Exception("That backup is empty.");
            return found;
        }

        public static string Describe(string name)
        {
            return name == "tablets.json" ? "tablets" : name == "settings.json" ? "settings" : name == "passwords.json" ? "tablet passwords" : "album link";
        }
    }

    // Airports near a point, from the list shipped with the app (code|name|latitude|longitude|size per line).
    public static class Airports
    {
        // Up to 'most' airports within 'miles', as the JSON the tracker page reads. Big airports first, then nearest.
        public static string Near(IEnumerable<string> lines, double lat, double lon, double miles = 45, int most = 24)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var found = new List<Tuple<int, double, string>>();
            foreach (var line in lines)
            {
                var p = line.Split('|');
                double la, lo;
                if (p.Length != 5 || !double.TryParse(p[2], System.Globalization.NumberStyles.Float, inv, out la) || !double.TryParse(p[3], System.Globalization.NumberStyles.Float, inv, out lo)) continue;
                if (Math.Abs(la - lat) > 1.5) continue;
                double dLat = (la - lat) * 69.0, dLon = (lo - lon) * 69.0 * Math.Cos(lat * Math.PI / 180), d = Math.Sqrt(dLat * dLat + dLon * dLon);
                if (d > miles || !Regex.IsMatch(p[0], "^[A-Z0-9]{2,5}$") || "LMS".IndexOf(p[4]) < 0 || p[4].Length != 1) continue;
                found.Add(Tuple.Create("LMS".IndexOf(p[4]), d, "{\"c\":\"" + p[0] + "\",\"lat\":" + la.ToString("0.####", inv) + ",\"lon\":" + lo.ToString("0.####", inv) + ",\"s\":\"" + p[4] + "\"}"));
            }
            return "[" + string.Join(",", found.OrderBy(x => x.Item1).ThenBy(x => x.Item2).Take(most).Select(x => x.Item3).ToArray()) + "]";
        }
    }

    public static class Progress
    {
        // "@progress 42 Downloading photo 90 of 228" -> 42 and the text. False for any other line.
        public static bool Read(string line, out int percent, out string text)
        {
            percent = 0; text = "";
            var m = Regex.Match(line ?? "", @"^@progress (\d{1,3}) (.*)$");
            if (!m.Success) return false;
            percent = Math.Min(100, int.Parse(m.Groups[1].Value)); text = m.Groups[2].Value;
            return true;
        }
    }

    public class ManualRun { public DateTime At { get; set; } public int Code { get; set; } public string Log { get; set; } }

    public class Verdict
    {
        public Light Light; public string Head; public string Detail;
        public Verdict(Light light, string head, string detail) { Light = light; Head = head; Detail = detail; }
    }

    public static class SyncJudge
    {
        public static int StaleHours = 26; // the longest normal wait between runs, plus 2 hours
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
            if (!job.Headless) return new Verdict(Light.Bad, "Nightly job needs updating", "Press More > Set up nightly sync once. It stops the pop-up window and lets a failed sync try again by itself.");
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
            return Regex.IsMatch((link ?? "").Trim(), @"^https://(www\.)?icloud\.com/sharedalbum/(?:[a-z-]+/)?#[A-Za-z0-9_-]{10,}$", RegexOptions.IgnoreCase);
        }
        // Why a pasted link was refused, without repeating the link.
        public static string Why(string link)
        {
            string s = (link ?? "").Trim();
            string how = "\n\nTo get the right one: in Photos open the shared album, tap the people icon, turn on Public Website, then Share Link. It looks like https://www.icloud.com/sharedalbum/# followed by a code.";
            if (s.Length == 0) return "Paste the link first.";
            if (Regex.IsMatch(s, @"^https://share\.icloud\.com/|icloud\.com/photos", RegexOptions.IgnoreCase))
                return "That is an iCloud Link to some photos, not a shared album's public website link. The sync cannot read that kind." + how;
            if (Regex.IsMatch(s, @"icloud\.com/sharedalbum", RegexOptions.IgnoreCase))
                return "That is a shared album link, but the part after the # does not look like an album code (letters, numbers, - and _ with no spaces). Part of it may be missing." + how;
            if (!Regex.IsMatch(s, @"^https://", RegexOptions.IgnoreCase))
                return "That does not start with https://, so part of the link may be missing." + how;
            return "That is not an iCloud shared album link." + how;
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

        // ADS-B receivers on the network: anything that serves aircraft.json the way readsb, dump1090 and tar1090 do.
        // Returns addresses the tracker page can use, like "192.168.1.20:8080" or "192.168.1.20/tar1090".
        public static List<string> FindReceivers(string network)
        {
            var found = new List<string>();
            var tries = new List<string>();
            foreach (var ip in Scan(network, 8080)) tries.Add(ip + ":8080");
            foreach (var ip in Scan(network, 80)) { tries.Add(ip + "/tar1090"); tries.Add(ip); }
            foreach (var address in tries)
            {
                if (found.Any(f => f.Split(':')[0].Split('/')[0] == address.Split(':')[0].Split('/')[0])) continue; // one per device
                try
                {
                    var request = (HttpWebRequest)WebRequest.Create("http://" + address + "/data/aircraft.json");
                    request.Timeout = 2500; request.ReadWriteTimeout = 2500; request.Proxy = null;
                    using (var response = request.GetResponse())
                    using (var reader = new StreamReader(response.GetResponseStream()))
                    {
                        var start = new char[400];
                        int n = reader.Read(start, 0, start.Length);
                        if (new string(start, 0, n).Contains("\"aircraft\"")) found.Add(address);
                    }
                }
                catch (Exception) { /* not a receiver */ }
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
