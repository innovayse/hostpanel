using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Admin;
using Innovayse.Hostpanel.Domain.Audit;
using Innovayse.Hostpanel.Domain.Auth;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Campaigns;
using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.Domain.Faqs;
using Innovayse.Hostpanel.Domain.Fraud;
using Innovayse.Hostpanel.Domain.Hosting;
using Innovayse.Hostpanel.Domain.Locations;
using Innovayse.Hostpanel.Domain.Migration;
using Innovayse.Hostpanel.Domain.Notifications;
using Innovayse.Hostpanel.Domain.Orders;
using Innovayse.Hostpanel.Domain.Partners;
using Innovayse.Hostpanel.Domain.Plugins;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Projects;
using Innovayse.Hostpanel.Domain.Scheduling;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Domain.Services;
using Innovayse.Hostpanel.Domain.Settings;
using Innovayse.Hostpanel.Domain.Slides;
using Innovayse.Hostpanel.Domain.Ssh;
using Innovayse.Hostpanel.Domain.Ssl;
using Innovayse.Hostpanel.Domain.StatusPage;
using Innovayse.Hostpanel.Domain.Support;
using Innovayse.Hostpanel.Domain.Testimonials;
using Innovayse.Hostpanel.Infrastructure.Auth;
using Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;
using Innovayse.Hostpanel.Infrastructure.Security;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Innovayse.Hostpanel.SharedKernel.Domain;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Innovayse.Hostpanel.Infrastructure.Persistence;

/// <summary>
/// Root EF Core DbContext for the Hostpanel backend.
/// Extends <see cref="IdentityDbContext{TUser}"/> to include ASP.NET Core Identity tables.
/// All entity configurations are discovered automatically via <see cref="OnModelCreating"/>.
/// </summary>
public sealed class AppDbContext : IdentityDbContext<AppUser>, IHostpanelDbContext, IDataProtectionKeyContext
{
    /// <summary>The service the model's protected columns are encrypted with.</summary>
    private readonly IEncryptionService _encryption;

    /// <summary>Initializes a new instance of the <see cref="AppDbContext"/> class.</summary>
    /// <param name="options">The provider and connection the context runs on, configured at registration.</param>
    /// <param name="encryption">
    /// The service that encrypts the <see cref="ProtectedColumns"/>. Required: a context cannot
    /// exist without it, so no path (design time, tests, a second host) can build a model that
    /// silently stores credentials in plain text.
    /// </param>
    /// <remarks>
    /// EF caches the built model per context type, so the converter in it is bound to the service
    /// of the first context built in the process. The key never changes while a process runs, so
    /// every context agrees with it.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="encryption"/> is null.</exception>
    public AppDbContext(DbContextOptions<AppDbContext> options, IEncryptionService encryption)
        : base(options)
    {
        ArgumentNullException.ThrowIfNull(encryption);
        _encryption = encryption;
    }

    /// <inheritdoc/>
    public DbSet<LatestRelease> LatestReleases => Set<LatestRelease>();

    /// <summary>Gets the activity log entries table.</summary>
    /// <inheritdoc/>
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();

    /// <inheritdoc/>
    public DbSet<ActivityRead> ActivityReads => Set<ActivityRead>();

    /// <summary>
    /// Gets the roles held by each subject. Separate from Identity's own role tables
    /// because it is keyed by whatever the configured identity provider calls a person,
    /// which in single sign-on mode is not a row in <c>AspNetUsers</c>.
    ///
    /// <para>
    /// Named for the subject rather than the user because <c>IdentityDbContext</c> already
    /// has a <c>UserRoles</c> of its own, holding something else entirely. Two properties
    /// of that name on one context would compile, with <c>new</c>, and mislead every
    /// reader after.
    /// </para>
    /// </summary>
    public DbSet<SubjectRole> SubjectRoles => Set<SubjectRole>();

    /// <summary>
    /// Gets the browser sessions of the generic OpenID Connect sign-in (<c>Auth:Provider=oidc</c>); empty under any other provider.
    /// </summary>
    public DbSet<OidcSession> OidcSessions => Set<OidcSession>();

