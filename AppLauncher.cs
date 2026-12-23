using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;

internal static class AppLauncher
{
    private static int cycleCursor;

    internal static void Trigger(AiAppConfig config)
    {
        List<AiAppSlot> apps = config.GetEnabledApps();
        if (apps.Count == 0)
            throw new InvalidOperationException("尚未配置 AI 键应用，请右键托盘图标点击「选择 AI 键应用…」。");

        if (config.Mode == AiTriggerMode.Cycle && apps.Count > 1)
        {
            TriggerCycle(apps);
            return;
        }

        AiAppSlot primary = apps[apps.Count - 1];
        if (TryHideOrMinimize(primary))
            return;

        Exception firstError = null;
        for (int i = 0; i < apps.Count; i++)
        {
            try { ShowOrLaunch(apps[i]); }
            catch (Exception err)
            {
                if (firstError == null)
                    firstError = err;
            }
        }
        if (firstError != null)
            throw firstError;
    }

    private static void TriggerCycle(List<AiAppSlot> apps)
    {
        IntPtr fg = WindowsActions.GetCurrentForegroundWindow();
        int fgIndex = -1;
        if (fg != IntPtr.Zero)
        {
            uint fgPid = WindowsActions.GetWindowProcessId(fg);
            for (int i = 0; i < apps.Count; i++)
            {
                if (IsProcessMatchingApp(fgPid, apps[i].Path))
                {
                    fgIndex = i;
                    break;
                }
            }
        }
        int nextIndex = fgIndex >= 0 ? (fgIndex + 1) % apps.Count : (cycleCursor % apps.Count);
        cycleCursor = (nextIndex + 1) % apps.Count;
        ShowOrLaunch(apps[nextIndex]);
    }

    private static bool TryHideOrMinimize(AiAppSlot slot)
    {
        string resolved = ResolveTargetExecutable(slot.Path);
        if (IsAntigravity(slot.Path, resolved))
            return WindowsActions.TryHideAntigravity(slot.Path);

        if (string.IsNullOrEmpty(resolved))
            return false;
        IntPtr fg = WindowsActions.GetCurrentForegroundWindow();
        if (fg == IntPtr.Zero)
            return false;
        uint fgPid = WindowsActions.GetWindowProcessId(fg);
        if (!IsProcessMatchingApp(fgPid, slot.Path))
            return false;
        return WindowsActions.MinimizeWindow(fg);
    }

    private static void ShowOrLaunch(AiAppSlot slot)
    {
        string target = slot.Path.Trim();
        if (IsWebUrl(target))
        {
            LaunchShell(target);
            return;
        }
        if (!File.Exists(target))
            throw new FileNotFoundException("找不到应用文件：" + target, target);

        string resolved = ResolveTargetExecutable(target);
        if (IsAntigravity(target, resolved))
        {
            WindowsActions.ShowAntigravity(target);
            return;
        }
        if (IsFastfly(target, resolved))
        {
            WindowsActions.ShowFastfly(resolved);
            return;
        }

        if (!string.IsNullOrEmpty(resolved) && TryActivateRunningApp(resolved))
            return;
        LaunchShell(target);
    }

    private static bool TryActivateRunningApp(string executable)
    {
        int sessionId;
        using (var current = Process.GetCurrentProcess())
            sessionId = current.SessionId;
        string procName = Path.GetFileNameWithoutExtension(executable);
        foreach (var proc in Process.GetProcessesByName(procName))
        {
            using (proc)
            {
                try
                {
                    if (proc.SessionId != sessionId)
                        continue;
                    if (!string.Equals(proc.MainModule.FileName, executable, StringComparison.OrdinalIgnoreCase))
                        continue;
                    IntPtr hwnd = proc.MainWindowHandle;
                    if (hwnd == IntPtr.Zero)
                        hwnd = WindowsActions.FindFirstVisibleWindow((uint)proc.Id);
                    if (hwnd != IntPtr.Zero && WindowsActions.ActivateWindow(hwnd))
                        return true;
                }
                catch (InvalidOperationException) { }
                catch (Win32Exception) { }
            }
        }
        return false;
    }

