using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Storage.Streams;

internal sealed class BluetoothButtons : IMouseButtons
{
    private static readonly Guid ButtonCharacteristic = new Guid("0783b03e-8535-b5a0-7140-a304d2495cb8");

    // The in-box compiler uses split WinMD files, while the .NET projection
    // references the combined SDK WinMD. Resolve the bridge at runtime.
    private static readonly MethodInfo AsTask = typeof(System.WindowsRuntimeSystemExtensions).GetMethods()
        .Single(method => method.Name == "AsTask" && method.IsGenericMethodDefinition &&
            method.GetGenericArguments().Length == 1 && method.GetParameters().Length == 1 &&
            method.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1");

    private BluetoothLEDevice device;
    private GattDeviceService service;
    private GattCharacteristic characteristic;
    private bool disposed;
    public event Action<MouseButton> Pressed;
    public event Action<byte[]> AudioFrame;

    public bool IsConnected
    {
        get { return characteristic != null && device.ConnectionStatus == BluetoothConnectionStatus.Connected; }
    }

    public async Task Connect(bool refresh)
    {
        ulong? address = MousePresence.GetBluetoothAddress();
        if (!address.HasValue)
            throw new InvalidOperationException("找不到已连接的 MK500 蓝牙鼠标。");

        var cache = refresh ? BluetoothCacheMode.Uncached : BluetoothCacheMode.Cached;
        var opened = await WaitFor<BluetoothLEDevice>(BluetoothLEDevice.FromBluetoothAddressAsync(address.Value));
        if (opened == null && !disposed)
            opened = await WaitFor<BluetoothLEDevice>(BluetoothLEDevice.FromBluetoothAddressAsync(address.Value, BluetoothAddressType.Random));
        if (opened == null)
            throw new InvalidOperationException("找不到已配对的 MK500 蓝牙鼠标。");
        if (disposed) { opened.Dispose(); return; }
        device = opened;

        var found = await WaitFor<GattDeviceServicesResult>(
            device.GetGattServicesForUuidAsync(BluetoothUuidHelper.FromShortId(0xFFF0), cache));
        service = found.Services.FirstOrDefault();
        foreach (var extra in found.Services.Skip(1))
            extra.Dispose();
        if (disposed)
        {
            if (service != null) service.Dispose();
            return;
        }
        if (found.Status != GattCommunicationStatus.Success || service == null)
            throw new InvalidOperationException("无法连接 MK500 按键服务（" + found.Status + "）。");

        var result = await WaitFor<GattCharacteristicsResult>(
            service.GetCharacteristicsForUuidAsync(ButtonCharacteristic, cache));
        if (disposed) return;
        characteristic = result.Characteristics.FirstOrDefault();
        if (result.Status != GattCommunicationStatus.Success || characteristic == null)
            throw new InvalidOperationException("无法读取 MK500 按键通道（" + result.Status + "）。");

        characteristic.ValueChanged += OnValue;
        var status = await WaitFor<GattCommunicationStatus>(characteristic
            .WriteClientCharacteristicConfigurationDescriptorAsync(GattClientCharacteristicConfigurationDescriptorValue.Notify));
        if (status != GattCommunicationStatus.Success)
            throw new InvalidOperationException("无法订阅 MK500 按键（" + status + "）。");
    }

    private static Task<T> WaitFor<T>(object operation)
    {
        return (Task<T>)AsTask.MakeGenericMethod(typeof(T)).Invoke(null, new[] { operation });
    }

    private void OnValue(GattCharacteristic sender, GattValueChangedEventArgs args)
    {
        var buffer = args.CharacteristicValue;
        if (buffer.Length != 17 && buffer.Length != 32)
            return;
        using (var reader = DataReader.FromBuffer(buffer))
        {
            var packet = new byte[buffer.Length];
            reader.ReadBytes(packet);
            MouseReports.Dispatch(packet, 0, packet.Length, Pressed, AudioFrame);
        }
    }

    public void Dispose()
    {
        disposed = true;
        if (characteristic != null) characteristic.ValueChanged -= OnValue;
        if (service != null) service.Dispose();
        if (device != null) device.Dispose();
    }
}
