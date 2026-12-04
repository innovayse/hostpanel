namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// The control panel modules the provisioning test doubles stand in for. The host provisions no panel itself, so every test that
/// needs a panel server uses these ids, the way an installed panel plugin's module ids are stored: <see cref="Primary"/> for the
/// usual server, <see cref="Second"/> where a test needs a second panel (two modules in use, a module filter).
/// </summary>
public static class TestPanelModules
{
    /// <summary>The id of the panel most tests seed their servers on, as an installed panel plugin would declare it.</summary>
    public const string Primary = "fake-panel";

    /// <summary>The id of a second panel, as an installed panel plugin would declare it.</summary>
    public const string Second = "test-panel";

    /// <summary>Every module the test doubles report as supported: <see cref="Primary"/> and <see cref="Second"/>.</summary>
    public static IReadOnlyCollection<string> Supported { get; } = Array.AsReadOnly([Primary, Second]);
}
