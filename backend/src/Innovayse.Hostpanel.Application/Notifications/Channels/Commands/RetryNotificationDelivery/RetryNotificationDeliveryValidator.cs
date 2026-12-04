using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.RetryNotificationDelivery;

/// <summary>Validates <see cref="RetryNotificationDeliveryCommand"/>.</summary>
public sealed class RetryNotificationDeliveryValidator : LocalizedValidator<RetryNotificationDeliveryCommand>
{
    /// <summary>Initializes a new instance of the <see cref="RetryNotificationDeliveryValidator"/> class.</summary>
    /// <param name="localizer">The validation message localizer.</param>
    public RetryNotificationDeliveryValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.DeliveryId).MustBePositiveId(L["NotificationDeliveryIdInvalid"]);
    }
}
