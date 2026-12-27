using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Clients.Commands.ResendMyInvitation;

/// <summary>Validates <see cref="ResendMyInvitationCommand"/> before the handler executes.</summary>
public sealed class ResendMyInvitationValidator : LocalizedValidator<ResendMyInvitationCommand>
{
    /// <summary>Initializes validator with localization service.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public ResendMyInvitationValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.InvitationId).MustBePositiveId(L["ClientInvitationIdInvalid"]);
    }
}
