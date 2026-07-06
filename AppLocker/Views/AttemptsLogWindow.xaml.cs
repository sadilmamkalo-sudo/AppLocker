using System.IO;
using System.Windows;
using AppLocker.Models;

namespace AppLocker.Views;

public partial class AttemptsLogWindow : Window
{
    public AttemptsLogWindow()
    {
        InitializeComponent();
        LoadAttempts();
    }

    private void LoadAttempts()
    {
        var logPath = Path.Combine(App.AttemptsPath, "log.json");
        if (!File.Exists(logPath))
        {
            CountText.Text = "No attempts recorded";
            return;
        }

        try
        {
            var json = File.ReadAllText(logPath);
            var attempts = System.Text.Json.JsonSerializer.Deserialize<List<FailedAttempt>>(json);

            if (attempts != null && attempts.Count > 0)
            {
                attempts.Reverse();
                AttemptsList.ItemsSource = attempts;
                CountText.Text = $"{attempts.Count} attempt(s) recorded";
            }
            else
            {
                CountText.Text = "No attempts recorded";
            }
        }
        catch
        {
            CountText.Text = "Error reading log";
        }
    }

    private void ClearAll_Click(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(
            "Delete all recorded attempts?",
            "Clear Log",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes) return;

        try
        {
            var logPath = Path.Combine(App.AttemptsPath, "log.json");
            if (File.Exists(logPath)) File.Delete(logPath);

            if (Directory.Exists(App.AttemptsPath))
            {
                foreach (var file in Directory.GetFiles(App.AttemptsPath, "attempt_*.jpg"))
                {
                    File.Delete(file);
                }
            }

            AttemptsList.ItemsSource = null;
            CountText.Text = "0 attempts";
        }
        catch { }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            System.Diagnostics.Process.Start("explorer.exe", App.AttemptsPath);
        }
        catch { }
    }
}
