using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

internal static class WindowsActions
{
    private const int AsfwAny = -1;
    private const uint GwOwner = 4;
    private const int GwlExStyle = -20;
    private const long WsExToolWindow = 0x00000080L;
    private const long WsExNoActivate = 0x08000000L;
    private static readonly List<IntPtr> HiddenWindows = new List<IntPtr>();

    internal static void ToggleVoiceTyping()
    {
        var shortcut = new[] { Key(0x5B, 1), Key(0x48, 0), Key(0x48, 2), Key(0x5B, 3) };
        int size = Marshal.SizeOf(typeof(Input));
        uint sent = SendInput((uint)shortcut.Length, shortcut, size);
        if (sent != shortcut.Length)
        {
            int error = Marshal.GetLastWin32Error();
            if (sent > 0)
                SendInput(2, new[] { shortcut[2], shortcut[3] }, size);
            throw new Win32Exception(error, "无法发送 Win + H。请在普通应用的文字输入框中试一次。");
        }
    }

    internal static bool TryHideAntigravity(string configuredPath = null)
    {
        string executable;
        HashSet<uint> processIds = GetAntigravityProcesses(configuredPath, out executable);
        if (processIds.Count == 0)
            return false;

        IntPtr foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero || !IsWindowVisible(foreground) || IsIconic(foreground))
            return false;

        uint foregroundPid;
        GetWindowThreadProcessId(foreground, out foregroundPid);
        if (!processIds.Contains(foregroundPid))
            return false;

        List<IntPtr> visible = FindVisibleAntigravityWindows(processIds);
        if (visible.Count == 0)
            return false;

