using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.DispatchNotificationsCron;

/// <summary>Validator of <see cref="DispatchNotificationsCronCommand"/>; the command has no fields.</summary>
public sealed class DispatchNotificationsCronValidator : LocalizedValidator<DispatchNotificationsCronCommand>
{
    /// <summary>Initializes a new instance of the <see cref="DispatchNotificationsCronValidator"/> class.</summary>
    /// <param name="localizer">The validation message localizer.</param>
    public DispatchNotificationsCronValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
    }
}
