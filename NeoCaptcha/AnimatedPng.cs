using System.Buffers.Binary;
using System.IO.Compression;

namespace NeoCaptcha;

/// <summary>Writes black-and-white animated PNGs, which SkiaSharp can't encode.</summary>
internal static class AnimatedPng
{
    private static readonly uint[] CrcTable = CreateCrcTable();

    /// <param name="frames">One [column, row] grid per frame; true is white.</param>
    /// <param name="frameCount">The number of frames.</param>
    /// <param name="width">Image width in pixels.</param>
    /// <param name="height">Image height in pixels.</param>
    /// <param name="dotSize">Width and height of one grid cell in pixels.</param>
    /// <param name="framesPerSecond">The playback speed.</param>
    public static byte[] Encode(IEnumerable<bool[,]> frames, int frameCount, int width, int height, int dotSize,
        int framesPerSecond)
    {
        using var output = new MemoryStream();
        output.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        // 1 bit per pixel, grayscale, default compression and filtering, not interlaced.
        WriteChunk(output, "IHDR"u8, [.. UInt32(width), .. UInt32(height), 1, 0, 0, 0, 0]);
        WriteChunk(output, "acTL"u8, [.. UInt32(frameCount), .. UInt32(0)]); // 0 = loop forever

        var sequence = 0;
        foreach (var frame in frames)
        {
            var isFirst = sequence == 0;
            WriteChunk(output, "fcTL"u8,
            [
                .. UInt32(sequence++), .. UInt32(width), .. UInt32(height), .. UInt32(0), .. UInt32(0),
                0, 1, 0, (byte)framesPerSecond, // delay: 1 / framesPerSecond
                0, 0 // keep the previous frame, then overwrite all of it
            ]);
            var pixels = Compress(frame, width, height, dotSize);
            if (isFirst) WriteChunk(output, "IDAT"u8, pixels);
            else WriteChunk(output, "fdAT"u8, [.. UInt32(sequence++), .. pixels]);
        }

        WriteChunk(output, "IEND"u8, []);
        return output.ToArray();
    }

    private static byte[] Compress(bool[,] frame, int width, int height, int dotSize)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal))
        {
            var line = new byte[1 + (width + 7) / 8]; // the first byte is the filter type: none
            for (var y = 0; y < height; y++)
            {
                Array.Clear(line);
                for (var x = 0; x < width; x++)
                {
                    if (frame[x / dotSize, y / dotSize]) line[1 + x / 8] |= (byte)(0x80 >> (x % 8));
                }

                zlib.Write(line);
            }
        }

        return output.ToArray();
    }

    private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, byte[] data)
    {
        byte[] body = [.. type, .. data];
        output.Write(UInt32(data.Length));
        output.Write(body);

        var crc = uint.MaxValue;
        foreach (var value in body) crc = CrcTable[(byte)(crc ^ value)] ^ (crc >> 8);
        output.Write(UInt32((int)~crc));
    }

    private static byte[] UInt32(int value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        return bytes;
    }

    private static uint[] CreateCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < table.Length; i++)
        {
            var value = i;
            for (var bit = 0; bit < 8; bit++) value = (value & 1) != 0 ? 0xEDB88320 ^ (value >> 1) : value >> 1;
            table[i] = value;
        }

        return table;
    }
}
