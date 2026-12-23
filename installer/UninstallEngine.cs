using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;

internal sealed class UninstallSnapshot
{
    internal string InstallDir;
    internal string CurrentDir;
    internal string SelfExePath;
    internal string StartupShortcutPath;
    internal int RunningProcesses;
    internal bool InstallDirExists;
    internal bool HasStartupShortcut;
    internal bool HasRegistryEntry;
    internal bool IsRunningFromInstallDir;
    internal bool CanCleanCurrentDir;
    internal List<string> ScheduledTasks = new List<string>();
}

internal sealed class UninstallReport
{
    internal readonly List<string> Completed = new List<string>();
    internal readonly List<string> Warnings = new List<string>();
    internal string SelfDeleteExe;
    internal string SelfDeleteDir;
}

internal static class UninstallEngine
{
    internal const string ShutdownEventName = @"Local\HanvonMK500Shutdown";
    internal const string UninstallRegSubKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MK500ButtonHelper";
    private static readonly string[] AppFiles = { "MK500.exe", "audio_decoder.dll", "Install.cmd", "Setup.ps1", "README.md", "Uninstall.cmd" };
    private static readonly string[] ConfigFiles = { "ai_apps.cfg", "antigravity.path", "fastfly.path", "mk500-verify.log", "mk500-watch.log" };

    internal static UninstallSnapshot Inspect()
    {
        string installDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MK500 Button Helper");
        string selfExe = Process.GetCurrentProcess().MainModule.FileName;
        string currentDir = Path.GetDirectoryName(selfExe) ?? AppDomain.CurrentDomain.BaseDirectory;
        string startupPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "MK500 Button Helper.lnk");
        bool fromInstall = PathsEqual(currentDir, installDir);
        bool canCleanCur = !fromInstall && !IsSourceDirectory(currentDir) && File.Exists(Path.Combine(currentDir, "MK500.exe"));

