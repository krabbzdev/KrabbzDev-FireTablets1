using System.IO;
// Run by build.ps1 before the installer is made. Prints failures and exits non-zero.
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using FireTabletManager;

static class CoreTests
{
    static int failed;
    static void Check(bool ok, string name) { if (!ok) { failed++; Console.WriteLine("FAIL: " + name); } }

    static int Main()
    {
        var now = new DateTime(2026, 12, 4, 12, 0, 0);
        var job = new JobInfo { Exists = true, State = 3, Result = 0, Last = now.AddHours(-9), Next = now.AddHours(15) };
        Check(SyncJudge.Judge(job, null, now).Light == Light.Ok, "good run");
        job.Result = 1; Check(SyncJudge.Judge(job, null, now).Light == Light.Bad, "failed run");
        Check(SyncJudge.Judge(job, new ManualRun { At = now.AddHours(-1), Code = 0 }, now).Light == Light.Ok, "manual run fixes it");
        job.Result = 0; Check(SyncJudge.Judge(job, new ManualRun { At = now.AddHours(-1), Code = 1 }, now).Head == "Last sync failed", "manual failure after good run");
        job.Last = now.AddHours(-50); Check(SyncJudge.Judge(job, null, now).Head == "No sync for 50 hours", "stale");
        job.Result = 267011; job.Last = new DateTime(1999, 11, 30); Check(SyncJudge.Judge(job, null, now).Light == Light.Busy, "never ran");
        job.State = 1; Check(SyncJudge.Judge(job, null, now).Light == Light.Bad, "disabled");
        Check(SyncJudge.Judge(new JobInfo(), null, now).Light == Light.None, "no job");
        job.State = 3; job.Result = 0; job.Last = now.AddHours(-9); job.Headless = false; Check(SyncJudge.Judge(job, null, now).Head == "Nightly job needs updating", "old job that opens a window");

        Check(Store.IsHomeAddress("192.168.1.146") && Store.IsHomeAddress("192.168.1.5") && Store.IsHomeAddress("172.20.0.1"), "home addresses");
        Check(!Store.IsHomeAddress("8.8.8.8") && !Store.IsHomeAddress("172.40.0.1") && !Store.IsHomeAddress("192.168.1.999") && !Store.IsHomeAddress("evil.example"), "other addresses refused");
        var two = new List<Tablet> { new Tablet { Id = "living" }, new Tablet { Id = "office" } };
        Check(Store.NewId("Living Room", two) == "living-room" && Store.NewId("Office", two) == "office-2", "ids stay unique");

        Check(TabletOption.All[TabletOption.IndexOf("tracker")].Name == "Flight and Weather Tracker" && TabletOption.IndexOf("nonsense") == TabletOption.All.Length - 1, "tablet options");
        Check(Fully.Url("10.0.0.2", "loadStartUrl", "a\"b&c d", null) == "http://10.0.0.2:2323/loadStartUrl?type=json&password=a%22b%26c%20d", "password escaped");
        Check(Fully.IsSecret("remoteAdminPassword") && Fully.IsSecret("kioskPin") && Fully.IsSecret("mqttPassword") && !Fully.IsSecret("startURL") && !Fully.IsSecret("screenBrightness"), "secret keys");
        Check(Fully.IsLocked("remoteAdmin") && !Fully.IsLocked("startURL"), "locked keys");
        try { Fully.Parse("{\"status\":\"Error\",\"statustext\":\"Please login\"}"); Check(false, "tablet error raised"); }
        catch (Exception e) { Check(e.Message == "Tablet says: Please login", "tablet error text"); }
        Check(Fully.TabletType(new Dictionary<string, object> { { "deviceModel", "KFSNWI" } }) == "Fire Max 11 (2023)", "tablet type");
        Check(Fully.TabletType(new Dictionary<string, object> { { "deviceModel", "ABC1" } }) == "ABC1" && Fully.TabletType(new Dictionary<string, object>()) == null, "unknown tablet type");
        Check(Fully.NeedsLogin("Tablet says: Please login") && !Fully.NeedsLogin("The tablet did not answer."), "login needed");
        var info = new Dictionary<string, object> { { "batteryLevel", 88 }, { "isPlugged", true }, { "isInScreensaver", true } };
        Check(Fully.Describe(info) == "Battery 88%, charging  |  screen dark", "device summary");
        double free, total;
        var room = new Dictionary<string, object> { { "internalStorageFreeSpace", 13207024435L }, { "internalStorageTotalSpace", 27917287424L } };
        Check(Fully.Storage(room, out free, out total) && Fully.Gigabytes(free) == "12.3 GB" && Fully.Gigabytes(total) == "26 GB", "free space");
        Check(!Fully.Storage(info, out free, out total) && Fully.Gigabytes(524288000) == "500 MB", "no storage reported");

        Check(Album.IsValid("https://www.icloud.com/sharedalbum/#B0FAKEFAKEFAKE") && !Album.IsValid("https://example.com/#B0FAKEFAKEFAKE") && !Album.IsValid("hello"), "album link check");
        Check(Album.IsValid("https://www.icloud.com/sharedalbum/#D2FAKEfake-FAKE_fake0123456789"), "long album link");
        var feed = new AppSettings { AdsbSource = "adsbfi" };
        Check(feed.TrackerScript().Contains("\"adsb\":\"adsbfi\"") && !new AppSettings { AdsbSource = "x\";alert(1)", PiAddress = "192.168.1.20:8080" }.TrackerScript().Contains("adsb") && new AppSettings().TrackerScript().Contains("\"adsb\":\"adsbfi\""), "tracker plane source");
        Check(new AppSettings { TrackerHide = "route,bad\"x,forecast" }.TrackerScript().Contains("\"show\":{\"forecast\":false,\"route\":false}") && !new AppSettings().TrackerScript().Contains("show"), "tracker parts");
        var streets = Places.ReadAddresses("[{\"display_name\":\"100, Main Street, Tampa, Florida\",\"lat\":\"27.9506\",\"lon\":\"-82.4572\"}]");
        Check(streets.Count == 1 && streets[0].Lat == 27.9506 && Places.ReadCities("{\"results\":[{\"name\":\"Tampa\",\"latitude\":27.9,\"longitude\":-82.4,\"country_code\":\"US\"}]}")[0].Detail == "Tampa (US)", "address and city search");
        var where = new AppSettings { TrackerPlace = "Tampa\"};x<", WeatherLat = 27.95, WeatherLon = -82.46, MapLat = 95, MapLon = 0, PiAddress = "192.168.1.20:8080", TrackerTz = "America/New_York", SyncEveryHours = 4 };
        string script = where.TrackerScript();
        Check(script.Contains("\"place\":\"Tampax\"") && script.Contains("\"lat\":27.95,\"lon\":-82.46") && script.Contains("\"mapLat\":27.95,\"mapLon\":-82.46") && script.Contains("\"pi\":\"192.168.1.20:8080\""), "tracker place " + script);
        Check(where.RepeatScript().Contains("-RepetitionInterval (New-TimeSpan -Hours 4)") && where.LongestGapHours() == 4 && new AppSettings { SyncEveryHours = 5 }.Clean().SyncEveryHours == 0, "repeat schedule");
        var packed = BackupFile.Pack(new Dictionary<string, string> { { "tablets.json", "[]" }, { "album.txt", "x" }, { "evil.exe", "no" } }, new DateTime(2026, 12, 4));
        var unpacked = BackupFile.Unpack(packed);
        Check(BackupFile.Unpack("{\"app\":\"KrabbzDev-FireTabletMonitor\",\"files\":{\"tablets.json\":\"[]\"}}").ContainsKey("tablets.json"), "old-name backup still restores");
        bool refused = false; try { BackupFile.Unpack("{\"app\":\"other\",\"files\":{}}"); } catch (Exception) { refused = true; }
        Check(unpacked.Count == 2 && unpacked["tablets.json"] == "[]" && !unpacked.ContainsKey("evil.exe") && refused && Store.Defaults().Count == 0, "backup file");
        string near = Airports.Near(new[] { "# note", "TPA|Tampa Intl|27.9755|-82.5332|L", "CLW|Clearwater Air Park|27.9767|-82.7587|S", "JFK|Kennedy|40.6413|-73.7781|L", "X\"Y|bad|27.9|-82.5|L" }, 27.9506, -82.4572);
        Check(near == "[{\"c\":\"TPA\",\"lat\":27.9755,\"lon\":-82.5332,\"s\":\"L\"},{\"c\":\"CLW\",\"lat\":27.9767,\"lon\":-82.7587,\"s\":\"S\"}]" && new AppSettings().TrackerScript(near).Contains("\"airports\":[{"), "airports nearby " + near);
        Check(new AppSettings { PiAddress = "192.168.1.20/tar1090" }.Clean().PiAddress == "192.168.1.20/tar1090" && new AppSettings { PiAddress = "192.168.1.20:8080" }.Clean().PiAddress.Length > 0 && new AppSettings { PiAddress = "a/b/c\"" }.Clean().PiAddress == "", "receiver address");
        int pct; string step;
        Check(Progress.Read("@progress 42 Downloading photo 90 of 228", out pct, out step) && pct == 42 && step == "Downloading photo 90 of 228" && !Progress.Read("Done.", out pct, out step), "progress line");
        var sched = new AppSettings(); Check(sched.SyncEveryHours == 4 && sched.LongestGapHours() == 4, "4 hours by default"); sched.SyncEveryHours = 0; sched.Clean();
        Check(sched.TriggerScript() == "New-ScheduledTaskTrigger -Daily -At '03:00'" && sched.LongestGapHours() == 24, "daily schedule");
        sched.SyncDays = "Fri,Mon,bad';x"; sched.SyncHour = 22; sched.SyncMinute = 30; sched.Clean();
        Check(sched.SyncDays == "Mon,Fri" && sched.TriggerScript() == "New-ScheduledTaskTrigger -Weekly -DaysOfWeek Monday,Friday -At '22:30'" && sched.LongestGapHours() == 96, "weekly schedule " + sched.TriggerScript() + sched.LongestGapHours());
        Check(Album.Why("https://share.icloud.com/photos/0abc").Contains("iCloud Link") && Album.Why("https://www.icloud.com/sharedalbum/#ab cd!").Contains("missing") && !Album.Why("https://www.icloud.com/sharedalbum/#ab cd!").Contains("ab cd"), "album link reasons");
        Check(Album.HideLinks("x https://www.icloud.com/sharedalbum/#B0FAKE y") == "x [iCloud link hidden] y", "album link hidden");

        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var hits = Scanner.Scan("127.0.0", ((IPEndPoint)listener.LocalEndpoint).Port);
        listener.Stop();
        Check(hits.Contains("127.0.0.1"), "scan finds a listening address");

        Check(Releases.IsNewer("v1.0.10", "1.0.9") && !Releases.IsNewer("v1.0.9", "1.0.9") && !Releases.IsNewer("v1.0.8", "1.0.9") && !Releases.IsNewer("latest", "1.0.9"), "newer release");
        var file = Path.Combine(Path.GetTempPath(), "ftm-settings-test.json");
        File.Delete(file);
        var fresh = AppSettings.Load(file);
        Check(fresh.AutoUpdate && fresh.NotifyOnFail && fresh.DarkFrom == 21 && fresh.DarkUntil == 8 && fresh.PhotoSeconds == 12, "default settings");
        fresh.DarkFrom = 23; fresh.DarkUntil = 6; fresh.PhotoSeconds = 45; fresh.Save(file);
        Check(AppSettings.Load(file).FrameJson() == "{\"offStart\":23,\"offEnd\":6,\"seconds\":45,\"darkAgain\":60,\"labels\":true,\"timer\":true,\"transitions\":true}", "settings saved and read back");
        Check(AppSettings.Load(file).TrackerScript() == "window.TRACKER_LOCAL = {\"offStart\":23,\"offEnd\":6,\"darkAgain\":60,\"adsb\":\"adsbfi\"};\n", "tracker settings script");
        File.WriteAllText(file, "{\"DarkFrom\":99,\"PhotoSeconds\":0,\"Appearance\":\"pink\"}");
        var odd = AppSettings.Load(file);
        Check(odd.DarkFrom == 21 && odd.PhotoSeconds == 12 && odd.Appearance == "windows" && odd.AutoUpdate, "odd settings fall back");
        File.Delete(file);

        Console.WriteLine(failed == 0 ? "All tests passed." : failed + " test(s) failed.");
        return failed;
    }
}
