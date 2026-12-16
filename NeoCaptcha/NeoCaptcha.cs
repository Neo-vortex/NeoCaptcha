using System.Security.Cryptography;
using SkiaSharp;

namespace NeoCaptcha;

public class Captcha
{
    public Captcha(CaptchaOptions options)
    {
        ValidateOptions(options);
        Text = GenerateRandomText(options.CharacterCount);
        ImageAsByteArray = CreateCaptchaImage(Text, options);
    }

    private static void ValidateOptions(CaptchaOptions options)
    {
        if (options.CharacterCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), "CharacterCount must be greater than zero.");
        if (options.Width <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), "Width must be greater than zero.");
        if (options.Height <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), "Height must be greater than zero.");
        if (options.MotionContrast is not (>= 0 and <= 1))
            throw new ArgumentOutOfRangeException(nameof(options), "MotionContrast must be between 0 and 1.");
    }

    public string Text { get; }
    public byte[] ImageAsByteArray { get; }

    // Leaves out characters that people confuse once distorted: 0/O/Q/D, 1/I/L/7, 2/Z, 5/S, 3/8/B, 6/G, E/F, U/V, VV/W.
    private const string Characters = "ABCEGHJKMNPRSTVXY479";

    private static string GenerateRandomText(int characterCount)
    {
        return new string(Enumerable.Range(0, characterCount)
            .Select(_ => Characters[RandomNumberGenerator.GetInt32(Characters.Length)]).ToArray());
    }

    private static byte[] CreateCaptchaImage(string text, CaptchaOptions options)
    {
        if (options.ImageFormat == CaptchaImageFormat.APNG)
        {
            // Motion already hides the text, so keep the letters themselves plain and separate.
            var plain = options with { IsTextDistortionEnabled = false, IsRandomRotation = false };
            return MotionRenderer.Render(LayOutText(text, plain, maxHeight: 0.62f), options.Width, options.Height, options.MotionContrast);
        }

        using var surface = SKSurface.Create(new SKImageInfo(options.Width, options.Height));
        var canvas = surface.Canvas;

        DrawBackground(canvas, options);
        DrawForeground(canvas, text, options);

        using var image = surface.Snapshot();
        using var data = image.Encode(
            options.ImageFormat == CaptchaImageFormat.JPG ? SKEncodedImageFormat.Jpeg : SKEncodedImageFormat.Png,
            100);
        return data.ToArray();
    }

    private static readonly SKColor BackgroundStart = SKColors.LightGray;
    private static readonly SKColor BackgroundEnd = SKColors.White;

    private static void DrawBackground(SKCanvas canvas, CaptchaOptions options)
    {
        using var shader = SKShader.CreateLinearGradient(
            new SKPoint(0, 0),
            new SKPoint(options.Width, options.Height),
            new[] { BackgroundStart, BackgroundEnd },
            null,
            SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader };
        canvas.DrawRect(new SKRect(0, 0, options.Width, options.Height), paint);

        if (options.IsBackgroundNoiseEnabled) AddBackgroundNoise(canvas, options);
    }

    private static void AddBackgroundNoise(SKCanvas canvas, CaptchaOptions options)
    {
        using var paint = new SKPaint();

        // Random positions: dots on a regular grid can be filtered out trivially.
        for (var i = 0; i < options.Width * options.Height / 9; i++)
        {
            paint.Color = GetRandomGrayColor();
            canvas.DrawPoint(Random.Shared.Next(options.Width), Random.Shared.Next(options.Height), paint);
        }
    }

    private static void DrawForeground(SKCanvas canvas, string text, CaptchaOptions options)
    {
        // Text and noise share one paint, so noise can't be separated by color.
        using var shader = CreateTextShader(options);
        using var blur = options.IsBlurringEnabled
            ? SKMaskFilter.CreateBlur(SKBlurStyle.Normal, options.Height / 80f)
            : null;
        using var paint = new SKPaint
        {
            IsAntialias = true,
            Shader = shader,
            MaskFilter = blur
        };

        // A separate layer, so that cuts erase text and noise but not the background.
        canvas.SaveLayer();
        var warp = options.IsTextDistortionEnabled ? CreateWarp(options) : null;
        foreach (var glyph in LayOutText(text, options))
        {
            using (glyph)
            using (var warped = warp is null ? null : WarpPath(glyph, warp))
            {
                canvas.DrawPath(warped ?? glyph, paint);
            }
        }

        if (options.UseRandomLineNoise) AddLineNoise(canvas, options, paint);
        if (options.IsStrokeCuttingEnabled) CutStrokes(canvas, options);
        canvas.Restore();

        if (options.IsContrastInversionEnabled) InvertRandomAreas(canvas, options);
    }

    /// <summary>Erases thin curves through the text, which breaks letters into pieces.</summary>
    private static void CutStrokes(SKCanvas canvas, CaptchaOptions options)
    {
        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = options.Height * 0.03f,
            BlendMode = SKBlendMode.Clear
        };
        for (var i = 0; i < 2; i++)
        {
            using var path = CreateRandomCurve(0, options.Width, options);
            canvas.DrawPath(path, paint);
        }
    }

    /// <summary>
    /// Inverts the image inside random circles, so no single threshold separates text from background.
    /// </summary>
    private static void InvertRandomAreas(SKCanvas canvas, CaptchaOptions options)
    {
        using var paint = new SKPaint
        {
            IsAntialias = true,
            Color = SKColors.White,
            BlendMode = SKBlendMode.Difference
        };
        // Even-odd: where two circles overlap, the image flips back.
        using var circles = new SKPath { FillType = SKPathFillType.EvenOdd };
        var count = Math.Max(2, (int)MathF.Round(options.Width * 1.6f / options.Height));
        for (var i = 0; i < count; i++)
        {
            circles.AddCircle(
                options.Width * (i + RandomBetween(0.2f, 0.8f)) / count,
                options.Height * RandomBetween(0.2f, 0.8f),
                options.Height * RandomBetween(0.2f, 0.45f));
        }

        canvas.DrawPath(circles, paint);
    }

    /// <summary>Returns one path per character, scaled together to fit the image.</summary>
    private static List<SKPath> LayOutText(string text, CaptchaOptions options, float maxHeight = 0.7f)
    {
        const float baseSize = 100; // arbitrary; the result is scaled to fit below
        var glyphs = new List<SKPath>();
        var total = SKRect.Empty;
        var cursor = 0f;

        foreach (var character in text)
        {
            using var font = new SKFont(GetRandomTypeface(), baseSize * RandomBetween(0.9f, 1.15f));
            var path = font.GetTextPath(character.ToString());
            path.Transform(SKMatrix.CreateSkew(RandomBetween(-0.2f, 0.2f), 0));

            var maxAngle = options.IsRandomRotation ? 30f : options.IsTextDistortionEnabled ? 10f : 0f;
            path.Transform(SKMatrix.CreateRotationDegrees(RandomBetween(-maxAngle, maxAngle)));

            // With distortion on, neighbours nearly touch. Overlapping them stops more OCR, but people can't read it.
            var bounds = path.TightBounds;
            var gap = options.IsTextDistortionEnabled ? RandomBetween(0, 0.06f) * baseSize : 0.15f * baseSize;
            if (glyphs.Count > 0) cursor += gap;
            path.Transform(SKMatrix.CreateTranslation(
                cursor - bounds.Left, RandomBetween(-0.08f, 0.08f) * baseSize - bounds.MidY));
            cursor += bounds.Width;

            total = glyphs.Count == 0 ? path.TightBounds : SKRect.Union(total, path.TightBounds);
            glyphs.Add(path);
        }

        if (total.Width <= 0 || total.Height <= 0) return glyphs; // no usable font installed

        var scaleX = options.Width * 0.88f / total.Width;
        var scaleY = options.Height * maxHeight / total.Height;
        // Fill the image, but don't stretch letters beyond recognition.
        var fit = SKMatrix.CreateScale(Math.Min(scaleX, scaleY * 1.25f), Math.Min(scaleY, scaleX * 1.25f));
        fit = fit.PreConcat(SKMatrix.CreateTranslation(-total.MidX, -total.MidY));
        fit = fit.PostConcat(SKMatrix.CreateTranslation(options.Width / 2f, options.Height / 2f));
        foreach (var glyph in glyphs) glyph.Transform(fit);
        return glyphs;
    }

    /// <summary>A random smooth wave, shared by all characters of one captcha.</summary>
    private static Func<SKPoint, SKPoint> CreateWarp(CaptchaOptions options)
    {
        var amplitudeX = options.Height * RandomBetween(0.03f, 0.06f);
        var amplitudeY = options.Height * RandomBetween(0.035f, 0.065f);
        var frequencyX = MathF.Tau / (options.Height * RandomBetween(0.8f, 1.2f));
        var frequencyY = MathF.Tau / (options.Width * RandomBetween(0.35f, 0.6f));
        var phaseX = RandomBetween(0, MathF.Tau);
        var phaseY = RandomBetween(0, MathF.Tau);

        return point => new SKPoint(
            point.X + amplitudeX * MathF.Sin(point.Y * frequencyX + phaseX),
            point.Y + amplitudeY * MathF.Sin(point.X * frequencyY + phaseY));
    }

    private static SKPath WarpPath(SKPath source, Func<SKPoint, SKPoint> warp)
    {
        // Sample along the outline so that straight strokes bend as well.
        const float step = 1f;
        var result = new SKPath { FillType = source.FillType };
        using var measure = new SKPathMeasure(source, false, 4);
        do
        {
            var length = measure.Length;
            for (var distance = 0f; distance < length; distance += step)
            {
                if (!measure.GetPosition(distance, out var point)) break;
                if (distance == 0f) result.MoveTo(warp(point));
                else result.LineTo(warp(point));
            }

            result.Close();
        } while (measure.NextContour());

        return result;
    }

    private static void AddLineNoise(SKCanvas canvas, CaptchaOptions options, SKPaint textPaint)
    {
        using var paint = textPaint.Clone();
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeCap = SKStrokeCap.Round;

        // A long curve that runs through all characters and joins them together.
        DrawCurve(0, options.Width, options.Height * RandomBetween(0.03f, 0.045f));

        // Short arcs that look like pieces of letters.
        for (var i = 0; i < Math.Max(1, options.CharacterCount / 3); i++)
        {
            var start = RandomBetween(0, options.Width * 0.9f);
            DrawCurve(start, start + options.Width * RandomBetween(0.08f, 0.2f),
                options.Height * RandomBetween(0.015f, 0.035f));
        }

        void DrawCurve(float startX, float endX, float strokeWidth)
        {
            paint.StrokeWidth = strokeWidth;
            using var path = CreateRandomCurve(startX, endX, options);
            canvas.DrawPath(path, paint);
        }
    }

    private static SKPath CreateRandomCurve(float startX, float endX, CaptchaOptions options)
    {
        var path = new SKPath();
        path.MoveTo(startX, RandomY());
        path.CubicTo(
            startX + (endX - startX) / 3, RandomY(),
            startX + (endX - startX) * 2 / 3, RandomY(),
            endX, RandomY());
        return path;

        float RandomY() => options.Height * RandomBetween(0.1f, 0.9f);
    }

    /// <summary>
    /// Multi-color text blends colors across the whole text, because one color per character would show where
    /// each one starts. Otherwise the text is the exact negative of the background: inverted areas then use the
    /// same two brightness levels as the rest, so the inversion can't be undone by looking at brightness.
    /// </summary>
    private static SKShader CreateTextShader(CaptchaOptions options)
    {
        var colors = options.IsMultiColorText
            ? Enumerable.Range(0, 4)
                .Select(_ => SKColor.FromHsl(RandomBetween(0, 360), RandomBetween(60, 100), RandomBetween(20, 30)))
                .ToArray()
            : new[] { Negative(BackgroundStart), Negative(BackgroundEnd) };
        return SKShader.CreateLinearGradient(
            new SKPoint(0, 0), new SKPoint(options.Width, options.Height), colors, null, SKShaderTileMode.Clamp);

        static SKColor Negative(SKColor color) =>
            new((byte)(255 - color.Red), (byte)(255 - color.Green), (byte)(255 - color.Blue));
    }

    private static float RandomBetween(float min, float max) => min + Random.Shared.NextSingle() * (max - min);

    private static SKColor GetRandomGrayColor()
    {
        var gray = (byte)Random.Shared.Next(50, 200);
        return new SKColor(gray, gray, gray);
    }

    // Looking up typefaces is slow, and they are immutable and safe to share, so
    // load them once per process. Only families that are really installed are
    // used: asking for a missing one silently returns the same default font.
    private static readonly Lazy<SKTypeface[]> Typefaces = new(() =>
    {
        string[] families =
        {
            "Arial", "Courier New", "Calibri", "Tahoma", "Verdana", "Georgia",
            "Liberation Sans", "Liberation Serif", "Liberation Mono",
            "DejaVu Sans", "DejaVu Serif", "DejaVu Sans Mono", "Noto Sans", "Noto Serif"
        };
        var installed = families
            .Select(family => SKFontManager.Default.MatchFamily(family, SKFontStyle.Bold))
            .Where(typeface => typeface is not null && typeface.ContainsGlyphs(Characters))
            .DistinctBy(typeface => typeface.FamilyName)
            .ToArray();
        return installed.Length > 0 ? installed : new[] { SKTypeface.Default };
    });

    private static SKTypeface GetRandomTypeface() =>
        Typefaces.Value[Random.Shared.Next(Typefaces.Value.Length)];

    public static class ImageHelper
    {
        public static void SaveImageToFile(byte[] imageBytes, string filePath)
        {
            if (imageBytes is null || imageBytes.Length == 0)
                throw new ArgumentException("Image bytes cannot be null or empty", nameof(imageBytes));
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path cannot be null or empty", nameof(filePath));

            try
            {
                File.WriteAllBytes(filePath, imageBytes);
            }
            catch (Exception ex)
            {
                throw new IOException("Failed to save the image file.", ex);
            }
        }
    }
}

