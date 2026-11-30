using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;

namespace Innovayse.Hostpanel.Application.Billing.Extensions;

/// <summary>
/// The one definition of "the rule for this place", shared by the uniqueness check of the rule use cases and by the
/// rate lookup, so a rule is found for the same country and region however it is asked for, and of "the rules that
/// apply to this kind of client".
/// </summary>
public static class TaxRuleQueryExtensions
{
    /// <summary>Narrows the rules to one place: a country, and a region of it or the whole country.</summary>
    /// <param name="source">The rules to narrow.</param>
    /// <param name="country">The country code, as <see cref="TaxRule.Country"/> stores it (upper case), or null for the default rules.</param>
    /// <param name="region">The region, compared without regard to case, or null for the country-wide rule.</param>
    /// <returns>The rules of that place, one per audience.</returns>
    public static IQueryable<TaxRule> ForPlace(this IQueryable<TaxRule> source, string? country, string? region)
    {
        ArgumentNullException.ThrowIfNull(source);

        var normalizedRegion = string.IsNullOrWhiteSpace(region) ? null : region.Trim().ToLower();
        return normalizedRegion is null
            ? source.Where(r => r.Country == country && r.Region == null)
            : source.Where(r => r.Country == country && r.Region != null && r.Region.ToLower() == normalizedRegion);
    }

    /// <summary>Narrows the rules to one place and one audience; the uniqueness check asks it, because one rule exists per place and audience.</summary>
    /// <param name="source">The rules to narrow.</param>
    /// <param name="country">The country code, as <see cref="TaxRule.Country"/> stores it (upper case), or null for the default rule.</param>
    /// <param name="region">The region, compared without regard to case, or null for the country-wide rule.</param>
    /// <param name="appliesTo">The audience the rule is written for.</param>
    /// <returns>The rule of that place and audience; at most one exists.</returns>
    public static IQueryable<TaxRule> ForPlace(this IQueryable<TaxRule> source, string? country, string? region, TaxRuleAudience appliesTo)
    {
        ArgumentNullException.ThrowIfNull(source);

        return source.ForPlace(country, region).Where(r => r.AppliesTo == appliesTo);
    }

    /// <summary>
    /// Narrows the rules to those a kind of client is taxed by: the rules written for that kind and the rules written for every
    /// client, the former first, so the first row is the rule that wins.
    /// </summary>
    /// <param name="source">The rules to narrow, already limited to one place.</param>
    /// <param name="audience">The client's own kind: <see cref="TaxRuleAudience.Individuals"/> or <see cref="TaxRuleAudience.Businesses"/>.</param>
    /// <returns>The matching rules, the one written for the client's kind first.</returns>
    public static IQueryable<TaxRule> ForAudience(this IQueryable<TaxRule> source, TaxRuleAudience audience)
    {
        ArgumentNullException.ThrowIfNull(source);

        return source
            .Where(r => r.AppliesTo == audience || r.AppliesTo == TaxRuleAudience.All)
            .OrderBy(r => r.AppliesTo == TaxRuleAudience.All);
    }
}
