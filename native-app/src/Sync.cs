// The photo sync on this PC: the PhotoFrameSync scheduled task, sync.js, the album link and Node.js.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace FireTabletManager
{
    public static class Sync
    {
        public const string TaskName = "PhotoFrameSync";
        public const string Folder = @"C:\PhotoFrameSync"; // the same folder INSTALL.bat used, so an existing setup carries over

        public static string AlbumFile { get { return Path.Combine(Folder, "album.txt"); } }
        static string ScriptFile { get { return Path.Combine(Folder, "sync.js"); } }
        static string ManualFile { get { return Path.Combine(Store.DataDir, "last-sync.json"); } }
        static string Bundled { get { return Path.Combine(Application.StartupPath, "sync"); } }

        public static bool HasAlbum { get { return File.Exists(AlbumFile) && new FileInfo(AlbumFile).Length > 5; } }
        public static bool Ready { get { return HasAlbum && File.Exists(ScriptFile); } }

        public static string NodePath()
        {
            string standard = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"nodejs\node.exe");
            if (File.Exists(standard)) return standard;
            return (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')
                .Where(d => d.Trim().Length > 0 && d.IndexOfAny(Path.GetInvalidPathChars()) < 0)
                .Select(d => Path.Combine(d.Trim(), "node.exe")).FirstOrDefault(File.Exists);
        }

        // Copies the sync script that shipped with this app and tells it which tablets are photo frames.
        public static void WriteFiles(List<Tablet> tablets)
        {
            Directory.CreateDirectory(Path.Combine(Folder, @"worker\public"));
            File.Copy(Path.Combine(Bundled, "sync.js"), ScriptFile, true);
            File.Copy(Path.Combine(Bundled, "frame.html"), Path.Combine(Folder, @"worker\public\frame.html"), true);
            var frames = tablets.Where(t => t.Role == "photos").Select(t => new { ip = t.Ip, id = t.Id }).ToList();
            File.WriteAllText(Path.Combine(Folder, "frames.json"), new JavaScriptSerializer().Serialize(frames), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(Folder, "frame-settings.json"), AppSettings.Load().FrameJson(), new UTF8Encoding(false));
            File.Copy(Path.Combine(Bundled, "tracker.html"), Path.Combine(Folder, "tracker.html"), true);
            File.Copy(Path.Combine(Bundled, "send-tracker.js"), Path.Combine(Folder, "send-tracker.js"), true);
            var chosen = AppSettings.Load();
            string airports = "";
            try { airports = Airports.Near(File.ReadLines(Path.Combine(Bundled, "airports.txt")), chosen.CentreLat, chosen.CentreLon); } catch (Exception) { /* no list: no airport markers */ }
            File.WriteAllText(Path.Combine(Folder, "tracker-settings.js"), chosen.TrackerScript(airports), new UTF8Encoding(false));
        }

        public static void SaveAlbum(string link)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(AlbumFile, link.Trim() + "\r\n", new UTF8Encoding(false));
        }

        public static JobInfo ReadJob()
        {
            try
            {
                dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
                service.Connect();
                dynamic task = service.GetFolder("\\").GetTask(TaskName);
                bool headless = true;
                try { headless = !Path.GetFileName(((object)task.Definition.Actions.Item(1).Path).ToString().Trim('"')).Equals("node.exe", StringComparison.OrdinalIgnoreCase); } catch (Exception) { /* cannot tell: assume it is fine */ }
                return new JobInfo { Exists = true, State = (int)task.State, Result = unchecked((int)task.LastTaskResult), Last = (DateTime)task.LastRunTime, Next = (DateTime)task.NextRunTime, Headless = headless };
            }
            catch (FileNotFoundException) { return new JobInfo { Exists = false }; }
            catch (Exception e)
            {
                if (unchecked((uint)e.HResult) == 0x80070002) return new JobInfo { Exists = false };
                return new JobInfo { Readable = false };
            }
        }

        public static ManualRun ReadManual()
        {
            try
            {
                var run = new JavaScriptSerializer().Deserialize<ManualRun>(File.ReadAllText(ManualFile));
                if (run != null && run.At.Kind == DateTimeKind.Utc) run.At = run.At.ToLocalTime(); // saved times come back as UTC
                return run;
            }
            catch (Exception) { return null; }
        }

        // Runs sync.js once. Calls back with each line, links hidden; returns the saved result.
        public static ManualRun Run(Action<string> line, bool full = false, bool scheduled = false)
        {
            var log = new StringBuilder();
            Action<string> add = text =>
            {
                if (text == null) return;
                string clean = Album.HideLinks(text);
                if (!clean.StartsWith("@progress ")) lock (log) { log.AppendLine(clean); }
                line(clean);
            };
            int code = -1;
            try
            {
                string node = NodePath();
                if (node == null) throw new Exception("Node.js is not installed on this PC. Use Install Node.js.");
                var start = new ProcessStartInfo(node, scheduled ? "sync.js" : full ? "sync.js --full --no-retry" : "sync.js --no-retry") // a person is watching a manual run, so it reports a failure at once; the nightly run tries again by itself
                {
                    WorkingDirectory = Folder, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
                };
                using (var p = new Process { StartInfo = start })
                {
                    p.OutputDataReceived += (s, e) => add(e.Data);
                    p.ErrorDataReceived += (s, e) => add(e.Data);
                    p.Start();
                    p.StandardInput.Close();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    p.WaitForExit();
                    code = p.ExitCode;
                }
            }
            catch (Exception e) { add(e.Message); }
            var run = new ManualRun { At = DateTime.Now, Code = code, Log = log.ToString() };
            try { Directory.CreateDirectory(Store.DataDir); File.WriteAllText(scheduled ? Path.Combine(Store.DataDir, "last-nightly.json") : ManualFile, new JavaScriptSerializer().Serialize(run)); }
            catch (IOException) { }
            return run;
        }

        // What the Windows job runs (FireTabletManager.exe --sync): the same sync, with no console window. The result code goes back to Task Scheduler.
        public static int RunScheduled()
        {
            var run = Run(text => { }, false, true);
            return run.Code == 0 ? 0 : 1;
        }

        // Sends the tracker page and its settings to a tracker tablet, with the same Node.js sender (and firewall rule) as the photos.
        // Sends the page and its settings to one tablet: a tracker's page, or a photo frame's page (no photos, so it is quick).
        public static string SendTracker(Tablet t)
        {
            string node = NodePath();
            if (node == null) throw new Exception("Node.js is not installed on this PC. Use Install Node.js.");
            if (!Store.IsHomeAddress(t.Ip)) throw new Exception("That is not a home network address.");
            var start = new ProcessStartInfo(node, "send-tracker.js " + (t.Role == "photos" ? "frame " : "") + t.Ip + " " + System.Text.RegularExpressions.Regex.Replace(t.Id, "[^a-z0-9-]", ""))
            {
                WorkingDirectory = Folder, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            using (var p = Process.Start(start))
            {
                var errors = p.StandardError.ReadToEndAsync();
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0) throw new Exception(Album.HideLinks(errors.Result.Trim()));
                return output.Trim();
            }
        }

        static string Quote(string s) { return "'" + s.Replace("'", "''") + "'"; }

        // Asks Windows for administrator rights once (needed for the firewall rule), for this same user's task.
        static bool Elevated(string script)
        {
            script = "$ErrorActionPreference='Stop'\ntry {\n" + script + "\nexit 0 } catch { Write-Host $_; Start-Sleep 8; exit 1 }";
            var start = new ProcessStartInfo("powershell.exe", "-NoProfile -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(script)))
            { UseShellExecute = true, Verb = "runas" };
            try { using (var p = Process.Start(start)) { p.WaitForExit(); return p.ExitCode == 0; } }
            catch (System.ComponentModel.Win32Exception) { return false; } // the person said No
        }

        public static bool SetUpNightly(AppSettings settings)
        {
            string node = NodePath();
            if (node == null) throw new Exception("Node.js is not installed on this PC. Use Install Node.js first.");
            string user = Environment.UserDomainName + "\\" + Environment.UserName;
            return Elevated(
                "Remove-NetFirewallRule -DisplayName " + Quote(TaskName) + " -ErrorAction SilentlyContinue\n" +
                "New-NetFirewallRule -DisplayName " + Quote(TaskName) + " -Direction Inbound -Action Allow -Program " + Quote(node) + " -RemoteAddress LocalSubnet | Out-Null\n" +
                "$a = New-ScheduledTaskAction -Execute " + Quote(Application.ExecutablePath) + " -Argument '--sync' -WorkingDirectory " + Quote(Folder) + "\n" +
                "$p = New-ScheduledTaskPrincipal -UserId " + Quote(user) + " -LogonType Interactive\n" +
                "$t = " + settings.TriggerScript() + "\n" + settings.RepeatScript() +
                "Register-ScheduledTask -TaskName " + Quote(TaskName) + " -Force -Action $a -Principal $p -Trigger $t -Settings (New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Hours 2) -MultipleInstances IgnoreNew -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 5)) | Out-Null");
        }

        public static bool RemoveNightly()
        {
            return Elevated("Unregister-ScheduledTask -TaskName " + Quote(TaskName) + " -Confirm:$false");
        }

        public static void InstallNode()
        {
            Process.Start(new ProcessStartInfo("cmd.exe", "/k winget install -e --id OpenJS.NodeJS.LTS") { UseShellExecute = true });
        }
    }
}
