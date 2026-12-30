/**
 * Shared option lists for the admin screens: every dropdown and radio group whose values are a
 * closed set the API defines. Each `value` is a member of the enum or const object in `types/`,
 * never a repeated literal. Badge colours live in `tones.ts`, not here.
 *
 * Option labels are getters so they resolve in the operator's current language each time a
 * dropdown reads them, rather than freezing the language that was active at import time.
 */

import { TrialStatus } from '@/types/trialstatus'
import { translate } from '@/lib/translate'
import { STOREFRONT_LOCALES } from '@/lib/storefrontTranslations'
import { ClientStatus } from '@/types/client'
import { ContactType } from '@/types/contact'
import { CurrencyCode } from '@/types/currency'
import { BillableItemType, RecurringPeriod } from '@/types/billableitem'
import { DnsRecordType, DomainStatus } from '@/types/domain'
import { CampaignStatus } from '@/types/emailcampaign'
import { EmailLogOutcome } from '@/types/emaillog'
import { EnabledFilter } from '@/types/enabledfilter'
import { GatewayLogResult } from '@/types/gatewaylog'
import { FraudCheckKind, FraudDecision, FraudReasonCode } from '@/types/fraud'
import { InvoiceStatus, InvoiceTransactionType } from '@/types/invoice'
import { NetworkIssuePriority, NetworkIssueStatus, NetworkIssueType } from '@/types/networkissue'
import { OrderItemFulfilmentState, OrderStatus } from '@/types/order'
import { PublishedFilter } from '@/types/publishedfilter'
import { QuoteStage, QuoteValidity } from '@/types/quote'
import { BillingCycle, ServiceStatus } from '@/types/service'
import { TicketPriority, TicketStatus } from '@/types/ticket'
import { PaymentMethod, TransactionDirection } from '@/types/transaction'

/**
 * One option of a dropdown or radio group: the wire value and the label shown for it.
 *
 * @typeParam T - The wire value type; an enum when the options cover a closed set.
 */
export interface SelectOption<T extends string = string> {
  /** Value stored and sent to the API. */
  value: T
  /** Text shown to the operator, in the current language. */
  label: string
}

/** Client account status options for dropdowns. */
export const CLIENT_STATUS_OPTIONS: SelectOption<ClientStatus>[] = [
  { value: ClientStatus.Active, get label() { return translate('shared.active') } },
  { value: ClientStatus.Inactive, get label() { return translate('shared.inactive') } },
  { value: ClientStatus.Suspended, get label() { return translate('clients.clientForm.suspended') } },
  { value: ClientStatus.Closed, get label() { return translate('clients.clientForm.closed') } },
]

/** Every contact type, for naming a contact's type in a list and in the contact form. */
export const CONTACT_TYPE_OPTIONS: SelectOption<ContactType>[] = [
  { value: ContactType.Billing, get label() { return translate('nav.billing') } },
  { value: ContactType.Technical, get label() { return translate('clients.contactForm.technical') } },
  { value: ContactType.General, get label() { return translate('nav.settingsChildren.general') } },
]

/** Every kind of invoice transaction, for naming it in the transaction list of an invoice. */
export const TRANSACTION_TYPE_OPTIONS: SelectOption<InvoiceTransactionType>[] = [
  { value: InvoiceTransactionType.Payment, get label() { return translate('billing.gatewayLog.payment') } },
  { value: InvoiceTransactionType.Refund, get label() { return translate('billing.gatewayLog.refund') } },
  { value: InvoiceTransactionType.Credit, get label() { return translate('billing.gatewayLog.credit') } },
  { value: InvoiceTransactionType.Reversal, get label() { return translate('billing.gatewayLog.reversal') } },
]

/** Service status options for dropdowns. */
export const SERVICE_STATUS_OPTIONS: SelectOption<ServiceStatus>[] = [
  { value: ServiceStatus.Pending, get label() { return translate('constants.serviceStatusOptions.pending') } },
  { value: ServiceStatus.Active, get label() { return translate('shared.active') } },
  { value: ServiceStatus.Suspended, get label() { return translate('clients.clientForm.suspended') } },
  { value: ServiceStatus.Terminated, get label() { return translate('constants.serviceStatusOptions.terminated') } },
]

/** Language options for dropdowns: the default, then every content language (the one shared list) by its own name. */
export const LANGUAGE_OPTIONS: SelectOption[] = [
  { value: '', get label() { return translate('shared.default') } },
  ...STOREFRONT_LOCALES.map((locale): SelectOption => ({ value: locale, get label() { return translate(`storefront.locales.${locale}`) } })),
]

