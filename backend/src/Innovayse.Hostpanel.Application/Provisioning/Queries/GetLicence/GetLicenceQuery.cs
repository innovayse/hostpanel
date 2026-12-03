namespace Innovayse.Hostpanel.Application.Provisioning.Queries.GetLicence;

/// <summary>Reads the licence behind one service live from the vendor, for staff.</summary>
/// <param name="ServiceId">Client service primary key.</param>
public sealed record GetLicenceQuery(int ServiceId);
