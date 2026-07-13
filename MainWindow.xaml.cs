using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using DatasetPreparationTool.Models;
using DatasetPreparationTool.Services;
using Microsoft.Win32;

namespace DatasetPreparationTool;

public partial class MainWindow : Window
{
    private DatasetConfigRoot _config = ConfigService.CreateDefault();
    private ProgressWindow? _progressWindow;

    public MainWindow()
    {
        InitializeComponent();
        LoadConfigToUi(_config);

        TrySetWindowIcon();

        Loaded += (_, _) => FitToWorkArea();
    }

    private void FitToWorkArea()
    {
        var area = SystemParameters.WorkArea;

        var width = Math.Min(Width, area.Width);
        var height = Math.Min(Height, area.Height);

        Width = width;
        Height = height;
        Left = area.Left + (area.Width - width) / 2;
        Top = area.Top + (area.Height - height) / 2;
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
            // A malformed icon should never stop the application from opening.
        }
    }

    private void BrowseSource_Click(object sender, RoutedEventArgs e)
    {
        BrowseFolder(SourceTextBox);
    }

    private void BrowseOutput_Click(object sender, RoutedEventArgs e)
    {
        BrowseFolder(OutputTextBox);
    }

    private static void BrowseFolder(System.Windows.Controls.TextBox target)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select Folder",
            InitialDirectory = string.IsNullOrWhiteSpace(target.Text)
                ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
                : target.Text,
        };

        if (dialog.ShowDialog() == true)
        {
            target.Text = dialog.FolderName;
        }
    }

    private void TrainRatioSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TrainRatioLabel is null)
        {
            return;
        }

        TrainRatioLabel.Text = $"{(int)e.NewValue}%";
    }

    private void ResetDefaults_Click(object sender, RoutedEventArgs e)
    {
        LoadConfigToUi(ConfigService.CreateDefault());
    }

    private void SaveConfig_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "JSON files (*.json)|*.json",
            FileName = "dataset-config.json",
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        ReadUiIntoConfig();
        ConfigService.SaveAsync(dialog.FileName, _config).GetAwaiter().GetResult();
        MessageBox.Show(this, "Configuration saved.", "Saved", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void LoadConfig_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "JSON files (*.json)|*.json",
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        _config = ConfigService.LoadAsync(dialog.FileName).GetAwaiter().GetResult();
        LoadConfigToUi(_config);
    }

    private void OpenOutput_Click(object sender, RoutedEventArgs e)
    {
        var output = OutputTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(output))
        {
            MessageBox.Show(this, "Please set an output folder first.", "No Output", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!Directory.Exists(output))
        {
            MessageBox.Show(this, $"Output folder does not exist yet:\n{output}", "Folder Not Found", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Process.Start(new ProcessStartInfo(output) { UseShellExecute = true });
    }

    private async void RunDataset_Click(object sender, RoutedEventArgs e)
    {
        if (_progressWindow is { IsVisible: true })
        {
            _progressWindow.Activate();
            return;
        }

        var source = SourceTextBox.Text.Trim();
        var output = OutputTextBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(source))
        {
            MessageBox.Show(this, "Please select a source folder.", "Missing Source", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!Directory.Exists(source))
        {
            MessageBox.Show(this, $"Source folder does not exist:\n{source}", "Invalid Source", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(output))
        {
            MessageBox.Show(this, "Please select an output folder.", "Missing Output", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            Directory.CreateDirectory(output);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Cannot create output folder:\n{ex.Message}", "Invalid Output", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ReadUiIntoConfig();

        string? tempConfigPath = null;
        try
        {
            tempConfigPath = await ConfigService.WriteTempConfigAsync(_config);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to prepare config:\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        _progressWindow = new ProgressWindow(source, output, tempConfigPath)
        {
            Owner = this,
        };
        _progressWindow.Closed += (_, _) =>
        {
            _progressWindow = null;
            RunButton.IsEnabled = true;
        };

        RunButton.IsEnabled = false;
        _progressWindow.Show();
    }

    private void ReadUiIntoConfig()
    {
        _config.Dataset.Enabled = DatasetEnabledCheck.IsChecked == true;
        _config.Dataset.TrainRatio = TrainRatioSlider.Value / 100.0;
        _config.Dataset.Seed = ParseInt(SeedTextBox.Text, _config.Dataset.Seed);
        _config.Dataset.ImageTypes = PreprocessImageTypesTextBox.Text
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => x.TrimStart('.'))
            .Where(x => x.Length > 0)
            .ToList();

        _config.Output.Enabled = OutputEnabledCheck.IsChecked == true;
        _config.Output.CreateClassesTxt = CreateClassesCheck.IsChecked == true;
        _config.Output.CreateDataYaml = CreateYamlCheck.IsChecked == true;

        _config.Resize.Enabled = ResizeEnabledCheck.IsChecked == true;
        _config.Resize.Width = ParseInt(ResizeWidthTextBox.Text, _config.Resize.Width);
        _config.Resize.Height = ParseInt(ResizeHeightTextBox.Text, _config.Resize.Height);
        _config.Resize.PadValue = ParseInt(PadValueTextBox.Text, _config.Resize.PadValue);

        _config.Bbox.Enabled = BboxEnabledCheck.IsChecked == true;
        _config.Bbox.MinArea = ParseInt(MinAreaTextBox.Text, _config.Bbox.MinArea);
        _config.Bbox.MinVisibility = ParseDouble(MinVisibilityTextBox.Text, _config.Bbox.MinVisibility);
        _config.Bbox.Clip = BboxClipCheck.IsChecked == true;

        ReadAugmentationUiIntoConfig();

        _config.Debug.Enabled = PreprocessDebugEnabledCheck.IsChecked == true;
        _config.Debug.SaveVisualizations = PreprocessSaveVisualizationsCheck.IsChecked == true;
        _config.Debug.MaxSamples = ParseInt(PreprocessMaxSamplesTextBox.Text, _config.Debug.MaxSamples);
    }

    private void ReadAugmentationUiIntoConfig()
    {
        var aug = _config.Augmentation;
        aug.Enabled = AugEnabledCheck.IsChecked == true;
        aug.AugmentCopies = ParseInt(AugCopiesTextBox.Text, aug.AugmentCopies);
        aug.AugmentBackgrounds = AugBackgroundsCheck.IsChecked == true;
        aug.PipelineProb = ParseDouble(AugPipelineProbTextBox.Text, aug.PipelineProb);

        var geometry = aug.Geometry;
        geometry.Enabled = GeometryEnabledCheck.IsChecked == true;
        geometry.Hflip = ParseDouble(GeometryHflipTextBox.Text, geometry.Hflip);
        geometry.Vflip = ParseDouble(GeometryVflipTextBox.Text, geometry.Vflip);
        geometry.Rotate90 = ParseDouble(GeometryRotate90TextBox.Text, geometry.Rotate90);
        geometry.SafeRotate = ParseDouble(GeometrySafeRotateTextBox.Text, geometry.SafeRotate);
        geometry.SafeRotateLimit = ParseInt(GeometrySafeRotateLimitTextBox.Text, geometry.SafeRotateLimit);
        geometry.Affine = ParseDouble(GeometryAffineTextBox.Text, geometry.Affine);
        geometry.AffineScale = ParseDouble(GeometryAffineScaleTextBox.Text, geometry.AffineScale);
        geometry.AffineShift = ParseDouble(GeometryAffineShiftTextBox.Text, geometry.AffineShift);
        geometry.AffineShear = ParseInt(GeometryAffineShearTextBox.Text, geometry.AffineShear);
        geometry.Perspective = ParseDouble(GeometryPerspectiveTextBox.Text, geometry.Perspective);
        geometry.PerspectiveScale = ParseDoubleList(GeometryPerspectiveScaleTextBox.Text, geometry.PerspectiveScale);

        var bright = aug.Brightness;
        bright.Enabled = BrightEnabledCheck.IsChecked == true;
        bright.BrightnessContrast = ParseDouble(BrightBrightnessContrastTextBox.Text, bright.BrightnessContrast);
        bright.BrightnessLimit = ParseDouble(BrightBrightnessLimitTextBox.Text, bright.BrightnessLimit);
        bright.ContrastLimit = ParseDouble(BrightContrastLimitTextBox.Text, bright.ContrastLimit);
        bright.Hsv = ParseDouble(BrightHsvTextBox.Text, bright.Hsv);
        bright.HueShiftLimit = ParseInt(BrightHueShiftLimitTextBox.Text, bright.HueShiftLimit);
        bright.SatShiftLimit = ParseInt(BrightSatShiftLimitTextBox.Text, bright.SatShiftLimit);
        bright.ValShiftLimit = ParseInt(BrightValShiftLimitTextBox.Text, bright.ValShiftLimit);
        bright.Gamma = ParseDouble(BrightGammaTextBox.Text, bright.Gamma);
        bright.GammaLimit = ParseIntList(BrightGammaLimitTextBox.Text, bright.GammaLimit);
        bright.Clahe = ParseDouble(BrightClaheTextBox.Text, bright.Clahe);
        bright.ColorJitter = ParseDouble(BrightColorJitterTextBox.Text, bright.ColorJitter);

        var blur = aug.Blur;
        blur.Enabled = BlurEnabledCheck.IsChecked == true;
        blur.Blur = ParseDouble(BlurBlurTextBox.Text, blur.Blur);
        blur.BlurLimit = ParseIntList(BlurLimitTextBox.Text, blur.BlurLimit);
        blur.MotionBlur = ParseDouble(BlurMotionBlurTextBox.Text, blur.MotionBlur);
        blur.MotionBlurLimit = ParseInt(BlurMotionBlurLimitTextBox.Text, blur.MotionBlurLimit);
        blur.JpegCompression = ParseDouble(BlurJpegCompressionTextBox.Text, blur.JpegCompression);
        blur.JpegQualityRange = ParseIntList(BlurJpegQualityRangeTextBox.Text, blur.JpegQualityRange);

        var noise = aug.Noise;
        noise.Enabled = NoiseEnabledCheck.IsChecked == true;
        noise.GaussNoise = ParseDouble(NoiseGaussNoiseTextBox.Text, noise.GaussNoise);
        noise.NoiseStdRange = ParseDoubleList(NoiseStdRangeTextBox.Text, noise.NoiseStdRange);
        noise.Shadow = ParseDouble(NoiseShadowTextBox.Text, noise.Shadow);
        noise.Fog = ParseDouble(NoiseFogTextBox.Text, noise.Fog);
        noise.Sunflare = ParseDouble(NoiseSunflareTextBox.Text, noise.Sunflare);
        noise.CoarseDropout = ParseDouble(NoiseCoarseDropoutTextBox.Text, noise.CoarseDropout);
        noise.CoarseDropoutHoles = ParseIntList(NoiseCoarseDropoutHolesTextBox.Text, noise.CoarseDropoutHoles);
        noise.CoarseDropoutHeight = ParseDoubleList(NoiseCoarseDropoutHeightTextBox.Text, noise.CoarseDropoutHeight);
        noise.CoarseDropoutWidth = ParseDoubleList(NoiseCoarseDropoutWidthTextBox.Text, noise.CoarseDropoutWidth);
    }

    private void LoadConfigToUi(DatasetConfigRoot config)
    {
        _config = config;

        DatasetEnabledCheck.IsChecked = config.Dataset.Enabled;
        TrainRatioSlider.Value = (int)Math.Round(config.Dataset.TrainRatio * 100);
        SeedTextBox.Text = config.Dataset.Seed.ToString();
        PreprocessImageTypesTextBox.Text = string.Join(", ", config.Dataset.ImageTypes);

        OutputEnabledCheck.IsChecked = config.Output.Enabled;
        CreateClassesCheck.IsChecked = config.Output.CreateClassesTxt;
        CreateYamlCheck.IsChecked = config.Output.CreateDataYaml;

        ResizeEnabledCheck.IsChecked = config.Resize.Enabled;
        ResizeWidthTextBox.Text = config.Resize.Width.ToString();
        ResizeHeightTextBox.Text = config.Resize.Height.ToString();
        PadValueTextBox.Text = config.Resize.PadValue.ToString();
        SetResizeFieldsEnabled(config.Resize.Enabled);

        BboxEnabledCheck.IsChecked = config.Bbox.Enabled;
        MinAreaTextBox.Text = config.Bbox.MinArea.ToString();
        MinVisibilityTextBox.Text = config.Bbox.MinVisibility.ToString("0.##");
        BboxClipCheck.IsChecked = config.Bbox.Clip;

        LoadAugmentationToUi(config.Augmentation);

        PreprocessDebugEnabledCheck.IsChecked = config.Debug.Enabled;
        PreprocessSaveVisualizationsCheck.IsChecked = config.Debug.SaveVisualizations;
        PreprocessMaxSamplesTextBox.Text = config.Debug.MaxSamples.ToString();
    }

    private void LoadAugmentationToUi(AugmentationSection aug)
    {
        AugEnabledCheck.IsChecked = aug.Enabled;
        AugCopiesTextBox.Text = aug.AugmentCopies.ToString(CultureInfo.InvariantCulture);
        AugBackgroundsCheck.IsChecked = aug.AugmentBackgrounds;
        AugPipelineProbTextBox.Text = FormatDouble(aug.PipelineProb);

        var geometry = aug.Geometry;
        GeometryEnabledCheck.IsChecked = geometry.Enabled;
        GeometryHflipTextBox.Text = FormatDouble(geometry.Hflip);
        GeometryVflipTextBox.Text = FormatDouble(geometry.Vflip);
        GeometryRotate90TextBox.Text = FormatDouble(geometry.Rotate90);
        GeometrySafeRotateTextBox.Text = FormatDouble(geometry.SafeRotate);
        GeometrySafeRotateLimitTextBox.Text = geometry.SafeRotateLimit.ToString(CultureInfo.InvariantCulture);
        GeometryAffineTextBox.Text = FormatDouble(geometry.Affine);
        GeometryAffineScaleTextBox.Text = FormatDouble(geometry.AffineScale);
        GeometryAffineShiftTextBox.Text = FormatDouble(geometry.AffineShift);
        GeometryAffineShearTextBox.Text = geometry.AffineShear.ToString(CultureInfo.InvariantCulture);
        GeometryPerspectiveTextBox.Text = FormatDouble(geometry.Perspective);
        GeometryPerspectiveScaleTextBox.Text = FormatDoubleList(geometry.PerspectiveScale);

        var bright = aug.Brightness;
        BrightEnabledCheck.IsChecked = bright.Enabled;
        BrightBrightnessContrastTextBox.Text = FormatDouble(bright.BrightnessContrast);
        BrightBrightnessLimitTextBox.Text = FormatDouble(bright.BrightnessLimit);
        BrightContrastLimitTextBox.Text = FormatDouble(bright.ContrastLimit);
        BrightHsvTextBox.Text = FormatDouble(bright.Hsv);
        BrightHueShiftLimitTextBox.Text = bright.HueShiftLimit.ToString(CultureInfo.InvariantCulture);
        BrightSatShiftLimitTextBox.Text = bright.SatShiftLimit.ToString(CultureInfo.InvariantCulture);
        BrightValShiftLimitTextBox.Text = bright.ValShiftLimit.ToString(CultureInfo.InvariantCulture);
        BrightGammaTextBox.Text = FormatDouble(bright.Gamma);
        BrightGammaLimitTextBox.Text = FormatIntList(bright.GammaLimit);
        BrightClaheTextBox.Text = FormatDouble(bright.Clahe);
        BrightColorJitterTextBox.Text = FormatDouble(bright.ColorJitter);

        var blur = aug.Blur;
        BlurEnabledCheck.IsChecked = blur.Enabled;
        BlurBlurTextBox.Text = FormatDouble(blur.Blur);
        BlurLimitTextBox.Text = FormatIntList(blur.BlurLimit);
        BlurMotionBlurTextBox.Text = FormatDouble(blur.MotionBlur);
        BlurMotionBlurLimitTextBox.Text = blur.MotionBlurLimit.ToString(CultureInfo.InvariantCulture);
        BlurJpegCompressionTextBox.Text = FormatDouble(blur.JpegCompression);
        BlurJpegQualityRangeTextBox.Text = FormatIntList(blur.JpegQualityRange);

        var noise = aug.Noise;
        NoiseEnabledCheck.IsChecked = noise.Enabled;
        NoiseGaussNoiseTextBox.Text = FormatDouble(noise.GaussNoise);
        NoiseStdRangeTextBox.Text = FormatDoubleList(noise.NoiseStdRange);
        NoiseShadowTextBox.Text = FormatDouble(noise.Shadow);
        NoiseFogTextBox.Text = FormatDouble(noise.Fog);
        NoiseSunflareTextBox.Text = FormatDouble(noise.Sunflare);
        NoiseCoarseDropoutTextBox.Text = FormatDouble(noise.CoarseDropout);
        NoiseCoarseDropoutHolesTextBox.Text = FormatIntList(noise.CoarseDropoutHoles);
        NoiseCoarseDropoutHeightTextBox.Text = FormatDoubleList(noise.CoarseDropoutHeight);
        NoiseCoarseDropoutWidthTextBox.Text = FormatDoubleList(noise.CoarseDropoutWidth);
    }

    private void ResizeEnabledCheck_Changed(object sender, RoutedEventArgs e)
    {
        SetResizeFieldsEnabled(ResizeEnabledCheck.IsChecked == true);
    }

    private void SetResizeFieldsEnabled(bool enabled)
    {
        ResizeWidthTextBox.IsEnabled = enabled;
        ResizeHeightTextBox.IsEnabled = enabled;
        PadValueTextBox.IsEnabled = enabled;
    }

    private static int ParseInt(string text, int fallback) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : fallback;

    private static double ParseDouble(string text, double fallback) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : fallback;

    private static List<int> ParseIntList(string text, List<int> fallback)
    {
        var values = text
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(item => int.TryParse(item, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value
                : (int?)null)
            .ToList();

        return values.Any(value => value is null)
            ? fallback
            : values.Select(value => value!.Value).ToList();
    }

    private static List<double> ParseDoubleList(string text, List<double> fallback)
    {
        var values = text
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(item => double.TryParse(item, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                ? value
                : (double?)null)
            .ToList();

        return values.Any(value => value is null)
            ? fallback
            : values.Select(value => value!.Value).ToList();
    }

    private static string FormatDouble(double value) =>
        value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string FormatIntList(IEnumerable<int> values) =>
        string.Join(", ", values.Select(value => value.ToString(CultureInfo.InvariantCulture)));

    private static string FormatDoubleList(IEnumerable<double> values) =>
        string.Join(", ", values.Select(FormatDouble));
}
