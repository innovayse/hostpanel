namespace Innovayse.Hostpanel.Domain.Products;

/// <summary>
/// Judges a client's answers to a product's option groups as a whole: every answer names one of the product's
/// orderable groups, once, and every required group is answered.
/// </summary>
public static class ProductOptionSelection
{
    /// <summary>The most answers one order line may carry; far above any real product, it bounds the work an answer list causes.</summary>
    public const int MaxAnswers = 50;

    /// <summary>Checks the answers against the product's groups and returns what was chosen.</summary>
    /// <param name="groups">
    /// The product's groups with their options. A group with no option is not offered to the client, so it may not be
    /// answered and is never required.
    /// </param>
    /// <param name="answers">The client's answers, any order.</param>
    /// <returns>
    /// The choices in the groups' display order. A group answered "nothing" (a checkbox left off, a quantity of zero, an
    /// empty text) has no entry.
    /// </returns>
    /// <exception cref="DomainRuleException">
    /// <see cref="ProductsErrors.ProductOptionAnswerInvalid"/> when the answers do not fit the groups: too many, a group
    /// not offered, a group answered twice, a required group left unanswered, or an answer its group refuses.
    /// </exception>
    public static IReadOnlyList<ChosenProductOption> Resolve(
        IReadOnlyCollection<ProductOptionGroup> groups, IReadOnlyCollection<ProductOptionAnswer> answers)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(answers);

        if (answers.Count > MaxAnswers)
        {
            throw Invalid($"At most {MaxAnswers} options may be answered.");
        }

        var offered = groups.Where(g => g.Options.Count > 0).ToDictionary(g => g.Id);
        var byGroup = new Dictionary<int, ProductOptionAnswer>(answers.Count);
        foreach (var answer in answers)
        {
            ArgumentNullException.ThrowIfNull(answer);
            if (!offered.ContainsKey(answer.GroupId))
            {
                throw Invalid($"Option group {answer.GroupId} is not offered with this product.");
            }

            if (!byGroup.TryAdd(answer.GroupId, answer))
            {
                throw Invalid($"Option group {answer.GroupId} is answered more than once.");
            }
        }

        var chosen = new List<ChosenProductOption>(byGroup.Count);
        foreach (var group in offered.Values.OrderBy(g => g.DisplayOrder).ThenBy(g => g.Id))
        {
            if (!byGroup.TryGetValue(group.Id, out var answer))
            {
                if (group.IsRequired)
                {
                    throw Invalid($"Option group {group.Id} is required.");
                }

                continue;
            }

            var choice = group.Answer(answer);
            if (choice is not null)
            {
                chosen.Add(choice);
            }
        }

        return chosen;
    }

    /// <summary>Builds the refusal every malformed answer ends in.</summary>
    /// <param name="message">What was wrong, for the log.</param>
    /// <returns>The exception to throw.</returns>
    internal static DomainRuleException Invalid(string message)
    {
        return new DomainRuleException(ProductsErrors.ProductOptionAnswerInvalid, message);
    }
}
