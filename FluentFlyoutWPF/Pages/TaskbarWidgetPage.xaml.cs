// Copyright (c) 2024-2026 The FluentFlyout Authors
// Copyright (c) 2026 Alan Vázquez Cruz (ISaicargI)
// SPDX-License-Identifier: GPL-3.0-or-later

using FluentFlyout.Classes;
using FluentFlyout.Classes.Settings;
using FluentFlyout.Controls;
using FluentFlyoutWPF.Classes.Utils;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace FluentFlyoutWPF.Pages;

public partial class TaskbarWidgetPage : Page
{
    private readonly Dictionary<string, Border> _swatchRings = new(StringComparer.OrdinalIgnoreCase);

    public TaskbarWidgetPage()
    {
        InitializeComponent();
        DataContext = SettingsManager.Current;
        UpdateMonitorList();
        BuildLumiColorSwatches();
    }

    private void BuildLumiColorSwatches()
    {
        LumiColorSwatchesPanel.Children.Clear();
        _swatchRings.Clear();
        bool isSpanish = string.Equals(LocalizationManager.LanguageCode, "es", StringComparison.OrdinalIgnoreCase);
        string activeId = AmongUsWalkerControl.CurrentColorId;

        foreach (var preset in AmongUsWalkerControl.ColorPresets)
        {
            string capturedId = preset.Id;
            var dot = new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(preset.Body),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x88, 0x00, 0x00, 0x00)),
                BorderThickness = new Thickness(1)
            };

            bool isSelected = string.Equals(activeId, capturedId, StringComparison.OrdinalIgnoreCase);
            var ring = new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(12),
                Margin = new Thickness(2),
                Padding = new Thickness(2),
                BorderThickness = new Thickness(2),
                BorderBrush = isSelected ? new SolidColorBrush(Color.FromRgb(0x22, 0xD3, 0xEE)) : Brushes.Transparent,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = AmongUsWalkerControl.GetLocalizedColorName(capturedId, isSpanish),
                Child = dot
            };

            ring.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                AmongUsWalkerControl.SetGlobalColor(capturedId);
                UpdateSwatchSelection(capturedId);
            };

            _swatchRings[capturedId] = ring;
            LumiColorSwatchesPanel.Children.Add(ring);
        }
    }

    private void UpdateSwatchSelection(string activeId)
    {
        var cyan = new SolidColorBrush(Color.FromRgb(0x22, 0xD3, 0xEE));
        foreach (var kv in _swatchRings)
        {
            bool sel = string.Equals(kv.Key, activeId, StringComparison.OrdinalIgnoreCase);
            kv.Value.BorderBrush = sel ? cyan : Brushes.Transparent;
        }
    }

    private void LumiHeadphonesSwitch_Click(object sender, RoutedEventArgs e)
    {
        AmongUsWalkerControl.SetGlobalHeadphones(LumiHeadphonesSwitch.IsChecked ?? false);
    }

    private void UpdateMonitorList()
    {
        MonitorUtil.UpdateMonitorList(
            TaskbarWidgetSelectedMonitorComboBox,
            () => SettingsManager.Current.TaskbarWidgetSelectedMonitor,
            value => SettingsManager.Current.TaskbarWidgetSelectedMonitor = value);
    }

    private void AppFiltering_Click(object sender, RoutedEventArgs e)
    {
        SettingsWindow.NavigateToPage(typeof(AppFilteringPage));
    }
}