    /// <summary>Gets the last sign-in to this product of each person a sign-on provider owns; empty where this product owns its accounts.</summary>
    public DbSet<SignOnRecord> SignOnRecords => Set<SignOnRecord>();

    /// <summary>Gets the client groups table.</summary>
    public DbSet<ClientGroup> ClientGroups => Set<ClientGroup>();

    /// <summary>Gets the clients table.</summary>
    public DbSet<Client> Clients => Set<Client>();

    /// <summary>Gets the contacts table.</summary>
    public DbSet<Contact> Contacts => Set<Contact>();

    /// <summary>Gets the product groups table.</summary>
    public DbSet<ProductGroup> ProductGroups => Set<ProductGroup>();

    /// <summary>Gets the product bundles table.</summary>
    public DbSet<ProductBundle> ProductBundles => Set<ProductBundle>();

    /// <summary>Gets the product bundle components table.</summary>
    public DbSet<ProductBundleItem> ProductBundleItems => Set<ProductBundleItem>();

    /// <summary>Gets the products table.</summary>
    public DbSet<Product> Products => Set<Product>();

    /// <summary>Gets the product specification lines table.</summary>
    public DbSet<ProductFeature> ProductFeatures => Set<ProductFeature>();

    /// <summary>Gets the product option groups table.</summary>
    public DbSet<ProductOptionGroup> ProductOptionGroups => Set<ProductOptionGroup>();

    /// <summary>Gets the per-currency product prices table.</summary>
    public DbSet<ProductPrice> ProductPrices => Set<ProductPrice>();

    /// <summary>Gets the currencies table: one base row plus every rated currency.</summary>
    public DbSet<Domain.Billing.Currency> Currencies => Set<Domain.Billing.Currency>();

    /// <summary>Gets the tax rules table: the rate staff set per country, and per region of a country.</summary>
    public DbSet<Domain.Billing.TaxRule> TaxRules => Set<Domain.Billing.TaxRule>();

    /// <summary>Gets the VAT rates table: the standard and reduced rate of each EU member state, with the day each applies from.</summary>
    public DbSet<Domain.Billing.VatRate> VatRates => Set<Domain.Billing.VatRate>();

    /// <summary>Gets the client services table.</summary>
    public DbSet<ClientService> ClientServices => Set<ClientService>();

    /// <summary>Gets the cancellation requests table.</summary>
    public DbSet<CancellationRequest> CancellationRequests => Set<CancellationRequest>();

    /// <summary>Gets the records of the free trials clients used, one per client and product.</summary>
    public DbSet<ClientProductTrial> ClientProductTrials => Set<ClientProductTrial>();

    /// <summary>Gets the free trial reminders already sent, one per service and reminder day.</summary>
    public DbSet<TrialReminder> TrialReminders => Set<TrialReminder>();

    /// <summary>Gets the plan change requests table.</summary>
    public DbSet<ServiceChangeRequest> ServiceChangeRequests => Set<ServiceChangeRequest>();

    /// <summary>Gets the domains table.</summary>
    public DbSet<RegisteredDomain> Domains => Set<RegisteredDomain>();

    /// <summary>Gets the domain renewal reminder emails table.</summary>
    public DbSet<DomainReminder> DomainReminders => Set<DomainReminder>();

    /// <summary>Gets the order lines whose renewal extended a domain, named by this property like every other table.</summary>
    public DbSet<DomainLineRenewal> DomainLineRenewals => Set<DomainLineRenewal>();

    /// <summary>
    /// Gets the DNS records table. Records are reached through their domain; the set exists so
    /// the table takes its PascalCase name from this property like every other table here.
    /// </summary>
    public DbSet<DnsRecord> DnsRecords => Set<DnsRecord>();

    /// <summary>Gets the domain nameservers table, named by this property like every other table.</summary>
    public DbSet<Nameserver> Nameservers => Set<Nameserver>();

    /// <summary>Gets the table of the people who hold a role for a domain, named by this property like every other table.</summary>
    public DbSet<DomainRoleContact> DomainRoleContacts => Set<DomainRoleContact>();

