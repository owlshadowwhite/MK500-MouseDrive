using System;
using System.Runtime.InteropServices;

internal sealed class CaptureRoute : IDisposable
{
    private const int Capture = 1;
    private readonly IDeviceEnumerator devices = (IDeviceEnumerator)new DeviceEnumerator();
    private readonly IPolicyConfig policy = (IPolicyConfig)new PolicyConfig();
    private readonly string[] previous = new string[2]; // Console and multimedia.
    private readonly string cable;
    private bool disposed;

    internal CaptureRoute()
    {
        try
        {
            cable = FindCable();
            for (int role = 0; role < previous.Length; role++)
            {
                string current = DefaultId(role);
                if (!SameDevice(current, cable))
                {
                    policy.SetDefaultEndpoint(cable, role);
                    previous[role] = current;
                }
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private string DefaultId(int role)
    {
        IDevice device;
        devices.GetDefaultAudioEndpoint(Capture, role, out device);
        try
        {
            string id;
            device.GetId(out id);
            return id;
        }
        finally { Marshal.ReleaseComObject(device); }
    }

    private string FindCable()
    {
        IDeviceCollection collection;
        devices.EnumAudioEndpoints(Capture, 1, out collection);
        try
        {
            uint count;
            collection.GetCount(out count);
            for (uint index = 0; index < count; index++)
            {
                IDevice device;
                collection.Item(index, out device);
                try
                {
                    if (!Name(device).StartsWith("CABLE Output (VB-Audio", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string id;
                    device.GetId(out id);
                    return id;
                }
                finally { Marshal.ReleaseComObject(device); }
            }
        }
        finally { Marshal.ReleaseComObject(collection); }
        throw new InvalidOperationException("找不到 VB-CABLE 录音设备。");
    }

    private static string Name(IDevice device)
    {
        IPropertyStore properties;
        device.OpenPropertyStore(0, out properties);
        try
        {
            var key = new PropertyKey { Format = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 14 };
            PropertyValue value;
            properties.GetValue(ref key, out value);
            try { return value.Type == 31 ? Marshal.PtrToStringUni(value.Value) ?? "" : ""; }
            finally { PropVariantClear(ref value); }
        }
        finally { Marshal.ReleaseComObject(properties); }
    }

    private static bool SameDevice(string left, string right)
    {
        return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        Exception failure = null;
        for (int role = 0; role < previous.Length; role++)
        {
            if (previous[role] == null)
                continue;
            try
            {
                // Respect changes the user made during dictation.
                if (SameDevice(DefaultId(role), cable))
                    policy.SetDefaultEndpoint(previous[role], role);
            }
            catch (COMException error) { failure = error; }
        }
        Marshal.ReleaseComObject(policy);
        Marshal.ReleaseComObject(devices);
        if (failure != null)
            throw new InvalidOperationException("无法恢复之前的 Windows 录音设备。", failure);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey { internal Guid Format; internal uint Id; }
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropertyValue
    {
        [FieldOffset(0)] internal ushort Type;
        [FieldOffset(8)] internal IntPtr Value;
    }
    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropertyValue value);

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class DeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, uint state, out IDeviceCollection collection);
        void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceCollection
    {
        void GetCount(out uint count);
        void Item(uint index, out IDevice device);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice
    {
        void Activate(ref Guid type, uint context, IntPtr activation, out IntPtr result);
        void OpenPropertyStore(uint access, out IPropertyStore properties);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(ref PropertyKey key, out PropertyValue value);
    }
    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    private class PolicyConfig { }
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        // Unused slots precede SetDefaultEndpoint in the Windows policy interface.
        void GetMixFormat();
        void GetDeviceFormat();
        void ResetDeviceFormat();
        void SetDeviceFormat();
        void GetProcessingPeriod();
        void SetProcessingPeriod();
        void GetShareMode();
        void SetShareMode();
        void GetPropertyValue();
        void SetPropertyValue();
        void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string device, int role);
    }
}
