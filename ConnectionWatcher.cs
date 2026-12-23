using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

internal sealed class ConnectionWatcher : ApplicationContext
{
    private const string ActivateEvent = @"Local\HanvonMK500Activate";
    private readonly Control dispatcher = new Control();
    private readonly System.Windows.Forms.Timer disconnect = new System.Windows.Forms.Timer { Interval = 1500 };
    private readonly System.Windows.Forms.Timer retry = new System.Windows.Forms.Timer { Interval = 2000 };
    private readonly MousePresence presence;
    private readonly RegisteredWaitHandle activateRegistration;
    private readonly string logPath;
    private Process helper;
    private EventWaitHandle stopHelper;
    private MouseConnection connection;
    private ReceiverButtons receiverReports;
    private bool receiverOnline;
    private bool stoppingHelper;

    internal static void Run(bool verify)
    {
        bool created;
        using (var activate = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEvent))
        using (var single = new Mutex(false, @"Local\HanvonMK500Watcher", out created))
        {
            if (!created)
            {
                activate.Set();
                return;
            }

            using (var watcher = new ConnectionWatcher(verify, activate))
                Application.Run(watcher);
        }
    }

    private ConnectionWatcher(bool verify, EventWaitHandle activate)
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
        activateRegistration = ThreadPool.RegisterWaitForSingleObject(activate, (state, timedOut) => Post(StartHelper),
            null, Timeout.Infinite, false);
        MK500.Record(logPath, presence.IsRegistered ? "Watching mouse interfaces" : "Polling mouse interfaces");
        RefreshPresence();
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
        if (disposing)
        {
            activateRegistration.Unregister(null);
            presence.Dispose();
            if (receiverReports != null) receiverReports.Dispose();
            disconnect.Dispose();
            retry.Dispose();
            dispatcher.Dispose();
            if (helper != null)
            {
                stopHelper.Set();
                stopHelper.Dispose();
                helper.Dispose();
            }
        }
        base.Dispose(disposing);
    }
}
