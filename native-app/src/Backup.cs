// Back up and restore what the person set up: tablets, settings, tablet passwords and the album link.
// A backup is one file. One is also saved automatically each month in the app's data folder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace FireTabletManager
{
    public static class Backup
    {
        public static string Folder { get { return Path.Combine(Store.DataDir, "backups"); } }

        // The files that make up a setup, by the name used inside a backup.
        static Dictionary<string, string> Paths()
        {
            return new Dictionary<string, string> {
                { "tablets.json", Store.TabletFile }, { "settings.json", AppSettings.DefaultFile },
                { "passwords.json", Store.PasswordFile }, { "album.txt", Sync.AlbumFile } };
        }

        public static string Create()
        {
            var files = new Dictionary<string, string>();
            foreach (var pair in Paths()) if (File.Exists(pair.Value)) files[pair.Key] = File.ReadAllText(pair.Value);
            return BackupFile.Pack(files, DateTime.Now);
        }

        public static void SaveTo(string file) { File.WriteAllText(file, Create(), new UTF8Encoding(false)); }

        // Puts a backup's files back. Returns what was restored, for the message.
        public static string RestoreFrom(string file)
        {
            var files = BackupFile.Unpack(File.ReadAllText(file));
            var paths = Paths();
            foreach (var pair in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(paths[pair.Key]));
                File.WriteAllText(paths[pair.Key], pair.Value, new UTF8Encoding(false));
            }
            return string.Join(", ", files.Keys.Select(BackupFile.Describe).ToArray());
        }

        // Once a month, quietly. Keeps the newest 12.
        public static void AutoIfDue()
        {
            Directory.CreateDirectory(Folder);
            var old = Directory.GetFiles(Folder, "backup-*.json").OrderByDescending(f => f).ToList();
            if (old.Count > 0 && (DateTime.Now - File.GetLastWriteTime(old[0])).TotalDays < 30) return;
            if (!File.Exists(Store.TabletFile) && !File.Exists(AppSettings.DefaultFile)) return; // nothing set up yet
            SaveTo(Path.Combine(Folder, "backup-" + DateTime.Now.ToString("yyyy-MM-dd") + ".json"));
            foreach (var extra in old.Skip(11)) { try { File.Delete(extra); } catch (Exception) { } }
        }
    }
}