    /// <summary>Gets the email forwarding rules table, named by this property like every other table.</summary>
    public DbSet<EmailForwardingRule> EmailForwardingRules => Set<EmailForwardingRule>();

    /// <summary>Gets the billable items table.</summary>
    public DbSet<BillableItem> BillableItems => Set<BillableItem>();

    /// <summary>Gets the invoices table.</summary>
    public DbSet<Invoice> Invoices => Set<Invoice>();

    /// <summary>Gets the invoice items table.</summary>
    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();

    /// <summary>Gets the sent renewal reminders.</summary>
    public DbSet<InvoiceReminder> InvoiceReminders => Set<InvoiceReminder>();

    /// <summary>Gets the fulfilment records: one plugin told one thing about one invoice, and how far it got.</summary>
    public DbSet<FulfilmentRecord> FulfilmentRecords => Set<FulfilmentRecord>();

    /// <summary>Gets the notification channel outbox: one message owed to one channel plugin, and how far it got.</summary>
    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();

    /// <summary>Gets what staff chose for each notification channel: the event kinds and the language.</summary>
    public DbSet<NotificationChannelSubscription> NotificationChannelSubscriptions => Set<NotificationChannelSubscription>();

    /// <summary>Gets the clients' consents to be reached by the notification channels, per kind of address.</summary>
    public DbSet<ClientNotificationConsent> ClientNotificationConsents => Set<ClientNotificationConsent>();

    /// <summary>Gets the accounting event records: one plugin told one change of one billing document, and how far it got.</summary>
    public DbSet<AccountingEventRecord> AccountingEventRecords => Set<AccountingEventRecord>();

    /// <summary>Gets the customers payment gateway modules keep for clients: one per client and module.</summary>
    public DbSet<GatewayCustomer> GatewayCustomers => Set<GatewayCustomer>();

    /// <summary>Gets the clients' consents to have a stored payment method charged without them present.</summary>
    public DbSet<CardChargeConsent> CardChargeConsents => Set<CardChargeConsent>();

    /// <summary>Gets the exchange rate snapshots locked for gateway sessions charged in a currency other than the invoice's.</summary>
    public DbSet<GatewayChargeQuote> GatewayChargeQuotes => Set<GatewayChargeQuote>();

    /// <summary>Gets the claims on invoices while a stored payment method charge is in flight.</summary>
    public DbSet<InvoicePaymentClaim> InvoicePaymentClaims => Set<InvoicePaymentClaim>();

    /// <summary>Gets the gateway refunds a plugin accepted but has not paid out yet.</summary>
    public DbSet<PendingGatewayRefund> PendingGatewayRefunds => Set<PendingGatewayRefund>();

    /// <summary>Gets the transactions table.</summary>
    public DbSet<Transaction> Transactions => Set<Transaction>();

    /// <summary>Gets the invoice transactions table.</summary>
    public DbSet<InvoiceTransaction> InvoiceTransactions => Set<InvoiceTransaction>();

    /// <summary>Gets the quotes table.</summary>
    public DbSet<Quote> Quotes => Set<Quote>();

    /// <summary>Gets the quote items table.</summary>
    public DbSet<QuoteItem> QuoteItems => Set<QuoteItem>();

    /// <summary>Gets the credit notes table.</summary>
    public DbSet<CreditNote> CreditNotes => Set<CreditNote>();

    /// <summary>Gets the credit note lines table.</summary>
    public DbSet<CreditNoteItem> CreditNoteItems => Set<CreditNoteItem>();

    /// <summary>Gets the orders table.</summary>
    public DbSet<Order> Orders => Set<Order>();

    /// <summary>Gets the order items table.</summary>
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    /// <summary>Gets the support tickets table.</summary>
    public DbSet<Ticket> Tickets => Set<Ticket>();

    /// <summary>Gets the ticket replies table, named by this property like every other table.</summary>
    public DbSet<TicketReply> TicketReplies => Set<TicketReply>();