        HiddenWindows.Clear();
        HiddenWindows.AddRange(visible);
        foreach (IntPtr window in visible)
        {
            ShowOwnedPopups(window, false);
            ShowWindowAsync(window, 0);
        }
        return true;
    }

    internal static void ShowAntigravity(string configuredPath = null)
    {
        string executable;
        HashSet<uint> processIds = GetAntigravityProcesses(configuredPath, out executable);

        if (processIds.Count > 0)
        {
            List<IntPtr> visible = FindVisibleAntigravityWindows(processIds);
            if (visible.Count > 0)
            {
                HiddenWindows.Clear();
                if (ActivateWindow(visible[0]))
                    return;
            }
            else if (HiddenWindows.Count > 0)
            {
                var valid = new List<IntPtr>();
                foreach (IntPtr hwnd in HiddenWindows)
                {
                    if (!IsWindow(hwnd))
                        continue;
                    uint owner;
                    GetWindowThreadProcessId(hwnd, out owner);
                    if (processIds.Contains(owner))
                        valid.Add(hwnd);
                }
                HiddenWindows.Clear();
                if (valid.Count > 0)
                {
                    for (int i = valid.Count - 1; i >= 1; i--)
                    {
                        ShowWindow(valid[i], IsIconic(valid[i]) ? 9 : 5);
                        ShowOwnedPopups(valid[i], true);
                    }
                    if (ActivateWindow(valid[0]))
                    {
                        ShowOwnedPopups(valid[0], true);
                        return;
                    }
                }
            }
        }

        if (string.IsNullOrEmpty(executable))
            throw new FileNotFoundException("找不到已安装的 Antigravity 程序。");

        AllowSetForegroundWindow(AsfwAny);
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = true
        };
        if (!string.Equals(Path.GetExtension(executable), ".lnk", StringComparison.OrdinalIgnoreCase))
            startInfo.WorkingDirectory = Path.GetDirectoryName(executable);
        using (Process.Start(startInfo)) { }
    }

    private static HashSet<uint> GetAntigravityProcesses(string configuredPath, out string launchTarget)
    {
        launchTarget = ResolveAntigravityPath(configuredPath);
        bool isExecutable = launchTarget != null &&
            string.Equals(Path.GetExtension(launchTarget), ".exe", StringComparison.OrdinalIgnoreCase);
        string matchExecutable = isExecutable ? launchTarget : ResolveDefaultAntigravityExecutable();
        string processName = matchExecutable != null ? Path.GetFileNameWithoutExtension(matchExecutable) : "Antigravity";

        int sessionId;
        using (var current = Process.GetCurrentProcess())
            sessionId = current.SessionId;

        var processIds = new HashSet<uint>();
        foreach (var process in Process.GetProcessesByName(processName))
        {
            using (process)
            {
                try
                {
                    if (process.SessionId != sessionId)
                        continue;
                    string modulePath = process.MainModule.FileName;
                    if (launchTarget == null)
                        launchTarget = modulePath;
                    if (matchExecutable == null)
                        matchExecutable = modulePath;
                    else if (!string.Equals(modulePath, matchExecutable, StringComparison.OrdinalIgnoreCase))
                        continue;
                    processIds.Add((uint)process.Id);
                }
                catch (InvalidOperationException) { }
                catch (Win32Exception)
                {
                    if (!isExecutable || string.IsNullOrEmpty(configuredPath))
                        processIds.Add((uint)process.Id);
                }
            }
        }
        return processIds;
    }

    private static string ResolveAntigravityPath(string configuredPath)
    {
        if (!string.IsNullOrEmpty(configuredPath))
        {
            if (!Path.IsPathRooted(configuredPath) || !File.Exists(configuredPath))
                throw new FileNotFoundException("找不到已配置的 Antigravity 程序。", configuredPath);
            return configuredPath;
        }

        return ResolveDefaultAntigravityExecutable();
    }

    internal static string FindDefaultAntigravityExecutable()
    {
        return ResolveDefaultAntigravityExecutable();
    }

    internal static void AllowAnyForeground()
    {
        AllowSetForegroundWindow(AsfwAny);
    }

    internal static IntPtr GetCurrentForegroundWindow()
    {
        return GetForegroundWindow();
    }

    internal static uint GetWindowProcessId(IntPtr window)
    {
        uint pid;
        GetWindowThreadProcessId(window, out pid);
        return pid;
    }

    internal static bool MinimizeWindow(IntPtr window)
    {
        if (window == IntPtr.Zero || !IsWindow(window) || IsIconic(window))
            return false;
        return ShowWindowAsync(window, 6);
    }

    internal static IntPtr FindFirstVisibleWindow(uint processId)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((window, parameter) =>
        {
            uint owner;
            GetWindowThreadProcessId(window, out owner);
            if (owner != processId || !IsWindowVisible(window) || GetWindow(window, GwOwner) != IntPtr.Zero)
                return true;
            if ((GetWindowLongPtr(window, GwlExStyle).ToInt64() & (WsExToolWindow | WsExNoActivate)) != 0)
                return true;
            if (GetWindowTextLength(window) <= 0)
                return true;
            found = window;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    private static string ResolveDefaultAntigravityExecutable()
    {
        string[] candidates =
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Antigravity\Antigravity.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Antigravity\Antigravity.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Antigravity\Antigravity.exe")
        };
        foreach (string candidate in candidates)
        {
            if (!string.IsNullOrEmpty(candidate) && File.Exists(candidate))
                return candidate;
        }
        return null;
    }

    private static List<IntPtr> FindVisibleAntigravityWindows(HashSet<uint> processIds)
    {
        var result = new List<IntPtr>();
        var className = new StringBuilder(64);
        EnumWindows((window, parameter) =>
        {
            uint owner;
            GetWindowThreadProcessId(window, out owner);
            if (!processIds.Contains(owner) || !IsWindowVisible(window) || GetWindow(window, GwOwner) != IntPtr.Zero)
                return true;
            if ((GetWindowLongPtr(window, GwlExStyle).ToInt64() & (WsExToolWindow | WsExNoActivate)) != 0)
                return true;
            GetClassName(window, className, className.Capacity);
            if (!string.Equals(className.ToString(), "Chrome_WidgetWin_1", StringComparison.Ordinal))
                return true;
            if (GetWindowTextLength(window) <= 0)
                return true;
            result.Add(window);
            return true;
        }, IntPtr.Zero);
        return result;
    }

    internal static bool ActivateWindow(IntPtr window)
    {
        ShowWindow(window, IsIconic(window) ? 9 : 5);

        if (GetForegroundWindow() == window)
            return true;
        if (SetForegroundWindow(window))
            return true;

        IntPtr foreground = GetForegroundWindow();
        uint ignored;
        uint foregroundThread = foreground != IntPtr.Zero ? GetWindowThreadProcessId(foreground, out ignored) : 0;
        uint currentThread = GetCurrentThreadId();
        bool attached = foregroundThread != 0 && foregroundThread != currentThread &&
            AttachThreadInput(currentThread, foregroundThread, true);
        try
        {
            BringWindowToTop(window);
            if (SetForegroundWindow(window))
                return true;
        }
        finally
        {
            if (attached)
                AttachThreadInput(currentThread, foregroundThread, false);
        }

        SwitchToThisWindow(window, true);
        return GetForegroundWindow() == window;
    }

    internal static void ShowFastfly(string executable)
    {
        if (!Path.IsPathRooted(executable) || !File.Exists(executable))
            throw new FileNotFoundException("找不到已配置的 Fastfly 程序。", executable);

        int sessionId;
        using (var current = Process.GetCurrentProcess())
            sessionId = current.SessionId;
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(executable)))
        {
            using (process)
            {
                try
                {
                    if (process.SessionId != sessionId ||
                        !string.Equals(process.MainModule.FileName, executable, StringComparison.OrdinalIgnoreCase))
                        continue;
                    IntPtr window = process.MainWindowHandle;
                    if (window == IntPtr.Zero)
                        window = FindFastflyWindow(process.Id);
                    if (window != IntPtr.Zero && ShowWindowAsync(window, IsIconic(window) ? 9 : 5))
                        return;
                }
                catch (InvalidOperationException) { } // The process may exit while its window is being located.
                catch (Win32Exception) { } // Shell launch can still activate an inaccessible instance.
            }
        }

        using (Process.Start(new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = Path.GetDirectoryName(executable),
            UseShellExecute = true
        })) { }
    }

    private static IntPtr FindFastflyWindow(int processId)
    {
        IntPtr result = IntPtr.Zero;
        var className = new StringBuilder(64);
        EnumWindows((window, parameter) =>
        {
            uint owner;
            GetWindowThreadProcessId(window, out owner);
            if (owner != processId)
                return true;
            GetClassName(window, className, className.Capacity);
            if (!string.Equals(className.ToString(), "FLUTTER_RUNNER_WIN32_WINDOW", StringComparison.OrdinalIgnoreCase))
                return true;
            result = window;
            return false;
        }, IntPtr.Zero);
        return result;
    }

    private static Input Key(ushort code, uint flags)
    {
        return new Input { Type = 1, Data = new InputData { Keyboard = new KeyboardInput { Key = code, Flags = flags } } };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input { internal uint Type; internal InputData Data; }
    [StructLayout(LayoutKind.Explicit)]
    private struct InputData
    {
        [FieldOffset(0)] internal KeyboardInput Keyboard;
        [FieldOffset(0)] internal MouseInput Mouse;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput { internal ushort Key, Scan; internal uint Flags, Time; internal IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput { internal int X, Y; internal uint Data, Flags, Time; internal IntPtr Extra; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);
    private delegate bool WindowCallback(IntPtr window, IntPtr parameter);
    [DllImport("user32.dll")]
    private static extern bool EnumWindows(WindowCallback callback, IntPtr parameter);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);
    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "GetWindowTextLengthW")]
    private static extern int GetWindowTextLength(IntPtr window);
    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")]
    private static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32.dll")]
    private static extern bool ShowOwnedPopups(IntPtr window, bool show);
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr window);
    [DllImport("user32.dll")]
    private static extern void SwitchToThisWindow(IntPtr window, bool altTab);
    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);
    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint attach, uint attachTo, bool enable);
    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