/** Domain status options for dropdowns. */
export const DOMAIN_STATUS_OPTIONS: SelectOption[] = [
  { value: DomainStatus.Active, get label() { return translate('shared.active') } },
  { value: DomainStatus.PendingRegistration, get label() { return translate('constants.domainStatusOptions.pendingRegistration') } },
  { value: DomainStatus.PendingTransfer, get label() { return translate('constants.domainStatusOptions.pendingTransfer') } },
  { value: DomainStatus.Expired, get label() { return translate('billing.quotesList.expired') } },
  { value: DomainStatus.Redemption, get label() { return translate('constants.domainStatusOptions.redemption') } },
  { value: DomainStatus.Transferred, get label() { return translate('constants.domainStatusOptions.transferred') } },
  { value: DomainStatus.Cancelled, get label() { return translate('clients.clientSummary.cancelled') } },
]

/** Enabled-state filter options of a list whose rows are switched on or off (TLD configurations, tax rules). */
export const ENABLED_FILTER_OPTIONS: SelectOption<EnabledFilter>[] = [
  { value: EnabledFilter.Enabled, get label() { return translate('shared.enabled') } },
  { value: EnabledFilter.Disabled, get label() { return translate('shared.disabled') } },
]

/** Email campaign status options for the list's status filter. */
export const CAMPAIGN_STATUS_OPTIONS: SelectOption<CampaignStatus>[] = [
  { value: CampaignStatus.Draft, get label() { return translate('emailCampaigns.status.Draft') } },
  { value: CampaignStatus.Scheduled, get label() { return translate('emailCampaigns.status.Scheduled') } },
  { value: CampaignStatus.Sending, get label() { return translate('emailCampaigns.status.Sending') } },
  { value: CampaignStatus.Sent, get label() { return translate('emailCampaigns.status.Sent') } },
]

/** Payment method options for dropdowns (the empty entry means "none"). */
export const PAYMENT_METHOD_OPTIONS: SelectOption[] = [
  { value: '', get label() { return translate('shared.none') } },
  { value: PaymentMethod.Card, get label() { return translate('billing.addTransaction.creditDebitCard') } },
  { value: PaymentMethod.BankTransfer, get label() { return translate('constants.paymentMethodOptions.bankTransfer') } },
]

/** Payment methods a ledger transaction can name (the empty "none" entry is the caller's). */
export const TRANSACTION_METHOD_OPTIONS: SelectOption[] = [
  { value: PaymentMethod.Card, get label() { return translate('billing.addTransaction.creditDebitCard') } },
]

/** Currencies a billable item can be priced in. */
export const CURRENCY_OPTIONS: SelectOption[] = [
  { value: CurrencyCode.Usd, label: 'USD' },
  { value: CurrencyCode.Eur, label: 'EUR' },
  { value: CurrencyCode.Gbp, label: 'GBP' },
  { value: CurrencyCode.Amd, label: 'AMD' },
]

/** DNS record type options for dropdowns. */
export const DNS_RECORD_TYPE_OPTIONS: SelectOption[] = [
  { value: DnsRecordType.A, label: 'A' },
  { value: DnsRecordType.Aaaa, label: 'AAAA' },
  { value: DnsRecordType.Cname, label: 'CNAME' },
  { value: DnsRecordType.Mx, label: 'MX' },
  { value: DnsRecordType.Txt, label: 'TXT' },
  { value: DnsRecordType.Ns, label: 'NS' },
  { value: DnsRecordType.Srv, label: 'SRV' },
]

/** Billing cycle options for service dropdowns. */
export const BILLING_CYCLE_OPTIONS: SelectOption[] = [
  { value: BillingCycle.Monthly, get label() { return translate('settings.productForm.monthly') } },
  { value: BillingCycle.Quarterly, get label() { return translate('settings.productForm.quarterly') } },
  { value: BillingCycle.SemiAnnual, get label() { return translate('settings.productForm.semiAnnual') } },
  { value: BillingCycle.Annual, get label() { return translate('settings.productForm.annual') } },
  { value: BillingCycle.Biennial, get label() { return translate('settings.productForm.biennial') } },
]

/**
 * What a billing cycle column says: the cycle, or that the purchase is made once and has none.
 *
 * @param isOneTime - Whether the product or service is bought once and never renewed.
 * @param cycle - The stored billing cycle, which means nothing for a one-time purchase.
 * @returns The translated label.
 */
