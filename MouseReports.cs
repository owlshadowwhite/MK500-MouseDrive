using System;
using System.Threading.Tasks;

internal interface IMouseButtons : IDisposable
{
    event Action<MouseButton> Pressed;
    event Action<byte[]> AudioFrame;
    bool IsConnected { get; }
    Task Connect(bool refresh);
}

internal enum MouseButton { VoiceStart, VoiceStop, Ai }

internal static class MouseReports
{
    internal static void Dispatch(byte[] data, int offset, int length, Action<MouseButton> pressed, Action<byte[]> audio)
    {
        if (length == 32 && audio != null && data[offset] == 0x9C &&
            data[offset + 1] == 0x31 && data[offset + 2] == 12)
        {
            var frame = new byte[length];
            Buffer.BlockCopy(data, offset, frame, 0, length);
            audio(frame);
        }
        else if (length == 17 && pressed != null && data[offset] == 0x0A &&
            data[offset + 1] == 0x01 && data[offset + 2] == 0x99 && data[offset + 4] == 0x12)
        {
            // Byte 3 varies between captures of the same button (0x5A and 0x5B).
            switch (data[offset + 5])
            {
                case 0x32: pressed(MouseButton.VoiceStart); break;
                case 0x33: pressed(MouseButton.VoiceStop); break;
                case 0x34: pressed(MouseButton.Ai); break;
            }
        }
    }
}
