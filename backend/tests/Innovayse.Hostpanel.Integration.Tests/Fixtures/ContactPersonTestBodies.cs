using System.Text.Json;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// The request and answer shape of a person (domain contact or order payer), shared by every test file that sends or reads one.
/// </summary>
internal static class ContactPersonTestBodies
{
    /// <summary>A complete person as a request sends it, with the last name "Tester" and an email made from the first name.</summary>
    /// <param name="firstName">The first name.</param>
    /// <param name="phone">The phone number as typed.</param>
    /// <returns>The body.</returns>
    public static object Person(string firstName, string phone = "+37410123456") => new
    {
        firstName,
        lastName = "Tester",
        phone,
        email = $"{firstName.ToLowerInvariant()}@example.com",
    };

    /// <summary>Reads a person out of an answer.</summary>
    /// <param name="person">The JSON object.</param>
    /// <returns>The four details.</returns>
    public static (string? FirstName, string? LastName, string? Phone, string? Email) Read(JsonElement person) => (
        person.GetProperty("firstName").GetString(),
        person.GetProperty("lastName").GetString(),
        person.GetProperty("phone").GetString(),
        person.GetProperty("email").GetString());

    /// <summary>Reads which fields a validation refusal names, lower-cased.</summary>
    /// <param name="response">The refusal.</param>
    /// <returns>The keys of its <c>errors</c> object.</returns>
    public static async Task<IReadOnlyList<string>> ErrorFieldsAsync(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return [.. body.RootElement.GetProperty("errors").EnumerateObject().Select(f => f.Name.ToLowerInvariant())];
    }
}
