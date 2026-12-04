namespace Innovayse.Hostpanel.Domain.Billing;

/// <summary>
/// How the part of a reversed gateway payment that went beyond its invoice is taken back. An invoice reversal only ever takes
/// back what the session applied to the invoice (<see cref="Invoice.ReverseGatewayPayment"/>); the rest of the charge went to
/// the client's credit balance as a surplus, and the gateway took that back too. It comes off the balance as far as the
/// balance holds it; whatever the balance no longer holds (the client spent it) is a shortfall staff must settle with the
/// client, since the host can never take the balance below zero.
/// </summary>
/// <param name="FromCredit">The part taken off the client's credit balance; never negative.</param>
/// <param name="Shortfall">The part the balance could not cover, for staff to settle; never negative.</param>
public readonly record struct GatewaySurplusRecovery(decimal FromCredit, decimal Shortfall)
{
    /// <summary>Gets whether part of the surplus could not be taken back from the balance.</summary>
    public bool HasShortfall => Shortfall > 0m;

    /// <summary>Splits a reversed surplus into what the balance covers and what it does not.</summary>
    /// <param name="surplus">The part of the reversed charge that had gone to the balance; not negative.</param>
    /// <param name="creditBalance">The client's credit balance now; a negative value is read as zero.</param>
    /// <returns>The split; both parts zero when there is no surplus.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="surplus"/> is negative.</exception>
    public static GatewaySurplusRecovery Plan(decimal surplus, decimal creditBalance)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(surplus);

        var fromCredit = Math.Min(surplus, Math.Max(0m, creditBalance));
        return new GatewaySurplusRecovery(fromCredit, surplus - fromCredit);
    }
}
