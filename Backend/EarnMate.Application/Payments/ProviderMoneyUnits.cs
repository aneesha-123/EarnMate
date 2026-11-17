namespace EarnMate.Application.Payments;

public static class ProviderMoneyUnits
{
    public static long ToSubunits(decimal amount) =>
        decimal.ToInt64(decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero));

    public static decimal FromSubunits(long subunits) => subunits / 100m;
}
