// Copyright (c) 2026 Alan Vázquez Cruz (ISaicargI)
// SPDX-License-Identifier: GPL-3.0-or-later

using FluentFlyout.Classes.Settings;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Pages;

public partial class LumiSoundHubPage : Page
{
    public LumiSoundHubPage()
    {
        InitializeComponent();
        DataContext = SettingsManager.Current;
    }
}
