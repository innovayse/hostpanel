namespace Innovayse.Hostpanel.Domain.Domains;

/// <summary>
/// What the holder of a domain role agreed to, as the client stated it when they saved the contact. The two answers are
/// independent: a registry can need the details of a person who does not want them published.
/// </summary>
/// <param name="ShareWithRegistry">Whether the person's details may be sent to the registrar and the registry.</param>
/// <param name="PublishInWhois">Whether the person's details may be shown in the public WHOIS record.</param>
/// <param name="StatedAt">The moment the client stated it.</param>
public sealed record DomainRoleContactConsent(bool ShareWithRegistry, bool PublishInWhois, DateTimeOffset StatedAt);
