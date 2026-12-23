using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

internal sealed class UninstallerForm : Form
{
    private readonly UninstallSnapshot snapshot;
    private readonly CheckBox chkConfig;
    private readonly CheckBox chkCurrent;
    private readonly Button btnUninstall;
    private readonly Button btnCancel;
    internal UninstallReport ResultReport;

    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool silent = false;
        bool keepConfig = false;
        foreach (string arg in args)
        {
            if (string.Equals(arg, "--silent", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(arg, "/S", StringComparison.OrdinalIgnoreCase)) silent = true;
            if (string.Equals(arg, "--keep-config", StringComparison.OrdinalIgnoreCase)) keepConfig = true;
        }

        UninstallSnapshot snap = UninstallEngine.Inspect();
        if (silent)
        {
            UninstallReport rep = UninstallEngine.Execute(snap, !keepConfig, snap.CanCleanCurrentDir);
            UninstallEngine.LaunchSelfDelete(rep);
            return rep.Warnings.Count == 0 ? 0 : 1;
        }

        UninstallReport report = null;
        using (var form = new UninstallerForm(snap))
        {
            Application.Run(form);
            report = form.ResultReport;
        }
        if (report != null)
            UninstallEngine.LaunchSelfDelete(report);
        return 0;
    }

    private UninstallerForm(UninstallSnapshot snap)
    {
        snapshot = snap;
        Text = "卸载 汉王 MK500 按键助手";
        Font = new Font("Microsoft YaHei UI", 9.5f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        ClientSize = new Size(460, snap.CanCleanCurrentDir ? 338 : 306);

        var lblTitle = new Label
        {
            Text = "确认卸载「汉王 MK500 按键助手」？",
            Font = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(20, 18)
        };
        Controls.Add(lblTitle);

        var summaryLines = new List<string>
        {
            "• 运行进程：" + (snap.RunningProcesses > 0 ? "检测到 " + snap.RunningProcesses + " 个 MK500.exe（将自动结束）" : "当前未运行"),
            "• 安装目录：" + (snap.InstallDirExists ? snap.InstallDir : "未安装到默认目录"),
            "• 开机自启：" + (snap.HasStartupShortcut ? "已配置（将移除）" : "未配置"),
            "• 系统应用列表：" + (snap.HasRegistryEntry ? "已注册（将移除）" : "未注册")
        };
        if (snap.ScheduledTasks.Count > 0)
            summaryLines.Add("• 旧版计划任务：" + string.Join(", ", snap.ScheduledTasks.ToArray()) + "（将清理）");

        var lblInfo = new Label
        {
            Text = string.Join(Environment.NewLine, summaryLines.ToArray()),
            Location = new Point(22, 54),
            Size = new Size(416, 118),
            ForeColor = Color.FromArgb(45, 55, 72)
        };
        Controls.Add(lblInfo);

        int y = 180;
        chkConfig = new CheckBox
        {
            Text = "同时删除个人配置文件与日志（ai_apps.cfg、*.path、*.log）",
            Checked = true,
            AutoSize = true,
            Location = new Point(22, y)
        };
        Controls.Add(chkConfig);
        y += 30;

        if (snap.CanCleanCurrentDir)
        {
            chkCurrent = new CheckBox
            {
                Text = "同时清理当前文件夹中的便携版程序文件",
                Checked = !snap.InstallDirExists,
                AutoSize = true,
                Location = new Point(22, y)
            };
            Controls.Add(chkCurrent);
            y += 32;
        }

        var lblNote = new Label
        {
            Text = "提示：如曾安装第三方语音驱动 VB-CABLE，本卸载工具不会移除它；如需清理请在系统「应用」中单独卸载。",
            Location = new Point(22, y + 2),
            Size = new Size(416, 40),
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft YaHei UI", 8.5f)
        };
        Controls.Add(lblNote);

        btnUninstall = new Button
        {
            Text = "开始卸载",
            Size = new Size(106, 32),
            Location = new Point(222, ClientSize.Height - 46)
        };
        btnUninstall.Click += OnUninstallClick;
        btnCancel = new Button
        {
            Text = "取消",
            Size = new Size(96, 32),
            Location = new Point(340, ClientSize.Height - 46),
            DialogResult = DialogResult.Cancel
        };
        btnCancel.Click += (s, e) => Close();
        Controls.Add(btnUninstall);
        Controls.Add(btnCancel);
        CancelButton = btnCancel;
    }

    private void OnUninstallClick(object sender, EventArgs e)
    {
        btnUninstall.Enabled = false;
        btnCancel.Enabled = false;
        Cursor = Cursors.WaitCursor;
        Application.DoEvents();
        try
        {
            bool cleanCur = chkCurrent != null && chkCurrent.Checked;
            ResultReport = UninstallEngine.Execute(snapshot, chkConfig.Checked, cleanCur);
            var lines = new List<string>();
            if (ResultReport.Completed.Count == 0)
                lines.Add("未发现需要清理的 MK500 安装残留。");
            else
                foreach (string item in ResultReport.Completed) lines.Add("✓ " + item);
            if (ResultReport.Warnings.Count > 0)
            {
                lines.Add("");
                lines.Add("注意事项：");
                foreach (string w in ResultReport.Warnings) lines.Add("! " + w);
            }
            MessageBox.Show(this, string.Join(Environment.NewLine, lines.ToArray()),
                "卸载完成 - 汉王 MK500 按键助手", MessageBoxButtons.OK,
                ResultReport.Warnings.Count == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            Close();
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }
}
