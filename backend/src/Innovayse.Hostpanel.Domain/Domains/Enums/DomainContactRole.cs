namespace Innovayse.Hostpanel.Domain.Domains.Enums;

/// <summary>What a domain's contact person answers for, beside the registrant, whom the registrar holds.</summary>
public enum DomainContactRole
{
    /// <summary>Decides about the domain: ownership, transfers and changes of its data.</summary>
    Administrative = 0,

    /// <summary>Looks after the name servers and the DNS of the domain.</summary>
    Technical = 1,

    /// <summary>Answers for the payments of the domain.</summary>
    Financial = 2,
}
