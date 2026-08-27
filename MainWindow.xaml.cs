using System.Windows;
using System.Windows.Media.Imaging;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;

namespace VisionInspection;

public partial class MainWindow : System.Windows.Window
{
    private VideoCapture? _capture;
    private CancellationTokenSource? _cts;
    private Task? _captureTask;
    private int _pendingFrame;

    public MainWindow()
    {
        InitializeComponent();
    }

    private void StartButton_Click(object sender, RoutedEventArgs e)
    {
        if (_captureTask is { IsCompleted: false })
        {
            return;
        }

        var capture = OpenC270();
        if (!capture.IsOpened())
        {
            capture.Dispose();
            MessageBox.Show(
                "C270 を開けませんでした。USB接続と他アプリの使用状況を確認してください。",
                "Camera Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        capture.FrameWidth = 1280;
        capture.FrameHeight = 720;
        capture.Fps = 30;

        _capture = capture;
        _cts = new CancellationTokenSource();
        _pendingFrame = 0;
        _captureTask = Task.Run(() => CaptureLoop(_cts.Token));

        StartButton.IsEnabled = false;
        StopButton.IsEnabled = true;
    }

    private void StopButton_Click(object sender, RoutedEventArgs e)
    {
        StopCamera();
    }

    private void Window_Closed(object sender, EventArgs e)
    {
        StopCamera();
    }

    private static VideoCapture OpenC270()
    {
        var capture = new VideoCapture(0, VideoCaptureAPIs.DSHOW);
        if (capture.IsOpened())
        {
            return capture;
        }

        capture.Dispose();
        return new VideoCapture(0, VideoCaptureAPIs.MSMF);
    }

    private void CaptureLoop(CancellationToken token)
    {
        using var frame = new Mat();

        while (!token.IsCancellationRequested)
        {
            var capture = _capture;
            if (capture is null || !capture.IsOpened())
            {
                break;
            }

            if (!capture.Read(frame) || frame.Empty())
            {
                continue;
            }

            if (Interlocked.CompareExchange(ref _pendingFrame, 1, 0) != 0)
            {
                continue;
            }

            WriteableBitmap bitmap = frame.ToWriteableBitmap();
            bitmap.Freeze();

            try
            {
                Dispatcher.BeginInvoke(() =>
                {
                    try
                    {
                        CameraImage.Source = bitmap;
                    }
                    finally
                    {
                        Interlocked.Exchange(ref _pendingFrame, 0);
                    }
                });
            }
            catch (Exception)
            {
                Interlocked.Exchange(ref _pendingFrame, 0);
                break;
            }
        }
    }

    private void StopCamera()
    {
        _cts?.Cancel();
        _capture?.Release();

        try
        {
            _captureTask?.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
        }

        _capture?.Dispose();
        _capture = null;
        _cts?.Dispose();
        _cts = null;
        _captureTask = null;
        _pendingFrame = 0;

        CameraImage.Source = null;
        StartButton.IsEnabled = true;
        StopButton.IsEnabled = false;
    }
}
