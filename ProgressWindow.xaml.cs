using System.IO;
using System.Windows;
using System.Windows.Media;
using DatasetPreparationTool.Services;

namespace DatasetPreparationTool;

public partial class ProgressWindow : Window
{
    private readonly PythonDatasetService _service = new();
    private readonly string _tempConfigPath;
    private bool _finished;

    public ProgressWindow(string sourceDir, string outputDir, string tempConfigPath)
    {
        InitializeComponent();
        _tempConfigPath = tempConfigPath;

        TrySetWindowIcon();

        _service.ProgressChanged += OnProgressChanged;
        _service.LogReceived += OnLogReceived;
        _service.Completed += OnCompleted;
        _service.Failed += OnFailed;

        Loaded += async (_, _) =>
        {
            FitToWorkArea();

            try
            {
                var cancelFile = Path.Combine(Path.GetTempPath(), $"dataset-cancel-{Guid.NewGuid():N}.flag");
                _service.Start(sourceDir, outputDir, tempConfigPath, cancelFile);
            }
            catch (Exception ex)
            {
                AppendLog(ex.Message);
                StatusText.Text = "Failed to start";
                CancelButton.IsEnabled = false;
                CloseButton.IsEnabled = true;
                MessageBox.Show(this, ex.Message, "Startup Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }

            await Task.CompletedTask;
        };

        Closed += (_, _) =>
        {
            _service.Dispose();
            TryDeleteTempConfig();
        };
    }

    private void FitToWorkArea()
    {
        var area = SystemParameters.WorkArea;

        var height = Math.Min(Height, area.Height);
        var width = Math.Min(Width, area.Width);

        if (height < Height || Top < area.Top || Top + Height > area.Bottom)
        {
            Height = height;
            Top = area.Top + (area.Height - height) / 2;
        }

        if (width < Width || Left < area.Left || Left + Width > area.Right)
        {
            Width = width;
            Left = area.Left + (area.Width - width) / 2;
        }
    }

    private static ImageSource LoadIcon(string path)
    {
        using var stream = File.OpenRead(path);
        var decoder = new System.Windows.Media.Imaging.IconBitmapDecoder(
            stream,
            System.Windows.Media.Imaging.BitmapCreateOptions.None,
            System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
        return decoder.Frames[0];
    }

    private void TrySetWindowIcon()
    {
        if (!File.Exists(AppPaths.IconPath))
        {
            return;
        }

        try
        {
            Icon = LoadIcon(AppPaths.IconPath);
        }
        catch
        {
            // A malformed icon should never stop the progress window from opening.
        }
    }

    private void OnProgressChanged(int done, int total)
    {
        Dispatcher.Invoke(() =>
        {
            if (total > 0)
            {
                ProgressBar.IsIndeterminate = false;
                ProgressBar.Maximum = total;
                ProgressBar.Value = done;
                PercentText.Text = $"{(int)Math.Round(done * 100.0 / total)}%";
            }

            StatusText.Text = $"Processing {done} / {total} images";
        });
    }

    private void OnLogReceived(string message)
    {
        Dispatcher.Invoke(() => AppendLog(message));
    }

    private void OnCompleted(bool success)
    {
        Dispatcher.Invoke(() =>
        {
            if (success)
            {
                Finish("Complete", true);
                return;
            }

            var cancelled = StatusText.Text.StartsWith("Cancelling", StringComparison.OrdinalIgnoreCase);
            Finish(cancelled ? "Cancelled" : "Failed", false);

            if (!cancelled)
            {
                MessageBox.Show(this, "Dataset creation failed. See the log for details.", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        });
    }

    private void OnFailed(string message)
    {
        Dispatcher.Invoke(() =>
        {
            AppendLog(message);
            if (!_finished)
            {
                Finish("Failed", false);
                MessageBox.Show(this, "Dataset creation failed. See the log for details.", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        });
    }

    private void Finish(string status, bool success)
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        StatusText.Text = status;
        RunStateText.Text = success ? "COMPLETE" : status.ToUpperInvariant();
        CancelButton.IsEnabled = false;
        CloseButton.IsEnabled = true;

        if (success)
        {
            ProgressBar.IsIndeterminate = false;
            ProgressBar.Maximum = ProgressBar.Maximum > 0 ? ProgressBar.Maximum : 100;
            ProgressBar.Value = ProgressBar.Maximum;
            PercentText.Text = "100%";
            AppendLog("\nDataset creation complete.");
        }
    }

    private void AppendLog(string message)
    {
        LogTextBox.AppendText(message.TrimEnd() + Environment.NewLine);
        LogTextBox.ScrollToEnd();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        StatusText.Text = "Cancelling...";
        RunStateText.Text = "CANCELLING";
        CancelButton.IsEnabled = false;
        _service.Cancel();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void TryDeleteTempConfig()
    {
        try
        {
            if (File.Exists(_tempConfigPath))
            {
                File.Delete(_tempConfigPath);
            }
        }
        catch
        {
            // Ignore temp cleanup errors.
        }
    }
}
