// Copyright (c) 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using FluentFlyout.Classes.Settings;
using FluentFlyoutWPF.Classes.Clients;
using NLog;

namespace FluentFlyoutWPF.Classes.Services;

public static class TelemetryService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private const string ApiEndpoint = "events";

    public static Task SendTelemetryEventAsync(
        string eventName,
        string? experimentId = null,
        IReadOnlyDictionary<string, object>? eventData = null)
    {
        return Task.CompletedTask;
    }
}