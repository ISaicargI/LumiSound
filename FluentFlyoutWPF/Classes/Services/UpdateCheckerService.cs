// Copyright (c) 2024-2026 The FluentFlyout Authors
// Copyright (c) 2026 Alan Vázquez Cruz (Saicarg)
// SPDX-License-Identifier: GPL-3.0-or-later

using NLog;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace FluentFlyoutWPF.Classes.Services;

/// <summary>
/// Handles checking for application updates from the fork's GitHub Releases API
/// </summary>
public static class UpdateCheckerService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private static readonly HttpClient _http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMilliseconds(4500) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"{AppBranding.AppName}/1.0 (+{AppBranding.RepoUrl})");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    /// <summary>
    /// Result of an update check
    /// </summary>
    public class UpdateCheckResult
    {
        public bool IsUpdateAvailable { get; set; }
        public string NewestVersion { get; set; } = string.Empty;
        public string UpdateUrl { get; set; } = string.Empty;
        public DateTime CheckedAt { get; set; }
        public bool Success { get; set; }
    }

    /// <summary>
    /// Check for updates from the API
    /// </summary>
    /// <param name="currentVersion">The current app version (e.g., "v2.5.0")</param>
    /// <returns>UpdateCheckResult with update information</returns>
    public static async Task<UpdateCheckResult> CheckForUpdatesAsync(string currentVersion)
    {
        var result = new UpdateCheckResult
        {
            CheckedAt = DateTime.Now
        };

        try
        {
            using var resp = await _http.GetAsync(AppBranding.ReleasesApiUrl);
            if (resp.StatusCode == HttpStatusCode.NotFound)
            {
                result.Success = false;
                result.IsUpdateAvailable = false;
                return result;
            }
            resp.EnsureSuccessStatusCode();

            string response = await resp.Content.ReadAsStringAsync();
            using var json = JsonDocument.Parse(response);

            result.NewestVersion = json.RootElement.TryGetProperty("tag_name", out var tagProp)
                ? (tagProp.GetString() ?? string.Empty)
                : string.Empty;
            result.UpdateUrl = json.RootElement.TryGetProperty("html_url", out var urlProp)
                ? (urlProp.GetString() ?? AppBranding.ReleasesUrl)
                : AppBranding.ReleasesUrl;
            result.Success = !string.IsNullOrWhiteSpace(result.NewestVersion);

            // Compare versions
            result.IsUpdateAvailable = result.Success && currentVersion != "debug" && IsNewerVersion(currentVersion, result.NewestVersion);

            Logger.Info($"Update check complete. Current: {currentVersion}, Newest: {result.NewestVersion}, Update available: {result.IsUpdateAvailable}");
        }
        catch (HttpRequestException ex)
        {
            Logger.Info($"Failed to check for updates - network error: {ex.Message}");
            result.Success = false;
        }
        catch (TaskCanceledException ex)
        {
            Logger.Info(ex, "Failed to check for updates - request timed out.");
            result.Success = false;
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Unexpected error checking for updates");
            result.Success = false;
        }

        return result;
    }

    public static void OpenUpdateUrl(string url)
    {
        if (string.IsNullOrEmpty(url)) return;

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to open update URL");
        }
    }

    private static bool IsNewerVersion(string currentVersion, string newestVersion)
    {
        try
        {
            var current = Version.Parse(currentVersion.TrimStart('v'));
            var newest = Version.Parse(newestVersion.TrimStart('v'));
            return newest > current;
        }
        catch (Exception ex)
        {
            Logger.Error(ex, $"Failed to compare versions: {currentVersion} vs {newestVersion}");
            return false;
        }
    }
}