using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

internal enum AiTriggerMode
{
    LaunchAll = 0,
    Cycle = 1
}

internal sealed class AiAppSlot
{
    internal bool Enabled;
    internal string Name;
    internal string Path;

    internal string DisplayName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Name))
                return Name.Trim();
            return AiAppConfig.InferDisplayName(Path);
        }
    }
}

internal sealed class AiAppConfig
{
    internal const int MaxSlots = 3;
    private const string FileName = "ai_apps.cfg";
    internal AiTriggerMode Mode = AiTriggerMode.LaunchAll;
    internal readonly AiAppSlot[] Slots = new AiAppSlot[MaxSlots];

    internal AiAppConfig()
    {
        for (int i = 0; i < MaxSlots; i++)
            Slots[i] = new AiAppSlot { Enabled = false, Name = "", Path = "" };
    }

    internal static string PrimaryConfigPath
    {
        get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, FileName); }
    }

    private static string FallbackConfigPath
    {
        get
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MK500 Button Helper");
            return Path.Combine(dir, FileName);
        }
    }

    internal static AiAppConfig Load()
    {
        var config = new AiAppConfig();
        string path = File.Exists(PrimaryConfigPath) ? PrimaryConfigPath : (File.Exists(FallbackConfigPath) ? FallbackConfigPath : null);
        if (path != null)
        {
            ParseLines(config, File.ReadAllLines(path, Encoding.UTF8));
            return config;
        }

        LoadLegacyDefaults(config);
        return config;
    }

    internal void Save()
    {
        var lines = new List<string>();
        lines.Add("# MK500 AI Button Apps Configuration");
        lines.Add("mode=" + (Mode == AiTriggerMode.Cycle ? "cycle" : "all"));
        for (int i = 0; i < MaxSlots; i++)
        {
            AiAppSlot slot = Slots[i] ?? new AiAppSlot();
            string cleanName = (slot.Name ?? "").Replace("\t", " ").Replace("\r", "").Replace("\n", "").Trim();
            string cleanPath = (slot.Path ?? "").Replace("\r", "").Replace("\n", "").Trim();
            lines.Add("slot" + (i + 1) + "=" + (slot.Enabled ? "1" : "0") + "\t" + cleanName + "\t" + cleanPath);
        }

        try
        {
            File.WriteAllLines(PrimaryConfigPath, lines.ToArray(), new UTF8Encoding(false));
            return;
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }

        string fallback = FallbackConfigPath;
        Directory.CreateDirectory(Path.GetDirectoryName(fallback));
        File.WriteAllLines(fallback, lines.ToArray(), new UTF8Encoding(false));
    }

    internal List<AiAppSlot> GetEnabledApps()
    {
        var list = new List<AiAppSlot>();
        for (int i = 0; i < MaxSlots; i++)
        {
            AiAppSlot slot = Slots[i];
            if (slot != null && slot.Enabled && !string.IsNullOrWhiteSpace(slot.Path))
                list.Add(slot);
        }
        return list;
    }

    internal static string InferDisplayName(string targetPath)
    {
        if (string.IsNullOrWhiteSpace(targetPath))
            return "";
        string trimmed = targetPath.Trim();
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return trimmed;
        try
        {
            string name = Path.GetFileNameWithoutExtension(trimmed);
            return string.IsNullOrWhiteSpace(name) ? trimmed : name;
        }
        catch (ArgumentException)
        {
            return trimmed;
        }
    }

    private static void ParseLines(AiAppConfig config, string[] lines)
    {
        foreach (string raw in lines)
        {
            string line = raw == null ? "" : raw.Trim();
            if (line.Length == 0 || line.StartsWith("#"))
                continue;
            int eq = line.IndexOf('=');
            if (eq <= 0)
                continue;
            string key = line.Substring(0, eq).Trim().ToLowerInvariant();
            string val = line.Substring(eq + 1);
            if (key == "mode")
            {
                config.Mode = string.Equals(val.Trim(), "cycle", StringComparison.OrdinalIgnoreCase)
                    ? AiTriggerMode.Cycle : AiTriggerMode.LaunchAll;
                continue;
            }
            if (key.StartsWith("slot") && key.Length == 5)
            {
                int idx = key[4] - '1';
                if (idx < 0 || idx >= MaxSlots)
                    continue;
                string[] parts = val.Split('\t');
                config.Slots[idx].Enabled = parts.Length > 0 && parts[0].Trim() == "1";
                config.Slots[idx].Name = parts.Length > 1 ? parts[1].Trim() : "";
                config.Slots[idx].Path = parts.Length > 2 ? parts[2].Trim() : "";
            }
        }
    }

    private static void LoadLegacyDefaults(AiAppConfig config)
    {
        int next = 0;
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string fastflyFile = Path.Combine(baseDir, "fastfly.path");
        if (File.Exists(fastflyFile))
        {
            string p = File.ReadAllText(fastflyFile).Trim();
            if (p.Length > 0 && next < MaxSlots)
                config.Slots[next++] = new AiAppSlot { Enabled = true, Name = InferDisplayName(p), Path = p };
        }

        string agyFile = Path.Combine(baseDir, "antigravity.path");
        string agyPath = File.Exists(agyFile) ? File.ReadAllText(agyFile).Trim() : WindowsActions.FindDefaultAntigravityExecutable();
        if (!string.IsNullOrEmpty(agyPath) && next < MaxSlots)
            config.Slots[next++] = new AiAppSlot { Enabled = true, Name = InferDisplayName(agyPath), Path = agyPath };
    }
}
