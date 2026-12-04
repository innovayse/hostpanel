using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.TestNotificationChannel;

/// <summary>Validator of <see cref="TestNotificationChannelCommand"/>; whether the id names a channel is the handler's answer.</summary>
public sealed class TestNotificationChannelValidator : LocalizedValidator<TestNotificationChannelCommand>
{
    /// <summary>Initializes a new instance of the <see cref="TestNotificationChannelValidator"/> class.</summary>
    /// <param name="localizer">The validation message localizer.</param>
    public TestNotificationChannelValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.PluginId).NotEmpty();
    }
}
