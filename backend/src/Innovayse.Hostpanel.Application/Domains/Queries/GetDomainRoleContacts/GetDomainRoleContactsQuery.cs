namespace Innovayse.Hostpanel.Application.Domains.Queries.GetDomainRoleContacts;

/// <summary>Query to read the administrative, technical and financial contacts of a domain.</summary>
/// <param name="DomainId">Primary key of the domain.</param>
public sealed record GetDomainRoleContactsQuery(int DomainId);
