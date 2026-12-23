namespace DuLieuChung.Services;

public static class ShippingFeeCalculator
{
    public const decimal StandardBaseFee = 20_000m;
    public const decimal ExpressBaseFee = 35_000m;
    public const decimal IncludedWeightKg = 1.0m;
    public const decimal StandardExtraPerHalfKg = 6_000m;
    public const decimal ExpressExtraPerHalfKg = 10_000m;

    public static decimal Calculate(decimal weightKg, bool isExpress)
    {
        if (weightKg <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(weightKg), "Khối lượng phải lớn hơn 0 kg.");
        }

        var baseFee = isExpress ? ExpressBaseFee : StandardBaseFee;
        if (weightKg <= IncludedWeightKg)
        {
            return baseFee;
        }

        var extraWeight = weightKg - IncludedWeightKg;
        var halfKgUnits = Math.Ceiling(extraWeight / 0.5m);
        var perUnit = isExpress ? ExpressExtraPerHalfKg : StandardExtraPerHalfKg;
        return baseFee + (halfKgUnits * perUnit);
    }
}
