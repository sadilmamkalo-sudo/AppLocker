using OpenCvSharp;
using OpenCvSharp.Dnn;
using System.IO;
using System.Text.Json;

namespace AppLocker.Services;

public class FaceRecognitionService : IDisposable
{
    private Net? _yuNet;
    private Net? _sFace;
    private Mat? _enrolledFeature;
    private bool _initialized;

    private static readonly string ModelsDir = Path.Combine(App.AppDataPath, "Models");
    private static readonly string YuNetPath = Path.Combine(ModelsDir, "yunet.onnx");
    private static readonly string SFacePath = Path.Combine(ModelsDir, "sface.onnx");

    private const int YuNetInputSize = 320;
    private const int YuNetMaxDetections = 5000;

    private const float ScoreThreshold = 0.8f;
    private const float NmsThreshold = 0.3f;

    public bool IsInitialized => _initialized;
    public bool IsEnrolled => _enrolledFeature != null;

    public FaceRecognitionService()
    {
        Directory.CreateDirectory(ModelsDir);
    }

    public void Initialize()
    {
        try
        {
            if (!File.Exists(YuNetPath))
                DownloadModel("yunet.onnx",
                    "https://github.com/opencv/opencv_zoo/raw/main/models/face_detection_yunet/face_detection_yunet_2023mar.onnx",
                    YuNetPath);

            if (!File.Exists(SFacePath))
                DownloadModel("sface.onnx",
                    "https://github.com/opencv/opencv_zoo/raw/main/models/face_recognition_sface/face_recognition_sface_2021dec.onnx",
                    SFacePath);

            _yuNet = CvDnn.ReadNetFromOnnx(YuNetPath);
            _yuNet!.SetPreferableTarget(Target.CPU);

            _sFace = CvDnn.ReadNetFromOnnx(SFacePath);
            _sFace!.SetPreferableTarget(Target.CPU);

            LoadEnrolledFace();
            _initialized = true;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to initialize face recognition: {ex.Message}", ex);
        }
    }

