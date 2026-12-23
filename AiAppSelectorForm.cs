using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

internal sealed class AiAppSelectorForm : Form
{
    private static AiAppSelectorForm openInstance;
    private readonly CheckBox[] checks = new CheckBox[AiAppConfig.MaxSlots];
    private readonly TextBox[] paths = new TextBox[AiAppConfig.MaxSlots];
    private readonly RadioButton modeAll;
    private readonly RadioButton modeCycle;

    internal static void OpenDialog(Action onSaved)
    {
        if (openInstance != null && !openInstance.IsDisposed)
        {
            openInstance.WindowState = FormWindowState.Normal;
            openInstance.BringToFront();
            openInstance.Activate();
            return;
        }
        using (var form = new AiAppSelectorForm(AiAppConfig.Load()))
        {
            openInstance = form;
            try
            {
                if (form.ShowDialog() == DialogResult.OK && onSaved != null)
                    onSaved();
            }
            finally { openInstance = null; }
        }
    }

    private AiAppSelectorForm(AiAppConfig config)
    {
        Text = "选择 AI 键应用 - MK500 按键助手";
        Font = new Font("Microsoft YaHei UI", 9.5f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        ClientSize = new Size(670, 325);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

        var tip = new Label
        {
            Text = "勾选并设置 1～3 个 AI 键要启动的应用（支持 .exe、快捷方式 .lnk 或网址）：",
            Location = new Point(18, 16),
            AutoSize = true
        };
        Controls.Add(tip);

        for (int i = 0; i < AiAppConfig.MaxSlots; i++)
            AddSlotRow(i, config.Slots[i]);

        var box = new GroupBox
        {
            Text = "多应用触发方式（勾选 2～3 个应用时生效）",
            Location = new Point(18, 168),
            Size = new Size(634, 88)
        };
        modeAll = new RadioButton
        {
            Text = "同时启动 / 唤出全部已选应用（已在前台时再按切换隐藏/最小化）",
            Location = new Point(16, 26),
            AutoSize = true,
            Checked = config.Mode != AiTriggerMode.Cycle
        };
        modeCycle = new RadioButton
        {
            Text = "依次轮流切换已选应用（每按一次 AI 键切换到下一个应用）",
            Location = new Point(16, 54),
            AutoSize = true,
            Checked = config.Mode == AiTriggerMode.Cycle
        };
        box.Controls.Add(modeAll);
        box.Controls.Add(modeCycle);
        Controls.Add(box);

        var testBtn = new Button { Text = "测试当前选择", Location = new Point(18, 274), Size = new Size(112, 32) };
        var saveBtn = new Button { Text = "保存并生效", Location = new Point(448, 274), Size = new Size(106, 32) };
        var cancelBtn = new Button { Text = "取消", Location = new Point(564, 274), Size = new Size(88, 32), DialogResult = DialogResult.Cancel };
        testBtn.Click += delegate { RunTest(); };
        saveBtn.Click += delegate { SaveAndClose(); };
        Controls.Add(testBtn);
        Controls.Add(saveBtn);
        Controls.Add(cancelBtn);
        AcceptButton = saveBtn;
        CancelButton = cancelBtn;
    }

    private void AddSlotRow(int index, AiAppSlot slot)
    {
        int y = 50 + index * 38;
        var chk = new CheckBox { Text = "应用 " + (index + 1), Location = new Point(18, y + 3), Size = new Size(72, 24), Checked = slot.Enabled };
        var txt = new TextBox { Location = new Point(92, y + 2), Size = new Size(340, 25), Text = slot.Path ?? "" };
        var browse = new Button { Text = "浏览…", Location = new Point(440, y), Size = new Size(64, 28) };
        var running = new Button { Text = "运行中▾", Location = new Point(510, y), Size = new Size(76, 28) };
        var clear = new Button { Text = "清空", Location = new Point(592, y), Size = new Size(60, 28) };

        browse.Click += delegate { BrowseForSlot(index); };
        running.Click += delegate { ShowRunningPicker(index, running); };
        clear.Click += delegate { txt.Text = ""; chk.Checked = false; };
        checks[index] = chk;
        paths[index] = txt;
        Controls.AddRange(new Control[] { chk, txt, browse, running, clear });
    }

    private void BrowseForSlot(int index)
    {
        using (var dlg = new OpenFileDialog())
        {
            dlg.Title = "选择应用 " + (index + 1);
            dlg.Filter = "程序与快捷方式 (*.exe;*.lnk;*.cmd;*.bat;*.url)|*.exe;*.lnk;*.cmd;*.bat;*.url|所有文件 (*.*)|*.*";
            dlg.DereferenceLinks = false;
            if (!string.IsNullOrWhiteSpace(paths[index].Text) && File.Exists(paths[index].Text.Trim()))
                dlg.InitialDirectory = Path.GetDirectoryName(paths[index].Text.Trim());
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                paths[index].Text = dlg.FileName;
                checks[index].Checked = true;
            }
        }
    }

    private void ShowRunningPicker(int index, Control anchor)
    {
        var popup = new ContextMenuStrip();
        List<AiAppSlot> items = AppLauncher.ListRunningApps();
        if (items.Count == 0)
            popup.Items.Add(new ToolStripMenuItem("未检测到其他运行中的窗口") { Enabled = false });
        else
        {
            foreach (AiAppSlot item in items)
            {
                AiAppSlot captured = item;
                popup.Items.Add(captured.Name + "  (" + Path.GetFileName(captured.Path) + ")", null, delegate
                {
                    paths[index].Text = captured.Path;
                    checks[index].Checked = true;
                });
            }
        }
        popup.Show(anchor, new Point(0, anchor.Height));
    }

    private AiAppConfig BuildDraft()
    {
        var cfg = new AiAppConfig { Mode = modeCycle.Checked ? AiTriggerMode.Cycle : AiTriggerMode.LaunchAll };
        for (int i = 0; i < AiAppConfig.MaxSlots; i++)
        {
            string p = paths[i].Text.Trim();
            cfg.Slots[i] = new AiAppSlot { Enabled = checks[i].Checked && p.Length > 0, Name = AiAppConfig.InferDisplayName(p), Path = p };
        }
        return cfg;
    }

    private void RunTest()
    {
        try { AppLauncher.Trigger(BuildDraft()); }
        catch (Exception err) { MessageBox.Show(this, err.GetBaseException().Message, "测试失败", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private void SaveAndClose()
    {
        AiAppConfig cfg = BuildDraft();
        if (cfg.GetEnabledApps().Count == 0)
        {
            MessageBox.Show(this, "请至少勾选并选择一个有效的应用程序路径。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        try
        {
            cfg.Save();
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception err)
        {
            MessageBox.Show(this, "保存配置失败：" + err.GetBaseException().Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
