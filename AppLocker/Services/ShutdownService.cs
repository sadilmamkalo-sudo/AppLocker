using System.Diagnostics;

namespace AppLocker.Services;

public static class ShutdownService
{
    public static void Shutdown()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "shutdown",
                Arguments = "/s /t 0 /f",
                CreateNoWindow = true,
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"Failed to shutdown: {ex.Message}\n\nPlease shutdown manually.",
                "AppLocker - Shutdown Failed",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Warning);
        }
    }

    public static void CancelShutdown()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "shutdown",
                Arguments = "/a",
                CreateNoWindow = true,
                UseShellExecute = true
            });
        }
        catch { }
    }
}
