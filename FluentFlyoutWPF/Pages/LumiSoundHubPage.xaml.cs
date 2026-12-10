// Copyright (c) 2026 Alan Vázquez Cruz (ISaicargI)
// SPDX-License-Identifier: GPL-3.0-or-later

using FluentFlyout.Classes;
using FluentFlyout.Classes.Settings;
using FluentFlyout.Classes.Utils;
using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.Windows;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF.Pages;

public partial class LumiSoundHubPage : Page
{
    private sealed record DeviceComboItem(string Id, string Name);
    private bool _syncingDevices;
    private readonly Dictionary<string, Border> _accentRings = new(StringComparer.OrdinalIgnoreCase);

    public LumiSoundHubPage()
    {
        InitializeComponent();
        DataContext = SettingsManager.Current;
        BuildAccentSwatches();
        Loaded += (_, _) =>
        {
            RefreshAudioState();
            UpdateAccentSelection(LumiAccentPalette.Current.Id);
        };
    }

    private void BuildAccentSwatches()
    {
        AccentColorSwatchesPanel.Children.Clear();
        _accentRings.Clear();
        bool isSpanish = string.Equals(LocalizationManager.LanguageCode, "es", StringComparison.OrdinalIgnoreCase);
        string activeId = LumiAccentPalette.Current.Id;

        foreach (var preset in LumiAccentPalette.Presets)
        {
            string capturedId = preset.Id;
            var dot = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(preset.Accent),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x88, 0x00, 0x00, 0x00)),
                BorderThickness = new Thickness(1)
            };

            bool isSelected = string.Equals(activeId, capturedId, StringComparison.OrdinalIgnoreCase);
            var ring = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(13),
                Margin = new Thickness(2),
                Padding = new Thickness(2),
                BorderThickness = new Thickness(2),
                BorderBrush = isSelected ? new SolidColorBrush(Colors.White) : Brushes.Transparent,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = LumiAccentPalette.GetLocalizedName(capturedId, isSpanish),
                Child = dot
            };

            ring.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                LumiAccentPalette.SetGlobalAccent(capturedId);
                UpdateAccentSelection(capturedId);
            };

            _accentRings[capturedId] = ring;
            AccentColorSwatchesPanel.Children.Add(ring);
        }
    }

    private void UpdateAccentSelection(string activeId)
    {
        var white = new SolidColorBrush(Colors.White);
        foreach (var kv in _accentRings)
        {
            bool sel = string.Equals(kv.Key, activeId, StringComparison.OrdinalIgnoreCase);
            kv.Value.BorderBrush = sel ? white : Brushes.Transparent;
        }
    }

    private void RefreshAudioState()
    {
        _syncingDevices = true;
        try
        {
            var playDevices = AudioMixerHelper.GetPlaybackDevicesWithApps();
            var playItems = playDevices.Select(d => new DeviceComboItem(d.DeviceId, d.ShortName)).ToList();
            PlaybackDeviceCombo.ItemsSource = playItems;
            var defPlay = playDevices.FirstOrDefault(d => d.IsDefault);
            if (defPlay != null)
                PlaybackDeviceCombo.SelectedItem = playItems.FirstOrDefault(i => i.Id == defPlay.DeviceId);

            var capDevices = AudioMixerHelper.GetCaptureDevices();
            var capItems = capDevices.Select(d => new DeviceComboItem(d.DeviceId, d.ShortName)).ToList();
            CaptureDeviceCombo.ItemsSource = capItems;
            var defCap = capDevices.FirstOrDefault(d => d.IsDefault);
            if (defCap != null)
                CaptureDeviceCombo.SelectedItem = capItems.FirstOrDefault(i => i.Id == defCap.DeviceId);

            RefreshMicButton(defCap);
            RefreshPinnedState();
        }
        finally
        {
            _syncingDevices = false;
        }
    }

    private void RefreshMicButton(AudioMixerHelper.MixerCaptureSnapshot? mic)
    {
        if (mic == null)
        {
            MicMuteBtn.IsEnabled = false;
            MicMuteBtn.Content = Application.Current.TryFindResource("LumiHubNoMic")?.ToString() ?? "No microphone";
            MicMuteBtn.Icon = new SymbolIcon(SymbolRegular.MicOff24);
            MicMuteBtn.Appearance = ControlAppearance.Secondary;
            return;
        }

        MicMuteBtn.IsEnabled = true;
        int pct = (int)Math.Round(mic.Volume * 100);
        if (mic.IsMuted)
        {
            string mutedLabel = Application.Current.TryFindResource("LumiHubMicMuted")?.ToString() ?? "Muted";
            MicMuteBtn.Content = $"{mutedLabel} ({pct}%)";
            MicMuteBtn.Icon = new SymbolIcon(SymbolRegular.MicOff24);
            MicMuteBtn.Appearance = ControlAppearance.Danger;
        }
        else
        {
            string activeLabel = Application.Current.TryFindResource("LumiHubMicActive")?.ToString() ?? "Active";
            MicMuteBtn.Content = $"{activeLabel} ({pct}%)";
            MicMuteBtn.Icon = new SymbolIcon(SymbolRegular.Mic24);
            MicMuteBtn.Appearance = ControlAppearance.Secondary;
        }
    }

    private void RefreshPinnedState()
    {
        string pinned = SettingsManager.Current.PinnedSessionId;
        if (string.IsNullOrWhiteSpace(pinned))
        {
            PinnedSessionStatusText.Text = Application.Current.TryFindResource("LumiHubPinnedAuto")?.ToString() ?? "Automatic";
            ClearPinBtn.IsEnabled = false;
        }
        else
        {
            PinnedSessionStatusText.Text = pinned;
            ClearPinBtn.IsEnabled = true;
        }
    }

    private void PlaybackDeviceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingDevices || PlaybackDeviceCombo.SelectedItem is not DeviceComboItem item)
            return;

        if (AudioMixerHelper.SetDefaultAudioDevice(item.Id))
            SourcesHubWindow.RefreshIfOpen();
    }

    private void CaptureDeviceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingDevices || CaptureDeviceCombo.SelectedItem is not DeviceComboItem item)
            return;

        if (AudioMixerHelper.SetDefaultCaptureDevice(item.Id))
        {
            RefreshAudioState();
            SourcesHubWindow.RefreshIfOpen();
        }
    }

    private void MicMuteBtn_Click(object sender, RoutedEventArgs e)
    {
        AudioMixerHelper.ToggleDefaultCaptureMute();
        RefreshMicButton(AudioMixerHelper.GetDefaultCaptureDevice());
        SourcesHubWindow.RefreshIfOpen();
    }

    private void RefreshDevices_Click(object sender, RoutedEventArgs e)
    {
        RefreshAudioState();
    }

    private void ClearPin_Click(object sender, RoutedEventArgs e)
    {
        SettingsManager.Current.PinnedSessionId = string.Empty;
        RefreshPinnedState();
        SourcesHubWindow.RefreshIfOpen();
    }

    private void OpenMediaHub_Click(object sender, RoutedEventArgs e)
    {
        (Application.Current.MainWindow as MainWindow)?.OpenAudioHub(openMixerTab: false);
    }

    private void OpenMixerHub_Click(object sender, RoutedEventArgs e)
    {
        (Application.Current.MainWindow as MainWindow)?.OpenAudioHub(openMixerTab: true);
    }

    private void AppFiltering_Click(object sender, RoutedEventArgs e)
    {
        SettingsWindow.NavigateToPage(typeof(AppFilteringPage));
    }
}
