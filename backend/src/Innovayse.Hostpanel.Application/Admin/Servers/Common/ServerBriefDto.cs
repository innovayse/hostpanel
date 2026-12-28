namespace Innovayse.Hostpanel.Application.Admin.Servers.Common;

/// <summary>
/// The few facts about a server that other modules show next to a service (its name, where it
/// answers and where its webmail is), so they never read the Servers table themselves. <see cref="ServerOptionDto"/> extends it with the
/// server's state and capacity, so the two never describe the same facts twice.
/// </summary>
/// <param name="Id">The server's id.</param>
/// <param name="Name">The server's display name.</param>
/// <param name="Hostname">The server's host name.</param>
/// <param name="IpAddress">The server's IP address, when one is recorded.</param>
/// <param name="Module">The server's control panel module id, as stored.</param>
/// <param name="WebmailAddress">The address clients open the server's webmail at, or null when none is offered.</param>
public record ServerBriefDto(int Id, string Name, string Hostname, string? IpAddress, string Module, string? WebmailAddress);
