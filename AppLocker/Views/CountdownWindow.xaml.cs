using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace AppLocker.Views;

public partial class CountdownWindow : Window
{
    private readonly int _totalSeconds;
    private int _remainingSeconds;
    private readonly DispatcherTimer _timer;

    public CountdownWindow(int seconds)
    {
        InitializeComponent();

        _totalSeconds = seconds;
        _remainingSeconds = seconds;

        LoadBackgroundImage();
        UpdateDisplay();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += OnTick;
        _timer.Start();

        MouseMove += OnMouseMove;
    }

    private void LoadBackgroundImage()
    {
        var path = App.Settings.CountdownImagePath;
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            try
            {
                var img = new BitmapImage();
                img.BeginInit();
                img.UriSource = new Uri(path);
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.EndInit();
                BackgroundImage.Source = img;
            }
            catch { }
        }
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _remainingSeconds--;
        UpdateDisplay();

        if (_remainingSeconds <= 0)
        {
            _timer.Stop();
            Close();
        }
    }

    private void UpdateDisplay()
    {
        var ts = TimeSpan.FromSeconds(_remainingSeconds);
        CountdownText.Text = $"{ts.Minutes:D2}:{ts.Seconds:D2}";

        double progress = (double)_remainingSeconds / _totalSeconds;
        ProgressBar.Width = 300 * progress;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        CancelButton.Visibility = Visibility.Visible;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        _timer.Stop();
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _timer.Stop();
    }
}
