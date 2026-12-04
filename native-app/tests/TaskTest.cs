// Checks that the app reads the real Windows scheduled task. Argument: "missing" or "present".
using System;
using FireTabletManager;

static class TaskTest
{
    static int Main(string[] args)
    {
        var job = Sync.ReadJob();
        Console.WriteLine("readable={0} exists={1} state={2} result={3} last={4}", job.Readable, job.Exists, job.State, job.Result, job.Last);
        bool ok = job.Readable && job.Exists == (args[0] == "present");
        if (ok && job.Exists) ok = job.State == 3 && job.Result == 267011;
        Console.WriteLine(ok ? "Task read passed." : "FAIL: task read");
        return ok ? 0 : 1;
    }
}
