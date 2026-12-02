namespace FairFare.BLL.Calculators;

/// <summary>
/// Частка витрати, яку винен один учасник (боржник).
/// </summary>
public sealed record ShareAmount(Guid DebtorId, decimal Amount);
