using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class MK500 : ApplicationContext
{
    private readonly Control dispatcher = new Control();
    private readonly NotifyIcon tray;
    private readonly Icon trayIcon;
    private readonly ContextMenuStrip menu = new ContextMenuStrip();
    private readonly ToolStripMenuItem connection = new ToolStripMenuItem { Enabled = false };
    private readonly ToolStripMenuItem aiSummary = new ToolStripMenuItem { Enabled = false };
    private readonly System.Windows.Forms.Timer reconnect = new System.Windows.Forms.Timer { Interval = 5000 };
    private readonly System.Windows.Forms.Timer voiceTail = new System.Windows.Forms.Timer();
    private readonly System.Windows.Forms.Timer voiceSilence = new System.Windows.Forms.Timer { Interval = 200 };
    private readonly MouseMicrophone microphone = new MouseMicrophone();
    private readonly string logPath;
    private readonly RegisteredWaitHandle stopRegistration;
    private readonly bool useReceiver;
    private readonly string transport;
    private IMouseButtons buttons;
    private bool connecting;
    private bool refreshOnRetry;
    private bool voiceStopSent;
    private bool exiting;
    private int? lastAi;

    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        bool verify = Array.IndexOf(args, "--verify") >= 0;
        if (args.Length < 2 || args[0] != "--tray")
        {
            ConnectionWatcher.Run(verify);
            return;
        }

        bool created;
        using (var single = new Mutex(false, @"Local\HanvonMK500Buttons", out created))
        {
            if (!created)
                return;
            EventWaitHandle stop;
            if (!EventWaitHandle.TryOpenExisting(args[1], out stop))
                return;
            using (stop)
            using (var app = new MK500(verify, Array.IndexOf(args, "--receiver") >= 0, stop))
                Application.Run(app);
        }
    }

    private MK500(bool verify, bool useReceiver, EventWaitHandle stop)
    {
        this.useReceiver = useReceiver;
        transport = useReceiver ? "2.4G" : "蓝牙";
        if (verify)
            logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mk500-verify.log");
        dispatcher.CreateControl();
        menu.Items.Add(connection);
        menu.Items.Add(aiSummary);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("选择 AI 键应用…", null, (sender, args) => OpenAiSelector());
        menu.Items.Add("立即执行 AI 键", null, (sender, args) => TriggerAiApps());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("卸载 MK500…", null, (sender, args) => LaunchUninstaller());
        menu.Items.Add("退出", null, (sender, args) => ExitThread());
        RefreshAiSummary();
        trayIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        tray = new NotifyIcon { Icon = trayIcon ?? SystemIcons.Application, Text = "MK500 按键助手", ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (sender, args) => OpenAiSelector();
        voiceTail.Tick += AdvanceVoiceTail;
        voiceSilence.Tick += delegate
        {
            if (microphone.AudioTimedOut)
            {
                Record("Mouse audio stream ended");
                QueueVoiceStop();
            }
        };
        reconnect.Tick += async (sender, args) => await Connect();
        reconnect.Start();
        dispatcher.BeginInvoke(new Action(async () => await Connect()));
        stopRegistration = ThreadPool.RegisterWaitForSingleObject(stop, (state, timedOut) => Post(ExitThread),
            null, Timeout.Infinite, true);
    }

    private async Task Connect()
    {
        if (connecting || exiting || (buttons != null && buttons.IsConnected))
            return;
        connecting = true;
        connection.Text = "正在连接 MK500 " + transport + " 按键…";
        CloseVoice();
        if (buttons != null)
            buttons.Dispose();
        IMouseButtons next = useReceiver ? (IMouseButtons)new ReceiverButtons() : new BluetoothButtons();
        buttons = next;
        next.AudioFrame += microphone.Receive;
        next.Pressed += button => Post(() =>
        {
            if (!exiting && buttons == next)
                HandleButton(button);
        });
        try
        {
            await next.Connect(refreshOnRetry);
            if (!exiting)
            {
                refreshOnRetry = false;
                reconnect.Interval = 5000;
                connection.Text = "MK500 " + transport + " 按键已连接";
                Record(transport + " ready");
            }
        }
        catch (Exception error)
        {
            if (!exiting)
            {
                next.Dispose();
                buttons = null;
                refreshOnRetry = !refreshOnRetry;
                reconnect.Interval = 1000;
                connection.Text = "正在等待 MK500 " + transport + " 连接";
                Record(error.GetBaseException().Message);
            }
        }
        finally
        {
            connecting = false;
        }
    }

    private void HandleButton(MouseButton button)
    {
        if (button == MouseButton.VoiceStart)
        {
            if (voiceTail.Enabled)
                CloseVoice();
            RunAction("开始鼠标听写", microphone.Start);
            if (microphone.IsActive)
                voiceSilence.Start();
            return;
        }
        if (button == MouseButton.VoiceStop)
        {
            QueueVoiceStop();
            return;
        }
        int now = Environment.TickCount;
        if (IsRepeat(lastAi, now))
            return;
        lastAi = now;
        TriggerAiApps();
    }

    private void OpenAiSelector()
    {
        AiAppSelectorForm.OpenDialog(RefreshAiSummary);
    }

    private void RefreshAiSummary()
    {
        AiAppConfig cfg = AiAppConfig.Load();
        var enabled = cfg.GetEnabledApps();
        if (enabled.Count == 0)
        {
            aiSummary.Text = "AI 键：未配置应用";
            return;
        }
        var names = new string[enabled.Count];
        for (int i = 0; i < enabled.Count; i++)
            names[i] = enabled[i].DisplayName;
        string sep = cfg.Mode == AiTriggerMode.Cycle ? " / " : " + ";
        string joined = string.Join(sep, names);
        if (joined.Length > 36)
            joined = joined.Substring(0, 35) + "…";
        aiSummary.Text = "AI 键：" + joined;
    }

    private void TriggerAiApps()
    {
        RunAction("AI 键", () => AppLauncher.Trigger(AiAppConfig.Load()));
    }

    internal static void LaunchUninstaller()
    {
        string local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Uninstall.exe");
        string installed = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MK500 Button Helper", "Uninstall.exe");
        string target = File.Exists(local) ? local : (File.Exists(installed) ? installed : null);
        if (target == null)
        {
            MessageBox.Show(
                "未找到 Uninstall.exe。\n\n如果你使用的是单文件绿色版，直接右键退出托盘并删除 MK500.exe 与同目录 ai_apps.cfg 即可完成清理。",
                "卸载 MK500 按键助手", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = target,
                WorkingDirectory = Path.GetDirectoryName(target),
                UseShellExecute = true
            });
        }
        catch (Exception error)
        {
            MessageBox.Show("无法启动卸载程序：" + error.GetBaseException().Message,
                "卸载 MK500 按键助手", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void QueueVoiceStop()
    {
        voiceSilence.Stop();
        if (!microphone.IsActive || voiceTail.Enabled)
            return;
        voiceTail.Interval = 160; // Deliver the last queued PCM before stopping dictation.
        voiceTail.Start();
    }

    private void AdvanceVoiceTail(object sender, EventArgs args)
    {
        voiceTail.Stop();
        if (voiceStopSent)
        {
            CloseVoice();
            return;
        }
        StopVoiceTyping();
        voiceTail.Interval = 220; // Let Windows process the stop shortcut before restoring the input.
        voiceTail.Start();
    }

    private void StopVoiceTyping()
    {
        voiceStopSent = true;
        RunAction("停止鼠标听写", () => Record("PCM frames sent: " + microphone.StopTyping()));
    }

    private void CloseVoice()
    {
        voiceSilence.Stop();
        voiceTail.Stop();
        if (microphone.IsActive)
        {
            if (!voiceStopSent)
                StopVoiceTyping();
            RunAction("恢复录音设备", microphone.Dispose);
        }
        voiceStopSent = false;
    }

    private static bool IsRepeat(int? previous, int now)
    {
        return previous.HasValue && unchecked((uint)(now - previous.Value)) < 250;
    }

    private void RunAction(string name, Action action)
    {
        try
        {
            action();
            Record(name + ": OK");
        }
        catch (Exception error)
        {
            Report(name + " 操作失败", error);
        }
    }

    private void Report(string title, Exception error)
    {
        string message = error.GetBaseException().Message;
        Record(title + " " + message);
        if (!exiting) tray.ShowBalloonTip(3500, title, message, ToolTipIcon.Error);
    }

    private void Record(string message)
    {
        Record(logPath, message);
    }

    internal static void Record(string path, string message)
    {
        if (path == null)
            return;
        try { File.AppendAllText(path, DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void Post(Action action)
    {
        try { dispatcher.BeginInvoke(action); }
        catch (InvalidOperationException) { }
    }

    protected override void ExitThreadCore()
    {
        exiting = true;
        stopRegistration.Unregister(null);
        reconnect.Dispose();
        tray.Visible = false;
        CloseVoice();
        voiceTail.Dispose();
        voiceSilence.Dispose();
        tray.Dispose();
        if (trayIcon != null) trayIcon.Dispose();
        menu.Dispose();
        dispatcher.Dispose();
        if (buttons is BluetoothButtons)
        {
            // A disconnected GATT provider can wait for its own timeout.
            // Restore the microphone and remove the tray icon before that cleanup.
            try { Task.Run(new Action(buttons.Dispose)).Wait(500); }
            catch (AggregateException error) { Record(error.GetBaseException().Message); }
        }
        else if (buttons != null)
            buttons.Dispose();
        base.ExitThreadCore();
    }
}