    /// <summary>Gets the ticket tags table, named by this property like every other table.</summary>
    public DbSet<TicketTag> TicketTags => Set<TicketTag>();

    /// <summary>Gets the support departments table.</summary>
    public DbSet<Department> Departments => Set<Department>();

    /// <summary>Gets the knowledge base articles table.</summary>
    public DbSet<KbArticle> KbArticles => Set<KbArticle>();

    /// <summary>Gets the per-locale translations of the knowledge base articles.</summary>
    public DbSet<KbArticleTranslation> KbArticleTranslations => Set<KbArticleTranslation>();

    /// <summary>Gets the network issues table.</summary>
    public DbSet<NetworkIssue> NetworkIssues => Set<NetworkIssue>();

    /// <summary>Gets the predefined reply categories table.</summary>
    public DbSet<PredefinedReplyCategory> PredefinedReplyCategories => Set<PredefinedReplyCategory>();

    /// <summary>Gets the predefined replies table.</summary>
    public DbSet<PredefinedReply> PredefinedReplies => Set<PredefinedReply>();

    /// <summary>Gets the knowledge base categories table.</summary>
    public DbSet<KbCategory> KbCategories => Set<KbCategory>();

    /// <summary>Gets the announcements table.</summary>
    public DbSet<Announcement> Announcements => Set<Announcement>();

    /// <summary>Gets the email templates table.</summary>
    public DbSet<EmailTemplate> EmailTemplates => Set<EmailTemplate>();

    /// <summary>Gets the email logs table.</summary>
    public DbSet<EmailLog> EmailLogs => Set<EmailLog>();

    /// <summary>Gets the system configuration settings table.</summary>
    public DbSet<Setting> Settings => Set<Setting>();

    /// <summary>Client-user permission links.</summary>
    public DbSet<ClientUser> ClientUsers => Set<ClientUser>();

    /// <summary>Gets the user invitations table.</summary>
    public DbSet<Invitation> Invitations => Set<Invitation>();

    /// <summary>Gets the provisioning servers table.</summary>
    public DbSet<Server> Servers => Set<Server>();

    /// <summary>Gets the server groups table.</summary>
    public DbSet<ServerGroup> ServerGroups => Set<ServerGroup>();

    /// <summary>Gets the SSH keys customers added to their hosting services.</summary>
    public DbSet<SshKey> SshKeys => Set<SshKey>();

    /// <summary>Gets the websites plugins set up on customers' hosting services.</summary>
    public DbSet<ServiceWebsite> ServiceWebsites => Set<ServiceWebsite>();

    /// <summary>Gets the databases plugins set up on customers' hosting services.</summary>
    public DbSet<ServiceDatabase> ServiceDatabases => Set<ServiceDatabase>();

    /// <summary>Gets the per-server SSH key management settings.</summary>
    public DbSet<ServerSshSettings> ServerSshSettings => Set<ServerSshSettings>();

    /// <summary>Gets the download categories table.</summary>
    public DbSet<DownloadCategory> DownloadCategories => Set<DownloadCategory>();

    /// <summary>Gets the downloads table.</summary>
    public DbSet<Download> Downloads => Set<Download>();

    /// <summary>SSL certificate check results.</summary>
    public DbSet<SslCheck> SslChecks => Set<SslCheck>();

    /// <summary>The certificates sold through certificate plugins, one per certificate service.</summary>
    public DbSet<CertificateOrder> CertificateOrders => Set<CertificateOrder>();

    /// <summary>Disk and bandwidth usage stats cached from hosting servers.</summary>
    public DbSet<DiskUsageStat> DiskUsageStats => Set<DiskUsageStat>();

    /// <summary>Gets the homepage slides table.</summary>
    public DbSet<Slide> Slides => Set<Slide>();

    /// <summary>Gets the recurring jobs' run records (lease and last run), shared by every instance.</summary>
    public DbSet<JobRun> JobRuns => Set<JobRun>();

    /// <summary>Gets the migration jobs table.</summary>
    public DbSet<MigrationJob> MigrationJobs => Set<MigrationJob>();

