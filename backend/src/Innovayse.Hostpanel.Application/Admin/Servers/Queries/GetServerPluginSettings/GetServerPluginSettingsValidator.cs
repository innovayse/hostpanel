using FluentValidation;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Admin.Servers.Queries.GetServerPluginSettings;

/// <summary>Validates <see cref="GetServerPluginSettingsQuery"/>.</summary>
public sealed class GetServerPluginSettingsValidator : LocalizedValidator<GetServerPluginSettingsQuery>
{
    /// <summary>The longest module id, as the server record stores it.</summary>
    private const int MaxModuleLength = 100;

    /// <summary>Initializes a new instance of the <see cref="GetServerPluginSettingsValidator"/> class.</summary>
    /// <param name="localizer">The validation message localizer.</param>
    public GetServerPluginSettingsValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(query => query.Module).NotEmpty().MaximumLength(MaxModuleLength);
        RuleFor(query => query.ServerId).GreaterThan(0).When(query => query.ServerId is not null);
    }
}
