using System.Collections.Concurrent;
using Windows.Devices.Enumeration;

namespace IslandDesk.Platform.Windows;

public sealed record BluetoothDeviceInfo(string Id, string Name, bool IsConnected, bool IsLe);

/// <summary>
/// Lightweight, event-driven WinRT Bluetooth paired-device watcher using an AQS
/// AssociationEndpoint selector. Zero polling; gracefully degrades if Bluetooth
/// hardware or services are unavailable.
/// </summary>
public sealed class BluetoothWatcher : IDisposable
{
    private const string BluetoothClassicProtocolId = "{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}";
    private const string BluetoothLeProtocolId = "{bb7bb05e-5972-42b5-94fc-76eaa7084d49}";
    private const string IsConnectedProperty = "System.Devices.Aep.IsConnected";
    private const string IsPairedProperty = "System.Devices.Aep.IsPaired";
    private const string ProtocolIdProperty = "System.Devices.Aep.ProtocolId";

    private const string PairedBluetoothAqs =
        "(System.Devices.Aep.ProtocolId:=\"" + BluetoothClassicProtocolId + "\" OR " +
        "System.Devices.Aep.ProtocolId:=\"" + BluetoothLeProtocolId + "\") AND " +
        "System.Devices.Aep.IsPaired:=System.StructuredQueryType.Boolean#True";

    private static readonly string[] RequestedProperties =
    [
        IsConnectedProperty,
        IsPairedProperty,
        ProtocolIdProperty
    ];

    private readonly object _sync = new();
    private readonly ConcurrentDictionary<string, BluetoothDeviceInfo> _devices = new(StringComparer.OrdinalIgnoreCase);
    private DeviceWatcher? _watcher;
    private volatile bool _enumerationCompleted;
    private volatile bool _disposed;

    /// <summary>
    /// Raised after initial enumeration completes when a paired Bluetooth device connects
    /// or disconnects. Arguments are (deviceName, isConnected).
    /// </summary>
    public event Action<string, bool>? DeviceConnectionChanged;

    public bool IsRunning
    {
        get
        {
            lock (_sync)
            {
                return _watcher is { Status: DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted };
            }
        }
    }

    public void Start()
    {
        lock (_sync)
        {
            if (_disposed || _watcher is not null) return;

            try
            {
                _enumerationCompleted = false;
                var watcher = DeviceInformation.CreateWatcher(
                    PairedBluetoothAqs,
                    RequestedProperties,
                    DeviceInformationKind.AssociationEndpoint);

                watcher.Added += OnDeviceAdded;
                watcher.Updated += OnDeviceUpdated;
                watcher.Removed += OnDeviceRemoved;
                watcher.EnumerationCompleted += OnEnumerationCompleted;
                watcher.Stopped += OnWatcherStopped;

                _watcher = watcher;
                watcher.Start();
            }
            catch
            {
                CleanupWatcherLocked();
            }
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            CleanupWatcherLocked();
        }
    }

