// Copyright (c) 2024-2026 The FluentFlyout Authors
// Copyright (c) 2026 Alan Vázquez Cruz (ISaicargI)
// SPDX-License-Identifier: GPL-3.0-or-later

using FluentFlyout.Classes.Settings;
using FluentFlyoutWPF.Classes.Utils;
using Microsoft.Win32;
using NLog;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using MessageBox = Wpf.Ui.Controls.MessageBox;

namespace FluentFlyoutWPF.Pages;

public partial class SystemPage : Page
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    public SystemPage()
    {
        InitializeComponent();
        DataContext = SettingsManager.Current;
    }

    private void StartupSwitch_Click(object sender, RoutedEventArgs e)
    {
        SetStartup(StartupSwitch.IsChecked ?? false);
    }

    private void SetStartup(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true);
            if (key == null) return;
            const string appName = "LumiSound";
            var executablePath = Environment.ProcessPath;

            // Clean up legacy upstream startup entry if present
            if (key.GetValue("FluentFlyout") != null)
            {
                key.DeleteValue("FluentFlyout", false);
            }

            if (enable)
            {
                if (File.Exists(executablePath))
                {
                    key.SetValue(appName, $"\"{executablePath}\"");
                }
                else
                {
                    throw new FileNotFoundException("Application executable not found");
                }
            }
            else
            {
                if (key.GetValue(appName) != null)
                {
                    key.DeleteValue(appName, false);
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox messageBox = new()
            {
                Title = "Error",
                Content = $"Failed to set startup: {ex.Message}",
                CloseButtonText = "OK",
            };

            _ = messageBox.ShowDialogAsync();
        }
    }

    private void StartupHyperlink_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    private void ToggleSwitch_Click(object sender, RoutedEventArgs e)
    {
        bool isChecked = NIconHideSwitch.IsChecked ?? false;

        MainWindow mainWindow = (MainWindow)Application.Current.MainWindow;

        if (!isChecked)
        {
            mainWindow.nIcon.Register();
        }
        else
        {
            mainWindow.nIcon.Unregister();
        }
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        var saveFileDialog = new SaveFileDialog
        {
            FileName = $"LumiSound_Settings_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}",
            DefaultExt = ".xml",
            Filter = "XML Files (*.xml)|*.xml|All Files (*.*)|*.*"
        };

        if (saveFileDialog.ShowDialog() == true)
        {
            try
            {
                SettingsManager.SaveSettings(saveFileDialog.FileName);

                MessageBox messageBox = new()
                {
                    Title = Application.Current.FindResource("ExportSuccessful")?.ToString() ?? "OK",
                    Content = Application.Current.FindResource("SettingsExportedSuccessfully")?.ToString() ?? "Exported.",
                    CloseButtonText = "OK",
                };

                _ = messageBox.ShowDialogAsync();
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Error exporting settings");

                MessageBox messageBox = new()
                {
                    Title = Application.Current.FindResource("ExportFailed")?.ToString() ?? "Error",
                    Content = Application.Current.FindResource("FailedToExportSettings")?.ToString() ?? ex.Message,
                    CloseButtonText = "OK",
                };

                _ = messageBox.ShowDialogAsync();
            }
        }
    }

    private async void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        var openFileDialog = new OpenFileDialog
        {
            DefaultExt = ".xml",
            Filter = "XML Files (*.xml)|*.xml|All Files (*.*)|*.*"
        };

        if (openFileDialog.ShowDialog() == true)
        {
            MessageBox confirmBox = new()
            {
                Title = Application.Current.FindResource("ImportSettings")?.ToString() ?? "Import",
                Content = Application.Current.FindResource("ImportSettingsWarning")?.ToString() ?? "Continue?",
                CloseButtonText = "No",
                SecondaryButtonText = "Yes",
            };

            var result = await confirmBox.ShowDialogAsync();

            if (result == Wpf.Ui.Controls.MessageBoxResult.Secondary)
            {
                try
                {
                    SettingsManager.RestoreSettings(openFileDialog.FileName);
                    SettingsManager.SaveSettings();

                    MessageBox messageBox = new()
                    {
                        Title = Application.Current.FindResource("ImportSuccessful")?.ToString() ?? "OK",
                        Content = Application.Current.FindResource("SettingsImportedSuccessfully")?.ToString() ?? "Imported.",
                        CloseButtonText = "OK",
                    };

                    _ = messageBox.ShowDialogAsync();

                    Application.Current.Shutdown();
                    var exePath = Environment.ProcessPath;
                    if (!string.IsNullOrEmpty(exePath))
                        Process.Start(exePath);
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Error importing settings");

                    MessageBox messageBox = new()
                    {
                        Title = Application.Current.FindResource("ImportFailed")?.ToString() ?? "Error",
                        Content = Application.Current.FindResource("FailedToImportSettings")?.ToString() ?? ex.Message,
                        CloseButtonText = "OK",
                    };

                    _ = messageBox.ShowDialogAsync();
                }
            }
        }
    }

    private async void ResetDefaults_Click(object sender, RoutedEventArgs e)
    {
        MessageBox confirmBox = new()
        {
            Title = Application.Current.TryFindResource("ResetDefaultsConfirmTitle")?.ToString() ?? "Reset",
            Content = Application.Current.TryFindResource("ResetDefaultsConfirmMsg")?.ToString() ?? "Restore defaults?",
            CloseButtonText = "No",
            SecondaryButtonText = "Yes",
        };

        var result = await confirmBox.ShowDialogAsync();
        if (result == Wpf.Ui.Controls.MessageBoxResult.Secondary)
        {
            SettingsManager.Current.ResetToDefaults();
            SettingsWindow.NavigateToPage(typeof(SystemPage));

            MessageBox doneBox = new()
            {
                Title = Application.Current.TryFindResource("ResetDefaultsConfirmTitle")?.ToString() ?? "Reset",
                Content = Application.Current.TryFindResource("ResetDefaultsDoneMsg")?.ToString() ?? "Done.",
                CloseButtonText = "OK",
            };
            _ = doneBox.ShowDialogAsync();
        }
    }

    private void AppFiltering_Click(object sender, RoutedEventArgs e)
    {
        SettingsWindow.NavigateToPage(typeof(AppFilteringPage));
    }
}
