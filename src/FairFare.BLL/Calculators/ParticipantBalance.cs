namespace FairFare.BLL.Calculators;

/// <summary>
/// Фінансовий підсумок учасника.
/// TotalPaid — скільки він оплатив; TotalOwed — сума його часток у всіх витратах;
/// Balance = TotalPaid − TotalOwed: додатний — йому винні, від'ємний — він винен.
/// </summary>
public sealed record ParticipantBalance(
    Guid ParticipantId,
    string ParticipantName,
    decimal TotalPaid,
    decimal TotalOwed,
    decimal Balance)
{
    public bool IsCreditor => Balance > 0m;
    public bool IsDebtor => Balance < 0m;
    public bool IsSettled => Balance == 0m;
}
