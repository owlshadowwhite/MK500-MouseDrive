using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

internal sealed class ConnectionWatcher : ApplicationContext
{
    private const string ActivateEvent = @"Local\HanvonMK500Activate";
    private const string ShutdownEvent = @"Local\HanvonMK500Shutdown";
    private readonly Control dispatcher = new Control();
    private readonly System.Windows.Forms.Timer disconnect = new System.Windows.Forms.Timer { Interval = 1500 };
    private readonly System.Windows.Forms.Timer retry = new System.Windows.Forms.Timer { Interval = 2000 };
    private readonly MousePresence presence;
    private readonly RegisteredWaitHandle activateRegistration;
    private readonly RegisteredWaitHandle shutdownRegistration;
    private readonly string logPath;
    private readonly NotifyIcon waitingTray;
    private readonly Icon waitingIcon;
    private readonly ContextMenuStrip waitingMenu = new ContextMenuStrip();
    private readonly ToolStripMenuItem waitingSummary = new ToolStripMenuItem { Enabled = false };
    private Process helper;
    private EventWaitHandle stopHelper;
    private MouseConnection connection;
    private ReceiverButtons receiverReports;
    private bool receiverOnline;
    private bool stoppingHelper;
    private bool disposed;

    internal static void Run(bool verify)
    {
        bool created;
        using (var activate = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEvent))
        using (var shutdown = new EventWaitHandle(false, EventResetMode.AutoReset, ShutdownEvent))
        using (var single = new Mutex(false, @"Local\HanvonMK500Watcher", out created))
        {
            if (!created)
            {
                activate.Set();
                return;
            }

            using (var watcher = new ConnectionWatcher(verify, activate, shutdown))
                Application.Run(watcher);
        }
    }

    private ConnectionWatcher(bool verify, EventWaitHandle activate, EventWaitHandle shutdown)
    {
        if (verify)
            logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mk500-watch.log");
        dispatcher.CreateControl();
        presence = new MousePresence(() => Post(RefreshPresence));
        disconnect.Tick += delegate
        {
            disconnect.Stop();
            RefreshPresence(true);
        };
        retry.Tick += delegate { RefreshPresence(); };
        activateRegistration = ThreadPool.RegisterWaitForSingleObject(activate, (state, timedOut) => Post(OnActivated),
            null, Timeout.Infinite, false);
        shutdownRegistration = ThreadPool.RegisterWaitForSingleObject(shutdown, (state, timedOut) => Post(ExitThread),
            null, Timeout.Infinite, true);
        waitingMenu.Items.Add(new ToolStripMenuItem("正在等待 MK500 鼠标连接…") { Enabled = false });
        waitingMenu.Items.Add(waitingSummary);
        waitingMenu.Items.Add(new ToolStripSeparator());
        waitingMenu.Items.Add("选择 AI 键应用…", null, (s, e) => OpenWaitingSelector());
        waitingMenu.Items.Add("立即执行 AI 键", null, (s, e) => RunWaitingTest());
        waitingMenu.Items.Add(new ToolStripSeparator());
        waitingMenu.Items.Add("卸载 MK500…", null, (s, e) => MK500.LaunchUninstaller());
        waitingMenu.Items.Add("退出", null, (s, e) => ExitThread());
        RefreshWaitingSummary();
        waitingIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        waitingTray = new NotifyIcon { Icon = waitingIcon ?? SystemIcons.Application, Text = "MK500 按键助手（等待连接）", ContextMenuStrip = waitingMenu, Visible = true };
        waitingTray.DoubleClick += (s, e) => OpenWaitingSelector();
        MK500.Record(logPath, presence.IsRegistered ? "Watching mouse interfaces" : "Polling mouse interfaces");
        RefreshPresence();
    }

    private void OnActivated()
    {
        if (connection != MouseConnection.None)
            StartHelper();
        else
            OpenWaitingSelector();
    }

    private void OpenWaitingSelector()
    {
        AiAppSelectorForm.OpenDialog(RefreshWaitingSummary);
    }

    private void RefreshWaitingSummary()
    {
        AiAppConfig cfg = AiAppConfig.Load();
        var enabled = cfg.GetEnabledApps();
        if (enabled.Count == 0) { waitingSummary.Text = "AI 键：未配置应用"; return; }
        var names = new string[enabled.Count];
        for (int i = 0; i < enabled.Count; i++) names[i] = enabled[i].DisplayName;
        string joined = string.Join(cfg.Mode == AiTriggerMode.Cycle ? " / " : " + ", names);
        waitingSummary.Text = "AI 键：" + (joined.Length > 36 ? joined.Substring(0, 35) + "…" : joined);
    }

    private void RunWaitingTest()
    {
        try { AppLauncher.Trigger(AiAppConfig.Load()); }
        catch (Exception err) { waitingTray.ShowBalloonTip(3500, "AI 键操作失败", err.GetBaseException().Message, ToolTipIcon.Error); }
    }

    private void RefreshPresence()
    {
        RefreshPresence(false);
    }

    private void RefreshPresence(bool delayElapsed)
    {
        MouseConnection? available = presence.GetConnections();
        if (!available.HasValue)
        {
            retry.Start();
            return;
        }
        bool receiverPresent = (available.Value & MouseConnection.Receiver) != 0;
        WatchReceiver(receiverPresent);
        retry.Enabled = !presence.IsRegistered || (receiverPresent && receiverReports == null);

        var selected = (available.Value & MouseConnection.Bluetooth) != 0 ? MouseConnection.Bluetooth
            : receiverPresent && receiverOnline ? MouseConnection.Receiver : MouseConnection.None;
        if (selected != MouseConnection.None)
        {
            disconnect.Stop();
            SetConnection(selected);
        }
        else if (connection != MouseConnection.None)
        {
            if (delayElapsed)
                SetConnection(MouseConnection.None);
            else if (!disconnect.Enabled)
                disconnect.Start();
        }
    }

    private void WatchReceiver(bool present)
    {
        if (!present)
        {
            if (receiverReports != null)
                receiverReports.Dispose();
            receiverReports = null;
            receiverOnline = false;
            return;
        }
        if (receiverReports != null)
            return;

        var reports = new ReceiverButtons();
        reports.RadioChanged += online => Post(() =>
        {
            if (receiverReports == reports && receiverOnline != online)
            {
                receiverOnline = online;
                MK500.Record(logPath, online ? "Receiver radio connected" : "Receiver radio disconnected");
                RefreshPresence();
            }
        });
        try
        {
            reports.Start(true);
            receiverReports = reports;
        }
        catch (Win32Exception error) { MK500.Record(logPath, error.Message); }
    }

    private void SetConnection(MouseConnection value)
    {
        if (connection == value)
            return;
        connection = value;
        if (value == MouseConnection.None)
        {
            RefreshWaitingSummary();
            waitingTray.Visible = true;
        }
        MK500.Record(logPath, value == MouseConnection.None ? "Disconnected" : "Connected: " + value);
        if (helper != null)
        {
            stoppingHelper = true;
            stopHelper.Set();
        }
        else
            StartHelper();
    }

    private void StartHelper()
    {
        if (connection == MouseConnection.None || helper != null)
            return;

        string stopName = @"Local\HanvonMK500Stop-" + Guid.NewGuid().ToString("N");
        stopHelper = new EventWaitHandle(false, EventResetMode.ManualReset, stopName);
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = Application.ExecutablePath,
                Arguments = "--tray " + stopName + (connection == MouseConnection.Receiver ? " --receiver" : "") +
                    (logPath == null ? "" : " --verify"),
                UseShellExecute = false,
                CreateNoWindow = true
            },
            EnableRaisingEvents = true
        };
        process.Exited += (sender, args) => Post(() => OnHelperExited(process));
        helper = process;
        try
        {
            if (!process.Start())
                throw new InvalidOperationException("Unable to start MK500 helper.");
            waitingTray.Visible = false;
            MK500.Record(logPath, "Started helper");
        }
        catch (Win32Exception error)
        {
            MK500.Record(logPath, error.Message);
            OnHelperExited(process);
        }
        catch (InvalidOperationException error)
        {
            MK500.Record(logPath, error.Message);
            OnHelperExited(process);
        }
    }

    private void OnHelperExited(Process process)
    {
        if (helper != process)
            return;
        helper.Dispose();
        stopHelper.Dispose();
        helper = null;
        stopHelper = null;
        MK500.Record(logPath, "Helper exited");

        bool restart = connection != MouseConnection.None && stoppingHelper;
        stoppingHelper = false;
        if (restart)
            StartHelper();
    }

    private void Post(Action action)
    {
        try { dispatcher.BeginInvoke(action); }
        catch (InvalidOperationException) { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            activateRegistration.Unregister(null);
            shutdownRegistration.Unregister(null);
            waitingTray.Visible = false;
            waitingTray.Dispose();
            if (waitingIcon != null) waitingIcon.Dispose();
            waitingMenu.Dispose();
            presence.Dispose();
            if (receiverReports != null)
            {
                receiverReports.Dispose();
                receiverReports = null;
            }
            disconnect.Dispose();
            retry.Dispose();
            dispatcher.Dispose();
            if (helper != null)
            {
                Process proc = helper;
                EventWaitHandle stop = stopHelper;
                helper = null;
                stopHelper = null;
                try { if (stop != null) stop.Set(); } catch { }
                try { proc.WaitForExit(1000); } catch { }
                if (stop != null) stop.Dispose();
                proc.Dispose();
            }
        }
        base.Dispose(disposing);
    }
}
