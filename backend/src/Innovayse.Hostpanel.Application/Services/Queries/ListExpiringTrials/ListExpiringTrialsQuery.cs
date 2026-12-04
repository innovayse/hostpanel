namespace Innovayse.Hostpanel.Application.Services.Queries.ListExpiringTrials;

/// <summary>Lists the running free trials that end within a week, soonest first.</summary>
/// <param name="Page">1-based page number.</param>
/// <param name="PageSize">Items per page (max 100).</param>
public sealed record ListExpiringTrialsQuery(int Page = 1, int PageSize = 20);
