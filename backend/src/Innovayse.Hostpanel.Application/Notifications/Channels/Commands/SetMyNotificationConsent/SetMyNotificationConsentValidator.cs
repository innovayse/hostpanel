using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.SetMyNotificationConsent;

/// <summary>Validates <see cref="SetMyNotificationConsentCommand"/>.</summary>
public sealed class SetMyNotificationConsentValidator : LocalizedValidator<SetMyNotificationConsentCommand>
{
    /// <summary>Initializes a new instance of the <see cref="SetMyNotificationConsentValidator"/> class.</summary>
    /// <param name="localizer">The validation message localizer.</param>
    public SetMyNotificationConsentValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.AddressKind).IsInEnum().WithMessage(L["NotificationAddressKindUnknown"]);
    }
}