export const billingCycleLabel = (isOneTime: boolean, cycle: string): string =>
  isOneTime ? translate('shared.oneTime') : (BILLING_CYCLE_OPTIONS.find((option) => option.value === cycle)?.label ?? cycle)

/** Free trial state options for the service list filter. */
export const TRIAL_STATUS_OPTIONS: SelectOption[] = [
  { value: TrialStatus.Active, get label() { return translate('services.trial.status.Active') } },
  { value: TrialStatus.AwaitingPayment, get label() { return translate('services.trial.status.AwaitingPayment') } },
  { value: TrialStatus.ConvertedToPaid, get label() { return translate('services.trial.status.ConvertedToPaid') } },
  { value: TrialStatus.Terminated, get label() { return translate('services.trial.status.Terminated') } },
]

/** Billable item type options: a one time charge or a recurring one. */
export const BILLABLE_ITEM_TYPE_OPTIONS: SelectOption<BillableItemType>[] = [
  { value: BillableItemType.OneTime, get label() { return translate('billing.billableItems.typeOneTime') } },
  { value: BillableItemType.Recurring, get label() { return translate('billing.billableItems.typeRecurring') } },
]

/** How often a recurring billable item repeats. */
export const RECURRING_PERIOD_OPTIONS: SelectOption<RecurringPeriod>[] = [
  { value: RecurringPeriod.Weekly, get label() { return translate('constants.recurringPeriodOptions.weekly') } },
  { value: RecurringPeriod.Monthly, get label() { return translate('constants.recurringPeriodOptions.monthly') } },
  { value: RecurringPeriod.Quarterly, get label() { return translate('constants.recurringPeriodOptions.quarterly') } },
  { value: RecurringPeriod.Annually, get label() { return translate('constants.recurringPeriodOptions.annually') } },
]

/** Every invoice status, for the invoice filters and for naming a status; a filter puts its own "any" choice in front. */
export const INVOICE_STATUS_OPTIONS: SelectOption<InvoiceStatus>[] = [
  { value: InvoiceStatus.Draft, get label() { return translate('clients.clientSummary.draft') } },
  { value: InvoiceStatus.Unpaid, get label() { return translate('billing.invoiceDetail.unpaid') } },
  { value: InvoiceStatus.PaymentPending, get label() { return translate('billing.invoicesList.paymentPending') } },
  { value: InvoiceStatus.Paid, get label() { return translate('clients.clientSummary.paid') } },
  { value: InvoiceStatus.Overdue, get label() { return translate('clients.clientSummary.overdue') } },
  { value: InvoiceStatus.Collections, get label() { return translate('billing.invoicesList.collections') } },
  { value: InvoiceStatus.Cancelled, get label() { return translate('clients.clientSummary.cancelled') } },
  { value: InvoiceStatus.PartiallyRefunded, get label() { return translate('clients.clientSummary.partiallyRefunded') } },
  { value: InvoiceStatus.Refunded, get label() { return translate('clients.clientSummary.refunded') } },
]

/** Every quote stage, for the quote form and the quote filters; a filter puts its own "any" choice in front. */
export const QUOTE_STAGE_OPTIONS: SelectOption<QuoteStage>[] = [
  { value: QuoteStage.Draft, get label() { return translate('clients.clientSummary.draft') } },
  { value: QuoteStage.Delivered, get label() { return translate('billing.addQuote.delivered') } },
  { value: QuoteStage.OnHold, get label() { return translate('billing.addQuote.onHold') } },
  { value: QuoteStage.Accepted, get label() { return translate('billing.addQuote.accepted') } },
  { value: QuoteStage.Lost, get label() { return translate('billing.addQuote.lost') } },
  { value: QuoteStage.Expired, get label() { return translate('billing.quotesList.expired') } },
  { value: QuoteStage.Dead, get label() { return translate('billing.addQuote.dead') } },
]

/** Quote validity options for the quote filters; a filter puts its own "any" choice in front. */
export const QUOTE_VALIDITY_OPTIONS: SelectOption<QuoteValidity>[] = [
  { value: QuoteValidity.Valid, get label() { return translate('billing.quotesList.valid') } },
  { value: QuoteValidity.Expired, get label() { return translate('billing.quotesList.expired') } },
]

/** Transaction direction options for the transaction filters; a filter puts its own "any" choice in front. */
export const TRANSACTION_DIRECTION_OPTIONS: SelectOption<TransactionDirection>[] = [
  { value: TransactionDirection.In, get label() { return translate('billing.transactionsList.paymentsReceived') } },
  { value: TransactionDirection.Out, get label() { return translate('billing.transactionsList.paymentsSent') } },
]

