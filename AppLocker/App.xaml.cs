using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using AppLocker.Models;
using AppLocker.Services;
using AppLocker.Views;
using Hardcodet.Wpf.TaskbarNotification;

namespace AppLocker;

public partial class App : Application
{
    public static AppSettings Settings { get; private set; } = new();
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "AppLocker", "settings.json");

    private TaskbarIcon? _trayIcon;
    private PresenceService? _presenceService;
    private MainWindow? _settingsWindow;
    private CountdownWindow? _activeCountdownWindow;

    public static string AppDataPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppLocker");

    public static string AttemptsPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppLocker", "Attempts");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Directory.CreateDirectory(AppDataPath);
        Directory.CreateDirectory(AttemptsPath);
        LoadSettings();

        _presenceService = new PresenceService();
        _presenceService.OnCountdownStarted += OnCountdownStarted;
        _presenceService.OnCountdownCancelled += OnCountdownCancelled;
        _presenceService.OnShutdown += OnShutdown;
        _presenceService.OnAway += OnAway;
        _presenceService.OnPresent += OnPresent;

        SetupTrayIcon();

        if (!Settings.StartMinimized)
        {
            ShowSettingsWindow();
        }

        _presenceService.Start();
    }

    private void SetupTrayIcon()
    {
        _trayIcon = new TaskbarIcon
        {
            ToolTipText = "AppLocker - Monitoring",
            Visibility = Visibility.Visible
        };

        UpdateTrayIcon(AppLockerStatus.Monitoring);

        var contextMenu = new ContextMenu();
        var openItem = new MenuItem { Header = "Open Settings" };
        openItem.Click += (_, _) => ShowSettingsWindow();
        contextMenu.Items.Add(openItem);

        var logItem = new MenuItem { Header = "View Attempts Log" };
        logItem.Click += (_, _) => new AttemptsLogWindow().Show();
        contextMenu.Items.Add(logItem);

        contextMenu.Items.Add(new Separator());

        var toggleItem = new MenuItem { Header = "Pause Monitoring" };
        toggleItem.Click += (_, _) =>
        {
            _presenceService!.Paused = !_presenceService.Paused;
            toggleItem.Header = _presenceService.Paused ? "Resume Monitoring" : "Pause Monitoring";
            UpdateTrayIcon(_presenceService.Paused ? AppLockerStatus.Paused : AppLockerStatus.Monitoring);
        };
        contextMenu.Items.Add(toggleItem);

        contextMenu.Items.Add(new Separator());

        var quitItem = new MenuItem { Header = "Quit" };
        quitItem.Click += (_, _) => ShutdownApp();
        contextMenu.Items.Add(quitItem);

        _trayIcon.ContextMenu = contextMenu;
    }

    private enum AppLockerStatus { Monitoring, Countdown, Away, Paused }

    private void UpdateTrayIcon(AppLockerStatus status)
    {
        if (_trayIcon == null) return;
        using var bmp = new Bitmap(16, 16);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);

        var color = status switch
        {
            AppLockerStatus.Monitoring => Color.LimeGreen,
            AppLockerStatus.Countdown => Color.Orange,
            AppLockerStatus.Away => Color.Red,
            AppLockerStatus.Paused => Color.Gray,
            _ => Color.LimeGreen
        };

        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, 1, 1, 14, 14);
        var oldIcon = _trayIcon.Icon;
        var hIcon = bmp.GetHicon();
        var temp = Icon.FromHandle(hIcon);
        _trayIcon.Icon = (Icon)temp.Clone();
        temp.Dispose();
        oldIcon?.Dispose();
    }

    private void ShowSettingsWindow()
    {
        if (_settingsWindow != null)
        {
            _settingsWindow.Activate();
            return;
        }
        _settingsWindow = new MainWindow(_presenceService!);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    private void OnCountdownStarted(int seconds)
    {
        Dispatcher.Invoke(() =>
        {
            UpdateTrayIcon(AppLockerStatus.Countdown);
            _trayIcon!.ToolTipText = $"AppLocker - Locking in {seconds}s";

            _activeCountdownWindow = new CountdownWindow(seconds);
            _activeCountdownWindow.Closed += (_, _) =>
            {
                _activeCountdownWindow = null;
                if (_presenceService!.IsCountingDown)
                    _presenceService.CancelCountdown();
            };
            _activeCountdownWindow.Show();
        });
    }

    private void OnCountdownCancelled()
    {
        Dispatcher.Invoke(() =>
        {
            if (_activeCountdownWindow != null)
            {
                _activeCountdownWindow.Close();
                _activeCountdownWindow = null;
            }
            UpdateTrayIcon(AppLockerStatus.Monitoring);
            _trayIcon!.ToolTipText = "AppLocker - Monitoring";
        });
    }

    private void OnShutdown()
    {
        Dispatcher.Invoke(() =>
        {
            UpdateTrayIcon(AppLockerStatus.Away);
            _trayIcon!.ToolTipText = "AppLocker - Shutting down...";
        });
    }

    private void OnAway()
    {
        Dispatcher.Invoke(() =>
        {
            _trayIcon!.ToolTipText = "AppLocker - No face detected";
        });
    }

    private void OnPresent()
    {
        Dispatcher.Invoke(() =>
        {
            _trayIcon!.ToolTipText = "AppLocker - Monitoring";
        });
    }

    private void ShutdownApp()
    {
        _presenceService?.Stop();
        _trayIcon?.Dispose();
        Shutdown();
    }

    private void LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                Settings = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch { Settings = new AppSettings(); }
    }

    public static void SaveSettings()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(Settings, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(SettingsPath, json);
    }
}
