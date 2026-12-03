using Innovayse.Hostpanel.Shared.Contracts.Interfaces;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.PollCertificateOrdersCron;

/// <summary>
/// Scheduled command to bring every certificate order that is due up to date. Scheduled on startup by
/// <c>CertificateScheduledJobsStartup</c> and by its own handler after every pass, at the interval set in <c>ScheduledJobsOptions</c>.
/// </summary>
public sealed record PollCertificateOrdersCronCommand : IRecurringJob;
