using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

internal sealed class VirtualAudioCable : IDisposable
{
    private const int FrameBytes = 256; // 128 mono 16-bit samples at 16 kHz.
    private const int InQueue = 0x10;
    private static readonly int HeaderSize = Marshal.SizeOf(typeof(WaveHeader));
    private static readonly int FlagsOffset = Marshal.OffsetOf(typeof(WaveHeader), "Flags").ToInt32();
    private readonly List<IntPtr> headers = new List<IntPtr>();
    private readonly CaptureRoute route;
    private IntPtr output;

    internal VirtualAudioCable()
    {
        var format = new WaveFormat { Tag = 1, Channels = 1, Rate = 16000, BytesPerSecond = 32000,
            BlockAlignment = 2, Bits = 16 };
        uint device = FindCablePlayback();
        Check(waveOutOpen(out output, new UIntPtr(device), ref format, IntPtr.Zero, IntPtr.Zero, 0));
        try
        {
            for (int i = 0; i < 16; i++)
            {
                IntPtr block = Marshal.AllocHGlobal(HeaderSize + FrameBytes);
                Marshal.StructureToPtr(new WaveHeader { Data = IntPtr.Add(block, HeaderSize), Length = FrameBytes },
                    block, false);
                uint result = waveOutPrepareHeader(output, block, HeaderSize);
                if (result != 0)
                {
                    Marshal.FreeHGlobal(block);
                    Check(result);
                }
                headers.Add(block);
            }
            route = new CaptureRoute();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal bool Write(byte[] pcm)
    {
        foreach (var block in headers)
        {
            if ((Marshal.ReadInt32(block, FlagsOffset) & InQueue) != 0)
                continue;
            Marshal.Copy(pcm, 0, IntPtr.Add(block, HeaderSize), FrameBytes);
            return waveOutWrite(output, block, HeaderSize) == 0;
        }
        return false;
    }

    public void Dispose()
    {
        try
        {
            if (route != null) route.Dispose();
        }
        finally
        {
            if (output != IntPtr.Zero)
            {
                waveOutReset(output);
                foreach (IntPtr block in headers)
                {
                    if (waveOutUnprepareHeader(output, block, HeaderSize) == 0)
                        Marshal.FreeHGlobal(block);
                }
                headers.Clear();
                waveOutClose(output);
                output = IntPtr.Zero;
            }
        }
    }

    private static uint FindCablePlayback()
    {
        uint count = waveOutGetNumDevs();
        uint size = (uint)Marshal.SizeOf(typeof(WaveOutCaps));
        for (uint index = 0; index < count; index++)
        {
            WaveOutCaps caps;
            if (waveOutGetDevCaps(new UIntPtr(index), out caps, size) == 0 &&
                caps.Name.StartsWith("CABLE Input (VB-Audio", StringComparison.OrdinalIgnoreCase))
                return index;
        }
        throw new InvalidOperationException("找不到 VB-CABLE 播放设备。");
    }

    private static void Check(uint result)
    {
        if (result != 0)
            throw new InvalidOperationException("无法打开 VB-CABLE 音频通道，错误 " + result + "。");
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct WaveFormat
    {
        internal ushort Tag, Channels;
        internal uint Rate, BytesPerSecond;
        internal ushort BlockAlignment, Bits, Extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHeader
    {
        internal IntPtr Data;
        internal uint Length, BytesRecorded;
        internal IntPtr User;
        internal uint Flags, Loops;
        internal IntPtr Next, Reserved;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WaveOutCaps
    {
        internal ushort Manufacturer, Product;
        internal uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] internal string Name;
        internal uint Formats;
        internal ushort Channels, Reserved;
        internal uint Support;
    }

    [DllImport("winmm.dll")]
    private static extern uint waveOutGetNumDevs();
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern uint waveOutGetDevCaps(UIntPtr device, out WaveOutCaps caps, uint size);
    [DllImport("winmm.dll")]
    private static extern uint waveOutOpen(out IntPtr output, UIntPtr device, ref WaveFormat format,
        IntPtr callback, IntPtr instance, uint flags);
    [DllImport("winmm.dll")]
    private static extern uint waveOutPrepareHeader(IntPtr output, IntPtr header, int size);
    [DllImport("winmm.dll")]
    private static extern uint waveOutWrite(IntPtr output, IntPtr header, int size);
    [DllImport("winmm.dll")]
    private static extern uint waveOutReset(IntPtr output);
    [DllImport("winmm.dll")]
    private static extern uint waveOutUnprepareHeader(IntPtr output, IntPtr header, int size);
    [DllImport("winmm.dll")]
    private static extern uint waveOutClose(IntPtr output);
}
