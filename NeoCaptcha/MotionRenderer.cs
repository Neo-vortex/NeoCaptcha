using SkiaSharp;

namespace NeoCaptcha;

/// <summary>
/// Draws text that is clear in motion but hard to make out in a single frame. Text and background are both random
/// dots that scroll in opposite directions, and the text has more dark ones. Each letter also wobbles, so
/// averaging the frames gives a smear instead of the text.
/// </summary>
internal static class MotionRenderer
{
    private const int MinFrameCount = 36;
    private const int FramesPerSecond = 30;

    // Share of dots replaced by noise in each frame, which makes comparing frames less reliable.
    private const double NoiseRatio = 0.05;

    // How far letters move from their position, relative to the image height.
    private const float WobbleX = 0.07f;
    private const float WobbleY = 0.12f;

    public static byte[] Render(IReadOnlyList<SKPath> glyphs, int width, int height, float contrast)
    {
        var dotSize = Math.Max(2, height / 40);
        var columns = (width + dotSize - 1) / dotSize;
        var rows = (height + dotSize - 1) / dotSize;
        var phases = glyphs
            .Select(_ => (X: Random.Shared.NextSingle() * MathF.Tau, Y: Random.Shared.NextSingle() * MathF.Tau))
            .ToArray();

        // The dots wrap around after exactly one loop, so the animation repeats without a visible jump.
        var frameCount = Math.Max(MinFrameCount, rows + rows % 2);
        var textDots = CreateDots(columns, frameCount, (1 - contrast) / 2);
        var backgroundDots = CreateDots(columns, frameCount, (1 + contrast) / 2);
        var textDirection = Random.Shared.Next(2) == 0 ? 1 : -1;

        var frames = Enumerable.Range(0, frameCount).Select(frame =>
        {
            var angle = MathF.Tau * frame / frameCount;
            var isText = CreateMask(glyphs, i => new SKPoint(
                WobbleX * height * MathF.Sin(angle + phases[i].X),
                WobbleY * height * MathF.Sin(angle + phases[i].Y)), columns, rows, dotSize);
            var dots = new bool[columns, rows];
            for (var x = 0; x < columns; x++)
            {
                for (var y = 0; y < rows; y++)
                {
                    var offset = isText[x, y] ? frame * textDirection : -frame * textDirection;
                    var row = (y + offset + frameCount) % frameCount;
                    dots[x, y] = Random.Shared.NextDouble() < NoiseRatio
                        ? Random.Shared.Next(2) == 0
                        : (isText[x, y] ? textDots : backgroundDots)[x, row];
                }
            }

            return dots;
        });

        var image = AnimatedPng.Encode(frames, frameCount, width, height, dotSize, FramesPerSecond);
        foreach (var glyph in glyphs) glyph.Dispose();
        return image;
    }

    private static bool[,] CreateMask(IReadOnlyList<SKPath> glyphs, Func<int, SKPoint> getOffset, int columns,
        int rows, int dotSize)
    {
        using var bitmap = new SKBitmap(columns, rows);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint { IsAntialias = true, Color = SKColors.Black })
        {
            canvas.Clear(SKColors.White);
            canvas.Scale(1f / dotSize);
            for (var i = 0; i < glyphs.Count; i++)
            {
                var offset = getOffset(i);
                canvas.Save();
                canvas.Translate(offset);
                canvas.DrawPath(glyphs[i], paint);
                canvas.Restore();
            }
        }

        var mask = new bool[columns, rows];
        for (var x = 0; x < columns; x++)
        for (var y = 0; y < rows; y++)
            mask[x, y] = bitmap.GetPixel(x, y).Red < 128;
        return mask;
    }

    /// <summary>
    /// Random dots with the same share of white ones in every column, so that averaging frames shows no more than
    /// the chosen contrast.
    /// </summary>
    private static bool[,] CreateDots(int columns, int length, float whiteShare)
    {
        var dots = new bool[columns, length];
        var column = Enumerable.Range(0, length).Select(i => i < MathF.Round(length * whiteShare)).ToArray();
        for (var x = 0; x < columns; x++)
        {
            Random.Shared.Shuffle(column);
            for (var y = 0; y < length; y++) dots[x, y] = column[y];
        }

        return dots;
    }
}
