using FluentFlyout.Classes.Utils;
using NAudio.CoreAudioApi;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows.Automation;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace FluentFlyoutWPF.Classes.Utils;

public static class YtMusicApiBridge
{
    private static readonly HttpClient _http = new()
    {
        BaseAddress = new Uri("http://127.0.0.1:26538"),
        Timeout = TimeSpan.FromMilliseconds(8000)
    };

    private static readonly HttpClient _publicHttp = CreatePublicHttpClient();
    private static DateTime _lastAutoplayTriggerUtc = DateTime.MinValue;
    private static int _autoplayInProgress;

    private static HttpClient CreatePublicHttpClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMilliseconds(4500) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 LumiSound/1.0");
        return c;
    }

    public record SearchSongItem(string VideoId, string Title, string Subtitle, string? ThumbnailUrl, string Kind, string? ExternalUrl = null);
    public record QueueTrackItem(int Index, string VideoId, string Title, string Artist, string Duration, string? ThumbnailUrl, bool Selected);

    public static bool IsYtMusicSession(string? sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return false;
        if (sessionId.Contains("youtube", StringComparison.OrdinalIgnoreCase) &&
            sessionId.Contains("music", StringComparison.OrdinalIgnoreCase))
            return true;

        try
        {
            var (appName, _) = MediaPlayerData.GetAndCacheMediaPlayerData(sessionId);
            if (appName.Contains("YouTube Music", StringComparison.OrdinalIgnoreCase))
                return true;

            int? pid = MediaPlayerData.GetAndCacheProcessId(sessionId);
            if (pid.HasValue)
            {
                using var p = Process.GetProcessById(pid.Value);
                if (p.ProcessName.Contains("YouTube Music", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        catch { }

        return sessionId.Contains("com.github.th-ch.youtube-music", StringComparison.OrdinalIgnoreCase);
    }

    public static string? ResolveProcessNameForSession(string? sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return null;

        try
        {
            int? pid = MediaPlayerData.GetAndCacheProcessId(sessionId);
            if (pid.HasValue && pid.Value > 0)
            {
                using var p = Process.GetProcessById(pid.Value);
                return p.ProcessName;
            }
        }
        catch { }

        if (IsYtMusicSession(sessionId)) return "YouTube Music";
        if (sessionId.Contains("spotify", StringComparison.OrdinalIgnoreCase)) return "Spotify";
        if (sessionId.Contains("amazon", StringComparison.OrdinalIgnoreCase)) return "Amazon Music";
        if (sessionId.Contains("chrome", StringComparison.OrdinalIgnoreCase)) return "chrome";
        if (sessionId.Contains("msedge", StringComparison.OrdinalIgnoreCase)) return "msedge";
        if (sessionId.Contains("brave", StringComparison.OrdinalIgnoreCase)) return "brave";
        if (sessionId.Contains("firefox", StringComparison.OrdinalIgnoreCase)) return "firefox";
        if (sessionId.Contains("apple", StringComparison.OrdinalIgnoreCase)) return "AppleMusic";

        var (appName, _) = MediaPlayerData.GetAndCacheMediaPlayerData(sessionId);
        if (appName.Contains("YouTube Music", StringComparison.OrdinalIgnoreCase)) return "YouTube Music";
        if (appName.Contains("Spotify", StringComparison.OrdinalIgnoreCase)) return "Spotify";
        if (appName.Contains("Amazon Music", StringComparison.OrdinalIgnoreCase)) return "Amazon Music";
        if (appName.Contains("Chrome", StringComparison.OrdinalIgnoreCase)) return "chrome";
        if (appName.Contains("Edge", StringComparison.OrdinalIgnoreCase)) return "msedge";

        return null;
    }

    public static async Task<string?> GetRepeatModeAsync()
    {
        try
        {
            var resp = await _http.GetStringAsync("/api/v1/repeat-mode");
            using var doc = JsonDocument.Parse(resp);
            if (doc.RootElement.TryGetProperty("mode", out var modeProp) && modeProp.ValueKind == JsonValueKind.String)
                return modeProp.GetString();
        }
        catch { }
        return null;
    }

    public static async Task<string?> SwitchRepeatAsync()
    {
        try
        {
            using var content = new StringContent("{\"iteration\":1}", Encoding.UTF8, "application/json");
            using var resp = await _http.PostAsync("/api/v1/switch-repeat", content);
            await Task.Delay(120);
            return await GetRepeatModeAsync();
        }
        catch { }
        return null;
    }

    public static async Task<bool?> GetShuffleStateAsync()
    {
        try
        {
            var resp = await _http.GetStringAsync("/api/v1/shuffle");
            using var doc = JsonDocument.Parse(resp);
            if (doc.RootElement.TryGetProperty("state", out var stateProp) &&
                (stateProp.ValueKind == JsonValueKind.True || stateProp.ValueKind == JsonValueKind.False))
                return stateProp.GetBoolean();
        }
        catch { }
        return null;
    }

    public static async Task<bool?> ToggleShuffleAsync()
    {
        try
        {
            using var content = new StringContent("{}", Encoding.UTF8, "application/json");
            using var resp = await _http.PostAsync("/api/v1/shuffle", content);
            await Task.Delay(120);
            return await GetShuffleStateAsync();
        }
        catch { }
        return null;
    }

    private static async Task<bool> IsYtMusicApiAliveAsync(int timeoutMs = 450)
    {
        try
        {
            using var cts = new CancellationTokenSource(timeoutMs);
            using var probe = await _http.GetAsync("/api/v1/song", cts.Token);
            return probe.IsSuccessStatusCode || probe.StatusCode == HttpStatusCode.NoContent;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsValidVideoId(string? id)
    {
        if (string.IsNullOrEmpty(id) || id.Length != 11) return false;
        foreach (char c in id)
        {
            if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-'))
                return false;
        }
        return true;
    }

    private static bool HasRunningProcess(string processName)
    {
        Process[] procs = Process.GetProcessesByName(processName);
        bool any = procs.Length > 0;
        foreach (var p in procs)
            p.Dispose();
        return any;
    }

    private static void PrepareYtMusicConfigForSong(string videoId)
    {
        if (!IsValidVideoId(videoId)) return;
        try
        {
            string cfgPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "YouTube Music", "config.json");
            if (!File.Exists(cfgPath)) return;

            var root = JsonNode.Parse(File.ReadAllText(cfgPath, Encoding.UTF8)) as JsonObject;
            if (root == null) return;

            root["url"] = $"https://music.youtube.com/watch?v={videoId}&list=RDAMVM{videoId}";
            if (root["options"] is not JsonObject options)
            {
                options = new JsonObject();
                root["options"] = options;
            }
            options["resumeOnStart"] = true;
            options["startingPage"] = "";

            string tmpPath = cfgPath + ".tmp";
            File.WriteAllText(
                tmpPath,
                root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tmpPath, cfgPath, overwrite: true);
        }
        catch { }
    }

    private static void MinimizeYtMusicWindows()
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("YouTube Music"))
            {
                if (p.MainWindowHandle != IntPtr.Zero)
                    ShowWindow(p.MainWindowHandle, 6 /* SW_MINIMIZE */);
                p.Dispose();
            }
        }
        catch { }
    }

    private static async Task<bool> LaunchOrReloadYtMusicWithSongAsync(string videoId, bool forceRestart, Action<string>? onStatus)
    {
        PrepareYtMusicConfigForSong(videoId);

        if (forceRestart)
        {
            onStatus?.Invoke("Cargando canción en YouTube Music...");
            try
            {
                foreach (var p in Process.GetProcessesByName("YouTube Music"))
                {
                    try
                    {
                        if (p.MainWindowHandle != IntPtr.Zero)
                            p.CloseMainWindow();
                    }
                    catch { }
                    p.Dispose();
                }

                var closeSw = Stopwatch.StartNew();
                while (closeSw.ElapsedMilliseconds < 800)
                {
                    if (!HasRunningProcess("YouTube Music"))
                        break;
                    await Task.Delay(100);
                }

                foreach (var p in Process.GetProcessesByName("YouTube Music"))
                {
                    try { p.Kill(entireProcessTree: true); } catch { }
                    p.Dispose();
                }

                await Task.Delay(500);
            }
            catch { }
        }

        if (!await EnsureYtMusicReadyAsync(onStatus))
            return false;

        MinimizeYtMusicWindows();

        var sw = Stopwatch.StartNew();
        string? curVid = null;
        bool? isPaused = null;
        bool sentPlayEarly = false;

        while (sw.ElapsedMilliseconds < 10000)
        {
            await Task.Delay(350);
            (curVid, isPaused) = await GetCurrentSongStateAsync();

            if (string.Equals(curVid, videoId, StringComparison.Ordinal))
            {
                if (isPaused != false)
                {
                    for (int attempt = 0; attempt < 3; attempt++)
                    {
                        using var emptyPlay = new StringContent("{}", Encoding.UTF8, "application/json");
                        using var playResp = await _http.PostAsync("/api/v1/play", emptyPlay);
                        await Task.Delay(450);
                        (_, isPaused) = await GetCurrentSongStateAsync();
                        if (isPaused == false)
                            break;
                    }
                }

                MinimizeYtMusicWindows();
                return true;
            }

            if (!sentPlayEarly && sw.ElapsedMilliseconds >= 3500 && isPaused == true)
            {
                sentPlayEarly = true;
                try
                {
                    using var emptyPlay = new StringContent("{}", Encoding.UTF8, "application/json");
                    using var playResp = await _http.PostAsync("/api/v1/play", emptyPlay);
                }
                catch { }
            }
        }

        MinimizeYtMusicWindows();
        return string.Equals(curVid, videoId, StringComparison.Ordinal);
    }

    public static async Task<bool> EnsureYtMusicReadyAsync(Action<string>? onStatus = null)
    {
        if (await IsYtMusicApiAliveAsync(600))
            return true;

        string exePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "youtube-music", "YouTube Music.exe");

        bool launchedByUs = false;
        if (File.Exists(exePath))
        {
            onStatus?.Invoke("Iniciando YouTube Music en segundo plano...");
            try
            {
                if (!HasRunningProcess("YouTube Music"))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = exePath,
                        UseShellExecute = true,
                        WindowStyle = ProcessWindowStyle.Minimized
                    });
                    launchedByUs = true;
                }
            }
            catch { }
        }

        bool minimizedOnce = false;
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 12000)
        {
            if (launchedByUs && !minimizedOnce)
            {
                try
                {
                    foreach (var p in Process.GetProcessesByName("YouTube Music"))
                    {
                        if (p.MainWindowHandle != IntPtr.Zero)
                        {
                            ShowWindow(p.MainWindowHandle, 6 /* SW_MINIMIZE */);
                            minimizedOnce = true;
                        }
                        p.Dispose();
                    }
                }
                catch { }
            }

            await Task.Delay(450);
            try
            {
                using var cts = new CancellationTokenSource(600);
                using var probe = await _http.GetAsync("/api/v1/song", cts.Token);
                if (probe.IsSuccessStatusCode || probe.StatusCode == HttpStatusCode.NoContent)
                {
                    if (launchedByUs)
                    {
                        await Task.Delay(1800);
                        try
                        {
                            foreach (var p in Process.GetProcessesByName("YouTube Music"))
                            {
                                if (p.MainWindowHandle != IntPtr.Zero)
                                    ShowWindow(p.MainWindowHandle, 6 /* SW_MINIMIZE */);
                                p.Dispose();
                            }
                        }
                        catch { }
                    }
                    return true;
                }
            }
            catch { }
        }

        return false;
    }

    // Official YouTube Music InnerTube filter parameter for "Songs" (Canciones) only — excludes Music Videos
    private const string YtmSongsOnlyParams = "EgWKAQIIAWoMEAMQBBAJEAoQBRAV";

    private static async Task<List<SearchSongItem>> SearchSongsPublicInnertubeAsync(string query)
    {
        var results = new List<SearchSongItem>();
        try
        {
            var payload = new Dictionary<string, object>
            {
                ["context"] = new
                {
                    client = new
                    {
                        clientName = "WEB_REMIX",
                        clientVersion = "1.20250101.01.00",
                        hl = "es",
                        gl = "MX"
                    }
                },
                ["query"] = query.Trim(),
                ["params"] = YtmSongsOnlyParams
            };
            string json = JsonSerializer.Serialize(payload);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var resp = await _publicHttp.PostAsync("https://music.youtube.com/youtubei/v1/search?prettyPrint=false", content);
            if (!resp.IsSuccessStatusCode) return results;

            string raw = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(raw);
            var seen = new HashSet<string>();
            ExtractSearchItemsRecursive(doc.RootElement, results, seen);
        }
        catch { }

        return results.Take(8).ToList();
    }

    // --- Structured JSON YouTube Music Search (Songs-only, matching normal YTM Songs list) ---
    public static async Task<List<SearchSongItem>> SearchSongsAsync(string query, Action<string>? onStatus = null)
    {
        var results = new List<SearchSongItem>();
        if (string.IsNullOrWhiteSpace(query)) return results;

        // Prefer Songs-only InnerTube search first so results match YouTube Music's normal Songs list (zero Videos)
        results = await SearchSongsPublicInnertubeAsync(query);
        if (results.Count > 0)
            return results.Take(8).ToList();

        if (await IsYtMusicApiAliveAsync())
        {
            try
            {
                var payload = new Dictionary<string, object>
                {
                    ["query"] = query.Trim(),
                    ["params"] = YtmSongsOnlyParams
                };
                string json = JsonSerializer.Serialize(payload);
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                using var resp = await _http.PostAsync("/api/v1/search", content);
                if (resp.IsSuccessStatusCode)
                {
                    string raw = await resp.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(raw);
                    var seen = new HashSet<string>();
                    ExtractSearchItemsRecursive(doc.RootElement, results, seen);
                }
            }
            catch { }
        }

        return results.Take(8).ToList();
    }

    private static void ExtractSearchItemsRecursive(JsonElement node, List<SearchSongItem> results, HashSet<string> seen)
    {
        if (results.Count >= 8) return;

        if (node.ValueKind == JsonValueKind.Object)
        {
            if (node.TryGetProperty("musicCardShelfRenderer", out var card))
                TryParseCardShelf(card, results, seen);

            if (node.TryGetProperty("musicResponsiveListItemRenderer", out var item))
                TryParseResponsiveListItem(item, results, seen);

            foreach (var prop in node.EnumerateObject())
            {
                if (results.Count >= 8) return;
                if (prop.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                    ExtractSearchItemsRecursive(prop.Value, results, seen);
            }
        }
        else if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var elem in node.EnumerateArray())
            {
                if (results.Count >= 8) return;
                ExtractSearchItemsRecursive(elem, results, seen);
            }
        }
    }

    private static void TryParseCardShelf(JsonElement card, List<SearchSongItem> results, HashSet<string> seen)
    {
        string title = ExtractRunsText(card, "title");
        if (string.IsNullOrWhiteSpace(title)) return;

        string subtitle = ExtractRunsText(card, "subtitle");
        string? thumb = FindBestThumbnailUrl(card);
        bool isArtist = subtitle.Contains("Artista", StringComparison.OrdinalIgnoreCase)
                     || subtitle.Contains("Artist", StringComparison.OrdinalIgnoreCase);

        string? videoId = FindFirstPropertyString(card, "videoId");
        if (!string.IsNullOrWhiteSpace(videoId) && videoId.Length == 11)
        {
            if (!seen.Add(videoId)) return;
            results.Add(new SearchSongItem(
                videoId,
                title,
                string.IsNullOrWhiteSpace(subtitle) ? "Mejor resultado" : subtitle,
                thumb,
                isArtist ? "Artista" : "Top"));
            return;
        }

        if (isArtist && seen.Add("artist:" + title.Trim().ToLowerInvariant()))
        {
            results.Add(new SearchSongItem(
                string.Empty,
                title,
                string.IsNullOrWhiteSpace(subtitle) ? "Artista" : subtitle,
                thumb,
                "Artista"));
        }
    }

    private static void TryParseResponsiveListItem(JsonElement item, List<SearchSongItem> results, HashSet<string> seen)
    {
        string? videoId = FindFirstPropertyString(item, "videoId");
        if (string.IsNullOrWhiteSpace(videoId) || videoId.Length != 11 || !seen.Add(videoId)) return;

        string? thumb = FindBestThumbnailUrl(item);
        string title = "";
        string subtitle = "";

        if (item.TryGetProperty("flexColumns", out var cols) && cols.ValueKind == JsonValueKind.Array)
        {
            int idx = 0;
            foreach (var col in cols.EnumerateArray())
            {
                if (col.TryGetProperty("musicResponsiveListItemFlexColumnRenderer", out var rend))
                {
                    string txt = ExtractRunsText(rend, "text");
                    if (idx == 0) title = txt;
                    else if (idx == 1) subtitle = txt;
                }
                idx++;
            }
        }

        if (string.IsNullOrWhiteSpace(title)) return;
        // Strictly filter out Music Videos / Podcasts so only Songs appear
        if (subtitle.Contains("Vídeo", StringComparison.OrdinalIgnoreCase) ||
            subtitle.Contains("Video", StringComparison.OrdinalIgnoreCase) ||
            subtitle.Contains("visualizaciones", StringComparison.OrdinalIgnoreCase) ||
            subtitle.Contains("views", StringComparison.OrdinalIgnoreCase))
            return;

        results.Add(new SearchSongItem(videoId, title, string.IsNullOrWhiteSpace(subtitle) ? "YouTube Music" : subtitle, thumb, "Canción"));
    }

    private static string ExtractRunsText(JsonElement parent, string propName)
    {
        if (!parent.TryGetProperty(propName, out var obj) || obj.ValueKind != JsonValueKind.Object) return "";
        if (!obj.TryGetProperty("runs", out var runs) || runs.ValueKind != JsonValueKind.Array) return "";
        var sb = new StringBuilder();
        foreach (var r in runs.EnumerateArray())
        {
            if (r.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String)
                sb.Append(t.GetString());
        }
        return sb.ToString().Trim();
    }

    private static string? FindFirstPropertyString(JsonElement node, string propertyName)
    {
        if (node.ValueKind == JsonValueKind.Object)
        {
            if (node.TryGetProperty(propertyName, out var found) && found.ValueKind == JsonValueKind.String)
                return found.GetString();

            foreach (var prop in node.EnumerateObject())
            {
                if (prop.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                {
                    var res = FindFirstPropertyString(prop.Value, propertyName);
                    if (res != null) return res;
                }
            }
        }
        else if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var elem in node.EnumerateArray())
            {
                var res = FindFirstPropertyString(elem, propertyName);
                if (res != null) return res;
            }
        }
        return null;
    }

    private static string? FindBestThumbnailUrl(JsonElement node)
    {
        string? best = null;
        if (node.ValueKind == JsonValueKind.Object)
        {
            if (node.TryGetProperty("thumbnails", out var thumbs) && thumbs.ValueKind == JsonValueKind.Array)
            {
                foreach (var t in thumbs.EnumerateArray())
                {
                    if (t.TryGetProperty("url", out var u) && u.ValueKind == JsonValueKind.String)
                        best = u.GetString();
                }
                if (!string.IsNullOrWhiteSpace(best)) return best;
            }

            foreach (var prop in node.EnumerateObject())
            {
                if (prop.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                {
                    var res = FindBestThumbnailUrl(prop.Value);
                    if (!string.IsNullOrWhiteSpace(res)) return res;
                }
            }
        }
        else if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var elem in node.EnumerateArray())
            {
                var res = FindBestThumbnailUrl(elem);
                if (!string.IsNullOrWhiteSpace(res)) return res;
            }
        }
        return best;
    }

    private static string? TryGetDirectVideoId(JsonElement renderer) =>
        renderer.ValueKind == JsonValueKind.Object &&
        renderer.TryGetProperty("videoId", out var v) &&
        v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;

    private static List<(int Index, string VideoId, bool Selected, HashSet<string> AllVideoIds)> ParseQueueItems(string raw)
    {
        var list = new List<(int, string, bool, HashSet<string>)>();
        if (string.IsNullOrWhiteSpace(raw)) return list;

        using var doc = JsonDocument.Parse(raw);
        if (!doc.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            return list;

        int idx = 0;
        foreach (var elem in items.EnumerateArray())
        {
            if (elem.ValueKind == JsonValueKind.Object)
            {
                if (elem.TryGetProperty("playlistPanelVideoRenderer", out var direct))
                {
                    string? vid = TryGetDirectVideoId(direct);
                    bool sel = direct.TryGetProperty("selected", out var selProp) && selProp.ValueKind == JsonValueKind.True;
                    if (!string.IsNullOrWhiteSpace(vid))
                        list.Add((idx, vid, sel, new HashSet<string>(StringComparer.Ordinal) { vid }));
                }
                else if (elem.TryGetProperty("playlistPanelVideoWrapperRenderer", out var wrapper))
                {
                    var allIds = new HashSet<string>(StringComparer.Ordinal);
                    string? primaryVid = null;
                    bool sel = false;

                    if (wrapper.TryGetProperty("primaryRenderer", out var primary) &&
                        primary.TryGetProperty("playlistPanelVideoRenderer", out var wrapped))
                    {
                        primaryVid = TryGetDirectVideoId(wrapped);
                        sel = wrapped.TryGetProperty("selected", out var selProp) && selProp.ValueKind == JsonValueKind.True;
                        if (!string.IsNullOrWhiteSpace(primaryVid))
                            allIds.Add(primaryVid);
                    }

                    if (wrapper.TryGetProperty("counterpart", out var counterparts) && counterparts.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var cp in counterparts.EnumerateArray())
                        {
                            if (cp.ValueKind == JsonValueKind.Object &&
                                cp.TryGetProperty("counterpartRenderer", out var cr) &&
                                cr.TryGetProperty("playlistPanelVideoRenderer", out var cpRend))
                            {
                                string? cpVid = TryGetDirectVideoId(cpRend);
                                if (!string.IsNullOrWhiteSpace(cpVid))
                                    allIds.Add(cpVid);
                            }
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(primaryVid))
                        list.Add((idx, primaryVid, sel, allIds));
                    else if (allIds.Count > 0)
                        list.Add((idx, allIds.First(), sel, allIds));
                }
            }

            idx++;
        }

        return list;
    }

    private static async Task<List<(int Index, string VideoId, bool Selected, HashSet<string> AllVideoIds)>> GetQueueItemsAsync()
    {
        try
        {
            using var resp = await _http.GetAsync("/api/v1/queue");
            if (!resp.IsSuccessStatusCode || resp.StatusCode == HttpStatusCode.NoContent)
                return [];

            string raw = await resp.Content.ReadAsStringAsync();
            return ParseQueueItems(raw);
        }
        catch
        {
            return [];
        }
    }

    public static async Task<List<QueueTrackItem>> GetDetailedQueueItemsAsync()
    {
        var list = new List<QueueTrackItem>();
        try
        {
            using var resp = await _http.GetAsync("/api/v1/queue");
            if (!resp.IsSuccessStatusCode || resp.StatusCode == HttpStatusCode.NoContent)
                return list;

            string raw = await resp.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(raw)) return list;

            using var doc = JsonDocument.Parse(raw);
            if (!doc.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
                return list;

            int idx = 0;
            foreach (var elem in items.EnumerateArray())
            {
                if (elem.ValueKind == JsonValueKind.Object)
                {
                    JsonElement? rend = null;
                    if (elem.TryGetProperty("playlistPanelVideoRenderer", out var direct))
                        rend = direct;
                    else if (elem.TryGetProperty("playlistPanelVideoWrapperRenderer", out var wrapper) &&
                             wrapper.TryGetProperty("primaryRenderer", out var primary) &&
                             primary.TryGetProperty("playlistPanelVideoRenderer", out var wrapped))
                        rend = wrapped;

                    if (rend.HasValue)
                    {
                        var r = rend.Value;
                        string title = ExtractRunsText(r, "title");
                        if (!string.IsNullOrWhiteSpace(title))
                        {
                            string artist = ExtractRunsText(r, "longBylineText");
                            if (string.IsNullOrWhiteSpace(artist))
                                artist = ExtractRunsText(r, "shortBylineText");
                            string duration = ExtractRunsText(r, "lengthText");
                            string? thumb = FindBestThumbnailUrl(r);
                            string vid = TryGetDirectVideoId(r) ?? string.Empty;
                            bool sel = r.TryGetProperty("selected", out var sp) && sp.ValueKind == JsonValueKind.True;
                            list.Add(new QueueTrackItem(idx, vid, title, artist, duration, thumb, sel));
                        }
                    }
                }
                idx++;
            }
        }
        catch { }

        return list;
    }

    public static async Task<bool> JumpToQueueIndexAsync(int index)
    {
        if (index < 0) return false;
        try
        {
            string body = JsonSerializer.Serialize(new { index });
            using var patchReq = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/queue")
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            using var resp = await _http.SendAsync(patchReq);
            if (!resp.IsSuccessStatusCode) return false;

            await Task.Delay(140);
            var (_, isPaused) = await GetCurrentSongStateAsync();
            if (isPaused != false)
            {
                using var playBody = new StringContent("{}", Encoding.UTF8, "application/json");
                using var playResp = await _http.PostAsync("/api/v1/play", playBody);
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static async Task<bool> RemoveFromQueueIndexAsync(int index)
    {
        if (index < 0) return false;
        try
        {
            using var resp = await _http.DeleteAsync($"/api/v1/queue/{index}");
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<(bool Alive, string? VideoId, bool? IsPaused)> TryGetCurrentSongStateAsync(int timeoutMs = 1200)
    {
        try
        {
            using var cts = new CancellationTokenSource(timeoutMs);
            using var resp = await _http.GetAsync("/api/v1/song", cts.Token);
            if (!resp.IsSuccessStatusCode && resp.StatusCode != HttpStatusCode.NoContent)
                return (false, null, null);
            if (resp.StatusCode == HttpStatusCode.NoContent)
                return (true, null, null);

            string raw = await resp.Content.ReadAsStringAsync(cts.Token);
            if (string.IsNullOrWhiteSpace(raw)) return (true, null, null);

            using var doc = JsonDocument.Parse(raw);
            string? vid = doc.RootElement.TryGetProperty("videoId", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            bool? paused = doc.RootElement.TryGetProperty("isPaused", out var p) && (p.ValueKind == JsonValueKind.True || p.ValueKind == JsonValueKind.False) ? p.GetBoolean() : null;
            return (true, vid, paused);
        }
        catch
        {
            return (false, null, null);
        }
    }

    private static async Task<(string? VideoId, bool? IsPaused)> GetCurrentSongStateAsync()
    {
        var (_, vid, paused) = await TryGetCurrentSongStateAsync(2500);
        return (vid, paused);
    }

    private static async Task<(string? VideoId, string Title, string Artist, bool? IsPaused, double ElapsedSec, double DurationSec)> GetDetailedSongStateAsync()
    {
        try
        {
            using var resp = await _http.GetAsync("/api/v1/song");
            if (!resp.IsSuccessStatusCode || resp.StatusCode == HttpStatusCode.NoContent)
                return (null, "", "", null, 0, 0);

            string raw = await resp.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(raw))
                return (null, "", "", null, 0, 0);

            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            string? vid = root.TryGetProperty("videoId", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            string title = root.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? (t.GetString() ?? "") : "";
            string artist = root.TryGetProperty("artist", out var a) && a.ValueKind == JsonValueKind.String ? (a.GetString() ?? "") : "";
            bool? paused = root.TryGetProperty("isPaused", out var p) && (p.ValueKind == JsonValueKind.True || p.ValueKind == JsonValueKind.False) ? p.GetBoolean() : null;
            double elapsed = root.TryGetProperty("elapsedSeconds", out var e) && e.TryGetDouble(out double ev) ? ev : 0;
            double duration = root.TryGetProperty("songDuration", out var d) && d.TryGetDouble(out double dv) ? dv : 0;
            return (vid, title, artist, paused, elapsed, duration);
        }
        catch
        {
            return (null, "", "", null, 0, 0);
        }
    }

    public static async Task CheckAndContinueYtMusicAutoplayAsync()
    {
        if ((DateTime.UtcNow - _lastAutoplayTriggerUtc).TotalSeconds < 15)
            return;
        if (Interlocked.CompareExchange(ref _autoplayInProgress, 1, 0) != 0)
            return;

        try
        {
            var (vid, title, artist, isPaused, elapsed, duration) = await GetDetailedSongStateAsync();
            if (isPaused != true || duration < 15 || elapsed < duration - 2 || string.IsNullOrWhiteSpace(vid))
                return;

            string? repeatMode = await GetRepeatModeAsync();
            if (string.Equals(repeatMode, "ONE", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(repeatMode, "ALL", StringComparison.OrdinalIgnoreCase))
                return;

            _lastAutoplayTriggerUtc = DateTime.UtcNow;

            var items = await GetQueueItemsAsync();
            int curIdx = items.FindIndex(x => x.Selected);
            if (curIdx < 0)
                curIdx = items.FindLastIndex(x => string.Equals(x.VideoId, vid, StringComparison.Ordinal));

            if (curIdx >= 0 && curIdx < items.Count - 1)
            {
                string patchBody = JsonSerializer.Serialize(new { index = curIdx + 1 });
                using var patchReq = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/queue")
                {
                    Content = new StringContent(patchBody, Encoding.UTF8, "application/json")
                };
                using var patchResp = await _http.SendAsync(patchReq);
                await Task.Delay(300);
                using var playContent = new StringContent("{}", Encoding.UTF8, "application/json");
                using var playResp = await _http.PostAsync("/api/v1/play", playContent);
                return;
            }

            // Reached end of finite manual queue: queue & play a related track via artist/title search
            string seedQuery = !string.IsNullOrWhiteSpace(artist) ? artist : title;
            if (string.IsNullOrWhiteSpace(seedQuery)) return;

            var existingIds = items.Select(x => x.VideoId).Where(x => !string.IsNullOrWhiteSpace(x)).ToHashSet(StringComparer.Ordinal);
            existingIds.Add(vid);

            var candidates = await SearchSongsAsync(seedQuery);
            string? nextVid = candidates.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c.VideoId) && c.VideoId.Length == 11 && !existingIds.Contains(c.VideoId))?.VideoId
                           ?? candidates.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c.VideoId) && c.VideoId.Length == 11 && !string.Equals(c.VideoId, vid, StringComparison.Ordinal))?.VideoId;

            if (!string.IsNullOrWhiteSpace(nextVid))
                await PlaySongImmediatelyAsync(nextVid);
        }
        catch { }
        finally
        {
            Interlocked.Exchange(ref _autoplayInProgress, 0);
        }
    }

    public static async Task<bool> AddSongToQueueOnlyAsync(string videoId)
    {
        if (string.IsNullOrWhiteSpace(videoId)) return false;

        if (!await IsYtMusicApiAliveAsync())
            return await LaunchOrReloadYtMusicWithSongAsync(videoId, forceRestart: false, null);

        try
        {
            async Task<bool> PostQueueAsync(string insertPos)
            {
                string body = JsonSerializer.Serialize(new { videoId, insertPosition = insertPos });
                using var content = new StringContent(body, Encoding.UTF8, "application/json");
                using var qResp = await _http.PostAsync("/api/v1/queue", content);
                return qResp.IsSuccessStatusCode;
            }

            var prevItems = await GetQueueItemsAsync();
            if (prevItems.Count == 0)
            {
                if (await PostQueueAsync("INSERT_AT_END"))
                {
                    await Task.Delay(350);
                    var afterItems = await GetQueueItemsAsync();
                    if (afterItems.Count > 0)
                        return true;
                }
                return await LaunchOrReloadYtMusicWithSongAsync(videoId, forceRestart: true, null);
            }

            if (await PostQueueAsync("INSERT_AT_END"))
                return true;
            return await PostQueueAsync("INSERT_AFTER_CURRENT_VIDEO");
        }
        catch
        {
            return false;
        }
    }

    public static async Task<bool> PlaySongImmediatelyAsync(string videoId, Action<string>? onStatus = null)
    {
        if (string.IsNullOrWhiteSpace(videoId)) return false;

        var (alive, initialVid, initialPaused) = await TryGetCurrentSongStateAsync(1200);
        if (!alive)
        {
            bool launched = await LaunchOrReloadYtMusicWithSongAsync(videoId, forceRestart: false, onStatus);
            if (launched) return true;

            // Graceful fallback when Pear/YTM Desktop local API isn't active (or user runs YTM PWA/browser):
            // open the exact track URL directly so playback always succeeds.
            return TryOpenUrl($"https://music.youtube.com/watch?v={Uri.EscapeDataString(videoId)}");
        }

        try
        {
            async Task<bool> PostQueueAsync(string insertPos)
            {
                string body = JsonSerializer.Serialize(new { videoId, insertPosition = insertPos });
                using var content = new StringContent(body, Encoding.UTF8, "application/json");
                using var qResp = await _http.PostAsync("/api/v1/queue", content);
                return qResp.IsSuccessStatusCode;
            }

            async Task SendQueuePatchAsync(int idx)
            {
                string patchBody = JsonSerializer.Serialize(new { index = idx });
                using var patchReq = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/queue")
                {
                    Content = new StringContent(patchBody, Encoding.UTF8, "application/json")
                };
                using var patchResp = await _http.SendAsync(patchReq);
            }

            async Task<int> PollForSongQueueIndexAsync(int prevCount, int prevLastQueueIdx, bool insertedAtEnd, int maxAttempts = 8)
            {
                for (int attempt = 0; attempt < maxAttempts; attempt++)
                {
                    await Task.Delay(70);
                    var items = await GetQueueItemsAsync();
                    if (items.Count == 0) continue;

                    int lastPos = items.FindLastIndex(x => x.AllVideoIds.Contains(videoId));
                    if (lastPos >= 0)
                    {
                        int qIdx = items[lastPos].Index;
                        if (prevLastQueueIdx < 0 || items.Count > prevCount || qIdx != prevLastQueueIdx)
                            return qIdx;
                    }

                    // Immediate count-growth shortcut even if YTM canonicalized the videoId
                    if (items.Count > prevCount)
                    {
                        if (insertedAtEnd)
                            return items[^1].Index;

                        int selPos = items.FindIndex(x => x.Selected);
                        if (selPos >= 0 && selPos + 1 < items.Count)
                            return items[selPos + 1].Index;
                    }
                }
                return -1;
            }

            var prevItems = await GetQueueItemsAsync();
            int curSelPos = prevItems.FindIndex(x => x.Selected);
            int curSelQueueIdx = curSelPos >= 0 ? prevItems[curSelPos].Index : -1;
            int existingPos = prevItems.FindLastIndex(x => x.AllVideoIds.Contains(videoId));
            int existingQueueIdx = existingPos >= 0 ? prevItems[existingPos].Index : -1;
            int targetQueueIdx = -1;

            if (prevItems.Count == 0)
            {
                if (await PostQueueAsync("INSERT_AT_END"))
                    targetQueueIdx = await PollForSongQueueIndexAsync(0, -1, insertedAtEnd: true, maxAttempts: 8);

                if (targetQueueIdx < 0)
                    return await LaunchOrReloadYtMusicWithSongAsync(videoId, forceRestart: true, onStatus);
            }
            else if (existingPos >= 0)
            {
                if (existingPos == curSelPos)
                {
                    targetQueueIdx = existingQueueIdx;
                }
                else if (curSelQueueIdx >= 0 && existingQueueIdx < curSelQueueIdx)
                {
                    // Played earlier: move down to bottom of played history right above Autoplay
                    string moveBody = JsonSerializer.Serialize(new { toIndex = curSelQueueIdx });
                    using var moveReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/queue/{existingQueueIdx}")
                    {
                        Content = new StringContent(moveBody, Encoding.UTF8, "application/json")
                    };
                    using var moveResp = await _http.SendAsync(moveReq);
                    await Task.Delay(120);

                    var movedItems = await GetQueueItemsAsync();
                    if (curSelPos >= 0 && curSelPos < movedItems.Count && movedItems[curSelPos].AllVideoIds.Contains(videoId))
                    {
                        targetQueueIdx = movedItems[curSelPos].Index;
                    }
                    else
                    {
                        int movedPos = movedItems.FindLastIndex(x => x.AllVideoIds.Contains(videoId));
                        if (movedPos >= 0 && movedItems[movedPos].Index >= curSelQueueIdx)
                        {
                            targetQueueIdx = movedItems[movedPos].Index;
                        }
                        else
                        {
                            using var delResp = await _http.DeleteAsync($"/api/v1/queue/{existingQueueIdx}");
                            await Task.Delay(90);
                            prevItems = await GetQueueItemsAsync();
                            int refreshedPos = prevItems.FindLastIndex(x => x.AllVideoIds.Contains(videoId));
                            existingQueueIdx = refreshedPos >= 0 ? prevItems[refreshedPos].Index : -1;
                        }
                    }
                }
                else
                {
                    // Upcoming in queue: jump directly without waiting for re-insertion
                    targetQueueIdx = existingQueueIdx;
                }
            }

            if (targetQueueIdx < 0)
            {
                int prevCount = prevItems.Count;
                int prevLastQueueIdx = existingQueueIdx;

                // INSERT_AFTER_CURRENT_VIDEO works reliably & instantly on RDAMVM Radio queues
                if (await PostQueueAsync("INSERT_AFTER_CURRENT_VIDEO"))
                    targetQueueIdx = await PollForSongQueueIndexAsync(prevCount, prevLastQueueIdx, insertedAtEnd: false, maxAttempts: 8);

                if (targetQueueIdx < 0 && await PostQueueAsync("INSERT_AT_END"))
                    targetQueueIdx = await PollForSongQueueIndexAsync(prevCount, prevLastQueueIdx, insertedAtEnd: true, maxAttempts: 8);

                if (targetQueueIdx < 0)
                {
                    var fallbackQueue = await GetQueueItemsAsync();
                    int fallbackPos = fallbackQueue.FindLastIndex(x => x.AllVideoIds.Contains(videoId));
                    if (fallbackPos >= 0)
                        targetQueueIdx = fallbackQueue[fallbackPos].Index;
                }
            }

            string? curVid = null;
            bool? isPaused = null;
            bool switched = false;

            if (targetQueueIdx >= 0)
            {
                await SendQueuePatchAsync(targetQueueIdx);

                if (initialPaused != false)
                {
                    await Task.Delay(80);
                    using var earlyPlay = new StringContent("{}", Encoding.UTF8, "application/json");
                    using var earlyResp = await _http.PostAsync("/api/v1/play", earlyPlay);
                }

                var playSw = Stopwatch.StartNew();
                bool repatched = false;
                while (playSw.ElapsedMilliseconds < 1200)
                {
                    await Task.Delay(80);
                    (curVid, isPaused) = await GetCurrentSongStateAsync();
                    if (string.Equals(curVid, videoId, StringComparison.Ordinal) ||
                        (!string.IsNullOrWhiteSpace(curVid) && !string.Equals(curVid, initialVid, StringComparison.Ordinal)))
                    {
                        switched = true;
                        break;
                    }

                    if (!repatched && playSw.ElapsedMilliseconds >= 600)
                    {
                        repatched = true;
                        var curQueue = await GetQueueItemsAsync();
                        int retryPos = curQueue.FindLastIndex(x => x.AllVideoIds.Contains(videoId));
                        if (retryPos >= 0)
                            await SendQueuePatchAsync(curQueue[retryPos].Index);
                    }
                }

                if (switched || prevItems.Count > 0)
                {
                    if (isPaused != false)
                    {
                        using var emptyPlay = new StringContent("{}", Encoding.UTF8, "application/json");
                        using var playResp = await _http.PostAsync("/api/v1/play", emptyPlay);
                    }

                    return true;
                }
            }

            if (prevItems.Count == 0)
            {
                bool reloaded = await LaunchOrReloadYtMusicWithSongAsync(videoId, forceRestart: true, onStatus);
                if (reloaded) return true;
            }

            // Fallback: open exact track URL directly so playback never dead-ends
            return TryOpenUrl($"https://music.youtube.com/watch?v={Uri.EscapeDataString(videoId)}");
        }
        catch
        {
            return TryOpenUrl($"https://music.youtube.com/watch?v={Uri.EscapeDataString(videoId)}");
        }
    }

    private static bool TryOpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static async Task<List<SearchSongItem>> SearchCatalogSongsAsync(string query)
    {
        var results = new List<SearchSongItem>();
        if (string.IsNullOrWhiteSpace(query)) return results;

        try
        {
            string url = $"https://itunes.apple.com/search?term={Uri.EscapeDataString(query.Trim())}&media=music&entity=song&limit=6";
            string raw = await _publicHttp.GetStringAsync(url);
            using var doc = JsonDocument.Parse(raw);
            if (!doc.RootElement.TryGetProperty("results", out var arr) || arr.ValueKind != JsonValueKind.Array)
                return results;

            foreach (var item in arr.EnumerateArray())
            {
                string title = item.TryGetProperty("trackName", out var t) ? (t.GetString() ?? "") : "";
                string artist = item.TryGetProperty("artistName", out var a) ? (a.GetString() ?? "") : "";
                string album = item.TryGetProperty("collectionName", out var c) ? (c.GetString() ?? "") : "";
                string? art = item.TryGetProperty("artworkUrl100", out var w) ? w.GetString()?.Replace("100x100bb", "120x120bb") : null;
                string? trackUrl = item.TryGetProperty("trackViewUrl", out var u) ? u.GetString() : null;
                if (string.IsNullOrWhiteSpace(title)) continue;

                string sub = string.IsNullOrWhiteSpace(album) ? artist : $"{artist} • {album}";
                results.Add(new SearchSongItem(string.Empty, title, sub, art, "Canción", trackUrl));
            }
        }
        catch { }

        return results;
    }

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
    private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
    private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    private static IntPtr GetWindowLongPtrSafe(IntPtr hWnd, int nIndex) =>
        IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : new IntPtr(GetWindowLong32(hWnd, nIndex));

    private static IntPtr SetWindowLongPtrSafe(IntPtr hWnd, int nIndex, IntPtr dwNewLong) =>
        IntPtr.Size == 8 ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong) : new IntPtr(SetWindowLong32(hWnd, nIndex, dwNewLong.ToInt32()));

    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_KEYUP = 0x0101;
    private const int VK_RETURN = 0x0D;
    private const int SW_HIDE = 0;
    private const int SW_SHOWNOACTIVATE = 4;
    private const int SW_SHOWMINNOACTIVE = 7;
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TRANSPARENT = 0x00000020L;
    private const long WS_EX_LAYERED = 0x00080000L;
    private const long WS_EX_NOACTIVATE = 0x08000000L;
    private const uint LWA_ALPHA = 0x00000002;
    private static readonly IntPtr HWND_BOTTOM = new(1);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;

    /// <summary>
    /// Keeps an external app window 100% invisible (alpha=0, click-through, bottom Z-order)
    /// while Chromium/WebView renders its UIA tree in the background, and restores its
    /// original state cleanly on Dispose — ZERO foreground popups, ZERO terminal-like flashing.
    /// </summary>
    private sealed class StealthWindowScope : IDisposable
    {
        private readonly IntPtr _hwnd;
        private readonly bool _cloaked;
        private readonly bool _wasVisible;
        private readonly IntPtr _origExStyle;

        public StealthWindowScope(IntPtr hwnd, bool wasAlreadyForeground, bool launchedFresh)
        {
            _hwnd = hwnd;
            if (hwnd == IntPtr.Zero) return;

            _wasVisible = IsWindowVisible(hwnd);
            bool isMin = IsIconic(hwnd);

            // If user already has the window open (foreground OR sitting quietly behind other windows),
            // do NOT touch its visibility or Z-order at all — UIA works directly in place.
            if (!launchedFresh && _wasVisible && !isMin)
                return;

            // Otherwise (minimized, hidden in tray, or freshly launched):
            // make it 100% invisible + click-through + bottom Z-order BEFORE waking its UIA tree.
            _origExStyle = GetWindowLongPtrSafe(hwnd, GWL_EXSTYLE);
            long stealthStyle = _origExStyle.ToInt64() | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE;
            SetWindowLongPtrSafe(hwnd, GWL_EXSTYLE, new IntPtr(stealthStyle));
            SetLayeredWindowAttributes(hwnd, 0, 0, LWA_ALPHA);
            SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            ShowWindow(hwnd, SW_SHOWNOACTIVATE);
            SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            _cloaked = true;
        }

        public void Dispose()
        {
            if (!_cloaked || _hwnd == IntPtr.Zero) return;
            try
            {
                if (!_wasVisible)
                    ShowWindow(_hwnd, SW_HIDE);
                else
                    ShowWindow(_hwnd, SW_SHOWMINNOACTIVE);

                SetLayeredWindowAttributes(_hwnd, 0, 255, LWA_ALPHA);
                SetWindowLongPtrSafe(_hwnd, GWL_EXSTYLE, _origExStyle);
            }
            catch { }
        }
    }

    private static string NormalizeSearchToken(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        // Strip parenthetical suffixes like "(Remastered)" / "(Live)" and diacritics for reliable UIA label matching
        string trimmed = text.Split('(')[0].Split('[')[0].Trim();
        string formD = trimmed.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        foreach (char ch in formD)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark)
                sb.Append(char.ToLowerInvariant(ch));
        }
        return sb.ToString().Normalize(NormalizationForm.FormC).Trim();
    }

    private static IntPtr FindMainWindowHandle(string processName)
    {
        IntPtr hwnd = IntPtr.Zero;
        var pids = new HashSet<uint>();
        try
        {
            var procs = Process.GetProcessesByName(processName);
            foreach (var p in procs)
            {
                pids.Add((uint)p.Id);
                if (hwnd == IntPtr.Zero && p.MainWindowHandle != IntPtr.Zero)
                    hwnd = p.MainWindowHandle;
                p.Dispose();
            }
        }
        catch { }

        if (hwnd != IntPtr.Zero || pids.Count == 0)
            return hwnd;

        // Fallback for apps minimized to system tray (MainWindowHandle == 0 while Chrome_WidgetWin_1 still exists)
        IntPtr fallback = IntPtr.Zero;
        try
        {
            EnumWindows((h, _) =>
            {
                GetWindowThreadProcessId(h, out uint wndPid);
                if (!pids.Contains(wndPid)) return true;

                var cls = new StringBuilder(64);
                GetClassName(h, cls, cls.Capacity);
                string clsStr = cls.ToString();
                if (clsStr.Equals("Chrome_WidgetWin_1", StringComparison.OrdinalIgnoreCase) ||
                    GetWindowTextLength(h) > 0)
                {
                    if (IsWindowVisible(h) || IsIconic(h))
                    {
                        hwnd = h;
                        return false;
                    }
                    if (fallback == IntPtr.Zero && clsStr.Equals("Chrome_WidgetWin_1", StringComparison.OrdinalIgnoreCase))
                        fallback = h;
                }
                return true;
            }, IntPtr.Zero);
        }
        catch { }

        return hwnd != IntPtr.Zero ? hwnd : fallback;
    }

    private static async Task<IntPtr> LaunchProcessCloakedAsync(string processName, Action startAction, int maxWaitMs = 8000)
    {
        startAction();
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < maxWaitMs)
        {
            IntPtr hwnd = FindMainWindowHandle(processName);
            if (hwnd != IntPtr.Zero)
            {
                // Immediately cloak before first paint so user sees ZERO flash
                try
                {
                    IntPtr orig = GetWindowLongPtrSafe(hwnd, GWL_EXSTYLE);
                    SetWindowLongPtrSafe(hwnd, GWL_EXSTYLE, new IntPtr(orig.ToInt64() | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE));
                    SetLayeredWindowAttributes(hwnd, 0, 0, LWA_ALPHA);
                    SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                }
                catch { }
                return hwnd;
            }
            await Task.Delay(35);
        }
        return IntPtr.Zero;
    }

    private static bool TryInvokeElement(AutomationElement? el)
    {
        if (el == null) return false;
        try
        {
            if (el.TryGetCurrentPattern(InvokePattern.Pattern, out var invObj) && invObj is InvokePattern inv)
            {
                inv.Invoke();
                return true;
            }
            if (el.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var selObj) && selObj is SelectionItemPattern sel)
            {
                sel.Select();
                return true;
            }
            if (el.TryGetCurrentPattern(TogglePattern.Pattern, out var togObj) && togObj is TogglePattern tog)
            {
                tog.Toggle();
                return true;
            }
        }
        catch { }
        return false;
    }

    private static async Task<bool> TrySetSpotifySearchQueryViaUiaAsync(IntPtr hwnd, string fullQuery, int maxWaitMs = 2800)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < maxWaitMs)
        {
            try
            {
                var root = AutomationElement.FromHandle(hwnd);
                if (root != null)
                {
                    var winRect = root.Current.BoundingRectangle;
                    if (!winRect.IsEmpty && winRect.Height >= 200)
                    {
                        var edits = root.FindAll(TreeScope.Descendants,
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
                        if (edits != null && edits.Count > 0)
                        {
                            AutomationElement? topSearchBox = null;
                            double bestTop = double.MaxValue;
                            for (int i = 0; i < edits.Count; i++)
                            {
                                var ed = edits[i];
                                System.Windows.Rect rect;
                                try { rect = ed.Current.BoundingRectangle; }
                                catch { continue; }

                                if (rect.IsEmpty || rect.Width < 80) continue;
                                if (rect.Top < winRect.Top + 120 && rect.Top < bestTop)
                                {
                                    bestTop = rect.Top;
                                    topSearchBox = ed;
                                }
                            }

                            if (topSearchBox != null &&
                                topSearchBox.TryGetCurrentPattern(ValuePattern.Pattern, out var vpObj) &&
                                vpObj is ValuePattern vp)
                            {
                                vp.SetValue(fullQuery);
                                PostMessage(hwnd, WM_KEYDOWN, (IntPtr)VK_RETURN, IntPtr.Zero);
                                PostMessage(hwnd, WM_KEYUP, (IntPtr)VK_RETURN, IntPtr.Zero);
                                return true;
                            }
                        }
                    }
                }
            }
            catch { }

            await Task.Delay(220);
        }
        return false;
    }

    private static async Task<bool> TrySelectSongsFilterTabInSpotifyAsync(IntPtr hwnd, int maxWaitMs = 2200)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < maxWaitMs)
        {
            try
            {
                var root = AutomationElement.FromHandle(hwnd);
                if (root != null)
                {
                    var winRect = root.Current.BoundingRectangle;
                    if (!winRect.IsEmpty)
                    {
                        double minLeft = winRect.Width >= 850 ? winRect.Left + Math.Max(250, winRect.Width * 0.22) : winRect.Left + 40;
                        double maxTop = winRect.Top + 210;

                        var cond = new OrCondition(
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.RadioButton),
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem),
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Hyperlink));

                        var chips = root.FindAll(TreeScope.Descendants, cond);
                        if (chips != null)
                        {
                            for (int i = 0; i < chips.Count; i++)
                            {
                                var chip = chips[i];
                                string name;
                                System.Windows.Rect rect;
                                try
                                {
                                    name = (chip.Current.Name ?? string.Empty).Trim();
                                    rect = chip.Current.BoundingRectangle;
                                }
                                catch { continue; }

                                if (rect.IsEmpty || rect.Left < minLeft || rect.Top > maxTop) continue;
                                if (name.Equals("Canciones", StringComparison.OrdinalIgnoreCase) ||
                                    name.Equals("Songs", StringComparison.OrdinalIgnoreCase))
                                {
                                    if (TryInvokeElement(chip))
                                        return true;
                                }
                            }
                        }
                    }
                }
            }
            catch { }

            await Task.Delay(250);
        }
        return false;
    }

    private static async Task<bool> TryInvokePlayButtonInWindowAsync(
        string processName,
        string? expectedTitle,
        string? expectedArtist = null,
        int maxWaitMs = 5500)
    {
        bool isSpotify = processName.Equals("Spotify", StringComparison.OrdinalIgnoreCase);
        string normTitle = NormalizeSearchToken(expectedTitle);
        string normArtist = NormalizeSearchToken(expectedArtist);
        var titleWords = normTitle.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length >= 2).ToArray();
        var artistWords = normArtist.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length >= 3).ToArray();
        var sw = Stopwatch.StartNew();

        while (sw.ElapsedMilliseconds < maxWaitMs)
        {
            await Task.Delay(350);

            IntPtr hwnd = FindMainWindowHandle(processName);
            if (hwnd == IntPtr.Zero) continue;

            try
            {
                var root = AutomationElement.FromHandle(hwnd);
                if (root == null) continue;

                var winRect = root.Current.BoundingRectangle;
                if (winRect.IsEmpty || winRect.Height < 200) continue;

                // Spotify has a left library sidebar and right Now-Playing panel;
                // Amazon Music has a top nav bar and full-width results (NO left sidebar!).
                double minTop = winRect.Top + (isSpotify ? 125 : 95);
                double maxBottom = winRect.Bottom - 95;
                double minLeft = isSpotify
                    ? (winRect.Width >= 850 ? winRect.Left + Math.Max(260, winRect.Width * 0.23) : winRect.Left + 80)
                    : winRect.Left + 12;
                double maxRight = isSpotify
                    ? (winRect.Width >= 1050 ? winRect.Right - Math.Max(260, winRect.Width * 0.20) : winRect.Right - 20)
                    : winRect.Right - 12;

                var buttons = root.FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
                if (buttons == null || buttons.Count == 0) continue;

                AutomationElement? bestBtn = null;
                int bestScore = 0;
                double bestTop = double.MaxValue;
                AutomationElement? topmostGenericPlay = null;
                double genericPlayTop = double.MaxValue;

                for (int i = 0; i < buttons.Count; i++)
                {
                    var btn = buttons[i];
                    string name;
                    System.Windows.Rect rect;
                    try
                    {
                        name = btn.Current.Name ?? string.Empty;
                        rect = btn.Current.BoundingRectangle;
                    }
                    catch { continue; }

                    if (rect.IsEmpty || rect.Width < 12 || rect.Height < 12) continue;
                    if (rect.Top < minTop || rect.Bottom > maxBottom) continue;
                    if (rect.Left < minLeft || rect.Right > maxRight) continue;

                    string cleanName = name.Trim();
                    bool isPlayPrefix =
                        cleanName.StartsWith("Reproducir", StringComparison.OrdinalIgnoreCase) ||
                        cleanName.StartsWith("Play", StringComparison.OrdinalIgnoreCase);
                    if (!isPlayPrefix) continue;

                    string normName = NormalizeSearchToken(cleanName);

                    // Disqualify playlists, podcasts, albums, or mixes explicitly
                    if (normName.Contains("playlist", StringComparison.Ordinal) ||
                        normName.Contains("lista", StringComparison.Ordinal) ||
                        normName.Contains("podcast", StringComparison.Ordinal) ||
                        normName.Contains("episodio", StringComparison.Ordinal))
                        continue;

                    bool isExactGeneric =
                        cleanName.Equals("Reproducir", StringComparison.OrdinalIgnoreCase) ||
                        cleanName.Equals("Play", StringComparison.OrdinalIgnoreCase);
                    if (isExactGeneric)
                    {
                        if (rect.Top < genericPlayTop)
                        {
                            genericPlayTop = rect.Top;
                            topmostGenericPlay = btn;
                        }
                        continue;
                    }

                    // STRICT TITLE REQUIREMENT:
                    // Never allow an artist-only match (e.g. "Regalo De Dios de Julión Álvarez")
                    // to hijack a search for a different song ("Te Hubieras Ido Antes")!
                    int titleScore = 0;
                    if (!string.IsNullOrEmpty(normTitle))
                    {
                        if (normName.Contains(normTitle, StringComparison.Ordinal))
                        {
                            titleScore = 40;
                        }
                        else if (titleWords.Length > 0)
                        {
                            int matchedWords = titleWords.Count(w => normName.Contains(w, StringComparison.Ordinal));
                            if (matchedWords == titleWords.Length)
                                titleScore = 30;
                            else if (matchedWords * 100 >= titleWords.Length * 60)
                                titleScore = 16;
                        }

                        // Zero title match -> DISQUALIFY immediately regardless of artist!
                        if (titleScore == 0)
                            continue;
                    }

                    int artistScore = 0;
                    if (!string.IsNullOrEmpty(normArtist))
                    {
                        if (normName.Contains(normArtist, StringComparison.Ordinal))
                            artistScore = 25;
                        else if (artistWords.Length > 0 && artistWords.Any(w => normName.Contains(w, StringComparison.Ordinal)))
                            artistScore = 14;
                    }

                    int syntaxBonus = (normName.Contains(" de ", StringComparison.Ordinal) || normName.Contains(" by ", StringComparison.Ordinal)) ? 6 : 0;
                    int score = titleScore + artistScore + syntaxBonus;

                    if (score > bestScore || (score == bestScore && score > 0 && rect.Top < bestTop))
                    {
                        bestScore = score;
                        bestTop = rect.Top;
                        bestBtn = btn;
                    }
                }

                // Strong verified title+artist match -> play immediately!
                AutomationElement? target = null;
                if (bestBtn != null && (bestScore >= 40 || (bestScore >= 24 && string.IsNullOrEmpty(normArtist))))
                {
                    target = bestBtn;
                }
                else if (sw.ElapsedMilliseconds >= 2200)
                {
                    target = bestBtn ?? topmostGenericPlay;
                }

                if (target != null && TryInvokeElement(target))
                    return true;
            }
            catch { }
        }

        return false;
    }

    private static void StartSpotifySilentProcess()
    {
        try
        {
            string appDataExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Spotify", "Spotify.exe");
            if (File.Exists(appDataExe))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = appDataExe,
                    Arguments = "--minimized",
                    WindowStyle = ProcessWindowStyle.Minimized,
                    UseShellExecute = false
                });
                return;
            }
        }
        catch { }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = @"shell:AppsFolder\SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify",
            UseShellExecute = true
        });
    }

    public static async Task<bool> LaunchAndSearchSpotifyAsync(string query, string? expectedTitle = null, string? expectedArtist = null)
    {
        string clean = query.Trim();
        IntPtr prevForeground = GetForegroundWindow();

        try
        {
            IntPtr hwnd = FindMainWindowHandle("Spotify");
            bool launchedFresh = false;
            bool wasAlreadyForeground = (hwnd != IntPtr.Zero && prevForeground == hwnd);

            if (hwnd == IntPtr.Zero)
            {
                launchedFresh = true;
                hwnd = await LaunchProcessCloakedAsync("Spotify", StartSpotifySilentProcess, maxWaitMs: 8000);
                if (hwnd != IntPtr.Zero)
                    await Task.Delay(1200);
            }

            if (hwnd == IntPtr.Zero) return false;

            using var stealth = new StealthWindowScope(hwnd, wasAlreadyForeground, launchedFresh);
            if (launchedFresh || IsIconic(hwnd))
                await Task.Delay(250);

            // 1) Write clean multi-word query directly in Spotify's top Search Edit box via UIA
            //    (NEVER shows '+' signs, NEVER brings Spotify to the foreground!)
            bool typedViaUia = await TrySetSpotifySearchQueryViaUiaAsync(hwnd, clean, maxWaitMs: 3000);
            if (!typedViaUia)
            {
                // Last-resort fallback only if Spotify UIA Edit was unavailable
                Process.Start(new ProcessStartInfo
                {
                    FileName = $"spotify:search:{Uri.EscapeDataString(clean)}",
                    UseShellExecute = true
                });
                await Task.Delay(900);
                // Re-enforce bottom/invisible immediately in case ShellExecute tried to raise it
                SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
            else
            {
                await Task.Delay(550);
            }

            // 2) Switch to Spotify's "Canciones" / "Songs" tab so playlists & lyric-matches never hijack playback
            bool selectedSongsTab = await TrySelectSongsFilterTabInSpotifyAsync(hwnd, maxWaitMs: 2200);
            if (selectedSongsTab)
                await Task.Delay(550);

            // 3) Invoke the strictly title-verified Song Play button in the center column
            return await TryInvokePlayButtonInWindowAsync("Spotify", expectedTitle ?? clean, expectedArtist, maxWaitMs: 5000);
        }
        catch
        {
            return false;
        }
    }

    public static async Task<bool> TrySaveSpotifyTrackToLibraryAsync(string query, string? expectedTitle = null, string? expectedArtist = null)
    {
        string clean = query.Trim();
        IntPtr prevForeground = GetForegroundWindow();
        try
        {
            IntPtr hwnd = FindMainWindowHandle("Spotify");
            if (hwnd == IntPtr.Zero)
            {
                await LaunchAndSearchSpotifyAsync(clean, expectedTitle, expectedArtist);
                return false;
            }

            bool wasForeground = (prevForeground == hwnd);
            using var stealth = new StealthWindowScope(hwnd, wasForeground, launchedFresh: false);

            if (!await TrySetSpotifySearchQueryViaUiaAsync(hwnd, clean, maxWaitMs: 2500))
                return false;

            await Task.Delay(550);
            await TrySelectSongsFilterTabInSpotifyAsync(hwnd, maxWaitMs: 2000);
            await Task.Delay(550);

            var root = AutomationElement.FromHandle(hwnd);
            if (root == null) return false;
            var winRect = root.Current.BoundingRectangle;
            double minTop = winRect.Top + 125;
            double maxBottom = winRect.Bottom - 105;
            double minLeft = winRect.Width >= 850 ? winRect.Left + Math.Max(260, winRect.Width * 0.23) : winRect.Left + 80;
            double maxRight = winRect.Width >= 1050 ? winRect.Right - Math.Max(260, winRect.Width * 0.20) : winRect.Right - 20;

            var buttons = root.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
            if (buttons == null) return false;

            AutomationElement? saveBtn = null;
            double bestTop = double.MaxValue;
            for (int i = 0; i < buttons.Count; i++)
            {
                var btn = buttons[i];
                string name;
                System.Windows.Rect rect;
                try
                {
                    name = btn.Current.Name ?? string.Empty;
                    rect = btn.Current.BoundingRectangle;
                }
                catch { continue; }

                if (rect.IsEmpty || rect.Top < minTop || rect.Bottom > maxBottom || rect.Left < minLeft || rect.Right > maxRight)
                    continue;

                bool isAddBtn =
                    name.Contains("Guardar en Tu biblioteca", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Agregar a Tus me gusta", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Añadir a Tus me gusta", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Agregar a playlist", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Save to Your Library", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Add to Liked Songs", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Add to playlist", StringComparison.OrdinalIgnoreCase);

                if (isAddBtn && rect.Top < bestTop)
                {
                    bestTop = rect.Top;
                    saveBtn = btn;
                }
            }

            return TryInvokeElement(saveBtn);
        }
        catch { }

        return false;
    }

    private static bool TrySubmitAmazonSearchViaUia(AutomationElement root, System.Windows.Rect winRect, System.Windows.Rect editRect, string cleanQuery)
    {
        try
        {
            // 1) Look for the circular '>' submit button to the right of Amazon's top search box
            var buttons = root.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
            if (buttons != null)
            {
                AutomationElement? rightmostSubmit = null;
                double rightmostX = double.MinValue;

                for (int i = 0; i < buttons.Count; i++)
                {
                    var btn = buttons[i];
                    string name;
                    System.Windows.Rect r;
                    try
                    {
                        name = (btn.Current.Name ?? string.Empty).Trim();
                        r = btn.Current.BoundingRectangle;
                    }
                    catch { continue; }

                    if (r.IsEmpty || r.Top > winRect.Top + 150) continue;
                    // Must sit inside/immediately right of the search bar, excluding the profile avatar on the far right
                    if (r.Left < editRect.Left + editRect.Width * 0.45 || r.Left > editRect.Right + 90) continue;

                    // Skip the 'X' clear button
                    if (name.Contains("Limpiar", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Clear", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Borrar", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Cerrar", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Close", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (name.Contains("Buscar", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Search", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Enviar", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Submit", StringComparison.OrdinalIgnoreCase) ||
                        r.Left > rightmostX)
                    {
                        rightmostX = r.Left;
                        rightmostSubmit = btn;
                    }
                }

                if (rightmostSubmit != null && TryInvokeElement(rightmostSubmit))
                    return true;
            }

            // 2) Fallback: click the first autocomplete suggestion row directly underneath the search Edit
            string normQuery = NormalizeSearchToken(cleanQuery);
            var cond = new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Hyperlink),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
            var items = root.FindAll(TreeScope.Descendants, cond);
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    string name;
                    System.Windows.Rect r;
                    try
                    {
                        name = (item.Current.Name ?? string.Empty).Trim();
                        r = item.Current.BoundingRectangle;
                    }
                    catch { continue; }

                    if (r.IsEmpty || r.Top < editRect.Bottom - 5 || r.Top > editRect.Bottom + 110) continue;
                    if (r.Left < editRect.Left - 20 || r.Left > editRect.Right + 40) continue;
                    if (!string.IsNullOrEmpty(normQuery) && NormalizeSearchToken(name).Contains(normQuery.Split(' ')[0], StringComparison.Ordinal))
                    {
                        if (TryInvokeElement(item))
                            return true;
                    }
                }
            }
        }
        catch { }

        return false;
    }

    public static async Task<bool> LaunchAmazonMusicAsync(string query, string? expectedTitle = null, string? expectedArtist = null, bool openWebFallback = false)
    {
        string clean = query.Trim();
        IntPtr prevForeground = GetForegroundWindow();
        try
        {
            if (openWebFallback)
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = $"https://music.amazon.com/search/{Uri.EscapeDataString(clean)}",
                    UseShellExecute = true
                });
                return true;
            }

            IntPtr hwnd = FindMainWindowHandle("Amazon Music");
            bool launchedFresh = false;
            bool wasForeground = (hwnd != IntPtr.Zero && prevForeground == hwnd);

            if (hwnd == IntPtr.Zero)
            {
                launchedFresh = true;
                hwnd = await LaunchProcessCloakedAsync("Amazon Music", () => LaunchNativeAmazonMusic(clean, openWebFallback: false), maxWaitMs: 9000);
                if (hwnd != IntPtr.Zero)
                    await Task.Delay(1500);
            }

            if (hwnd == IntPtr.Zero) return false;

            using var stealth = new StealthWindowScope(hwnd, wasForeground, launchedFresh);

            // Wait up to 9s on cold start (or 3s when already running) for Amazon's WebView Search Edit box to mount
            int editWaitMs = launchedFresh ? 9000 : 3000;
            var swEdit = Stopwatch.StartNew();
            AutomationElement? root = null;
            AutomationElement? searchEdit = null;

            while (swEdit.ElapsedMilliseconds < editWaitMs)
            {
                try
                {
                    root = AutomationElement.FromHandle(hwnd);
                    searchEdit = root?.FindFirst(TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
                    if (searchEdit != null)
                        break;
                }
                catch { }
                await Task.Delay(300);
            }

            if (root == null || searchEdit == null) return false;

            if (searchEdit.TryGetCurrentPattern(ValuePattern.Pattern, out var vpObj) && vpObj is ValuePattern vp)
            {
                var winRect = root.Current.BoundingRectangle;
                var editRect = searchEdit.Current.BoundingRectangle;

                vp.SetValue(clean);
                await Task.Delay(400);

                // Submit search WITHOUT calling SetFocus() or bringing Amazon to front:
                // 1) Click the '>' search button or dropdown suggestion via UIA
                bool submitted = TrySubmitAmazonSearchViaUia(root, winRect, editRect, clean);
                if (!submitted)
                {
                    // 2) Silent WM_KEYDOWN Enter fallback
                    PostMessage(hwnd, WM_KEYDOWN, (IntPtr)VK_RETURN, IntPtr.Zero);
                    PostMessage(hwnd, WM_KEYUP, (IntPtr)VK_RETURN, IntPtr.Zero);
                }

                await Task.Delay(950);
                return await TryInvokePlayButtonInWindowAsync("Amazon Music", expectedTitle ?? clean, expectedArtist, maxWaitMs: 6500);
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    public static void LaunchNativeAmazonMusic(string query, bool openWebFallback = false)
    {
        string clean = query.Trim();
        try
        {
            if (openWebFallback)
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = $"https://music.amazon.com/search/{Uri.EscapeDataString(clean)}",
                    UseShellExecute = true
                });
                return;
            }

            string localExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Amazon Music", "Amazon Music.exe");
            if (File.Exists(localExe))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = localExe,
                    WindowStyle = ProcessWindowStyle.Minimized,
                    UseShellExecute = false
                });
                return;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = @"shell:AppsFolder\AmazonMobileLLC.AmazonMusic_kc6t79cpj4tp0!AmazonMobileLLC.AmazonMusic",
                UseShellExecute = true
            });
        }
        catch { }
    }

    public static string GetDefaultAudioOutputDisplayName()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var dev = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            string name = dev.FriendlyName ?? "Audio de Windows";
            if (name.Contains("Sonar", StringComparison.OrdinalIgnoreCase))
            {
                var (badge, _) = ClassifyDeviceBadge(name);
                return badge;
            }
            return name;
        }
        catch
        {
            return "Audio del sistema";
        }
    }

    public static bool IsSteelSeriesInstalled()
    {
        try
        {
            string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!string.IsNullOrWhiteSpace(progFiles))
            {
                if (File.Exists(Path.Combine(progFiles, "SteelSeries", "GG", "SteelSeriesGGClient.exe")) ||
                    File.Exists(Path.Combine(progFiles, "SteelSeries", "GG", "SteelSeriesGG.exe")))
                    return true;
            }

            string progData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            if (!string.IsNullOrWhiteSpace(progData))
            {
                if (File.Exists(Path.Combine(progData, "SteelSeries", "SteelSeries Engine 3", "coreProps.json")) ||
                    File.Exists(Path.Combine(progData, "SteelSeries", "GG", "coreProps.json")))
                    return true;
            }
        }
        catch { }

        return false;
    }

    public static void LaunchSteelSeriesGG()
    {
        string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string client = Path.Combine(progFiles, "SteelSeries", "GG", "SteelSeriesGGClient.exe");
        string host = Path.Combine(progFiles, "SteelSeries", "GG", "SteelSeriesGG.exe");
        try
        {
            string? target = File.Exists(client) ? client : (File.Exists(host) ? host : null);
            if (target != null)
                Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true });
        }
        catch { }
    }

    // --- Multi-Process CoreAudio SteelSeries Sonar Channel & Volume Inspector ---
    // Maps BOTH by PID and by ProcessName (fixes Electron multi-process apps like YouTube Music & Chrome!)
    public class AppAudioChannelInfo
    {
        public string ChannelBadge { get; set; } = "AUDIO";
        public string FullDeviceName { get; set; } = "";
        public int SortOrder { get; set; } = 99;
        public float Volume { get; set; } = 1.0f;
        public bool IsMuted { get; set; }
        public int ProcessId { get; set; }
        public string ProcessName { get; set; } = "";
        public bool IsActiveSession { get; set; }
    }

    public static (Dictionary<int, AppAudioChannelInfo> byPid, Dictionary<string, AppAudioChannelInfo> byName) GetPerProcessAudioChannels()
    {
        var byPid = new Dictionary<int, AppAudioChannelInfo>();
        var byName = new Dictionary<string, AppAudioChannelInfo>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                try
                {
                    string devName = dev.FriendlyName ?? "";
                    (string badge, int order) = ClassifyDeviceBadge(devName);
                    var sessions = dev.AudioSessionManager.Sessions;

                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var s = sessions[i];
                        int pid = (int)s.GetProcessID;
                        if (pid <= 0) continue;

                        string procName = "";
                        try
                        {
                            using var p = Process.GetProcessById(pid);
                            procName = p.ProcessName;
                        }
                        catch { continue; }

                        bool isActive = s.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive;
                        var info = new AppAudioChannelInfo
                        {
                            ChannelBadge = badge,
                            FullDeviceName = devName,
                            SortOrder = order,
                            Volume = s.SimpleAudioVolume.Volume,
                            IsMuted = s.SimpleAudioVolume.Mute,
                            ProcessId = pid,
                            ProcessName = procName,
                            IsActiveSession = isActive
                        };

                        if (!byPid.TryGetValue(pid, out var existingPid) || (isActive && !existingPid.IsActiveSession) || (order < existingPid.SortOrder && isActive == existingPid.IsActiveSession))
                            byPid[pid] = info;

                        if (!string.IsNullOrWhiteSpace(procName))
                        {
                            if (!byName.TryGetValue(procName, out var existingName) || (isActive && !existingName.IsActiveSession) || (order < existingName.SortOrder && isActive == existingName.IsActiveSession))
                                byName[procName] = info;
                        }
                    }
                }
                catch { }
                finally
                {
                    dev.Dispose();
                }
            }
        }
        catch { }

        return (byPid, byName);
    }

    public static AppAudioChannelInfo? ResolveAudioChannel(
        string? sessionId,
        Dictionary<int, AppAudioChannelInfo> byPid,
        Dictionary<string, AppAudioChannelInfo> byName)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return null;

        int? pid = MediaPlayerData.GetAndCacheProcessId(sessionId);
        if (pid.HasValue && byPid.TryGetValue(pid.Value, out var exact))
            return exact;

        string? procName = ResolveProcessNameForSession(sessionId);
        if (!string.IsNullOrWhiteSpace(procName) && byName.TryGetValue(procName, out var named))
            return named;

        return null;
    }

    public static bool SetSessionAudioVolume(string? sessionId, float? volume, bool toggleMute = false)
    {
        int? targetPid = string.IsNullOrWhiteSpace(sessionId) ? null : MediaPlayerData.GetAndCacheProcessId(sessionId);
        string? targetProcName = ResolveProcessNameForSession(sessionId);
        bool changedAny = false;

        // Collect all PIDs belonging to this app (crucial for Electron / YouTube Music / Chrome audio subprocesses)
        var matchingPids = new HashSet<int>();
        if (targetPid.HasValue && targetPid.Value > 0) matchingPids.Add(targetPid.Value);
        if (!string.IsNullOrWhiteSpace(targetProcName))
        {
            try
            {
                foreach (var p in Process.GetProcessesByName(targetProcName))
                {
                    matchingPids.Add(p.Id);
                    p.Dispose();
                }
            }
            catch { }
        }

        if (matchingPids.Count == 0) return false;

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            bool? desiredMute = null;

            foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                try
                {
                    var sessions = dev.AudioSessionManager.Sessions;
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var s = sessions[i];
                        int pid = (int)s.GetProcessID;
                        if (matchingPids.Contains(pid))
                        {
                            if (volume.HasValue)
                            {
                                float clamped = Math.Clamp(volume.Value, 0f, 1f);
                                s.SimpleAudioVolume.Volume = clamped;
                                if (!toggleMute && clamped > 0.001f && s.SimpleAudioVolume.Mute)
                                    s.SimpleAudioVolume.Mute = false;
                            }
                            if (toggleMute)
                            {
                                desiredMute ??= !s.SimpleAudioVolume.Mute;
                                s.SimpleAudioVolume.Mute = desiredMute.Value;
                            }
                            changedAny = true;
                        }
                    }
                }
                catch { }
                finally
                {
                    dev.Dispose();
                }
            }
        }
        catch { }

        return changedAny;
    }

    private static (string badge, int order) ClassifyDeviceBadge(string friendlyName)
    {
        if (friendlyName.Contains("Sonar", StringComparison.OrdinalIgnoreCase))
        {
            if (friendlyName.Contains("Media", StringComparison.OrdinalIgnoreCase) || friendlyName.Contains("Medios", StringComparison.OrdinalIgnoreCase)) return ("SONAR • MEDIOS", 1);
            if (friendlyName.Contains("Aux", StringComparison.OrdinalIgnoreCase)) return ("SONAR • AUX", 2);
            if (friendlyName.Contains("Gaming", StringComparison.OrdinalIgnoreCase) || friendlyName.Contains("Juego", StringComparison.OrdinalIgnoreCase)) return ("SONAR • EN JUEGO", 3);
            if (friendlyName.Contains("Chat", StringComparison.OrdinalIgnoreCase)) return ("SONAR • CHAT", 4);
            return ("STEELSERIES SONAR", 5);
        }
        if (friendlyName.Contains("Headphone", StringComparison.OrdinalIgnoreCase) || friendlyName.Contains("Auricular", StringComparison.OrdinalIgnoreCase))
            return ("AUDÍFONOS", 6);
        if (friendlyName.Contains("Speaker", StringComparison.OrdinalIgnoreCase) || friendlyName.Contains("Altavoces", StringComparison.OrdinalIgnoreCase))
            return ("BOCINAS", 7);

        return ("SALIDA GENERAL", 8);
    }

    // --- Bulletproof Win32 Foreground Window Activator (handles Electron/minimized/background lock) ---
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    public static bool TryBringProcessWindowToFront(string procName)
    {
        if (string.IsNullOrWhiteSpace(procName)) return false;
        var pids = new HashSet<uint>();
        try
        {
            foreach (var p in Process.GetProcessesByName(procName))
            {
                pids.Add((uint)p.Id);
                p.Dispose();
            }
        }
        catch { }
        return ActivateWindowByPids(pids, procName);
    }

    public static bool TryBringSessionWindowToFront(string? sessionId)
    {
        try
        {
            var candidatePids = new HashSet<uint>();
            if (!string.IsNullOrWhiteSpace(sessionId))
            {
                int? pid = MediaPlayerData.GetAndCacheProcessId(sessionId);
                if (pid.HasValue && pid.Value > 0) candidatePids.Add((uint)pid.Value);
            }

            string? procName = ResolveProcessNameForSession(sessionId);
            if (!string.IsNullOrWhiteSpace(procName))
            {
                foreach (var p in Process.GetProcessesByName(procName))
                {
                    candidatePids.Add((uint)p.Id);
                    p.Dispose();
                }
            }

            return ActivateWindowByPids(candidatePids, procName);
        }
        catch { }
        return false;
    }

    private static bool ActivateWindowByPids(HashSet<uint> candidatePids, string? procName)
    {
        try
        {
            IntPtr foundHwnd = IntPtr.Zero;
            EnumWindows((hWnd, _) =>
            {
                GetWindowThreadProcessId(hWnd, out uint wndPid);
                if (candidatePids.Contains(wndPid) && GetWindowTextLength(hWnd) > 0 && IsWindowVisible(hWnd))
                {
                    foundHwnd = hWnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);

            if (foundHwnd == IntPtr.Zero && !string.IsNullOrWhiteSpace(procName))
            {
                foreach (var p in Process.GetProcessesByName(procName))
                {
                    if (foundHwnd == IntPtr.Zero && p.MainWindowHandle != IntPtr.Zero)
                        foundHwnd = p.MainWindowHandle;
                    p.Dispose();
                }
            }

            if (foundHwnd != IntPtr.Zero)
            {
                IntPtr fgHwnd = GetForegroundWindow();
                uint fgThread = fgHwnd != IntPtr.Zero ? GetWindowThreadProcessId(fgHwnd, out _) : 0;
                uint curThread = GetCurrentThreadId();
                uint targetThread = GetWindowThreadProcessId(foundHwnd, out _);

                if (fgThread != 0 && fgThread != curThread) AttachThreadInput(curThread, fgThread, true);
                if (targetThread != 0 && targetThread != curThread) AttachThreadInput(curThread, targetThread, true);

                try
                {
                    if (IsIconic(foundHwnd))
                        ShowWindow(foundHwnd, 9 /* SW_RESTORE */);
                    else
                        ShowWindow(foundHwnd, 5 /* SW_SHOW */);

                    BringWindowToTop(foundHwnd);
                    SetForegroundWindow(foundHwnd);
                }
                finally
                {
                    if (fgThread != 0 && fgThread != curThread) AttachThreadInput(curThread, fgThread, false);
                    if (targetThread != 0 && targetThread != curThread) AttachThreadInput(curThread, targetThread, false);
                }
                return true;
            }
        }
        catch { }
        return false;
    }
}
