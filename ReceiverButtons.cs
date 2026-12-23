using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class ReceiverButtons : NativeWindow, IMouseButtons
{
    internal const string MouseMarker = "VID_ABC9&PID_CA89&MI_00&Col01#";
    private const string ReportsMarker = "VID_ABC9&PID_CA89&MI_01#";
    private const int RawHeaderSize = 24;
    private readonly Dictionary<IntPtr, bool> devices = new Dictionary<IntPtr, bool>();
    private byte[] input = new byte[256];
    private bool watchActivity;

    public event Action<MouseButton> Pressed;
    public event Action<byte[]> AudioFrame;
    internal event Action<bool> RadioChanged;

    public bool IsConnected { get { return Handle != IntPtr.Zero; } }

    public Task Connect(bool refresh)
    {
        Start(false);
        return Task.CompletedTask;
    }

    internal void Start(bool observeRadio)
    {
        CreateHandle(new CreateParams { Parent = new IntPtr(-3) });
        try
        {
            Register(0xFF03, 0, 0x2120, Handle); // INPUTSINK, DEVNOTIFY, PAGEONLY
            if (observeRadio)
            {
                // A receiver already plugged in at login may not have sent a
                // link report yet. Normal motion can establish the initial state.
                Register(1, 2, 0x2100, Handle);
                watchActivity = true;
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x00FE)
            devices.Remove(message.LParam);
        else if (message.Msg == 0x00FF)
            Read(message.LParam);
        base.WndProc(ref message);
    }

    private void Read(IntPtr message)
    {
        uint size = 0;
        if (GetRawInputData(message, 0x10000003, null, ref size, RawHeaderSize) != 0 ||
            size < RawHeaderSize + 8 || size > 65536)
            return;
        if (input.Length < size)
            input = new byte[size];
        if (GetRawInputData(message, 0x10000003, input, ref size, RawHeaderSize) != size)
            return;
        uint type = BitConverter.ToUInt32(input, 0);
        var device = new IntPtr(BitConverter.ToInt64(input, 8));
        if (type == 0 && watchActivity && Matches(device, MouseMarker))
            PublishRadio(true);
        if (type != 2 || !Matches(device, ReportsMarker))
            return;
        int width = BitConverter.ToInt32(input, RawHeaderSize);
        int count = BitConverter.ToInt32(input, RawHeaderSize + 4);
        if (width != 33 || count <= 0 || (long)width * count > size - RawHeaderSize - 8)
            return;
        for (int i = 0; i < count; i++)
            ReadReport(RawHeaderSize + 8 + i * width);
    }

    private void ReadReport(int offset)
    {
        if (input[offset] != 0x0A)
            return;
        byte kind = input[offset + 1];
        if (kind <= 1 && input[offset + 2] == 0x24 && input[offset + 4] == 0x22 && input[offset + 5] == 0x1F)
        {
            PublishRadio(kind == 1);
            return;
        }
        if (watchActivity && (kind == 0x9C || (kind == 1 && input[offset + 2] == 0x99)))
            PublishRadio(true);
        if (kind == 0x9C)
            MouseReports.Dispatch(input, offset + 1, 32, Pressed, AudioFrame);
        else
            MouseReports.Dispatch(input, offset, 17, Pressed, AudioFrame);
    }

    private void PublishRadio(bool online)
    {
        if (watchActivity)
        {
            Unregister(1, 2);
            watchActivity = false;
        }
        var changed = RadioChanged;
        if (changed != null)
            changed(online);
    }

    private bool Matches(IntPtr device, string marker)
    {
        bool match;
        if (devices.TryGetValue(device, out match))
            return match;
        uint size = 0;
        if (device == IntPtr.Zero || GetRawInputDeviceInfo(device, 0x20000007, null, ref size) != 0 ||
            size == 0 || size > 4096)
            return false;
        var name = new StringBuilder((int)size);
        match = GetRawInputDeviceInfo(device, 0x20000007, name, ref size) != uint.MaxValue &&
            name.ToString().IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0;
        devices[device] = match;
        return match;
    }

    public void Dispose()
    {
        if (Handle == IntPtr.Zero)
            return;
        if (watchActivity)
            Unregister(1, 2);
        Unregister(0xFF03, 0);
        DestroyHandle();
    }

    private static void Register(ushort page, ushort usage, uint flags, IntPtr window)
    {
        if (!SetRegistration(page, usage, flags, window))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "无法订阅 MK500 2.4G 接收器。");
    }

    private static void Unregister(ushort page, ushort usage)
    {
        SetRegistration(page, usage, 1, IntPtr.Zero);
    }

    private static bool SetRegistration(ushort page, ushort usage, uint flags, IntPtr window)
    {
        var registration = new Registration { Page = page, Usage = usage, Flags = flags, Window = window };
        return RegisterRawInputDevices(new[] { registration }, 1, (uint)Marshal.SizeOf(typeof(Registration)));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Registration
    {
        internal ushort Page, Usage;
        internal uint Flags;
        internal IntPtr Window;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices(Registration[] devices, uint count, uint size);
    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(IntPtr input, uint command, [Out] byte[] data, ref uint size, uint headerSize);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, StringBuilder name, ref uint size);
}
