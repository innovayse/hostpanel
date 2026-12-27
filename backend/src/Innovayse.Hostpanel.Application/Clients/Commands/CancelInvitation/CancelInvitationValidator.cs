using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Clients.Commands.CancelInvitation;

/// <summary>Validates <see cref="CancelInvitationCommand"/> before the handler executes.</summary>
public sealed class CancelInvitationValidator : LocalizedValidator<CancelInvitationCommand>
{
    /// <summary>Initializes validator with localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public CancelInvitationValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ClientId).MustBePositiveId(L["ClientIdInvalid"]);
        RuleFor(x => x.InvitationId).MustBePositiveId(L["ClientInvitationIdInvalid"]);
    }
}
