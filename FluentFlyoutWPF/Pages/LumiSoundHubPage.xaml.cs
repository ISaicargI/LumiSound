// Copyright (c) 2026 Alan Vázquez Cruz (ISaicargI)
// SPDX-License-Identifier: GPL-3.0-or-later

using FluentFlyout.Classes.Settings;
using System.Windows;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Pages;

public partial class LumiSoundHubPage : Page
{
    public LumiSoundHubPage()
    {
        InitializeComponent();
        DataContext = SettingsManager.Current;
    }

    private void OpenMediaFlyout_Click(object sender, RoutedEventArgs e)
    {
        SettingsWindow.NavigateToPage(typeof(MediaFlyoutPage));
    }

    private void OpenVolumeFlyout_Click(object sender, RoutedEventArgs e)
    {
        SettingsWindow.NavigateToPage(typeof(VolumeMixerPage));
    }
}
