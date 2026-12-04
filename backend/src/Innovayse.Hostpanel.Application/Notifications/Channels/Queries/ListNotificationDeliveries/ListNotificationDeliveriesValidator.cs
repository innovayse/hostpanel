using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Innovayse.Hostpanel.Domain.Notifications;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Queries.ListNotificationDeliveries;

/// <summary>Validates <see cref="ListNotificationDeliveriesQuery"/>.</summary>
public sealed class ListNotificationDeliveriesValidator : ListQueryValidator<ListNotificationDeliveriesQuery>
{
    /// <summary>Initializes a new instance of the <see cref="ListNotificationDeliveriesValidator"/> class.</summary>
    /// <param name="localizer">The validation message localizer.</param>
    public ListNotificationDeliveriesValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.PluginId)
            .MaximumLength(NotificationChannelSubscription.PluginIdMaxLength)
            .WithMessage(L["NotificationDeliveryFilterInvalid"]);
        RuleFor(x => x.Status)
            .IsInEnum()
            .When(x => x.Status is not null)
            .WithMessage(L["NotificationDeliveryFilterInvalid"]);
        RuleFor(x => x.Search)
            .Empty()
            .WithMessage(L["NotificationDeliveryFilterInvalid"]);
    }
}
