using System.Globalization;

namespace PrevoyanceCH.Services;

public static class SwissFormat
{
    private static readonly NumberFormatInfo ChNumberFormat = new()
    {
        NumberGroupSeparator = "'",
        NumberDecimalSeparator = ".",
        NumberGroupSizes = new[] { 3 }
    };

    public static string Chf(double amount, bool includeCurrency = true)
    {
        var rounded = Math.Round(amount);
        var formatted = rounded.ToString("#,##0", ChNumberFormat);
        return includeCurrency ? $"CHF {formatted}" : formatted;
    }

    public static string ChfCompact(double amount)
    {
        var abs = Math.Abs(amount);
        var sign = amount < 0 ? "-" : "";
        if (abs >= 1_000_000)
            return $"{sign}{(abs / 1_000_000.0).ToString("0.00", CultureInfo.InvariantCulture)}M";
        if (abs >= 1_000)
            return $"{sign}{(abs / 1_000.0).ToString("0.#", CultureInfo.InvariantCulture)}k";
        return $"{sign}{Math.Round(abs).ToString("0", CultureInfo.InvariantCulture)}";
    }

    public static string Pct(double pct, int decimals = 1)
    {
        return pct.ToString($"F{decimals}", CultureInfo.InvariantCulture) + " %";
    }

    public static string PerMille(double pm, int decimals = 2)
    {
        return pm.ToString($"F{decimals}", CultureInfo.InvariantCulture) + " ‰";
    }

    public static string SignedChf(double amount)
    {
        var prefix = amount > 0.5 ? "+" : "";
        return prefix + Chf(amount);
    }
}