public record CaptchaOptions
{
    public int CharacterCount { get; set; } = 6;
    public int Width { get; set; } = 220;
    public int Height { get; set; } = 70;
    public CaptchaImageFormat ImageFormat { get; set; } = CaptchaImageFormat.PNG;
    public bool IsMultiColorText { get; set; } = false;
    public bool IsRandomRotation { get; set; } = false;
    public bool IsBackgroundNoiseEnabled { get; set; } = false;
    public bool IsBlurringEnabled { get; set; } = false;
    public bool UseRandomLineNoise { get; set; } = true;

    /// <summary>Warps and tilts the text and moves the characters close together.</summary>
    public bool IsTextDistortionEnabled { get; set; } = true;

    /// <summary>Inverts the image inside random circles. The most effective option against OCR.</summary>
    public bool IsContrastInversionEnabled { get; set; } = true;

    /// <summary>Erases thin curves through the text, breaking letters into pieces. Also harder for people to read.</summary>
    public bool IsStrokeCuttingEnabled { get; set; } = false;

    /// <summary>
    /// APNG only: how much darker the text is than the background, from 0 (only motion shows the text) to 1
    /// (black on white). Higher is easier to read, for people and for OCR.
    /// </summary>
    public float MotionContrast { get; set; } = 0.45f;
}

public enum CaptchaImageFormat
{
    PNG,
    JPG,

    /// <summary>
    /// An animated PNG with text made of moving dots, clear in motion but not in single frames. It plays in a normal img element.
    /// The options that change colors, noise and distortion don't apply.
    /// </summary>
    APNG
}