    /// <summary>
    /// Returns the cached snapshot of paired Bluetooth devices observed by the watcher.
    /// </summary>
    public IReadOnlyList<BluetoothDeviceInfo> GetPairedDevices()
    {
        if (_disposed) return [];
        return _devices.Values.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// Performs a one-shot, crash-safe WinRT query for currently paired Bluetooth devices.
    /// </summary>
    public async Task<IReadOnlyList<BluetoothDeviceInfo>> QueryPairedDevicesAsync(CancellationToken ct = default)
    {
        if (_disposed) return [];

        try
        {
            var collection = await DeviceInformation
                .FindAllAsync(PairedBluetoothAqs, RequestedProperties, DeviceInformationKind.AssociationEndpoint)
                .AsTask(ct)
                .ConfigureAwait(false);

            var results = new List<BluetoothDeviceInfo>(collection.Count);
            foreach (var info in collection)
            {
                var entry = CreateDeviceInfo(info);
                results.Add(entry);
                _devices[entry.Id] = entry;
            }

            results.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
            return results;
        }
        catch
        {
            return GetPairedDevices();
        }
    }

    private void OnDeviceAdded(DeviceWatcher sender, DeviceInformation args)
    {
        if (_disposed) return;

        try
        {
            var entry = CreateDeviceInfo(args);
            var previous = _devices.TryGetValue(entry.Id, out var existing) ? existing : null;
            _devices[entry.Id] = entry;

            if (_enumerationCompleted &&
                entry.IsConnected &&
                previous?.IsConnected != true &&
                !string.IsNullOrWhiteSpace(entry.Name))
            {
                RaiseConnectionChanged(entry.Name, true);
            }
        }
        catch
        {
            // Ignore malformed WinRT device payloads.
        }
    }

    private void OnDeviceUpdated(DeviceWatcher sender, DeviceInformationUpdate args)
    {
        if (_disposed) return;

        try
        {
            if (!_devices.TryGetValue(args.Id, out var existing))
            {
                return;
            }

            if (!TryGetBoolProperty(args.Properties, IsConnectedProperty, out var isConnected))
            {
                return;
            }

            if (existing.IsConnected == isConnected)
            {
                return;
            }

            var updated = existing with { IsConnected = isConnected };
            _devices[args.Id] = updated;

            if (_enumerationCompleted && !string.IsNullOrWhiteSpace(updated.Name))
            {
                RaiseConnectionChanged(updated.Name, isConnected);
            }
        }
        catch
        {
            // Ignore transient WinRT update errors.
        }
    }

    private void OnDeviceRemoved(DeviceWatcher sender, DeviceInformationUpdate args)
    {
        if (_disposed) return;

        try
        {
            if (_devices.TryRemove(args.Id, out var removed) &&
                _enumerationCompleted &&
                removed.IsConnected &&
                !string.IsNullOrWhiteSpace(removed.Name))
            {
                RaiseConnectionChanged(removed.Name, false);
            }
        }
        catch
        {
            // Ignore transient WinRT removal errors.
        }
    }

    private void OnEnumerationCompleted(DeviceWatcher sender, object args)
    {
        _enumerationCompleted = true;
    }

    private void OnWatcherStopped(DeviceWatcher sender, object args)
    {
        _enumerationCompleted = false;
    }

    private void RaiseConnectionChanged(string name, bool connected)
    {
        try
        {
            DeviceConnectionChanged?.Invoke(name, connected);
        }
        catch
        {
            // Isolate subscriber exceptions from WinRT watcher callbacks.
        }
    }

    private void CleanupWatcherLocked()
    {
        _enumerationCompleted = false;
        var watcher = _watcher;
        _watcher = null;
        if (watcher is null) return;

        try
        {
            watcher.Added -= OnDeviceAdded;
            watcher.Updated -= OnDeviceUpdated;
            watcher.Removed -= OnDeviceRemoved;
            watcher.EnumerationCompleted -= OnEnumerationCompleted;
            watcher.Stopped -= OnWatcherStopped;

            if (watcher.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)
            {
                watcher.Stop();
            }
        }
        catch
        {
            // Best-effort WinRT watcher shutdown.
        }
    }

    private static BluetoothDeviceInfo CreateDeviceInfo(DeviceInformation info)
    {
        TryGetBoolProperty(info.Properties, IsConnectedProperty, out var isConnected);
        var isLe = false;
        if (info.Properties.TryGetValue(ProtocolIdProperty, out var protocolObj))
        {
            if (protocolObj is Guid guid)
            {
                isLe = string.Equals(guid.ToString("B"), BluetoothLeProtocolId, StringComparison.OrdinalIgnoreCase);
            }
            else if (protocolObj is string protocolStr)
            {
                isLe = string.Equals(protocolStr, BluetoothLeProtocolId, StringComparison.OrdinalIgnoreCase);
            }
        }

        return new BluetoothDeviceInfo(info.Id, info.Name, isConnected, isLe);
    }

    private static bool TryGetBoolProperty(IReadOnlyDictionary<string, object> properties, string key, out bool value)
    {
        if (properties.TryGetValue(key, out var raw) && raw is bool b)
        {
            value = b;
            return true;
        }

        value = false;
        return false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
        _devices.Clear();
    }
}
