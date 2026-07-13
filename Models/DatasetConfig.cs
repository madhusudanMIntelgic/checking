using System.Text.Json.Serialization;

namespace DatasetPreparationTool.Models;

public sealed class DatasetConfigRoot
{
    [JsonPropertyName("dataset")]
    public DatasetSection Dataset { get; set; } = new();

    [JsonPropertyName("output")]
    public OutputSection Output { get; set; } = new();

    [JsonPropertyName("resize")]
    public ResizeSection Resize { get; set; } = new();

    [JsonPropertyName("bbox")]
    public BboxSection Bbox { get; set; } = new();

    [JsonPropertyName("augmentation")]
    public AugmentationSection Augmentation { get; set; } = new();

    [JsonPropertyName("debug")]
    public DebugSection Debug { get; set; } = new();
}

public sealed class DatasetSection
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("train_ratio")]
    public double TrainRatio { get; set; } = 0.8;

    [JsonPropertyName("seed")]
    public int Seed { get; set; } = 42;

    [JsonPropertyName("image_types")]
    public List<string> ImageTypes { get; set; } = ["jpg", "jpeg", "png"];
}

public sealed class OutputSection
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("create_classes_txt")]
    public bool CreateClassesTxt { get; set; } = true;

    [JsonPropertyName("create_data_yaml")]
    public bool CreateDataYaml { get; set; } = true;
}

public sealed class ResizeSection
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    [JsonPropertyName("width")]
    public int Width { get; set; } = 1280;

    [JsonPropertyName("height")]
    public int Height { get; set; } = 720;

    [JsonPropertyName("pad_value")]
    public int PadValue { get; set; } = 114;
}

public sealed class BboxSection
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("min_area")]
    public int MinArea { get; set; } = 4;

    [JsonPropertyName("min_visibility")]
    public double MinVisibility { get; set; }

    [JsonPropertyName("clip")]
    public bool Clip { get; set; } = true;
}

public sealed class DebugSection
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("save_visualizations")]
    public bool SaveVisualizations { get; set; } = true;

    [JsonPropertyName("max_samples")]
    public int MaxSamples { get; set; } = 40;
}

public sealed class AugmentationSection
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("augment_copies")]
    public int AugmentCopies { get; set; } = 2;

    [JsonPropertyName("augment_backgrounds")]
    public bool AugmentBackgrounds { get; set; }

    [JsonPropertyName("pipeline_prob")]
    public double PipelineProb { get; set; } = 0.95;

    [JsonPropertyName("geometry")]
    public GeometrySection Geometry { get; set; } = new();

    [JsonPropertyName("brightness")]
    public BrightnessSection Brightness { get; set; } = new();

    [JsonPropertyName("blur")]
    public BlurSection Blur { get; set; } = new();

    [JsonPropertyName("noise")]
    public NoiseSection Noise { get; set; } = new();
}

public sealed class GeometrySection
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("hflip")]
    public double Hflip { get; set; } = 0.5;

    [JsonPropertyName("vflip")]
    public double Vflip { get; set; } = 0.2;

    [JsonPropertyName("rotate90")]
    public double Rotate90 { get; set; } = 0.15;

    [JsonPropertyName("safe_rotate")]
    public double SafeRotate { get; set; } = 0.25;

    [JsonPropertyName("safe_rotate_limit")]
    public int SafeRotateLimit { get; set; } = 20;

    [JsonPropertyName("affine")]
    public double Affine { get; set; } = 0.25;

    [JsonPropertyName("affine_scale")]
    public double AffineScale { get; set; } = 0.1;

    [JsonPropertyName("affine_shift")]
    public double AffineShift { get; set; } = 0.05;

    [JsonPropertyName("affine_shear")]
    public int AffineShear { get; set; } = 10;

    [JsonPropertyName("perspective")]
    public double Perspective { get; set; } = 0.12;

    [JsonPropertyName("perspective_scale")]
    public List<double> PerspectiveScale { get; set; } = [0.02, 0.08];
}

public sealed class BrightnessSection
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("brightness_contrast")]
    public double BrightnessContrast { get; set; } = 0.4;

    [JsonPropertyName("brightness_limit")]
    public double BrightnessLimit { get; set; } = 0.2;

    [JsonPropertyName("contrast_limit")]
    public double ContrastLimit { get; set; } = 0.2;

    [JsonPropertyName("hsv")]
    public double Hsv { get; set; } = 0.3;

    [JsonPropertyName("hue_shift_limit")]
    public int HueShiftLimit { get; set; } = 8;

    [JsonPropertyName("sat_shift_limit")]
    public int SatShiftLimit { get; set; } = 15;

    [JsonPropertyName("val_shift_limit")]
    public int ValShiftLimit { get; set; } = 12;

    [JsonPropertyName("gamma")]
    public double Gamma { get; set; } = 0.2;

    [JsonPropertyName("gamma_limit")]
    public List<int> GammaLimit { get; set; } = [85, 120];

    [JsonPropertyName("clahe")]
    public double Clahe { get; set; } = 0.1;

    [JsonPropertyName("color_jitter")]
    public double ColorJitter { get; set; } = 0.2;
}

public sealed class BlurSection
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("blur")]
    public double Blur { get; set; } = 0.18;

    [JsonPropertyName("blur_limit")]
    public List<int> BlurLimit { get; set; } = [3, 5];

    [JsonPropertyName("motion_blur")]
    public double MotionBlur { get; set; } = 0.12;

    [JsonPropertyName("motion_blur_limit")]
    public int MotionBlurLimit { get; set; } = 7;

    [JsonPropertyName("jpeg_compression")]
    public double JpegCompression { get; set; } = 0.15;

    [JsonPropertyName("jpeg_quality_range")]
    public List<int> JpegQualityRange { get; set; } = [55, 100];
}

public sealed class NoiseSection
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("gauss_noise")]
    public double GaussNoise { get; set; } = 0.2;

    [JsonPropertyName("noise_std_range")]
    public List<double> NoiseStdRange { get; set; } = [10.0, 35.0];

    [JsonPropertyName("shadow")]
    public double Shadow { get; set; } = 0.08;

    [JsonPropertyName("fog")]
    public double Fog { get; set; } = 0.06;

    [JsonPropertyName("sunflare")]
    public double Sunflare { get; set; } = 0.05;

    [JsonPropertyName("coarse_dropout")]
    public double CoarseDropout { get; set; } = 0.14;

    [JsonPropertyName("coarse_dropout_holes")]
    public List<int> CoarseDropoutHoles { get; set; } = [1, 6];

    [JsonPropertyName("coarse_dropout_height")]
    public List<double> CoarseDropoutHeight { get; set; } = [0.03, 0.12];

    [JsonPropertyName("coarse_dropout_width")]
    public List<double> CoarseDropoutWidth { get; set; } = [0.03, 0.12];
}
