using System.Globalization;
using System.Text;

namespace ArtSpot_Ops.Integration.ArtSpot;

public interface IPaymentExpectationParser
{
    PaymentExpectation Parse(string? sourceText);
}

public sealed class PaymentExpectationParser : IPaymentExpectationParser
{
    public PaymentExpectation Parse(string? sourceText)
    {
        var source = ArtSpotDetailParser.NormalizeText(sourceText);
        var normalized = RemoveDiacritics(source).ToLowerInvariant();
        var cash = normalized.Contains("efectivo", StringComparison.Ordinal);
        var transfer = normalized.Contains("transferencia", StringComparison.Ordinal) ||
                       normalized.Contains("transferir", StringComparison.Ordinal);

        return new PaymentExpectation(
            cash,
            transfer,
            cash || transfer ? "Media" : "Sin detección",
            source);
    }

    private static string RemoveDiacritics(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
