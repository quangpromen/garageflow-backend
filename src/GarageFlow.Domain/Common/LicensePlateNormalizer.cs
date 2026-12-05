using System.Text;

namespace GarageFlow.Domain.Common;

public static class LicensePlateNormalizer
{
    public static string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            throw new DomainException(ErrorCodes.ValidationError, "Biển số xe không được để trống.", 400);
        }

        var sb = new StringBuilder(input.Length);
        foreach (char c in input)
        {
            if (char.IsLetterOrDigit(c))
            {
                sb.Append(char.ToUpperInvariant(c));
            }
        }

        string normalized = sb.ToString();
        if (normalized.Length is < 4 or > 20)
        {
            throw new DomainException(
                ErrorCodes.ValidationError,
                "Biển số xe sau khi chuẩn hóa phải có từ 4 đến 20 ký tự chữ/số.",
                400);
        }

        return normalized;
    }

    public static string FormatDisplay(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            throw new DomainException(ErrorCodes.ValidationError, "Biển số hiển thị không được để trống.", 400);
        }

        var tokens = input.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string formatted = string.Join(' ', tokens).ToUpperInvariant();

        if (formatted.Length > 25)
        {
            formatted = formatted[..25];
        }

        return formatted;
    }
}
