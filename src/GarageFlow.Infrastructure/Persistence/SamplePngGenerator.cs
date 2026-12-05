using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace GarageFlow.Infrastructure.Persistence;

/// <summary>
/// Generates lightweight, valid RGB PNG images in pure .NET 8 (zero external packages)
/// for Demo intake angles and DVI evidence photos uploaded to MinIO during seeding.
/// </summary>
internal static class SamplePngGenerator
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static IReadOnlyDictionary<string, byte[]> CreateAllSampleImages() => new Dictionary<string, byte[]>(StringComparer.Ordinal)
    {
        // 4 góc xe + đồng hồ ODO
        ["seed/intake/front-left.png"] = CreatePanelPng(160, 100, (30, 64, 175), (219, 234, 254), (59, 130, 246)),
        ["seed/intake/front-right.png"] = CreatePanelPng(160, 100, (15, 118, 110), (204, 251, 241), (20, 184, 166)),
        ["seed/intake/rear-left.png"] = CreatePanelPng(160, 100, (67, 56, 202), (224, 231, 255), (99, 102, 241)),
        ["seed/intake/rear-right.png"] = CreatePanelPng(160, 100, (51, 65, 85), (226, 232, 240), (100, 116, 139)),
        ["seed/intake/odo-cluster.png"] = CreatePanelPng(160, 100, (17, 24, 39), (31, 41, 55), (34, 197, 94)),
        // Ảnh bằng chứng lỗi DVI (Red / Yellow)
        ["seed/dvi/brake-pad-red.png"] = CreatePanelPng(160, 100, (153, 27, 27), (254, 226, 226), (239, 68, 68)),
        ["seed/dvi/shock-leak-red.png"] = CreatePanelPng(160, 100, (185, 28, 28), (254, 202, 202), (220, 38, 38)),
        ["seed/dvi/filter-dirty-yellow.png"] = CreatePanelPng(160, 100, (146, 64, 14), (254, 243, 199), (245, 158, 11)),
        ["seed/dvi/belt-crack-yellow.png"] = CreatePanelPng(160, 100, (161, 98, 7), (254, 249, 195), (234, 179, 8))
    };

    public static byte[] CreatePanelPng(
        int width,
        int height,
        (byte R, byte G, byte B) borderColor,
        (byte R, byte G, byte B) backgroundColor,
        (byte R, byte G, byte B) accentColor)
    {
        int stride = 1 + (width * 3);
        byte[] rawScanlines = new byte[height * stride];

        for (int y = 0; y < height; y++)
        {
            int rowStart = y * stride;
            rawScanlines[rowStart] = 0; // Filter type: None

            for (int x = 0; x < width; x++)
            {
                bool isBorder = x < 4 || x >= width - 4 || y < 4 || y >= height - 4;
                bool isAccentBand = y >= 18 && y <= 34 && x >= 12 && x <= width - 13;
                bool isCenterBox = x >= 44 && x <= width - 45 && y >= 48 && y <= height - 18;

                var color = isBorder
                    ? borderColor
                    : (isAccentBand || isCenterBox ? accentColor : backgroundColor);

                int pixelOffset = rowStart + 1 + (x * 3);
                rawScanlines[pixelOffset] = color.R;
                rawScanlines[pixelOffset + 1] = color.G;
                rawScanlines[pixelOffset + 2] = color.B;
            }
        }

        byte[] compressedIdat;
        using (var ms = new MemoryStream())
        {
            using (var zlib = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true))
            {
                zlib.Write(rawScanlines, 0, rawScanlines.Length);
            }
            compressedIdat = ms.ToArray();
        }

        byte[] ihdrData = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdrData.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdrData.AsSpan(4, 4), height);
        ihdrData[8] = 8;  // Bit depth
        ihdrData[9] = 2;  // Color type: RGB
        ihdrData[10] = 0; // Compression
        ihdrData[11] = 0; // Filter
        ihdrData[12] = 0; // Interlace

        using var output = new MemoryStream();
        output.Write(PngSignature, 0, PngSignature.Length);
        WriteChunk(output, "IHDR", ihdrData);
        WriteChunk(output, "IDAT", compressedIdat);
        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    private static void WriteChunk(Stream output, string chunkType, ReadOnlySpan<byte> data)
    {
        Span<byte> lengthBytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lengthBytes, data.Length);
        output.Write(lengthBytes);

        byte[] typeBytes = Encoding.ASCII.GetBytes(chunkType);
        output.Write(typeBytes, 0, 4);

        if (!data.IsEmpty)
        {
            output.Write(data);
        }

        uint crc = ComputeCrc32(typeBytes, data);
        Span<byte> crcBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc);
        output.Write(crcBytes);
    }

    private static uint ComputeCrc32(ReadOnlySpan<byte> typeBytes, ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFFu;
        crc = UpdateCrc(crc, typeBytes);
        crc = UpdateCrc(crc, data);
        return crc ^ 0xFFFFFFFFu;
    }

    private static uint UpdateCrc(uint crc, ReadOnlySpan<byte> bytes)
    {
        foreach (byte b in bytes)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }
        return crc;
    }
}
