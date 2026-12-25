namespace Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;

/// <summary>Data for the <c>service-suspended</c> email.</summary>
/// <param name="Service">The service, read as <c>{{ service.* }}</c>.</param>
public sealed record ServiceSuspendedTemplateModel(ServiceLifecycleTemplateData Service) : EmailTemplateModel;
