using Innovayse.Hostpanel.Application.Common.Validators;
using Innovayse.Hostpanel.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Innovayse.Hostpanel.Application.Clients.Commands.RecordClientEmailChanged;

/// <summary>Validates <see cref="RecordClientEmailChangedCommand"/>: the client id is a positive id.</summary>
public sealed class RecordClientEmailChangedValidator : LocalizedValidator<RecordClientEmailChangedCommand>
{
    /// <summary>Initializes the validator.</summary>
    /// <param name="localizer">String localizer for validation messages.</param>
    public RecordClientEmailChangedValidator(IStringLocalizer<ApplicationValidationMessages> localizer)
        : base(localizer)
    {
        RuleFor(x => x.ClientId).MustBePositiveId(L["ClientIdInvalid"]);
    }
}
