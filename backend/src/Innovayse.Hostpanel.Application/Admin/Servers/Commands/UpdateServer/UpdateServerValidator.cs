using FluentValidation;
using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Admin.Servers.Extensions;
using Innovayse.Hostpanel.Application.Common;
using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Admin.Servers.Commands.UpdateServer;

/// <summary>Validates <see cref="UpdateServerCommand"/> before it reaches the handler.</summary>
public sealed class UpdateServerValidator : LocalizedValidator<UpdateServerCommand>
{
    /// <summary>Longest a server name may be.</summary>
    private const int NameMaxLength = 200;

    /// <summary>Longest an API username may be.</summary>
    private const int UsernameMaxLength = 100;

    /// <summary>
    ///     Initializes validator with localization service.
    /// </summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public UpdateServerValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.Id).MustBePositiveId(L["ServerIdInvalid"]);

        RuleFor(x => x.Name).NotEmpty().WithMessage(L["ServerNameRequired"])
            .MaximumLength(NameMaxLength).WithMessage(L["ServerNameTooLong", NameMaxLength]);

        RuleFor(x => x.Endpoint.Hostname).NotEmpty().WithMessage(L["ServerHostnameRequired"])
            .MaximumLength(ServerApiHostRules.MaxLength).WithMessage(L["ServerHostnameTooLong", ServerApiHostRules.MaxLength]);

        RuleFor(x => x.Module).Must(PluginServerModules.IsWellFormed).WithMessage(L["ServerModuleInvalid"]);

        // Optional: blank means the API is dialled at the hostname.
        RuleFor(x => x.Endpoint.ApiHost)
            .MustBeAnApiHost(L["ServerHostnameTooLong", ServerApiHostRules.MaxLength], L["ServerApiHostInvalid"], L["ServerApiHostRefused"]);

        RuleFor(x => x.Username).NotEmpty().WithMessage(L["ServerUsernameRequired"])
            .MaximumLength(UsernameMaxLength).WithMessage(L["ServerUsernameTooLong", UsernameMaxLength]);

        RuleFor(x => x.Credentials.Password).MaximumLength(ProtectedValueLimits.ServerPassword)
            .WithMessage(L["ServerCredentialTooLong", ProtectedValueLimits.ServerPassword]);
        RuleFor(x => x.Credentials.ApiToken).MaximumLength(ProtectedValueLimits.ServerApiToken)
            .WithMessage(L["ServerCredentialTooLong", ProtectedValueLimits.ServerApiToken]);
        RuleFor(x => x.Credentials.AccessHash).MaximumLength(ProtectedValueLimits.ServerAccessHash)
            .WithMessage(L["ServerCredentialTooLong", ProtectedValueLimits.ServerAccessHash]);

        // Optional: blank means clients are offered no webmail link.
        RuleFor(x => x.Hosting.WebmailAddress).Must(ServerWebmailAddressRules.IsWellFormed)
            .WithMessage(L["ServerWebmailAddressInvalid", ServerWebmailAddressRules.MaxLength]);

        RuleFor(x => x.Hosting.MonthlyCost).GreaterThanOrEqualTo(0).WithMessage(L["ServerMonthlyCostInvalid"]);

        RuleFor(x => x.Limits.MaxAccounts).GreaterThan(0).When(x => x.Limits.MaxAccounts.HasValue)
            .WithMessage(L["ServerMaxAccountsInvalid"]);
    }
}
