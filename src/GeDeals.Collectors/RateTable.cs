using GeDeals.Collectors.Http;
using GeDeals.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors;

/// <summary>NBG rates that apply on one Tbilisi day: GEL for one unit.</summary>
internal sealed record RateTable(DateOnly Day, decimal Usd, decimal Eur)
{
    public static async Task<RateTable> LoadAsync(AppDbContext db, DateOnly day, CancellationToken ct) =>
        new(day, await RateAsync(db, "USD", day, ct), await RateAsync(db, "EUR", day, ct));

    public (decimal Gel, decimal Usd) Convert(decimal amount, string currency)
    {
        var gel = currency switch
        {
            "GEL" => amount,
            "USD" => amount * Usd,
            "EUR" => amount * Eur,
            _ => throw new ArgumentException($"Unknown currency '{currency}'.", nameof(currency)),
        };
        return (Math.Round(gel, 2), currency == "USD" ? amount : Math.Round(gel / Usd, 2));
    }

    private static async Task<decimal> RateAsync(AppDbContext db, string currency, DateOnly day, CancellationToken ct) =>
        await db.ExchangeRates.Where(r => r.Currency == currency && r.ValidFrom <= day)
            .OrderByDescending(r => r.ValidFrom).Select(r => (decimal?)r.GelPerUnit).FirstOrDefaultAsync(ct)
        ?? throw new SiteErrorException($"There is no exchange rate for {currency}.");
}
