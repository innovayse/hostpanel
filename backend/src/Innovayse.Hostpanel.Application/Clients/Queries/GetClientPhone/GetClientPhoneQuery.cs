namespace Innovayse.Hostpanel.Application.Clients.Queries.GetClientPhone;

/// <summary>
/// Requests the phone number on a client record, so the Notifications module can read the address a text message goes to
/// without reading the Clients tables.
/// </summary>
/// <param name="ClientId">The client record whose phone is asked for.</param>
public sealed record GetClientPhoneQuery(int ClientId);
