namespace FairFare.BLL.Calculators;

/// <summary>
/// Спільні правила роботи з грошовими сумами: у базі даних суми зберігаються як numeric(18,2),
/// тому всі розрахунки ведуться в копійках, щоб не втрачати і не «створювати» гроші під час округлення.
/// </summary>
internal static class MoneyMath
{
    public const int Decimals = 2;

    public static decimal Round(decimal amount) =>
        Math.Round(amount, Decimals, MidpointRounding.AwayFromZero);

    public static bool HasAtMostTwoDecimals(decimal amount) => Round(amount) == amount;

    public static long ToCents(decimal amount) => (long)(Round(amount) * 100m);

    public static decimal FromCents(long cents) => cents / 100m;
}
