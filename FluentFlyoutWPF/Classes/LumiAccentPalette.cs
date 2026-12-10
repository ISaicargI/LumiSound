// Copyright (c) 2026 Alan Vázquez Cruz (ISaicargI)
// SPDX-License-Identifier: GPL-3.0-or-later

using FluentFlyout.Classes.Settings;
using System.Windows.Media;

namespace FluentFlyoutWPF.Classes;

public static class LumiAccentPalette
{
    public sealed record AccentPreset(
        string Id,
        string NameEs,
        string NameEn,
        Color Accent,
        Color TextOnAccent);

    public static readonly IReadOnlyList<AccentPreset> Presets =
    [
        // Exact 1:1 color match with Lumi fox presets (AmongUsWalkerControl.ColorPresets)
        new("Cyan",   "Cian",      "Cyan",     Color.FromRgb(0x38, 0xFE, 0xDC), Color.FromRgb(0x0B, 0x0F, 0x12)),
        new("Red",    "Rojo",      "Red",      Color.FromRgb(0xEF, 0x44, 0x44), Color.FromRgb(0xFF, 0xFF, 0xFF)),
        new("Blue",   "Azul",      "Blue",     Color.FromRgb(0x3B, 0x82, 0xF6), Color.FromRgb(0xFF, 0xFF, 0xFF)),
        new("Lime",   "Lima",      "Lime",     Color.FromRgb(0x4A, 0xDE, 0x80), Color.FromRgb(0x0B, 0x0F, 0x12)),
        new("Pink",   "Rosa",      "Pink",     Color.FromRgb(0xF4, 0x72, 0xB6), Color.FromRgb(0x0B, 0x0F, 0x12)),
        new("Orange", "Naranja",   "Orange",   Color.FromRgb(0xFB, 0x92, 0x3C), Color.FromRgb(0x0B, 0x0F, 0x12)),
        new("Yellow", "Amarillo",  "Yellow",   Color.FromRgb(0xFA, 0xCC, 0x15), Color.FromRgb(0x0B, 0x0F, 0x12)),
        new("Purple", "Morado",    "Purple",   Color.FromRgb(0xA8, 0x55, 0xF7), Color.FromRgb(0xFF, 0xFF, 0xFF)),
        new("Green",  "Verde",     "Green",    Color.FromRgb(0x22, 0xC5, 0x5E), Color.FromRgb(0x0B, 0x0F, 0x12)),
        new("White",  "Blanco",    "White",    Color.FromRgb(0xE2, 0xE8, 0xF0), Color.FromRgb(0x0B, 0x0F, 0x12)),
        new("Black",  "Obsidiana", "Obsidian", Color.FromRgb(0x94, 0xA3, 0xB8), Color.FromRgb(0x0B, 0x0F, 0x12)),
        new("Coral",  "Coral",     "Coral",    Color.FromRgb(0xFB, 0x71, 0x85), Color.FromRgb(0x0B, 0x0F, 0x12)),
    ];

    public static event Action<AccentPreset>? AccentChanged;

    public static AccentPreset Current => GetPreset(SettingsManager.Current?.LumiAccentColorId);

    public static Color CurrentColor => Current.Accent;

    public static Color CurrentTextOnAccent => Current.TextOnAccent;

    public static Color CurrentBorderActive
    {
        get
        {
            var c = CurrentColor;
            return Color.FromArgb(0x66, c.R, c.G, c.B);
        }
    }

    public static AccentPreset GetPreset(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            foreach (var p in Presets)
            {
                if (string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase))
                    return p;
            }
        }
        return Presets[0];
    }

    public static string GetLocalizedName(string? id, bool isSpanish)
    {
        var p = GetPreset(id);
        return isSpanish ? p.NameEs : p.NameEn;
    }

    public static void SetGlobalAccent(string id)
    {
        var preset = GetPreset(id);
        if (!string.Equals(SettingsManager.Current.LumiAccentColorId, preset.Id, StringComparison.OrdinalIgnoreCase))
        {
            SettingsManager.Current.LumiAccentColorId = preset.Id;
        }
        AccentChanged?.Invoke(preset);
    }
}
