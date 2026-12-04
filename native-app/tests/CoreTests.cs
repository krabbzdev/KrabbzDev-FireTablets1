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

        Check(Store.IsHomeAddress("10.3.40.146") && Store.IsHomeAddress("192.168.1.5") && Store.IsHomeAddress("172.20.0.1"), "home addresses");
        Check(!Store.IsHomeAddress("8.8.8.8") && !Store.IsHomeAddress("172.40.0.1") && !Store.IsHomeAddress("10.3.40.999") && !Store.IsHomeAddress("evil.example"), "other addresses refused");
        Check(Store.NewId("Living Room", Store.Defaults()) == "living-room" && Store.NewId("Office", Store.Defaults()) == "office-2", "ids stay unique");

        Check(TabletOption.All[TabletOption.IndexOf("tracker")].Name == "Flight and Weather Tracker" && TabletOption.IndexOf("nonsense") == TabletOption.All.Length - 1, "tablet options");
        Check(Fully.Url("10.0.0.2", "loadStartUrl", "a\"b&c d", null) == "http://10.0.0.2:2323/loadStartUrl?type=json&password=a%22b%26c%20d", "password escaped");
        Check(Fully.IsSecret("remoteAdminPassword") && Fully.IsSecret("kioskPin") && Fully.IsSecret("mqttPassword") && !Fully.IsSecret("startURL") && !Fully.IsSecret("screenBrightness"), "secret keys");
        Check(Fully.IsLocked("remoteAdmin") && !Fully.IsLocked("startURL"), "locked keys");
        try { Fully.Parse("{\"status\":\"Error\",\"statustext\":\"Please login\"}"); Check(false, "tablet error raised"); }
        catch (Exception e) { Check(e.Message == "Tablet says: Please login", "tablet error text"); }
        var info = new Dictionary<string, object> { { "batteryLevel", 88 }, { "isPlugged", true }, { "isInScreensaver", true } };
        Check(Fully.Describe(info) == "Battery 88%, charging  |  screen dark", "device summary");

        Check(Album.IsValid("https://www.icloud.com/sharedalbum/#B0FAKEFAKEFAKE") && !Album.IsValid("https://example.com/#B0FAKEFAKEFAKE") && !Album.IsValid("hello"), "album link check");
        Check(Album.HideLinks("x https://www.icloud.com/sharedalbum/#B0FAKE y") == "x [iCloud link hidden] y", "album link hidden");

        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var hits = Scanner.Scan("127.0.0", ((IPEndPoint)listener.LocalEndpoint).Port);
        listener.Stop();
        Check(hits.Contains("127.0.0.1"), "scan finds a listening address");

        Console.WriteLine(failed == 0 ? "All tests passed." : failed + " test(s) failed.");
        return failed;
    }
}
