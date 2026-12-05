using FluentAssertions;
using GarageFlow.Domain.Common;

namespace GarageFlow.Domain.UnitTests;

public class LicensePlateNormalizerTests
{
    [Theory]
    [InlineData("30K-568.99", "30K56899")]
    [InlineData("30k 568 99", "30K56899")]
    [InlineData("51h_339.88", "51H33988")]
    [InlineData("43a-61234", "43A61234")]
    public void Normalize_ShouldStripSeparatorsAndUppercase(string raw, string expected)
    {
        var result = LicensePlateNormalizer.Normalize(raw);
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("30A")]
    [InlineData("---")]
    public void Normalize_ShouldThrowDomainException_WhenInvalid(string? raw)
    {
        Action act = () => LicensePlateNormalizer.Normalize(raw);
        act.Should().Throw<DomainException>()
            .Where(ex => ex.ErrorCode == ErrorCodes.ValidationError && ex.StatusCode == 400);
    }

    [Fact]
    public void FormatDisplay_ShouldTrimCollapseSpacesAndUppercase()
    {
        var result = LicensePlateNormalizer.FormatDisplay("  30k -  568.99  ");
        result.Should().Be("30K - 568.99");
    }
}
