using System.Windows;
using System.Windows.Media;
using AppLocker.Services;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;

namespace AppLocker.Views;

public partial class EnrollmentWindow : System.Windows.Window
{
    private readonly PresenceService _presenceService;
    private readonly FaceRecognitionService _faceRec;
    private bool _faceDetected;
    private Mat? _lastFrame;

    public EnrollmentWindow(PresenceService presenceService)
    {
        InitializeComponent();

        _presenceService = presenceService;
        _faceRec = _presenceService.FaceRec;

        if (!_presenceService.IsCameraActive)
        {
            _presenceService.Start();
            StatusText.Text = "Starting camera...";
        }

        _presenceService.OnCameraFrame += OnCameraFrame;
    }

    private void OnCameraFrame(Mat frame)
    {
        Dispatcher.Invoke(() =>
        {
            try
            {
                using var displayFrame = frame.Clone();

                var (hasFace, faceData, confidence) = _faceRec.DetectFace(displayFrame);
                if (hasFace && faceData != null)
                {
                    _faceDetected = true;
                    _lastFrame = frame.Clone();

                    int x1 = (int)faceData[0];
                    int y1 = (int)faceData[1];
                    int x2 = (int)faceData[2];
                    int y2 = (int)faceData[3];

                    Cv2.Rectangle(displayFrame, new OpenCvSharp.Point(x1, y1), new OpenCvSharp.Point(x2, y2),
                                  new Scalar(0, 255, 0), 2);

                    StatusText.Text = $"Face detected! Confidence: {confidence * 100:F0}%";
                    StatusText.Foreground = FindResource("AccentBrush") as Brush ?? Brushes.LimeGreen;
                    CaptureButton.IsEnabled = true;
                    PreviewOverlayText.Visibility = Visibility.Collapsed;
                }
                else
                {
                    _faceDetected = false;
                    StatusText.Text = "No face detected. Position your face in frame.";
                    StatusText.Foreground = FindResource("TextSecondaryBrush") as Brush ?? Brushes.Gray;
                    CaptureButton.IsEnabled = false;
                    PreviewOverlayText.Visibility = Visibility.Visible;
                }

                CameraPreview.Source = BitmapSourceConverter.ToBitmapSource(displayFrame);
            }
            catch { }
        });
    }

    private async void CaptureButton_Click(object sender, RoutedEventArgs e)
    {
        if (_lastFrame == null) return;

        CaptureButton.IsEnabled = false;
        StatusText.Text = "Saving face...";

        bool success = _presenceService.SaveEnrolledFace(_lastFrame);

        if (success)
        {
            StatusText.Text = "✅ Face enrolled successfully!";
            StatusText.Foreground = FindResource("AccentBrush") as Brush ?? Brushes.LimeGreen;
            await Task.Delay(1000);
            DialogResult = true;
            Close();
        }
        else
        {
            StatusText.Text = "❌ Failed to capture face. Try again.";
            StatusText.Foreground = FindResource("DangerBrush") as Brush ?? Brushes.Red;
            CaptureButton.IsEnabled = true;
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _presenceService.OnCameraFrame -= OnCameraFrame;
        _lastFrame?.Dispose();
    }
}
