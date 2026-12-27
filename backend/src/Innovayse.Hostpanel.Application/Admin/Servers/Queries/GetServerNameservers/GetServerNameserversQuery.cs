namespace Innovayse.Hostpanel.Application.Admin.Servers.Queries.GetServerNameservers;

/// <summary>Reads the nameserver host names of one server, such as for the mail that tells a client their service is ready.</summary>
/// <param name="ServerId">The server to read.</param>
public sealed record GetServerNameserversQuery(int ServerId);
