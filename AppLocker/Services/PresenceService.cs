using OpenCvSharp;
using System.IO;
using System.Text.Json;
using AppLocker.Models;

namespace AppLocker.Services;

public class PresenceService : IDisposable
{
    private readonly CameraService _camera = new();
    private readonly FaceRecognitionService _faceRecognition = new();
    private readonly BluetoothService _bluetooth = new();

    private bool _running;
    private int _awayFrameCount;
    private CancellationTokenSource? _countdownCts;
    private bool _isCountingDown;
    private bool _paused;

    public bool IsCountingDown => _isCountingDown;
    public bool Paused { get => _paused; set => _paused = value; }

    public bool IsCameraActive => _camera.IsRunning;
    public bool IsBluetoothActive => _bluetooth.IsRunning;
    public bool IsFaceEnrolled => _faceRecognition.IsEnrolled;
    public int CurrentRssi => _bluetooth.CurrentRssi;
    public FaceRecognitionService FaceRec => _faceRecognition;

    public event Action? OnPresent;
    public event Action? OnAway;
    public event Action<int>? OnCountdownStarted;
    public event Action? OnCountdownCancelled;
    public event Action? OnShutdown;
    public event Action<Mat>? OnCameraFrame;
    public event Action<string>? OnError;
    public event Action<FailedAttempt>? OnFailedAttempt;

    public void InitializeFaceRec()
    {
        try
        {
            _faceRecognition.Initialize();
        }
        catch (Exception ex)
        {
            OnError?.Invoke($"Face recognition init failed: {ex.Message}");
        }
    }

    public void Start()
    {
        if (_running) return;

        InitializeFaceRec();

        if (App.Settings.CameraEnabled)
        {
            _camera.OnFrame += OnFrameCaptured;
            _camera.OnError += msg => OnError?.Invoke($"Camera: {msg}");
            _camera.Start();
        }

        if (App.Settings.BluetoothEnabled && !string.IsNullOrEmpty(App.Settings.BluetoothDeviceMac))
        {
            _bluetooth.TargetMac = App.Settings.BluetoothDeviceMac;
            _bluetooth.OnPresenceChanged += OnBtPresenceChanged;
            _bluetooth.Start();
        }

        _running = true;
    }

    public void Stop()
    {
        _running = false;
        _camera.Stop();
        _bluetooth.Stop();
        CancelCountdown();
    }

    private void OnFrameCaptured(Mat frame)
    {
        if (!_running || _paused || !_faceRecognition.IsInitialized) return;

        using var clonedFrame = frame.Clone();
        OnCameraFrame?.Invoke(clonedFrame);

        bool present = false;

        if (_faceRecognition.IsEnrolled)
        {
            present = _faceRecognition.IsUserPresent(clonedFrame);
        }
        else
        {
            var (hasFace, _, _) = _faceRecognition.DetectFace(clonedFrame);
            present = hasFace;
        }

        if (!present)
        {
            _awayFrameCount++;

            if (_awayFrameCount >= App.Settings.AwayDebounceFrames &&
                !_isCountingDown && App.Settings.CameraEnabled)
            {
                SaveFailedAttempt(clonedFrame);
                OnAway?.Invoke();
                StartCountdown();
            }
        }
        else
        {
            if (_awayFrameCount >= App.Settings.AwayDebounceFrames && _isCountingDown)
            {
                CancelCountdown();
            }
            _awayFrameCount = 0;
            OnPresent?.Invoke();
        }
    }

    private void OnBtPresenceChanged(bool connected)
    {
        if (!_running || _paused || !App.Settings.BluetoothEnabled) return;

        if (!connected && !_isCountingDown)
        {
            OnAway?.Invoke();
            StartCountdown();
        }
        else if (connected && _isCountingDown)
        {
            CancelCountdown();
        }
    }

    private void SaveFailedAttempt(Mat frame)
    {
        try
        {
            var timestamp = DateTime.Now;
            var filename = $"attempt_{timestamp:yyyyMMdd_HHmmss}.jpg";
            var path = Path.Combine(App.AttemptsPath, filename);

            frame.ImWrite(path);

            var attempt = new FailedAttempt
            {
                Timestamp = timestamp,
                ImagePath = path
            };

            var logPath = Path.Combine(App.AttemptsPath, "log.json");
            List<FailedAttempt> attempts;
            if (File.Exists(logPath))
            {
                var json = File.ReadAllText(logPath);
                attempts = JsonSerializer.Deserialize<List<FailedAttempt>>(json) ?? new();
            }
            else
            {
                attempts = new();
            }

            attempts.Add(attempt);
            File.WriteAllText(logPath, JsonSerializer.Serialize(attempts, new JsonSerializerOptions { WriteIndented = true }));

            OnFailedAttempt?.Invoke(attempt);
        }
        catch { }
    }

    public void StartCountdown()
    {
        if (_isCountingDown) return;
        _isCountingDown = true;

        _countdownCts = new CancellationTokenSource();
        var seconds = App.Settings.CountdownSeconds;
        OnCountdownStarted?.Invoke(seconds);

        Task.Run(() => CountdownLoop(seconds, _countdownCts.Token));
    }

    private void CountdownLoop(int seconds, CancellationToken ct)
    {
        for (int i = seconds; i > 0; i--)
        {
            if (ct.IsCancellationRequested) return;
            Thread.Sleep(1000);
        }

        if (!ct.IsCancellationRequested)
        {
            _isCountingDown = false;
            OnShutdown?.Invoke();
            ShutdownService.Shutdown();
        }
    }

    public void CancelCountdown()
    {
        if (!_isCountingDown) return;

        _countdownCts?.Cancel();
        _countdownCts?.Dispose();
        _countdownCts = null;
        _isCountingDown = false;
        _awayFrameCount = 0;

        OnCountdownCancelled?.Invoke();
    }

    public Mat? CaptureFrame()
    {
        return _camera.GetLatestFrame();
    }

    public bool SaveEnrolledFace(Mat frame)
    {
        return _faceRecognition.EnrollFace(frame);
    }

    public void Dispose()
    {
        Stop();
        _camera.Dispose();
        _faceRecognition.Dispose();
        _bluetooth.Dispose();
    }
}
