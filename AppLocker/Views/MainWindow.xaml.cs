using System.IO;
using System.Windows;
using System.Windows.Media;
using AppLocker.Services;

namespace AppLocker.Views;

public partial class MainWindow : Window
{
    private readonly PresenceService _presenceService;

    public MainWindow(PresenceService presenceService)
    {
        InitializeComponent();

        _presenceService = presenceService;
        _presenceService.OnCameraFrame += OnCameraFrame;
        _presenceService.OnFailedAttempt += OnFailedAttempt;

        LoadSettings();
        UpdateTheme();
        RefreshBtDevices();
    }

    private void LoadSettings()
    {
        var s = App.Settings;
        CameraToggle.IsChecked = s.CameraEnabled;
        BluetoothToggle.IsChecked = s.BluetoothEnabled;
        ThemeToggle.IsChecked = s.IsDarkTheme;
        ThemeLabel.Text = s.IsDarkTheme ? "Dark Mode" : "Light Mode";

        if (!string.IsNullOrEmpty(s.CountdownImagePath) && File.Exists(s.CountdownImagePath))
            ImagePathText.Text = Path.GetFileName(s.CountdownImagePath);

        if (!string.IsNullOrEmpty(s.EnrolledFacePath) && File.Exists(s.EnrolledFacePath))
        {
            FaceStatusText.Text = "✅ Face enrolled";
            FaceStatusText.Foreground = FindResource("AccentBrush") as Brush ?? Brushes.LimeGreen;
        }

        UpdateAttemptsCount();
    }

    private void UpdateTheme()
    {
        bool dark = App.Settings.IsDarkTheme;

        var bgColor = dark ? (Color)FindResource("DarkBg") : (Color)FindResource("LightBg");
        var surfaceColor = dark ? (Color)FindResource("DarkSurface") : (Color)FindResource("LightSurface");
        var textColor = dark ? (Color)FindResource("DarkText") : (Color)FindResource("LightText");
        var textSecColor = dark ? (Color)FindResource("DarkTextSecondary") : (Color)FindResource("LightTextSecondary");
        var borderColor = dark ? (Color)FindResource("DarkBorder") : (Color)FindResource("LightBorder");
        var accentColor = dark ? (Color)FindResource("DarkAccent") : (Color)FindResource("LightAccent");

        var bg = FindResource("BgBrush") as SolidColorBrush;
        var surface = FindResource("SurfaceBrush") as SolidColorBrush;
        var text = FindResource("TextBrush") as SolidColorBrush;
        var textSec = FindResource("TextSecondaryBrush") as SolidColorBrush;
        var border = FindResource("BorderBrush") as SolidColorBrush;
        var accent = FindResource("AccentBrush") as SolidColorBrush;

        if (bg != null) bg.Color = bgColor;
        if (surface != null) surface.Color = surfaceColor;
        if (text != null) text.Color = textColor;
        if (textSec != null) textSec.Color = textSecColor;
        if (border != null) border.Color = borderColor;
        if (accent != null) accent.Color = accentColor;

        Background = new SolidColorBrush(bgColor);
    }

    private void RefreshBtDevices()
    {
        BtDeviceCombo.Items.Clear();
        var btService = new BluetoothService();
        var devices = btService.GetPairedDevices();
        btService.Dispose();

        if (devices.Count == 0)
        {
            BtDeviceCombo.Items.Add(new { Name = "No paired devices found", Mac = "" });
        }
        else
        {
            foreach (var device in devices)
            {
                BtDeviceCombo.Items.Add(new { Name = $"{device.Item1} ({device.Item2})", Mac = device.Item2 });
            }
        }
    }

    private void OnCameraFrame(OpenCvSharp.Mat frame)
    {
        Dispatcher.Invoke(() =>
        {
            CameraStatus.Fill = FindResource("AccentBrush") as Brush ?? Brushes.LimeGreen;
            CameraStatusText.Text = "Active";
        });
    }

    private void OnFailedAttempt(Models.FailedAttempt attempt)
    {
        Dispatcher.Invoke(() => UpdateAttemptsCount());
    }

    private void UpdateAttemptsCount()
    {
        var logPath = Path.Combine(App.AttemptsPath, "log.json");
        if (File.Exists(logPath))
        {
            try
            {
                var json = File.ReadAllText(logPath);
                var attempts = System.Text.Json.JsonSerializer.Deserialize<List<Models.FailedAttempt>>(json);
                int count = attempts?.Count ?? 0;
                AttemptsCountText.Text = $"{count} attempt(s) recorded";
            }
            catch { AttemptsCountText.Text = "0 attempts recorded"; }
        }
    }

    private void CameraToggle_Checked(object sender, RoutedEventArgs e)
    {
        App.Settings.CameraEnabled = true;
        App.SaveSettings();
        _presenceService.Start();
    }

    private void CameraToggle_Unchecked(object sender, RoutedEventArgs e)
    {
        App.Settings.CameraEnabled = false;
        App.SaveSettings();
    }

    private void BluetoothToggle_Checked(object sender, RoutedEventArgs e)
    {
        App.Settings.BluetoothEnabled = true;
        App.SaveSettings();

        if (BtDeviceCombo.SelectedItem != null)
        {
            var mac = (string)BtDeviceCombo.SelectedItem.GetType().GetProperty("Mac")?.GetValue(BtDeviceCombo.SelectedItem)!;
            if (!string.IsNullOrEmpty(mac))
            {
                App.Settings.BluetoothDeviceMac = mac;
                App.SaveSettings();
            }
        }
    }

    private void BluetoothToggle_Unchecked(object sender, RoutedEventArgs e)
    {
        App.Settings.BluetoothEnabled = false;
        App.SaveSettings();
    }

    private void ThemeToggle_Checked(object sender, RoutedEventArgs e)
    {
        App.Settings.IsDarkTheme = true;
        ThemeLabel.Text = "Dark Mode";
        App.SaveSettings();
        UpdateTheme();
    }

    private void ThemeToggle_Unchecked(object sender, RoutedEventArgs e)
    {
        App.Settings.IsDarkTheme = false;
        ThemeLabel.Text = "Light Mode";
        App.SaveSettings();
        UpdateTheme();
    }

    private async void EnrollButton_Click(object sender, RoutedEventArgs e)
    {
        _presenceService.InitializeFaceRec();

        if (!_presenceService.FaceRec.IsInitialized)
        {
            MessageBox.Show("Face recognition failed to initialize.\nCheck internet connection for model download.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (!App.Settings.CameraEnabled)
        {
            MessageBox.Show("Please enable the camera in settings first.", "Camera Required", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var enrollWindow = new EnrollmentWindow(_presenceService);
        var result = enrollWindow.ShowDialog();

        if (result == true)
        {
            FaceStatusText.Text = "✅ Face enrolled";
            FaceStatusText.Foreground = FindResource("AccentBrush") as Brush ?? Brushes.LimeGreen;
        }
    }

    private void ChooseImage_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Image files (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp",
            Title = "Select Countdown Background Image"
        };

        if (dialog.ShowDialog() == true)
        {
            App.Settings.CountdownImagePath = dialog.FileName;
            App.SaveSettings();
            ImagePathText.Text = Path.GetFileName(dialog.FileName);
        }
    }

    private void ViewLog_Click(object sender, RoutedEventArgs e)
    {
        var logWindow = new AttemptsLogWindow();
        logWindow.Show();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _presenceService.OnCameraFrame -= OnCameraFrame;
        _presenceService.OnFailedAttempt -= OnFailedAttempt;
    }
}
