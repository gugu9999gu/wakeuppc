using System.Text.Json;
using WakeUpPc.Protocol;

namespace WakeUpPc.Agent.Config;

public sealed class AgentSettingsStore
{
    private static readonly JsonSerializerOptions WriteOptions = new(ProtocolJson.Options)
    {
        WriteIndented = true
    };

    private readonly string _settingsPath;
    private readonly object _gate = new();

    public AgentSettingsStore(string? customPath = null)
    {
        _settingsPath = customPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WakeUpPc",
            "settings.json");
    }

    public string SettingsPath => _settingsPath;

    public AgentSettings LoadOrCreate()
    {
        lock (_gate)
        {
            if (File.Exists(_settingsPath))
            {
                try
                {
                    var json = File.ReadAllText(_settingsPath);
                    var loaded = JsonSerializer.Deserialize<AgentSettings>(json, ProtocolJson.Options);
                    if (loaded is not null)
                    {
                        NormalizeDefaults(loaded);
                        return loaded;
                    }
                }
                catch
                {
                    // Corrupted config falls back to safe regenerated defaults.
                }
            }

            var created = new AgentSettings();
            NormalizeDefaults(created);
            SaveInternal(created);
            return created;
        }
    }

    public void Save(AgentSettings settings)
    {
        lock (_gate)
        {
            NormalizeDefaults(settings);
            SaveInternal(settings);
        }
    }

    private void SaveInternal(AgentSettings settings)
    {
        var directory = Path.GetDirectoryName(_settingsPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = $"{_settingsPath}.tmp";
        var json = JsonSerializer.Serialize(settings, WriteOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _settingsPath, overwrite: true);
    }

    private static void NormalizeDefaults(AgentSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.DeviceId))
        {
            settings.DeviceId = Guid.NewGuid().ToString("N")[..12];
        }

        if (string.IsNullOrWhiteSpace(settings.AuthToken))
        {
            settings.AuthToken = TokenAuthenticator.GenerateSecureToken();
        }

        if (settings.Port is < 1024 or > 65535)
        {
            settings.Port = ProtocolJson.DefaultAgentPort;
        }

        if (settings.DiscoveryPort is < 1024 or > 65535)
        {
            settings.DiscoveryPort = ProtocolJson.DefaultDiscoveryPort;
        }

        if (settings.IdleThresholdSeconds < 3)
        {
            settings.IdleThresholdSeconds = 10;
        }

        settings.RelayUrl = string.IsNullOrWhiteSpace(settings.RelayUrl)
            ? null
            : settings.RelayUrl.Trim();
    }
}
