using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ChangePackage;

/// <summary>Changes the hosting package assigned to a provisioned account on its server.</summary>
/// <param name="ServiceId">Client service primary key. Overlaid from the route.</param>
/// <param name="NewPackage">The name of the new hosting package to assign.</param>
/// <param name="TargetProductId">
/// The product the package belongs to, whose panel options go to the plugin with the change; <see langword="null"/> for the
/// service's own product. Set by the callers inside the module, never read from a request body.
/// </param>
public sealed record ChangePackageCommand(
    int ServiceId,
    string NewPackage,
    [property: JsonIgnore] int? TargetProductId = null);