    private static void DownloadModel(string name, string url, string destPath)
    {
        if (File.Exists(destPath)) return;
        using var client = new System.Net.Http.HttpClient();
        client.Timeout = TimeSpan.FromMinutes(5);
        var task = Task.Run(async () =>
        {
            var response = await client.GetAsync(url);
            response.EnsureSuccessStatusCode();
            using var fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None);
            await response.Content.CopyToAsync(fs);
        });
        task.GetAwaiter().GetResult();
    }

    public (bool hasFace, float[]? faceData, float confidence) DetectFace(Mat frame)
    {
        if (!_initialized || _yuNet == null)
            return (false, null, 0);

        try
        {
            var inputBlob = CvDnn.BlobFromImage(frame, 1.0 / 128.0,
                new Size(YuNetInputSize, YuNetInputSize),
                new Scalar(128, 128, 128), swapRB: true, crop: false);

            _yuNet.SetInput(inputBlob);
            using var output = _yuNet.Forward();

            if (output == null || output.Empty() || output.Size(2) == 0)
                return (false, null, 0);

            int numDetections = output.Size(2);
            int numValues = output.Size(1);

            var data = new float[numDetections * numValues];
            output.GetArray(out data);

            for (int i = 0; i < numDetections; i++)
            {
                float confidence = data[i * numValues + 4];
                if (confidence < ScoreThreshold) continue;

                int classId = (int)data[i * numValues + 5];
                if (classId != 0) continue;

                var faceData = new float[numValues];
                Array.Copy(data, i * numValues, faceData, 0, numValues);

                float x1 = faceData[0];
                float y1 = faceData[1];
                float x2 = faceData[2];
                float y2 = faceData[3];
                float scaleX = (float)frame.Width / YuNetInputSize;
                float scaleY = (float)frame.Height / YuNetInputSize;

                faceData[0] = x1 * scaleX;
                faceData[1] = y1 * scaleY;
                faceData[2] = x2 * scaleX;
                faceData[3] = y2 * scaleY;
                for (int j = 6; j < numValues; j += 2)
                {
                    faceData[j] *= scaleX;
                    faceData[j + 1] *= scaleY;
                }

                return (true, faceData, confidence);
            }

            return (false, null, 0);
        }
        catch
        {
            return (false, null, 0);
        }
    }

    public Mat? ExtractFeature(Mat frame, float[] faceData)
    {
        if (!_initialized || _sFace == null) return null;

        try
        {
            var alignedFace = AlignFace(frame, faceData);
            if (alignedFace == null) return null;

            var inputBlob = CvDnn.BlobFromImage(alignedFace, 1.0, new Size(112, 96),
                new Scalar(0, 0, 0), swapRB: false, crop: false);

            _sFace.SetInput(inputBlob);
            using var featureMat = _sFace.Forward();

            if (featureMat == null || featureMat.Empty())
            {
                alignedFace.Dispose();
                return null;
            }

            var result = featureMat.Clone();
            alignedFace.Dispose();
            return result;
        }
        catch
        {
            return null;
        }
    }

    private Mat? AlignFace(Mat frame, float[] faceData)
    {
        try
        {
            float x1 = faceData[0];
            float y1 = faceData[1];
            float x2 = faceData[2];
            float y2 = faceData[3];

            int left = Math.Max(0, (int)x1);
            int top = Math.Max(0, (int)y1);
            int width = Math.Min((int)(x2 - x1), frame.Width - left);
            int height = Math.Min((int)(y2 - y1), frame.Height - top);

            if (width <= 0 || height <= 0) return null;

            using var faceRoi = new Mat(frame, new Rect(left, top, width, height));
            var resized = new Mat();
            Cv2.Resize(faceRoi, resized, new Size(112, 96));
            return resized;
        }
        catch
        {
            return null;
        }
    }

    public float MatchFeatures(Mat feature1, Mat feature2)
    {
        if (feature1 == null || feature2 == null) return 0;

        try
        {
            var v1 = new float[feature1.Total()];
            var v2 = new float[feature2.Total()];
            feature1.GetArray(out v1);
            feature2.GetArray(out v2);

            return CosineSimilarity(v1, v2);
        }
        catch
        {
            return 0;
        }
    }

    private static float CosineSimilarity(float[] v1, float[] v2)
    {
        double dot = 0, n1 = 0, n2 = 0;
        for (int i = 0; i < v1.Length; i++)
        {
            dot += v1[i] * v2[i];
            n1 += v1[i] * v1[i];
            n2 += v2[i] * v2[i];
        }
        if (n1 < 1e-10 || n2 < 1e-10) return 0;
        return (float)(dot / (Math.Sqrt(n1) * Math.Sqrt(n2)));
    }

    public bool IsUserPresent(Mat frame)
    {
        if (!_initialized || !IsEnrolled || _enrolledFeature == null) return false;

        var (hasFace, faceData, _) = DetectFace(frame);
        if (!hasFace || faceData == null) return false;

        using var feature = ExtractFeature(frame, faceData);
        if (feature == null) return false;

        float similarity = MatchFeatures(feature, _enrolledFeature);
        return similarity >= App.Settings.FaceRecognitionThreshold;
    }

    public bool EnrollFace(Mat frame)
    {
        try
        {
            var (hasFace, faceData, _) = DetectFace(frame);
            if (!hasFace || faceData == null) return false;

            using var feature = ExtractFeature(frame, faceData);
            if (feature == null) return false;

            var values = new float[feature.Total()];
            feature.GetArray(out values);
            var json = JsonSerializer.Serialize(values);

            var path = Path.Combine(App.AppDataPath, "enrolled_face.json");
            File.WriteAllText(path, json);

            _enrolledFeature = feature.Clone();
            App.Settings.EnrolledFacePath = path;
            App.SaveSettings();

            return true;
        }
        catch
        {
            return false;
        }
    }

    private void LoadEnrolledFace()
    {
        try
        {
            var path = App.Settings.EnrolledFacePath;
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var values = JsonSerializer.Deserialize<float[]>(json);
                if (values != null && values.Length > 0)
                {
                    _enrolledFeature = new Mat(1, values.Length, MatType.CV_32F);
                    _enrolledFeature.SetArray(values);
                }
            }
        }
        catch { _enrolledFeature = null; }
    }

    public void Dispose()
    {
        _yuNet?.Dispose();
        _sFace?.Dispose();
        _enrolledFeature?.Dispose();
    }
}
