using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Clients.Commands.ResendInvitation;

/// <summary>Validates <see cref="ResendInvitationCommand"/> before the handler executes.</summary>
public sealed class ResendInvitationValidator : LocalizedValidator<ResendInvitationCommand>
{
    /// <summary>Initializes validator with localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public ResendInvitationValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ClientId).MustBePositiveId(L["ClientIdInvalid"]);
        RuleFor(x => x.InvitationId).MustBePositiveId(L["ClientInvitationIdInvalid"]);
    }
}