    /// <summary>Gets the migration log entries table.</summary>
    public DbSet<MigrationLog> MigrationLogs => Set<MigrationLog>();

    /// <summary>Gets the TLD configuration and pricing table.</summary>
    public DbSet<TldConfig> TldConfigs => Set<TldConfig>();

    /// <summary>Gets the slide per-locale translations table.</summary>
    public DbSet<SlideTranslation> SlideTranslations => Set<SlideTranslation>();

    /// <summary>Gets the storefront client testimonials table.</summary>
    public DbSet<Testimonial> Testimonials => Set<Testimonial>();

    /// <summary>Gets the per-locale translations of the storefront client testimonials.</summary>
    public DbSet<TestimonialTranslation> TestimonialTranslations => Set<TestimonialTranslation>();

    /// <summary>Gets the public status page's component groups.</summary>
    public DbSet<StatusComponentGroup> StatusComponentGroups => Set<StatusComponentGroup>();

    /// <summary>Gets the components the public status page reports on.</summary>
    public DbSet<StatusComponent> StatusComponents => Set<StatusComponent>();

    /// <summary>Gets the incidents announced on the public status page.</summary>
    public DbSet<StatusIncident> StatusIncidents => Set<StatusIncident>();

    /// <summary>Gets the timeline entries of the status page incidents.</summary>
    public DbSet<StatusIncidentUpdate> StatusIncidentUpdates => Set<StatusIncidentUpdate>();

    /// <summary>Gets the records of the automatic checks of the status page components.</summary>
    public DbSet<StatusCheck> StatusChecks => Set<StatusCheck>();

    /// <summary>Gets the storefront partners table.</summary>
    public DbSet<Partner> Partners => Set<Partner>();

    /// <summary>Gets the per-locale translations of the storefront partners.</summary>
    public DbSet<PartnerTranslation> PartnerTranslations => Set<PartnerTranslation>();

    /// <summary>Gets the storefront server locations table.</summary>
    public DbSet<ServerLocation> ServerLocations => Set<ServerLocation>();

    /// <summary>Gets the per-locale translations of the storefront server locations.</summary>
    public DbSet<ServerLocationTranslation> ServerLocationTranslations => Set<ServerLocationTranslation>();

    /// <summary>Gets the storefront portfolio projects table.</summary>
    public DbSet<Project> Projects => Set<Project>();

    /// <summary>Gets the per-locale translations of the storefront portfolio projects.</summary>
    public DbSet<ProjectTranslation> ProjectTranslations => Set<ProjectTranslation>();

    /// <summary>Gets the storefront frequently asked questions table.</summary>
    public DbSet<Faq> Faqs => Set<Faq>();

    /// <summary>Gets the per-locale translations of the storefront frequently asked questions.</summary>
    public DbSet<FaqTranslation> FaqTranslations => Set<FaqTranslation>();

    /// <summary>Gets the marketing email campaigns an admin writes and sends.</summary>
    public DbSet<EmailCampaign> EmailCampaigns => Set<EmailCampaign>();

    /// <summary>Gets the rules that pick the recipients of each campaign.</summary>
    public DbSet<EmailCampaignSegment> EmailCampaignSegments => Set<EmailCampaignSegment>();

    /// <summary>Gets the clients each campaign is delivered to, with the outcome of every delivery.</summary>
    public DbSet<EmailCampaignRecipient> EmailCampaignRecipients => Set<EmailCampaignRecipient>();

    /// <summary>Gets the IP addresses, ranges, e-mail domains and countries the operator blocks.</summary>
    public DbSet<BlockListEntry> BlockListEntries => Set<BlockListEntry>();

    /// <summary>Gets the log of fraud decisions about registrations and orders.</summary>
    public DbSet<FraudLogEntry> FraudLogEntries => Set<FraudLogEntry>();

    /// <summary>
    /// Gets the values plugins keep in their host-kept store, one row per plugin, opaque client reference (or none, for a
    /// plugin-wide value) and key. Written by the store adapter; on the Application port only for the Plugins module's
    /// purge on uninstall.
    /// </summary>
    public DbSet<PluginDataEntry> PluginDataEntries => Set<PluginDataEntry>();

