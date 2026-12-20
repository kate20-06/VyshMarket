namespace PaymentsService.Domain;

public sealed record Account(Guid UserId, decimal Balance);
