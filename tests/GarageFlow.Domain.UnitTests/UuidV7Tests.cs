using FluentAssertions;
using GarageFlow.Domain.Common;

namespace GarageFlow.Domain.UnitTests;

public class UuidV7Tests
{
    [Fact]
    public void NewGuid_ShouldSetVersion7AndRfcVariantBits()
    {
        var id = UuidV7.NewGuid();
        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes, bigEndian: true, out _);

        int version = (bytes[6] >> 4) & 0x0F;
        int variant = (bytes[8] >> 6) & 0x03;

        version.Should().Be(7);
        variant.Should().Be(2); // binary 10xx
    }

    [Fact]
    public void NewGuid_ShouldGenerateUniqueValues()
    {
        var set = Enumerable.Range(0, 500).Select(_ => UuidV7.NewGuid()).ToHashSet();
        set.Should().HaveCount(500);
    }

    [Fact]
    public void NewGuid_ShouldSortChronologically_WhenTimestampsIncrease()
    {
        var t1 = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var t2 = t1.AddMilliseconds(50);
        var t3 = t2.AddSeconds(10);

        var id1 = UuidV7.NewGuid(t1);
        var id2 = UuidV7.NewGuid(t2);
        var id3 = UuidV7.NewGuid(t3);

        string s1 = id1.ToString("D");
        string s2 = id2.ToString("D");
        string s3 = id3.ToString("D");

        string.CompareOrdinal(s1, s2).Should().BeLessThan(0);
        string.CompareOrdinal(s2, s3).Should().BeLessThan(0);
    }
}