    /// <summary>Gets the external identities linked to local accounts by sign-in plugins.</summary>
    public DbSet<ExternalLogin> ExternalLogins => Set<ExternalLogin>();

    /// <summary>Gets the pending external sign-in attempts, each used once and only within its lifetime.</summary>
    public DbSet<ExternalSignInAttempt> ExternalSignInAttempts => Set<ExternalSignInAttempt>();

    /// <summary>
    /// Gets the running totals of each plugin store scope (keys held, characters held, write revision), one row per
    /// plugin and opaque client reference (or none, for the plugin-wide scope). Every store write updates its scope's
    /// row, whose concurrency token serializes the writes of one scope and keeps the quota exact. It is on the
    /// Application port (<c>IHostpanelDbContext</c>) too, because the Plugins module's purge of a removed plugin
    /// releases and deletes these rows there.
    /// </summary>
    public DbSet<PluginDataScope> PluginDataScopes => Set<PluginDataScope>();

    /// <summary>Gets the products an operator bound plugin slot widgets to after install; see <see cref="PluginSlotProductBinding"/>.</summary>
    public DbSet<PluginSlotProductBinding> PluginSlotProductBindings => Set<PluginSlotProductBinding>();

    /// <summary>Gets the install records of uploaded and registry plugins; see <see cref="InstalledPlugin"/>.</summary>
    public DbSet<InstalledPlugin> InstalledPlugins => Set<InstalledPlugin>();

