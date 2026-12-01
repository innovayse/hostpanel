using Microsoft.AspNetCore.Mvc.Testing;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// The host a virtual server use case test talks to, and the gateway its servers resolve to. The host is shared by every test of a
/// class (building one costs memory a test run cannot spare); the gateway is the test's own.
/// </summary>
/// <param name="Web">The derived host, shared by the class.</param>
/// <param name="Gateway">The gateway this test scripts and reads back.</param>
public sealed record VirtualServerHost(WebApplicationFactory<Program> Web, FakeVirtualServerGateway Gateway);
