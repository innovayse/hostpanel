namespace Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;

/// <summary>The data of the staff alert about a mail the relay refused for good.</summary>
/// <param name="Recipient">The address the mail was sent to.</param>
/// <param name="MailSubject">The subject of the mail that was not delivered.</param>
/// <param name="Reason">The closed reason the relay refused it (an <c>EmailSendFailure</c> name).</param>
/// <param name="TemplateSlug">The template the undelivered mail was rendered from.</param>
public sealed record EmailDeliveryFailedAdminTemplateModel(string Recipient, string MailSubject, string Reason, string TemplateSlug) : EmailTemplateModel;
