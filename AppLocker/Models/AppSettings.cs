namespace AppLocker.Models;

public class AppSettings
{
    public bool CameraEnabled { get; set; } = true;
    public bool BluetoothEnabled { get; set; } = false;
    public string CountdownImagePath { get; set; } = "";
    public string EnrolledFacePath { get; set; } = "";
    public string BluetoothDeviceMac { get; set; } = "";
    public int BluetoothThresholdRssi { get; set; } = -70;
    public int CountdownSeconds { get; set; } = 30;
    public int FaceDetectionIntervalMs { get; set; } = 500;
    public double FaceRecognitionThreshold { get; set; } = 0.6;
    public int AwayDebounceFrames { get; set; } = 6;
    public bool IsDarkTheme { get; set; } = true;
    public bool StartMinimized { get; set; } = false;
}