    /// <summary>
    /// Gets the Data Protection key ring, shared by every instance so a token protected by one
    /// instance is read by any other and outlives a redeploy. Named by this property like every
    /// other table; the framework entity's own columns (<c>Id</c>, <c>FriendlyName</c>, <c>Xml</c>)
    /// are already PascalCase.
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    /// <summary>
    /// Saves every tracked change in one transaction, translating an optimistic-concurrency
    /// conflict to the persistence-agnostic <see cref="ConcurrencyConflictException"/>.
    /// </summary>
    /// <param name="acceptAllChangesOnSuccess">Whether the change tracker accepts the changes after a successful save.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The number of rows written.</returns>
    /// <exception cref="ConcurrencyConflictException">
    /// Another writer modified one of the saved aggregates concurrently, or another writer recorded the
    /// same gateway payment first (the unique reference of a gateway payment row was violated), another
    /// delivery claimed the same email first (the unique delivery key of an email log row was violated), or another
    /// call marked the same activity event read, or another call wrote the first value of the same plugin store key, or another call opened the same plugin store scope, or
    /// another call created the service of the same order line first, or another call recorded the same client's trial of
    /// the product first, or another attempt recorded the renewal of the same
    /// order line first, or another call opened a plan change request for the same service first, or another save recorded
    /// the contact of the same domain and role first, or another client
    /// group has the same name (the unique name index was violated), or a client and its group were saved against each
    /// other (the foreign key from the client to its group was violated), or another call created a plugin's product
    /// group first.
    /// </exception>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // The Application layer must not reference EF Core, so the DbContext is the one place that
            // knows the cause was a concurrency conflict. ExceptionHandlingMiddleware answers it 409.
            throw new ConcurrencyConflictException(
                "Another writer modified one of the saved aggregates concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: TransactionConfiguration.GatewayPaymentReferenceIndex,
        })
        {
            // A second gateway payment row under one method and reference means another writer recorded
            // this payment first: the same lost race as a concurrent save of the invoice, so it takes the
            // same path. Every settlement handler already answers that signal by re-reading the ledger and
            // treating the payment as the replay it is, instead of failing the request with a 500.
            throw new ConcurrencyConflictException(
                "Another writer recorded the same gateway payment concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: EmailLogConfiguration.IdempotencyKeyIndex,
        })
        {
            // A second claim of one delivery key means another delivery of the same message claimed it
            // first. It is the same lost race as two reclaims of one row, so it takes the same path and
            // the mail handler skips the send instead of mailing twice.
            throw new ConcurrencyConflictException(
                "Another delivery claimed the same email concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: PluginDataEntryConfiguration.ScopeKeyIndex,
        })
        {
            // Two calls wrote the first value of one plugin store key at once: the same lost race as a concurrent
            // save, so it takes the same path. PluginStore answers it by writing over the row that won.
            throw new ConcurrencyConflictException(
                "Another call wrote the same plugin store key concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ExternalLoginConfiguration.SubjectIndex or ExternalLoginConfiguration.UserProviderIndex,
        })
        {
            // Two callbacks linked the same external identity, or two identities of one provider to one account, at once:
            // the same lost race as a concurrent save. The sign-in handler answers it as an identity already linked.
            throw new ConcurrencyConflictException(
                "Another sign-in linked the same external identity concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: PluginDataScopeConfiguration.ScopeIndex,
        })
        {
            // Two calls made the first write of one plugin store scope at once and both opened its totals row: the
            // same lost race as a concurrent save, so it takes the same path. PluginStore retries from a fresh read.
            throw new ConcurrencyConflictException(
                "Another call opened the same plugin store scope concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: PluginSlotProductBindingConfiguration.BindingIndex,
        })
        {
            // Two operator saves bound the same widget to the same product at once: the same lost race as a concurrent
            // save, so it takes the same path. The save handler retries once from a fresh read.
            throw new ConcurrencyConflictException(
                "Another save bound the same plugin widget to the same product concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: GatewayCustomerConfiguration.ClientModuleIndex,
        })
        {
            // Two first requests for one client's customer at a gateway module ran at once: the same lost race as
            // a concurrent save, so it takes the same path. The caller re-reads the customer the winner recorded.
            throw new ConcurrencyConflictException(
                "Another call recorded the same gateway customer concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: InvoicePaymentClaimConfiguration.UnresolvedInvoiceIndex,
        })
        {
            // Two stored charges were started for one invoice at once: the loser writes no charge and answers that
            // one is already in progress, so the invoice is never charged twice.
            throw new ConcurrencyConflictException(
                "Another call claimed the same invoice for a stored charge concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: SshKeyConfiguration.ServiceFingerprintIndex,
        })
        {
            // Two adds recorded the same key on one service at once: the same lost race as a concurrent save. The SSH
            // key installer counts again from a fresh read and then finds the key already there.
            throw new ConcurrencyConflictException(
                "Another add recorded the same SSH key on the service concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ClientServiceConfiguration.OrderItemIndex,
        })
        {
            // Two attempts of one order line created its service at once: the same lost race as a concurrent save.
            // OrderServiceHandler answers it by reading the service the winner created, so the line gets one service.
            throw new ConcurrencyConflictException(
                "Another attempt created the service of the same order line concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ClientProductTrialConfiguration.ClientProductIndex,
        })
        {
            // Two starts of one client's trial of a product recorded it at once: the same lost race as a concurrent save.
            // OrderServiceHandler answers it as ORDER_TRIAL_ALREADY_USED, so the client gets one trial.
            throw new ConcurrencyConflictException(
                "Another call recorded the same client's trial of the product concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: DomainLineRenewalConfiguration.OrderItemIndex,
        })
        {
            // Two attempts of one order line recorded its renewal at once: the same lost race as a concurrent save.
            // RenewDomainHandler answers it by finding the renewal the winner recorded, so the line counts as renewed.
            throw new ConcurrencyConflictException(
                "Another attempt recorded the renewal of the same order line concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: DomainRoleContactConfiguration.DomainRoleIndex,
        })
        {
            // Two first saves of the contacts of one domain ran at once: the same lost race as a concurrent save.
            throw new ConcurrencyConflictException(
                "Another save recorded the contact of the same domain and role concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ServiceChangeRequestConfiguration.OpenRequestIndex,
        })
        {
            // Two requests to change the plan of one service were raised at once: the same lost race as a concurrent save.
            // RequestMyServicePlanChangeHandler answers it as the request that is already open.
            throw new ConcurrencyConflictException(
                "Another call opened a plan change request for the same service concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: TrialReminderConfiguration.ServiceDaysBeforeIndex,
        })
        {
            // Two runs of the daily trial step recorded the same reminder of one trial at once: the same lost race as a
            // concurrent save. ProcessTrialHandler answers it as the reminder already sent, so the client is mailed once.
            throw new ConcurrencyConflictException(
                "Another run recorded the same trial reminder concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ClientGroupConfiguration.NameIndex,
        })
        {
            // Two groups were saved under one name at once, or a rename took a name another group has: the same
            // lost race as a concurrent save. The create and update handlers answer it as
            // CLIENT_GROUP_NAME_ALREADY_EXISTS.
            throw new ConcurrencyConflictException(
                "Another client group already has the same name.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.ForeignKeyViolation,
            ConstraintName: ClientConfiguration.ClientGroupForeignKey,
        })
        {
            // A client joined a group while it was being deleted, or was saved into a group deleted a moment
            // before: the same lost race as a concurrent save. The delete handler answers it as CLIENT_GROUP_IN_USE.
            throw new ConcurrencyConflictException(
                "A client and its client group were saved against each other concurrently.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ProductGroupConfiguration.OwnerIndex,
        })
        {
            // Two first saves of a plugin's offers created its group at once: the same lost race as a
            // concurrent save. The plugin sales service answers it by reading the group the other call wrote.
            throw new ConcurrencyConflictException(
                "Another call created the plugin's product group first.", ex);
        }
    }

    /// <inheritdoc/>
    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken ct) => Database.BeginTransactionAsync(ct);

    /// <inheritdoc/>
    public async Task LockForTransactionAsync(string key, CancellationToken ct)
    {
        // The 64-bit hash of the key is the lock id; the lock is released by the server when the transaction ends.
        await Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
    }

    /// <inheritdoc/>
    public void DetachAll()
    {
        foreach (var entry in ChangeTracker.Entries().ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    /// <inheritdoc/>
    public void Detach(object entity)
    {
        Entry(entity).State = EntityState.Detached;
    }

    /// <inheritdoc/>
    public void DiscardPendingChanges()
    {
        foreach (var entry in ChangeTracker.Entries().ToList())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.State = EntityState.Detached;
                    break;
                case EntityState.Modified:
                case EntityState.Deleted:
                    entry.CurrentValues.SetValues(entry.OriginalValues);
                    entry.State = EntityState.Unchanged;
                    break;
                default:
                    // Unchanged entries are already saved; detached ones are not tracked at all.
                    break;
            }
        }
    }

    /// <inheritdoc/>
    public Task ReloadAsync(object entity, CancellationToken ct) => Entry(entity).ReloadAsync(ct);

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Credentials are encrypted here, from one list, rather than in each configuration: a
        // configuration cannot reach the service, and one that skipped the converter stored the
        // value in plain text without a sign.
        var converter = new EncryptedStringConverter(_encryption);
        foreach (var column in ProtectedColumns.All)
        {
            modelBuilder.Entity(column.Entity).Property(column.Property)
                .HasMaxLength(ProtectedColumnWidth.For(column.MaxPlainLength))
                .HasConversion(converter);
        }

        // The counter behind order numbers; read through INumberSequence so two concurrent orders
        // can never be handed the same number.
        modelBuilder.HasSequence<long>(NumberSequence.OrderSequenceName);

        // The counter behind credit note numbers (CN-0001), read the same way.
        modelBuilder.HasSequence<long>(NumberSequence.CreditNoteSequenceName);

        // Every entity carries DomainEvents (the kernel's BaseEntity); EF must never try to map
        // it. One convention here rather than an Ignore in each configuration; a configuration
        // that also ignores it is harmless.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(BaseEntity).IsAssignableFrom(entityType.ClrType))
            {
                modelBuilder.Entity(entityType.ClrType).Ignore(nameof(BaseEntity.DomainEvents));
            }
        }
    }
}