/** Gateway log outcome options for the log's result filter; a filter puts its own "any" choice in front. */
export const GATEWAY_LOG_RESULT_OPTIONS: SelectOption<GatewayLogResult>[] = [
  { value: GatewayLogResult.Payment, get label() { return translate('billing.gatewayLog.payment') } },
  { value: GatewayLogResult.Refund, get label() { return translate('billing.gatewayLog.refund') } },
  { value: GatewayLogResult.Credit, get label() { return translate('billing.gatewayLog.credit') } },
  { value: GatewayLogResult.Pending, get label() { return translate('billing.gatewayLog.pending') } },
  { value: GatewayLogResult.Reversal, get label() { return translate('billing.gatewayLog.reversal') } },
]

/** Email log outcome options for the log's outcome filter; a filter puts its own "any" choice in front. */
export const EMAIL_LOG_OUTCOME_OPTIONS: SelectOption<EmailLogOutcome>[] = [
  { value: EmailLogOutcome.Delivered, get label() { return translate('constants.emailLogOutcomeOptions.delivered') } },
  { value: EmailLogOutcome.Failed, get label() { return translate('constants.emailLogOutcomeOptions.failed') } },
]

/** Published-state options for the knowledge base and announcement filters; a filter puts its own "any" choice in front. */
export const PUBLISHED_FILTER_OPTIONS: SelectOption<PublishedFilter>[] = [
  { value: PublishedFilter.Published, get label() { return translate('shared.published') } },
  { value: PublishedFilter.Draft, get label() { return translate('support.knowledgebase.draft') } },
]

/** Every network issue type, for the issue form and the list filter; a filter puts its own "any" choice in front. */
export const NETWORK_ISSUE_TYPE_OPTIONS: SelectOption<NetworkIssueType>[] = [
  { value: NetworkIssueType.Server, get label() { return translate('support.networkIssueForm.server') } },
  { value: NetworkIssueType.Other, get label() { return translate('support.networkIssueForm.other') } },
]

/** Every network issue priority, for the issue form and the list filter; a filter puts its own "any" choice in front. */
export const NETWORK_ISSUE_PRIORITY_OPTIONS: SelectOption<NetworkIssuePriority>[] = [
  { value: NetworkIssuePriority.Low, get label() { return translate('support.networkIssueForm.low') } },
  { value: NetworkIssuePriority.Medium, get label() { return translate('support.networkIssueForm.medium') } },
  { value: NetworkIssuePriority.High, get label() { return translate('support.networkIssueForm.high') } },
  { value: NetworkIssuePriority.Critical, get label() { return translate('support.networkIssueForm.critical') } },
]

/** Every network issue status, for the issue form and the list filter; a filter puts its own "any" choice in front. */
export const NETWORK_ISSUE_STATUS_OPTIONS: SelectOption<NetworkIssueStatus>[] = [
  { value: NetworkIssueStatus.Reported, get label() { return translate('support.networkIssueForm.reported') } },
  { value: NetworkIssueStatus.Investigating, get label() { return translate('support.networkIssueForm.investigating') } },
  { value: NetworkIssueStatus.Scheduled, get label() { return translate('support.networkIssueForm.scheduled') } },
  { value: NetworkIssueStatus.Resolved, get label() { return translate('support.networkIssueForm.resolved') } },
]

/** Payment gateway options. */
export const GATEWAY_OPTIONS: SelectOption[] = [
  { value: PaymentMethod.None, get label() { return translate('shared.none') } },
  { value: PaymentMethod.BankTransfer, get label() { return translate('constants.paymentMethodOptions.bankTransfer') } },
]

/** Order status options for filter dropdowns. */
export const ORDER_STATUS_OPTIONS: SelectOption[] = [
  { value: '', get label() { return translate('clients.clientInvoices.allStatuses') } },
  { value: OrderStatus.Pending, get label() { return translate('constants.serviceStatusOptions.pending') } },
  { value: OrderStatus.Active, get label() { return translate('shared.active') } },
  { value: OrderStatus.Cancelled, get label() { return translate('clients.clientSummary.cancelled') } },
  { value: OrderStatus.Fraud, get label() { return translate('constants.orderStatusOptions.fraud') } },
  { value: OrderStatus.Incomplete, get label() { return translate('constants.orderStatusOptions.incomplete') } },
  { value: OrderStatus.UnderReview, get label() { return translate('constants.orderStatusOptions.underReview') } },
]

