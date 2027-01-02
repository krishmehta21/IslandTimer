using System.Text.Json;
using System.Text.Json.Serialization;
using IslandDesk.Core.Events;
using IslandDesk.Core.Settings;

namespace IslandDesk.Storage;

public sealed class JsonSettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _settingsPath;
    private readonly IEventBus _eventBus;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public AppSettings Current { get; private set; } = new();

    public JsonSettingsService(IEventBus eventBus, string? baseDirectory = null)
    {
        _eventBus = eventBus;
        var root = baseDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "IslandDesk");
        Directory.CreateDirectory(root);
        _settingsPath = Path.Combine(root, "settings.json");
    }

    public async Task LoadAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!File.Exists(_settingsPath))
            {
                Current = new AppSettings();
                await SaveInternalAsync(ct).ConfigureAwait(false);
                return;
            }

            var json = await File.ReadAllTextAsync(_settingsPath, ct).ConfigureAwait(false);
            Current = DeserializeAndMigrate(json);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await SaveInternalAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        _eventBus.Publish(new SettingsChangedEvent(Current));
    }

    public async Task UpdateAsync(Action<AppSettings> mutate, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(mutate);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            mutate(Current);
            await SaveInternalAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        _eventBus.Publish(new SettingsChangedEvent(Current));
    }

    public async Task ResetToDefaultsAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            Current = new AppSettings();
            await SaveInternalAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        _eventBus.Publish(new SettingsChangedEvent(Current));
    }

    public async Task ExportAsync(string filePath, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(Current, JsonOptions);
        await File.WriteAllTextAsync(filePath, json, ct).ConfigureAwait(false);
    }

    public async Task ImportAsync(string filePath, CancellationToken ct = default)
    {
        var json = await File.ReadAllTextAsync(filePath, ct).ConfigureAwait(false);
        var imported = DeserializeAndMigrate(json);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            Current = imported;
            await SaveInternalAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        _eventBus.Publish(new SettingsChangedEvent(Current));
    }

    private async Task SaveInternalAsync(CancellationToken ct)
    {
        var dir = Path.GetDirectoryName(_settingsPath)!;
        Directory.CreateDirectory(dir);
        var tempPath = Path.Combine(dir, $"settings.{Guid.NewGuid():N}.tmp");
        var json = JsonSerializer.Serialize(Current, JsonOptions);
        await File.WriteAllTextAsync(tempPath, json, ct).ConfigureAwait(false);
        File.Move(tempPath, _settingsPath, overwrite: true);
    }

    private static AppSettings DeserializeAndMigrate(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var version = doc.RootElement.TryGetProperty("schemaVersion", out var vProp) && vProp.TryGetInt32(out var v)
            ? v
            : 0;

        var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        if (version < 1)
        {
            settings.SchemaVersion = 1;
        }

        return settings;
    }
}