    private static bool IsProcessMatchingApp(uint pid, string configuredPath)
    {
        string resolved = ResolveTargetExecutable(configuredPath);
        if (string.IsNullOrEmpty(resolved))
            return false;
        try
        {
            using (var proc = Process.GetProcessById((int)pid))
            {
                if (string.Equals(proc.MainModule.FileName, resolved, StringComparison.OrdinalIgnoreCase))
                    return true;
                return string.Equals(proc.ProcessName, Path.GetFileNameWithoutExtension(resolved), StringComparison.OrdinalIgnoreCase);
            }
        }
        catch (Exception) { return false; }
    }

    internal static string ResolveTargetExecutable(string targetPath)
    {
        if (string.IsNullOrWhiteSpace(targetPath))
            return null;
        string p = targetPath.Trim();
        if (string.Equals(Path.GetExtension(p), ".exe", StringComparison.OrdinalIgnoreCase))
            return p;
        if (!string.Equals(Path.GetExtension(p), ".lnk", StringComparison.OrdinalIgnoreCase) || !File.Exists(p))
            return null;
        try
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return null;
            object shell = Activator.CreateInstance(shellType);
            object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { p });
            object target = sc.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null);
            string resolved = target as string;
            if (!string.IsNullOrEmpty(resolved) && string.Equals(Path.GetExtension(resolved), ".exe", StringComparison.OrdinalIgnoreCase))
                return resolved;
        }
        catch (Exception) { }
        return null;
    }

    internal static List<AiAppSlot> ListRunningApps()
    {
        var result = new List<AiAppSlot>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int selfId;
        int sessionId;
        using (var cur = Process.GetCurrentProcess()) { selfId = cur.Id; sessionId = cur.SessionId; }

        foreach (var proc in Process.GetProcesses())
        {
            using (proc)
            {
                try
                {
                    if (proc.Id == selfId || proc.SessionId != sessionId)
                        continue;
                    if (proc.MainWindowHandle == IntPtr.Zero || string.IsNullOrWhiteSpace(proc.MainWindowTitle))
                        continue;
                    string exe = proc.MainModule.FileName;
                    if (string.IsNullOrEmpty(exe) || !File.Exists(exe) || seen.Contains(exe))
                        continue;
                    string baseName = Path.GetFileNameWithoutExtension(exe);
                    if (string.Equals(baseName, "explorer", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(baseName, "TextInputHost", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(baseName, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
                        continue;
                    seen.Add(exe);
                    result.Add(new AiAppSlot { Enabled = true, Name = baseName, Path = exe });
                }
                catch (Exception) { }
            }
        }
        result.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return result;
    }

    private static bool IsAntigravity(string raw, string resolved)
    {
        return ContainsName(raw, "antigravity") || ContainsName(resolved, "antigravity");
    }

    private static bool IsFastfly(string raw, string resolved)
    {
        return !string.IsNullOrEmpty(resolved) && (ContainsName(raw, "fastfly") || ContainsName(resolved, "fastfly"));
    }

    private static bool ContainsName(string path, string keyword)
    {
        if (string.IsNullOrEmpty(path)) return false;
        return Path.GetFileName(path).IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool IsWebUrl(string target)
    {
        return target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            target.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
    }

    private static void LaunchShell(string target)
    {
        WindowsActions.AllowAnyForeground();
        var info = new ProcessStartInfo { FileName = target, UseShellExecute = true };
        if (!IsWebUrl(target) && !string.Equals(Path.GetExtension(target), ".lnk", StringComparison.OrdinalIgnoreCase))
            info.WorkingDirectory = Path.GetDirectoryName(target);
        using (Process.Start(info)) { }
    }
}
