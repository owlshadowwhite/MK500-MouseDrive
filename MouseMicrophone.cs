using System;
using System.IO;
using System.Runtime.InteropServices;

internal sealed class MouseMicrophone : IDisposable
{
    private readonly object gate = new object();
    private readonly byte[] pcm = new byte[512];
    private VirtualAudioCable cable;
    private GCHandle config;
    private bool decoderInitialized;
    private int framesWritten;
    private int lastFrame;

    internal bool IsActive
    {
        get { lock (gate) return cable != null; }
    }

    internal bool AudioTimedOut
    {
        get { lock (gate) return cable != null && unchecked((uint)(Environment.TickCount - lastFrame)) >= 650; }
    }

    internal void Start()
    {
        lock (gate)
        {
            if (cable != null)
                return;
            if (!File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "audio_decoder.dll")))
                throw new InvalidOperationException("找不到 MK500 原厂蓝牙音频解码库。");
            config = GCHandle.Alloc(new byte[] { 0x33, 12, 0, 0, 0, 0, 0, 0 }, GCHandleType.Pinned);
            try
            {
                ushort size = audio_sw_decoder_init(config.AddrOfPinnedObject());
                decoderInitialized = size != 0;
                if (size != 32)
                    throw new InvalidOperationException("MK500 音频解码器初始化失败。");
                cable = new VirtualAudioCable();
                framesWritten = 0;
                lastFrame = Environment.TickCount;
                WindowsActions.ToggleVoiceTyping();
            }
            catch
            {
                Dispose();
                throw;
            }
        }
    }

    internal void Receive(byte[] frame)
    {
        lock (gate)
        {
            if (cable == null)
                return;
            lastFrame = Environment.TickCount;
            if (audio_sw_decoder_buff(frame, (ushort)frame.Length, pcm) == 0 && cable.Write(pcm))
                framesWritten++;
        }
    }

    internal int StopTyping()
    {
        lock (gate)
        {
            if (cable != null)
                WindowsActions.ToggleVoiceTyping();
            return framesWritten;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            try
            {
                if (cable != null) cable.Dispose();
            }
            finally
            {
                cable = null;
                if (decoderInitialized) audio_sw_decoder_deinit();
                decoderInitialized = false;
                if (config.IsAllocated) config.Free();
            }
        }
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [DllImport("audio_decoder.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern ushort audio_sw_decoder_init(IntPtr data);
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [DllImport("audio_decoder.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern byte audio_sw_decoder_buff(byte[] frame, ushort length, [Out] byte[] output);
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [DllImport("audio_decoder.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void audio_sw_decoder_deinit();
}
