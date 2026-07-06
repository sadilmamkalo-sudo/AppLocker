using OpenCvSharp;

namespace AppLocker.Services;

public class CameraService : IDisposable
{
    private VideoCapture? _capture;
    private Thread? _captureThread;
    private bool _running;
    private Mat? _latestFrame;
    private readonly object _frameLock = new();

    public event Action<Mat>? OnFrame;
    public event Action<string>? OnError;

    public int CameraIndex { get; set; } = 0;
    public bool IsRunning => _running;

    public bool Start()
    {
        try
        {
            _capture = new VideoCapture(CameraIndex);
            if (!_capture.IsOpened())
            {
                OnError?.Invoke("Could not open camera.");
                return false;
            }

            _running = true;
            _captureThread = new Thread(CaptureLoop) { IsBackground = true };
            _captureThread.Start();
            return true;
        }
        catch (Exception ex)
        {
            OnError?.Invoke($"Camera error: {ex.Message}");
            return false;
        }
    }

    public void Stop()
    {
        _running = false;
        _captureThread?.Join(1000);
        _capture?.Release();
        _capture?.Dispose();
        _capture = null;
    }

    public Mat? GetLatestFrame()
    {
        lock (_frameLock)
        {
            return _latestFrame?.Clone();
        }
    }

    private void CaptureLoop()
    {
        using var frame = new Mat();
        while (_running)
        {
            try
            {
                if (_capture == null || !_capture.IsOpened()) break;

                if (_capture.Read(frame) && !frame.Empty())
                {
                    lock (_frameLock)
                    {
                        _latestFrame?.Dispose();
                        _latestFrame = frame.Clone();
                    }
                    OnFrame?.Invoke(frame);
                }
            }
            catch
            {
                Thread.Sleep(100);
            }
            Thread.Sleep(App.Settings.FaceDetectionIntervalMs);
        }
    }

    public void Dispose()
    {
        Stop();
    }
}
