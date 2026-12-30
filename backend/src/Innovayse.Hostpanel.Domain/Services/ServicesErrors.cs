namespace Innovayse.Hostpanel.Domain.Services;

/// <summary>
/// Refusal codes the <see cref="ClientService"/> aggregate throws as
/// <see cref="Innovayse.Hostpanel.Domain.DomainRuleException"/>.
/// </summary>
/// <remarks>
/// Declared here, not in <c>Application.Common.Errors.HostpanelErrorCodes</c>, because Domain may
/// not reference Application; <c>HostpanelErrorCodes</c> re-declares the same string values from
/// these constants so <c>ResourceCoverageTests</c> (which only reflects over
/// <c>HostpanelErrorCodes</c>) still requires a sentence for each one in every language.
/// </remarks>
public static class ServicesErrors
{
    /// <summary>The service is not Active, so it cannot be suspended (400): <see cref="ClientService.Suspend"/>, and a client may not run an action on its virtual server.</summary>
    public const string ServiceNotActive = "SERVICE_NOT_ACTIVE";

    /// <summary>The service is not Active, so it cannot change plan (400): <see cref="ClientService.ChangePlan"/>.</summary>
    public const string ServicePlanChangeNotActive = "SERVICE_PLAN_CHANGE_NOT_ACTIVE";

    /// <summary>The service is not in a running free trial (409): <see cref="ClientService.BeginTrialConversion"/>.</summary>
    public const string ServiceNotInTrial = "SERVICE_NOT_IN_TRIAL";

    /// <summary>
    /// The next due date of a service whose free trial is running cannot be changed (409), from
    /// <see cref="ClientService.ChangeBillingTerms"/>: the trial's conversion invoice is found by that date.
    /// </summary>
    public const string ServiceTrialDueDateFixed = "SERVICE_TRIAL_DUE_DATE_FIXED";

    /// <summary>
    /// A service bought once cannot be given a recurring amount, a renewal date, automatic billing or a recurring product
    /// (409), from <see cref="ClientService.ChangeBillingTerms"/>, and a product bought once cannot start a renewing service.
    /// </summary>
    public const string ServiceOneTimeNeverRenews = "SERVICE_ONE_TIME_NEVER_RENEWS";

    /// <summary>
    /// A service bought once has no hosting account and nothing running, so a client can neither cancel it nor change its
    /// password (409).
    /// </summary>
    public const string ServiceOneTimeNothingToManage = "SERVICE_ONE_TIME_NOTHING_TO_MANAGE";

    /// <summary>The service is already terminated (400): <see cref="ClientService.Terminate"/>.</summary>
    public const string ServiceTerminateNotAllowed = "SERVICE_TERMINATE_NOT_ALLOWED";

    /// <summary>The service is not Suspended (400): <see cref="ClientService.Unsuspend"/>.</summary>
    public const string ServiceNotSuspended = "SERVICE_NOT_SUSPENDED";

    /// <summary>
    /// The service is not Pending (400), from <see cref="ClientService.AssignHostingAccount"/>,
    /// <see cref="ClientService.Activate"/> and <see cref="ClientService.ActivateDigital"/>.
    /// </summary>
    public const string ServiceNotPending = "SERVICE_NOT_PENDING";

    /// <summary>
    /// The service is Terminated, which no status leaves (400), from <see cref="ClientService.StatusChangeRefusal"/>.
    /// </summary>
    public const string ServiceTerminatedStatusLocked = "SERVICE_TERMINATED_STATUS_LOCKED";

    /// <summary>
    /// Nothing is moved back to Pending (400), from <see cref="ClientService.StatusChangeRefusal"/>.
    /// </summary>
    public const string ServiceStatusPendingUnreachable = "SERVICE_STATUS_PENDING_UNREACHABLE";

    /// <summary>
    /// A Pending service was asked to become Active or Suspended before it was activated (400),
    /// from <see cref="ClientService.StatusChangeRefusal"/>.
    /// </summary>
    public const string ServicePendingNotActivated = "SERVICE_PENDING_NOT_ACTIVATED";

    /// <summary>
    /// A hold date without the suspension hold, or a termination reason without the end-of-cycle
    /// termination (400), from <see cref="ClientService.ConfigureAutomation"/>.
    /// </summary>
    public const string ServiceAutomationInconsistent = "SERVICE_AUTOMATION_INCONSISTENT";

    /// <summary>The service is not Terminated (409), from <see cref="ClientService.CorrectTerminationDate"/>.</summary>
    public const string ServiceNotTerminated = "SERVICE_NOT_TERMINATED";

    /// <summary>
    /// The plan change request is not in the status the move needs (409), from the transitions of
    /// <see cref="ServiceChangeRequest"/>.
    /// </summary>
    public const string ServiceChangeInvalidState = "SERVICE_CHANGE_INVALID_STATE";
}
