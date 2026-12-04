namespace Innovayse.Hostpanel.Application.Services.Queries.ListExpiringTrials;

/// <summary>A running free trial that is about to end.</summary>
/// <param name="ServiceId">The service on trial.</param>
/// <param name="ClientId">The owning client.</param>
/// <param name="ClientName">The client's full name.</param>
/// <param name="ProductName">The ordered product's name.</param>
/// <param name="Domain">The service's own domain; null when it has none.</param>
/// <param name="TrialEndsAt">When the trial ends; in the past for one not yet processed.</param>
/// <param name="TrialDaysLeft">Whole days left, rounded up; 0 once the end has passed.</param>
public sealed record ExpiringTrialDto(
    int ServiceId,
    int ClientId,
    string ClientName,
    string ProductName,
    string? Domain,
    DateTimeOffset TrialEndsAt,
    int TrialDaysLeft);
