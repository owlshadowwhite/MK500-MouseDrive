using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

[Flags]
internal enum MouseConnection { None = 0, Bluetooth = 1, Receiver = 2 }

internal sealed class MousePresence : IDisposable
{
    private const uint BufferSmall = 0x1A;
    private static readonly Guid MouseInterface = new Guid("378DE44C-56EF-11D1-BC8C-00A0C91405DD");
    private static readonly Regex BluetoothMouse = new Regex(
        @"HID#\{00001812-0000-1000-8000-00805f9b34fb\}_Dev_VID&022b54_PID&1600_REV&[0-9a-f]{4}_([0-9a-f]{12})&Col01#",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private readonly NotificationCallback callback;
    private IntPtr registration;

    internal MousePresence(Action changed)
    {
        var filter = new NotificationFilter { Size = (uint)Marshal.SizeOf(typeof(NotificationFilter)), Class = MouseInterface };
        callback = (handle, context, action, data, size) =>
        {
            changed();
            return 0;
        };
        if (CM_Register_Notification(ref filter, IntPtr.Zero, callback, out registration) != 0)
            registration = IntPtr.Zero;
    }

    internal bool IsRegistered { get { return registration != IntPtr.Zero; } }

    internal MouseConnection? GetConnections()
    {
        string enabled = GetEnabledInterfaces();
        if (enabled == null)
            return null;

        MouseConnection connections = MouseConnection.None;
        if (FindBluetoothAddress(enabled).HasValue)
            connections |= MouseConnection.Bluetooth;
        if (enabled.IndexOf(ReceiverButtons.MouseMarker, StringComparison.OrdinalIgnoreCase) >= 0)
            connections |= MouseConnection.Receiver;
        return connections;
    }

    internal static ulong? GetBluetoothAddress()
    {
        string enabled = GetEnabledInterfaces();
        return enabled == null ? null : FindBluetoothAddress(enabled);
    }

    private static ulong? FindBluetoothAddress(string enabled)
    {
        Match match = BluetoothMouse.Match(enabled);
        return match.Success ? (ulong?)ulong.Parse(match.Groups[1].Value, NumberStyles.HexNumber,
            CultureInfo.InvariantCulture) : null;
    }

    private static string GetEnabledInterfaces()
    {
        Guid kind = MouseInterface;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            uint length;
            if (CM_Get_Device_Interface_List_SizeW(out length, ref kind, null, 0) != 0)
                return null;
            var paths = new char[length];
            uint result = CM_Get_Device_Interface_ListW(ref kind, null, paths, length, 0);
            if (result == BufferSmall)
                continue;
            if (result != 0)
                return null;
            return new string(paths);
        }
        return null;
    }

    public void Dispose()
    {
        if (registration == IntPtr.Zero)
            return;
        CM_Unregister_Notification(registration);
        registration = IntPtr.Zero;
        GC.KeepAlive(callback);
    }

    // CM_NOTIFY_FILTER has a 16-byte header and a union large enough for
    // MAX_DEVICE_ID_LEN (200) WCHARs. Type zero selects a device interface.
    [StructLayout(LayoutKind.Explicit, Size = 416)]
    private struct NotificationFilter
    {
        [FieldOffset(0)] internal uint Size;
        [FieldOffset(16)] internal Guid Class;
    }

    private delegate uint NotificationCallback(IntPtr handle, IntPtr context, int action, IntPtr data, uint size);

    [DllImport("cfgmgr32.dll")]
    private static extern uint CM_Register_Notification(ref NotificationFilter filter, IntPtr context,
        NotificationCallback callback, out IntPtr registration);
    [DllImport("cfgmgr32.dll")]
    private static extern uint CM_Unregister_Notification(IntPtr registration);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint CM_Get_Device_Interface_List_SizeW(out uint length, ref Guid type, string device, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint CM_Get_Device_Interface_ListW(ref Guid type, string device,
        [Out] char[] paths, uint length, uint flags);
}
