using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.UpdateNotificationChannel;

/// <summary>Validator of <see cref="UpdateNotificationChannelCommand"/>: a known language and only known staff kinds.</summary>
public sealed class UpdateNotificationChannelValidator : LocalizedValidator<UpdateNotificationChannelCommand>
{
    /// <summary>Initializes a new instance of the <see cref="UpdateNotificationChannelValidator"/> class.</summary>
    /// <param name="localizer">The validation message localizer.</param>
    public UpdateNotificationChannelValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.Locale)
            .Must(locale => locale is not null && NotificationChannelCatalogue.IsLocale(locale))
            .WithMessage(L["NotificationLocaleUnknown"]);
        RuleFor(x => x.EventKinds)
            .NotNull()
            .Must(kinds => kinds is null || kinds.All(kind => kind is not null && NotificationChannelCatalogue.IsStaffKind(kind)))
            .WithMessage(L["NotificationKindUnknown"]);
        RuleFor(x => x.ClientAddressKind)
            .IsInEnum()
            .When(x => x.ClientAddressKind is not null)
            .WithMessage(L["NotificationAddressKindUnknown"]);
        RuleFor(x => x.ClientEventKinds)
            .Must(kinds => kinds is null || kinds.All(kind => kind is not null && NotificationChannelCatalogue.IsClientKind(kind)))
            .WithMessage(L["NotificationKindUnknown"]);
    }
}
