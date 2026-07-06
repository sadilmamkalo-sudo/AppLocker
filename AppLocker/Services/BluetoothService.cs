using InTheHand.Net.Bluetooth;
using InTheHand.Net.Sockets;

namespace AppLocker.Services;

public class BluetoothService : IDisposable
{
    private bool _running;
    private Thread? _scanThread;

    public event Action<bool>? OnPresenceChanged;
    public event Action<string>? OnError;

    public bool IsRunning => _running;
    public bool IsDeviceConnected { get; private set; }
    public int CurrentRssi { get; private set; } = -100;

    public string? TargetMac { get; set; }

    public void Start()
    {
        if (string.IsNullOrEmpty(TargetMac) || _running) return;

        try
        {
            var radio = BluetoothRadio.Default;
            if (radio == null)
            {
                OnError?.Invoke("No Bluetooth adapter found.");
                return;
            }
        }
        catch (Exception ex)
        {
            OnError?.Invoke($"Bluetooth error: {ex.Message}");
            return;
        }

        _running = true;
        _scanThread = new Thread(ScanLoop) { IsBackground = true };
        _scanThread.Start();
    }

    public void Stop()
    {
        _running = false;
        _scanThread?.Join(1000);
    }

    private void ScanLoop()
    {
        while (_running)
        {
            try
            {
                using var client = new BluetoothClient();
                var devices = client.DiscoverDevices(10);

                bool found = false;

                foreach (var device in devices)
                {
                    var mac = device.DeviceAddress.ToString();
                    if (mac.Equals(TargetMac, StringComparison.OrdinalIgnoreCase))
                    {
                        found = true;
                        bool connected = device.Connected;

                        if (!connected)
                        {
                            try
                            {
                                device.Refresh();
                                connected = device.Connected;
                            }
                            catch { }
                        }

                        if (connected != IsDeviceConnected)
                        {
                            IsDeviceConnected = connected;
                            OnPresenceChanged?.Invoke(connected);
                        }
                        break;
                    }
                }

                if (!found && IsDeviceConnected)
                {
                    IsDeviceConnected = false;
                    OnPresenceChanged?.Invoke(false);
                }
            }
            catch (Exception ex)
            {
                OnError?.Invoke($"BT scan: {ex.Message}");
            }

            for (int i = 0; i < 30 && _running; i++)
                Thread.Sleep(100);
        }
    }

    public List<Tuple<string, string>> GetPairedDevices()
    {
        var result = new List<Tuple<string, string>>();
        try
        {
            using var client = new BluetoothClient();
            var devices = client.DiscoverDevices(10);

            foreach (var device in devices)
            {
                if (device.Authenticated)
                {
                    var mac = device.DeviceAddress.ToString();
                    var name = device.DeviceName ?? "Unknown";
                    result.Add(Tuple.Create(name, mac));
                }
            }
        }
        catch { }
        return result;
    }

    public void Dispose()
    {
        Stop();
    }
}