        var snap = new UninstallSnapshot
        {
            InstallDir = installDir,
            CurrentDir = currentDir,
            SelfExePath = selfExe,
            StartupShortcutPath = startupPath,
            RunningProcesses = GetSessionMk500Processes().Count,
            InstallDirExists = Directory.Exists(installDir),
            HasStartupShortcut = File.Exists(startupPath),
            HasRegistryEntry = HasUninstallRegistry(),
            IsRunningFromInstallDir = fromInstall,
            CanCleanCurrentDir = canCleanCur,
            ScheduledTasks = FindMk500Tasks()
        };
        return snap;
    }

    internal static UninstallReport Execute(UninstallSnapshot snap, bool removeConfig, bool cleanCurrentDir)
    {
        var report = new UninstallReport();
        int stopped = StopRunningProcesses(report);
        if (stopped > 0) report.Completed.Add("已停止 " + stopped + " 个 MK500 运行进程");

        if (DeleteFileSafe(snap.StartupShortcutPath, report))
            report.Completed.Add("已删除开机自启快捷方式");

        int removedTasks = DeleteScheduledTasks(snap.ScheduledTasks, report);
        if (removedTasks > 0) report.Completed.Add("已清理 " + removedTasks + " 个旧版计划任务");

        if (DeleteUninstallRegistry(report))
            report.Completed.Add("已移除 Windows「已安装的应用」卸载项");

        bool selfDeleteInstall = false;
        if (Directory.Exists(snap.InstallDir))
        {
            CleanDirectoryFiles(snap.InstallDir, removeConfig, !snap.IsRunningFromInstallDir, report);
            if (snap.IsRunningFromInstallDir)
            {
                selfDeleteInstall = true;
                report.Completed.Add("已清理安装目录，退出后自动移除自身与空目录");
            }
            else
            {
                TryRemoveEmptyDir(snap.InstallDir);
                report.Completed.Add(Directory.Exists(snap.InstallDir)
                    ? "已清理安装目录中的 MK500 文件（保留非空目录）"
                    : "已彻底删除安装目录：" + snap.InstallDir);
            }
        }

        bool selfDeleteCurrent = false;
        if (cleanCurrentDir && snap.CanCleanCurrentDir)
        {
            CleanDirectoryFiles(snap.CurrentDir, removeConfig, false, report);
            selfDeleteCurrent = true;
            report.Completed.Add("已清理当前便携目录中的 MK500 文件");
        }

        if (selfDeleteInstall || selfDeleteCurrent)
        {
            report.SelfDeleteExe = snap.SelfExePath;
            report.SelfDeleteDir = selfDeleteInstall ? snap.InstallDir : null;
        }
        return report;
    }

    internal static void LaunchSelfDelete(UninstallReport report)
    {
        if (report == null || string.IsNullOrEmpty(report.SelfDeleteExe)) return;
        ScheduleSelfDelete(report.SelfDeleteExe, report.SelfDeleteDir);
    }

    private static int StopRunningProcesses(UninstallReport report)
    {
        var initial = GetSessionMk500Processes();
        if (initial.Count == 0) return 0;
        int total = initial.Count;
        foreach (Process p in initial) p.Dispose();

        EventWaitHandle ev;
        if (EventWaitHandle.TryOpenExisting(ShutdownEventName, out ev))
        {
            using (ev) { try { ev.Set(); } catch { } }
            for (int i = 0; i < 12; i++)
            {
                Thread.Sleep(100);
                var alive = GetSessionMk500Processes();
                int count = alive.Count;
                foreach (Process p in alive) p.Dispose();
                if (count == 0) return total;
            }
        }

        for (int pass = 0; pass < 3; pass++)
        {
            var remaining = GetSessionMk500Processes();
            if (remaining.Count == 0) break;
            foreach (Process p in remaining)
            {
                try { if (!p.HasExited) { p.Kill(); p.WaitForExit(3000); } }
                catch (Exception ex)
                {
                    bool exited = false;
                    try { exited = p.HasExited; } catch { }
                    if (!exited) report.Warnings.Add("结束进程失败 (PID " + p.Id + "): " + ex.Message);
                }
                finally { p.Dispose(); }
            }
            Thread.Sleep(250);
        }
        return total;
    }

    private static List<Process> GetSessionMk500Processes()
    {
        var list = new List<Process>();
        int mySession = Process.GetCurrentProcess().SessionId;
        foreach (Process p in Process.GetProcessesByName("MK500"))
        {
            try
            {
                if (p.SessionId == mySession) list.Add(p);
                else p.Dispose();
            }
            catch { p.Dispose(); }
        }
        return list;
    }

    private static void CleanDirectoryFiles(string dir, bool removeConfig, bool removeUninstallerExe, UninstallReport report)
    {
        foreach (string name in AppFiles) DeleteFileSafe(Path.Combine(dir, name), report);
        if (removeUninstallerExe) DeleteFileSafe(Path.Combine(dir, "Uninstall.exe"), report);
        if (removeConfig)
        {
            foreach (string name in ConfigFiles) DeleteFileSafe(Path.Combine(dir, name), report);
            try
            {
                foreach (string log in Directory.GetFiles(dir, "mk500-*.log")) DeleteFileSafe(log, report);
            }
            catch { }
        }
    }

    private static bool DeleteFileSafe(string path, UninstallReport report)
    {
        if (!File.Exists(path)) return false;
        try { File.SetAttributes(path, FileAttributes.Normal); File.Delete(path); return true; }
        catch (Exception ex) { report.Warnings.Add("无法删除 " + Path.GetFileName(path) + ": " + ex.Message); return false; }
    }

    private static void TryRemoveEmptyDir(string dir)
    {
        try
        {
            if (Directory.Exists(dir) && Directory.GetFileSystemEntries(dir).Length == 0)
                Directory.Delete(dir, false);
        }
        catch { }
    }

    private static bool HasUninstallRegistry()
    {
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallRegSubKey, false))
            return key != null;
    }

    private static bool DeleteUninstallRegistry(UninstallReport report)
    {
        if (!HasUninstallRegistry()) return false;
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallRegSubKey, false); return true; }
        catch (Exception ex) { report.Warnings.Add("清理卸载注册表失败: " + ex.Message); return false; }
    }

    private static List<string> FindMk500Tasks()
    {
        var found = new List<string>();
        try
        {
            string output = RunHidden("schtasks.exe", "/Query /FO CSV /NH");
            foreach (string raw in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!raw.StartsWith("\"")) continue;
                int end = raw.IndexOf('"', 1);
                if (end <= 1) continue;
                string name = raw.Substring(1, end - 1);
                if (name.StartsWith(@"\MK500", StringComparison.OrdinalIgnoreCase) && !found.Contains(name))
                    found.Add(name);
            }
        }
        catch { }
        return found;
    }

    private static int DeleteScheduledTasks(List<string> tasks, UninstallReport report)
    {
        int removed = 0;
        foreach (string task in tasks)
        {
            try
            {
                if (RunHiddenExit("schtasks.exe", "/Delete /TN \"" + task + "\" /F") == 0) removed++;
            }
            catch (Exception ex) { report.Warnings.Add("清理计划任务 " + task + " 失败: " + ex.Message); }
        }
        return removed;
    }

    private static string RunHidden(string file, string args)
    {
        using (var p = Process.Start(new ProcessStartInfo { FileName = file, Arguments = args, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }))
        {
            if (p == null) return "";
            string text = p.StandardOutput.ReadToEnd();
            p.WaitForExit(4000);
            return text;
        }
    }

    private static int RunHiddenExit(string file, string args)
    {
        using (var p = Process.Start(new ProcessStartInfo { FileName = file, Arguments = args, UseShellExecute = false, CreateNoWindow = true }))
        {
            if (p == null) return -1;
            p.WaitForExit(4000);
            return p.ExitCode;
        }
    }

    private static void ScheduleSelfDelete(string exePath, string dirToRemoveIfEmpty)
    {
        string qExe = "\"" + exePath + "\"";
        string cmd = "ping 127.0.0.1 -n 2 >nul & del /f /q " + qExe + " 2>nul & ping 127.0.0.1 -n 2 >nul & del /f /q " + qExe + " 2>nul";
        if (!string.IsNullOrEmpty(dirToRemoveIfEmpty))
            cmd += " & rmdir \"" + dirToRemoveIfEmpty + "\" 2>nul";
        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c " + cmd,
            WorkingDirectory = Path.GetTempPath(),
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        });
    }

    private static bool IsSourceDirectory(string dir)
    {
        try
        {
            if (Directory.Exists(Path.Combine(dir, ".git")) || File.Exists(Path.Combine(dir, "build.cmd")))
                return true;
            return Directory.GetFiles(dir, "*.cs").Length > 0;
        }
        catch { return true; }
    }

    private static bool PathsEqual(string a, string b)
    {
        string na = Path.GetFullPath(a).TrimEnd('\\', '/');
        string nb = Path.GetFullPath(b).TrimEnd('\\', '/');
        return string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);
    }
}
