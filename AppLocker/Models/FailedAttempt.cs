namespace AppLocker.Models;

public class FailedAttempt
{
    public DateTime Timestamp { get; set; }
    public string ImagePath { get; set; } = "";
}
