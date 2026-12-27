using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Clients.Commands.CancelMyInvitation;

/// <summary>Validates <see cref="CancelMyInvitationCommand"/> before the handler executes.</summary>
public sealed class CancelMyInvitationValidator : LocalizedValidator<CancelMyInvitationCommand>
{
    /// <summary>Initializes validator with localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public CancelMyInvitationValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.InvitationId).MustBePositiveId(L["ClientInvitationIdInvalid"]);
    }
}
