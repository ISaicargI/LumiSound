using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace FluentFlyoutWPF.Classes.Utils;

public static class SonarApiBridge
{
    public sealed record SonarPhysicalDevice(string Id, string FriendlyName, string ShortName);

    public sealed class SonarRoutingState
    {
        public Dictionary<string, string> ChannelToDeviceId { get; init; } = new(StringComparer.OrdinalIgnoreCase);
        public List<SonarPhysicalDevice> PhysicalDevices { get; init; } = [];
    }

    private static readonly HttpClient _ggHttp = new(new HttpClientHandler
    {
        ServerCertificateCustomValidationCallback = (req, _, _, _) => req.RequestUri?.IsLoopback == true
    })
    {
        Timeout = TimeSpan.FromMilliseconds(2000)
    };

    private static readonly HttpClient _sonarHttp = new()
    {
        Timeout = TimeSpan.FromMilliseconds(2500)
    };

    private static string? _cachedBaseUrl;

    public static string? TryMapFriendlyNameToSonarChannel(string? friendlyName)
    {
        if (string.IsNullOrWhiteSpace(friendlyName) ||
            !friendlyName.Contains("Sonar", StringComparison.OrdinalIgnoreCase))
            return null;

        if (friendlyName.Contains("Media", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("Medios", StringComparison.OrdinalIgnoreCase))
            return "media";

        if (friendlyName.Contains("Gaming", StringComparison.OrdinalIgnoreCase) ||
            friendlyName.Contains("Juego", StringComparison.OrdinalIgnoreCase))
            return "game";

        if (friendlyName.Contains("Aux", StringComparison.OrdinalIgnoreCase))
            return "aux";

        if (friendlyName.Contains("Chat", StringComparison.OrdinalIgnoreCase))
            return "chat";

        return null;
    }

    private static async Task<string?> DiscoverSonarBaseUrlAsync()
    {
        try
        {
            string progData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string coreProps = Path.Combine(progData, "SteelSeries", "SteelSeries Engine 3", "coreProps.json");
            if (!File.Exists(coreProps))
                coreProps = Path.Combine(progData, "SteelSeries", "GG", "coreProps.json");
            if (!File.Exists(coreProps))
                return null;

            string rawProps = await File.ReadAllTextAsync(coreProps);
            using var propsDoc = JsonDocument.Parse(rawProps);
            if (!propsDoc.RootElement.TryGetProperty("ggEncryptedAddress", out var addrProp))
                return null;

            string? ggAddr = addrProp.GetString();
            if (string.IsNullOrWhiteSpace(ggAddr))
                return null;

            using var resp = await _ggHttp.GetAsync($"https://{ggAddr}/subApps");
            if (!resp.IsSuccessStatusCode)
                return null;

            string subJson = await resp.Content.ReadAsStringAsync();
            using var subDoc = JsonDocument.Parse(subJson);
            if (subDoc.RootElement.TryGetProperty("subApps", out var subApps) &&
                subApps.TryGetProperty("sonar", out var sonar) &&
                sonar.TryGetProperty("metadata", out var meta) &&
                meta.TryGetProperty("webServerAddress", out var webAddrProp))
            {
                string? webAddr = webAddrProp.GetString();
                if (!string.IsNullOrWhiteSpace(webAddr))
                {
                    _cachedBaseUrl = webAddr.TrimEnd('/');
                    return _cachedBaseUrl;
                }
            }
        }
        catch { }

        return null;
    }

    public static async Task<SonarRoutingState?> GetRoutingStateAsync()
    {
        string? baseUrl = _cachedBaseUrl ?? await DiscoverSonarBaseUrlAsync();
        if (string.IsNullOrWhiteSpace(baseUrl))
            return null;

        try
        {
            using var redirResp = await _sonarHttp.GetAsync($"{baseUrl}/classicRedirections");
            using var devResp = await _sonarHttp.GetAsync($"{baseUrl}/audioDevices");
            if (!redirResp.IsSuccessStatusCode || !devResp.IsSuccessStatusCode)
            {
                _cachedBaseUrl = null;
                return null;
            }

            string redirJson = await redirResp.Content.ReadAsStringAsync();
            string devJson = await devResp.Content.ReadAsStringAsync();

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (var redirDoc = JsonDocument.Parse(redirJson))
            {
                if (redirDoc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var elem in redirDoc.RootElement.EnumerateArray())
                    {
                        string? id = elem.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
                        string? devId = elem.TryGetProperty("deviceId", out var devProp) ? devProp.GetString() : null;
                        if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(devId))
                            map[id] = devId;
                    }
                }
            }

            var physical = new List<SonarPhysicalDevice>();
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var devDoc = JsonDocument.Parse(devJson))
            {
                if (devDoc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var elem in devDoc.RootElement.EnumerateArray())
                    {
                        string? flow = elem.TryGetProperty("dataFlow", out var fProp) ? fProp.GetString() : null;
                        string? role = elem.TryGetProperty("role", out var rProp) ? rProp.GetString() : null;
                        if (!string.Equals(flow, "render", StringComparison.OrdinalIgnoreCase) ||
                            !string.Equals(role, "none", StringComparison.OrdinalIgnoreCase))
                            continue;

                        string? id = elem.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
                        string? friendly = elem.TryGetProperty("friendlyName", out var fnProp) ? fnProp.GetString() : null;
                        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(friendly) || !seenIds.Add(id))
                            continue;

                        physical.Add(new SonarPhysicalDevice(id, friendly, FormatShortPhysicalName(friendly)));
                    }
                }
            }

            return new SonarRoutingState
            {
                ChannelToDeviceId = map,
                PhysicalDevices = physical.OrderBy(d => d.ShortName, StringComparer.OrdinalIgnoreCase).ToList()
            };
        }
        catch
        {
            _cachedBaseUrl = null;
            return null;
        }
    }

    public static async Task<bool> SetChannelPhysicalDeviceAsync(string channelId, string physicalDeviceId)
    {
        if (string.IsNullOrWhiteSpace(channelId) || string.IsNullOrWhiteSpace(physicalDeviceId))
            return false;

        string? baseUrl = _cachedBaseUrl ?? await DiscoverSonarBaseUrlAsync();
        if (string.IsNullOrWhiteSpace(baseUrl))
            return false;

        try
        {
            string url = $"{baseUrl}/classicRedirections/{Uri.EscapeDataString(channelId)}/deviceId/{Uri.EscapeDataString(physicalDeviceId)}";
            using var resp = await _sonarHttp.PutAsync(url, null);
            if (!resp.IsSuccessStatusCode)
            {
                _cachedBaseUrl = null;
                return false;
            }
            return true;
        }
        catch
        {
            _cachedBaseUrl = null;
            return false;
        }
    }

    private static string FormatShortPhysicalName(string friendlyName)
    {
        int paren = friendlyName.IndexOf('(');
        if (paren > 3)
            return friendlyName[..paren].Trim();
        return friendlyName.Trim();
    }
}
