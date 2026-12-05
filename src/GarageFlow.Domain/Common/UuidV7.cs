using System.Buffers.Binary;
using System.Security.Cryptography;

namespace GarageFlow.Domain.Common;

/// <summary>
/// RFC 9562 UUIDv7 generator compatible with .NET 8 (AI-RULE-08).
/// </summary>
public static class UuidV7
{
    public static Guid NewGuid(DateTimeOffset? timestamp = null)
    {
        Span<byte> bytes = stackalloc byte[16];
        long unixMs = (timestamp ?? DateTimeOffset.UtcNow).ToUnixTimeMilliseconds();
        if (unixMs < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(timestamp), "Timestamp cannot precede Unix epoch.");
        }

        // Write 48-bit big-endian Unix millisecond timestamp into bytes[0..5]
        Span<byte> tsBytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(tsBytes, unixMs);
        tsBytes[2..8].CopyTo(bytes[..6]);

        // Fill remaining 10 bytes with cryptographic random bytes
        RandomNumberGenerator.Fill(bytes[6..]);

        // Set version 7 (0111xxxx) in byte 6
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x70);

        // Set RFC 4122 / 9562 variant (10xxxxxx) in byte 8
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);

        return new Guid(bytes, bigEndian: true);
    }
}
