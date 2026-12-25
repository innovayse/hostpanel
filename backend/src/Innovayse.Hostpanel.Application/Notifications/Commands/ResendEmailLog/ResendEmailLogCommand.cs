namespace Innovayse.Hostpanel.Application.Notifications.Commands.ResendEmailLog;

/// <summary>Command to send a failed logged email again to the same recipient with the same subject and body.</summary>
/// <param name="Id">The id of the failed email log entry.</param>
public sealed record ResendEmailLogCommand(int Id);
