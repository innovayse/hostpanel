namespace Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;

/// <summary>A service as the suspended, unsuspended and terminated emails read it.</summary>
/// <param name="ServiceId">The service, read as <c>service_id</c>.</param>
/// <param name="ProductName">The name of the product, read as <c>product_name</c>.</param>
/// <param name="Domain">The service's domain, or an empty text when it has none, read as <c>domain</c>.</param>
/// <param name="ServiceUrl">The absolute link to the service in the client area, read as <c>service_url</c>.</param>
public sealed record ServiceLifecycleTemplateData(int ServiceId, string ProductName, string Domain, string ServiceUrl);
