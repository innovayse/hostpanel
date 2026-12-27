namespace Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;

/// <summary>
/// A provisioned service as its email reads it. Everything but the id and the panel's reference is optional, because not every
/// service has it; a template shows a line only where the value is there. It carries no password.
/// </summary>
/// <param name="Id">The service id, read as <c>id</c>.</param>
/// <param name="ProvisioningRef">The panel's reference for the account, read as <c>provisioning_ref</c>.</param>
/// <param name="ProductName">The name of the product, read as <c>product_name</c>.</param>
/// <param name="Url">The service's page in the client area, read as <c>url</c>.</param>
/// <param name="Domain">The service's domain, when it has one, read as <c>domain</c>.</param>
/// <param name="Username">The panel user name, when it has one, read as <c>username</c>.</param>
/// <param name="PanelUrl">The control panel's sign-in address, when the panel names one, read as <c>panel_url</c>.</param>
/// <param name="ServerIp">The service's or server's IP address, when known, read as <c>server_ip</c>.</param>
/// <param name="Nameservers">The server's nameservers separated by commas, when set, read as <c>nameservers</c>.</param>
public sealed record ProvisionedServiceTemplateData(
    int Id,
    string ProvisioningRef,
    string ProductName,
    string Url,
    string? Domain,
    string? Username,
    string? PanelUrl,
    string? ServerIp,
    string? Nameservers);
