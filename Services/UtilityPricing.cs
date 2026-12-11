using System.Globalization;
using QuanLyKTX.Models;

namespace QuanLyKTX.Services;

public static class UtilityPricing
{
    public static List<UtilityRateBand>? ParseBands(string utility, string? text)
    {
        var rows = (text ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (rows.Length is < 1 or > 30) return null;
        var bands = new List<UtilityRateBand>();
        decimal previous = 0;
        for (var i = 0; i < rows.Length; i++)
        {
            var cells = rows[i].Split(':', StringSplitOptions.TrimEntries);
            if (cells.Length != 2 || !Parse(cells[1], out var price) ||
                price > 999999999m || decimal.Round(price, 2) != price)
                return null;

            decimal? limit = null;
            if (i == rows.Length - 1)
            {
                if (cells[0] != "*") return null;
            }
            else
            {
                if (!Parse(cells[0], out var upper) || upper <= previous ||
                    upper > 999999999m || decimal.Round(upper, 3) != upper)
                    return null;
                limit = upper;
                previous = upper;
            }
            bands.Add(new UtilityRateBand { Utility = utility, Tier = i + 1, UpperLimit = limit, UnitPrice = price });
        }
        return bands;
    }

    private static bool Parse(string value, out decimal amount) =>
        decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount);

    public static IEnumerable<UtilityInvoiceLine> Calculate(decimal usage, IEnumerable<UtilityRateBand> bands)
    {
        decimal previous = 0;
        foreach (var band in bands.OrderBy(x => x.Tier))
        {
            var upper = Math.Min(usage, band.UpperLimit ?? usage);
            var quantity = upper - previous;
            if (quantity <= 0) yield break;
            yield return new UtilityInvoiceLine
            {
                Utility = band.Utility,
                Tier = band.Tier,
                Quantity = quantity,
                UnitPrice = band.UnitPrice,
                Amount = decimal.Round(quantity * band.UnitPrice, 2, MidpointRounding.AwayFromZero)
            };
            previous = upper;
        }
    }
}