/** Fraud reason options, for the labels of the reasons an order or a fraud log entry names. */
export const FRAUD_REASON_OPTIONS: SelectOption<FraudReasonCode>[] = [
  { value: FraudReasonCode.BlockedIp, get label() { return translate('constants.fraudReasonOptions.blockedIp') } },
  { value: FraudReasonCode.BlockedEmailDomain, get label() { return translate('constants.fraudReasonOptions.blockedEmailDomain') } },
  { value: FraudReasonCode.BlockedCountry, get label() { return translate('constants.fraudReasonOptions.blockedCountry') } },
  { value: FraudReasonCode.DisposableEmail, get label() { return translate('constants.fraudReasonOptions.disposableEmail') } },
  { value: FraudReasonCode.SharedIpAccounts, get label() { return translate('constants.fraudReasonOptions.sharedIpAccounts') } },
  { value: FraudReasonCode.OrderVelocity, get label() { return translate('constants.fraudReasonOptions.orderVelocity') } },
  { value: FraudReasonCode.CountryMismatch, get label() { return translate('constants.fraudReasonOptions.countryMismatch') } },
  { value: FraudReasonCode.ProviderHighRisk, get label() { return translate('constants.fraudReasonOptions.providerHighRisk') } },
  { value: FraudReasonCode.AnonymousIp, get label() { return translate('constants.fraudReasonOptions.anonymousIp') } },
]

/** Fraud decision options, for the fraud log filter and the labels of its badges. */
export const FRAUD_DECISION_OPTIONS: SelectOption<FraudDecision>[] = [
  { value: FraudDecision.Approved, get label() { return translate('constants.fraudDecisionOptions.approved') } },
  { value: FraudDecision.Review, get label() { return translate('constants.fraudDecisionOptions.review') } },
  { value: FraudDecision.Rejected, get label() { return translate('constants.fraudDecisionOptions.rejected') } },
  { value: FraudDecision.ManualApproved, get label() { return translate('constants.fraudDecisionOptions.manualApproved') } },
  { value: FraudDecision.ManualRejected, get label() { return translate('constants.fraudDecisionOptions.manualRejected') } },
]

/** Fraud check kind options, for the labels of the fraud log's kind column. */
export const FRAUD_CHECK_KIND_OPTIONS: SelectOption<FraudCheckKind>[] = [
  { value: FraudCheckKind.Registration, get label() { return translate('constants.fraudCheckKindOptions.registration') } },
  { value: FraudCheckKind.Order, get label() { return translate('constants.fraudCheckKindOptions.order') } },
]

/** Fulfilment state options of one order line, for the labels of its badge. */
export const ORDER_LINE_FULFILMENT_OPTIONS: SelectOption[] = [
  { value: OrderItemFulfilmentState.Pending, get label() { return translate('constants.orderLineFulfilmentOptions.pending') } },
  { value: OrderItemFulfilmentState.InProgress, get label() { return translate('constants.orderLineFulfilmentOptions.inProgress') } },
  { value: OrderItemFulfilmentState.Fulfilled, get label() { return translate('constants.orderLineFulfilmentOptions.fulfilled') } },
  { value: OrderItemFulfilmentState.Failed, get label() { return translate('constants.orderLineFulfilmentOptions.failed') } },
  { value: OrderItemFulfilmentState.Refunded, get label() { return translate('constants.orderLineFulfilmentOptions.refunded') } },
  { value: OrderItemFulfilmentState.Refunding, get label() { return translate('constants.orderLineFulfilmentOptions.refunding') } },
  { value: OrderItemFulfilmentState.PartiallyRefunded, get label() { return translate('constants.orderLineFulfilmentOptions.partiallyRefunded') } },
]

/** Ticket status options for dropdowns: the status a ticket list is filtered by. */
export const TICKET_STATUS_OPTIONS: SelectOption[] = [
  { value: TicketStatus.Open, get label() { return translate('ticketStatus.Open') } },
  { value: TicketStatus.AwaitingReply, get label() { return translate('ticketStatus.AwaitingReply') } },
  { value: TicketStatus.Closed, get label() { return translate('ticketStatus.Closed') } },
]

/** Available ticket priority options for dropdowns. */
export const TICKET_PRIORITY_OPTIONS = [
  { value: TicketPriority.Low, get label() { return translate('support.networkIssueForm.low') } },
  { value: TicketPriority.Medium, get label() { return translate('support.networkIssueForm.medium') } },
  { value: TicketPriority.High, get label() { return translate('support.networkIssueForm.high') } },
]
