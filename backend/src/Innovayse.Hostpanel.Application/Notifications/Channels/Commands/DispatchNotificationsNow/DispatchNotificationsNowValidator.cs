using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.DispatchNotificationsNow;

/// <summary>Validator of <see cref="DispatchNotificationsNowCommand"/>; the command has no fields.</summary>
public sealed class DispatchNotificationsNowValidator : LocalizedValidator<DispatchNotificationsNowCommand>
{
    /// <summary>Initializes a new instance of the <see cref="DispatchNotificationsNowValidator"/> class.</summary>
    /// <param name="localizer">The validation message localizer.</param>
    public DispatchNotificationsNowValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
    }
}
