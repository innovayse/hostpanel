using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Settings;
using Innovayse.Hostpanel.Application.Domains.Registrar;
using Innovayse.Hostpanel.Application.Migration.Importers;
using Innovayse.Hostpanel.Application.Migration.Pull;
using Innovayse.Hostpanel.Application.Notifications.Common;
using Innovayse.Hostpanel.Application.Notifications.Rendering;
using Innovayse.Hostpanel.Infrastructure.Auth;
using Innovayse.Hostpanel.Infrastructure.Auth.Settings;
using Innovayse.Hostpanel.Infrastructure.Authorization;
using Innovayse.Hostpanel.Infrastructure.Catalog;
using Innovayse.Hostpanel.Infrastructure.Currency;
using Innovayse.Hostpanel.Infrastructure.Currency.Extensions;
using Innovayse.Hostpanel.Infrastructure.Demo;
using Innovayse.Hostpanel.Infrastructure.Email;
using Innovayse.Hostpanel.Infrastructure.Email.Settings;
using Innovayse.Hostpanel.Infrastructure.Hosting;
using Innovayse.Hostpanel.Infrastructure.Hosting.Extensions;
using Innovayse.Hostpanel.Infrastructure.ImageProcessing;
using Innovayse.Hostpanel.Infrastructure.Integrations.GitHub;
using Innovayse.Hostpanel.Infrastructure.Integrations.Migration;
using Innovayse.Hostpanel.Infrastructure.Integrations.Migration.Settings;
using Innovayse.Hostpanel.Infrastructure.Integrations.SshAgent;
using Innovayse.Hostpanel.Infrastructure.Monitoring;
using Innovayse.Hostpanel.Infrastructure.Notifications;
using Innovayse.Hostpanel.Infrastructure.Pdf;
using Innovayse.Hostpanel.Infrastructure.Pdf.Settings;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Innovayse.Hostpanel.Infrastructure.Persistence.Settings;
using Innovayse.Hostpanel.Infrastructure.Phones;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Innovayse.Hostpanel.Infrastructure.Plugins.Enums;
using Innovayse.Hostpanel.Infrastructure.Plugins.Extensions;
using Innovayse.Hostpanel.Infrastructure.Plugins.Registry;
using Innovayse.Hostpanel.Infrastructure.Plugins.Settings;
using Innovayse.Hostpanel.Infrastructure.Provisioning;
using Innovayse.Hostpanel.Infrastructure.Provisioning.Settings;
using Innovayse.Hostpanel.Infrastructure.Resilience;
using Innovayse.Hostpanel.Infrastructure.Resilience.Extensions;
using Innovayse.Hostpanel.Infrastructure.Resilience.Settings;
using Innovayse.Hostpanel.Infrastructure.Scheduling;
using Innovayse.Hostpanel.Infrastructure.Security;
using Innovayse.Hostpanel.Infrastructure.Security.Extensions;
using Innovayse.Hostpanel.Infrastructure.Security.Settings;
using Innovayse.Hostpanel.Infrastructure.Storage;
using Innovayse.Hostpanel.Infrastructure.Storage.Settings;
using Innovayse.Hostpanel.Infrastructure.Time;
using Innovayse.Hostpanel.Infrastructure.Vat;
using Innovayse.Hostpanel.Infrastructure.Vat.Settings;
using Innovayse.Hostpanel.Shared.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Innovayse.Hostpanel.Infrastructure;

/// <summary>
/// Registers all Infrastructure layer services into the DI container.
/// Call <see cref="AddInfrastructure"/> from <c>Program.cs</c>.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// The Data Protection application name every instance of this backend sets, so all of them
    /// derive the same keys from the shared key ring in the database.
    /// </summary>
    private const string DataProtectionApplicationName = "Hostpanel";

    /// <summary>
    /// Adds EF Core, Identity, JWT token services, the Infrastructure adapters, and discovers plugins.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="configuration">Application configuration.</param>
    /// <param name="loggerFactory">Logger factory used during plugin discovery at startup.</param>
    /// <param name="environment">The host environment, which decides whether plugin signatures are enforced.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        ILoggerFactory loggerFactory,
        IHostEnvironment environment)
    {
        // Encryption.
        //
        // The key is required in every environment. An absent key used to mean "skip encryption",
        // and appsettings.json ships EncryptionKey as "": server credentials, client-service
        // passwords and two-factor secrets were then written in plain text on a deployment that
        // looked healthy and logged nothing. The context itself also refuses to be built without
        // the service, so there is no second way in.
        var encryptionKey = configuration["EncryptionKey"];
        if (string.IsNullOrWhiteSpace(encryptionKey))
        {
            throw new InvalidOperationException(
                "EncryptionKey is not set. Server credentials, client-service "
                + "passwords and two-factor secrets would be stored unencrypted. "
                + "Generate one with: openssl rand -base64 32");
        }

        services.AddSingleton<IEncryptionService>(new AesEncryptionService(encryptionKey));

        // The secrets a deployed host must have chosen itself. Gathered from the keys they already live
        // under and judged on start: a value copied from a template (or the developer fallback of an
        // unset Jwt:Secret) is public, so the host refuses to boot on it instead of looking configured.
        services.AddSingleton<IValidateOptions<DeployedSecrets>, DeployedSecretsValidator>();
        services.AddOptions<DeployedSecrets>()
            .Configure(options =>
            {
                options.JwtSecret = configuration[$"{JwtOptions.SectionName}:{nameof(JwtOptions.Secret)}"]
                    ?? JwtTokenService.DevSecretFallback;
                options.EncryptionKey = encryptionKey;
                options.BackchannelLogoutKey = configuration[
                    $"{BackchannelLogoutOptions.SectionName}:{nameof(BackchannelLogoutOptions.Key)}"];
                options.DatabasePassword = DatabasePasswordOf(configuration.GetConnectionString("DefaultConnection"));
            })
            .ValidateOnStart();

        // Secret settings (gateway keys, registrar passwords, the setup token) are encrypted with
        // the same key.
        services.AddSingleton<ISecretSettingCipher, SecretSettingCipher>();
        services.AddScoped<IExternalSignInSettings, ExternalSignInSettings>();

        // Outbound HTTP resilience.
        //
        // Registered first because every AddHttpClient below reaches for it. Until this existed
        // not one of the eleven client registrations in this file had a retry, a breaker or a
        // timeout of its own, so a registrar or a control panel that stopped answering held a
        // request thread for HttpClient's 100-second default, and a third party having a bad
        // ten minutes became this platform having a bad ten minutes.
        //
        // The section is optional: every profile carries the measured default in
        // HttpResilienceOptions, and an operator only names one to move it. It is validated on
        // start rather than at first use, because the first use of a profile can be a customer's
        // provisioning run.
        services.AddHttpResilienceOptions(configuration);

        // EF Core
        // Domain events are delivered by an interceptor on the context, per scope: the gate lets a
        // bulk writer (migration pull, dev seed) discard events, and the interceptor reads it.
        services.AddScoped<IDomainEventGate, DomainEventGate>();
        services.AddScoped<DomainEventDispatchInterceptor>();
        services.AddScoped<FulfilmentRecordInterceptor>();
        services.AddScoped<BillingDocumentVersionInterceptor>();
        services.AddScoped<AccountingEventRecordInterceptor>();
        services.AddScoped<CatalogChangeInterceptor>();

        // Creation and change timestamps are stamped on save from the one clock, never by a factory.
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<AuditableEntityInterceptor>();

        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
        {
            // The fulfilment and accounting records go first, so the auditable stamp that follows stamps them on insert;
            // the billing document version is stamped before them, as the accounting records read it.
            options.AddInterceptors(
                serviceProvider.GetRequiredService<BillingDocumentVersionInterceptor>(),
                serviceProvider.GetRequiredService<FulfilmentRecordInterceptor>(),
                serviceProvider.GetRequiredService<AccountingEventRecordInterceptor>(),
                serviceProvider.GetRequiredService<AuditableEntityInterceptor>(),
                serviceProvider.GetRequiredService<DomainEventDispatchInterceptor>(),
                serviceProvider.GetRequiredService<CatalogChangeInterceptor>());

            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsql =>
                {
                    npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);

                    // One SQL statement per collection navigation rather than one join
                    // over all of them. Domain reads include four collections, and the
                    // single-query default multiplies their rows together. A query that needs the single statement's snapshot
                    // consistency opts back in with AsSingleQuery(); none does today.
                    npgsql.UseQuerySplittingBehavior(
                        Microsoft.EntityFrameworkCore.QuerySplittingBehavior.SplitQuery);
                });
        });

        // The unit of work handlers write against and save through: the same scoped context
        // instance, seen through the Application-layer port so no handler references Infrastructure.
        services.AddScoped<IHostpanelDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddScoped<IClientRecordStore, ClientRecordStore>();
        services.AddScoped<IActivityLogger, ActivityLogger>();
        services.AddScoped<IClientCredit, ClientCredit>();
        services.AddScoped<IBillingClientReader, BillingClientReader>();
        services.AddScoped<IClientExternalAccounts, ClientExternalAccounts>();
        services.AddScoped<ISetupTokenStore, SetupTokenStore>();
        services.AddScoped<INumberSequence, NumberSequence>();

        // Which instance runs a recurring job: the shared lease the job handlers take before a pass.
        services.AddScoped<IJobLease, JobLease>();

        // Storefront branding uploads. Both ports are stateless, so they are registered as
        // singletons: the processor holds only the ceilings it was configured with, and the
        // storage resolves the web root per call.
        services.AddOptions<BrandingOptions>()
            .Bind(configuration.GetSection(
                BrandingOptions.SectionName))
            .Validate(
                o => o.MaxBytes > 0 && o.MaxSourceEdge > 0 && o.MaxLogoEdge > 0,
                "Branding ceilings must all be positive.")
            .Validate(
                o => !Path.IsPathRooted(o.RelativePath) && !o.RelativePath.Contains(".."),
                "Branding:RelativePath must stay inside the web root.")
            .ValidateOnStart();
        services.AddSingleton<IBrandingImageProcessor,
            BrandingImageProcessor>();
        services.AddSingleton<IBrandingStorage,
            FileSystemBrandingStorage>();

        // Reports an unwritable upload volume at boot instead of at the first logo upload.
        services.AddHostedService<UploadFolderWritableCheck>();

        // Invoice PDFs: stateless, and the fonts it embeds are loaded once per process.
        services.AddSingleton<IValidateOptions<InvoicePdfOptions>, InvoicePdfOptionsValidator>();
        services.AddOptions<InvoicePdfOptions>()
            .Bind(configuration.GetSection(InvoicePdfOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<InvoicePdfRenderGate>();
        services.AddSingleton<IInvoicePdfRenderer, MigraDocInvoicePdfRenderer>();

        // Where people live decides almost everything below. Read from configuration once,
        // here, so there is one answer rather than a scattering of mode checks that can disagree.
        var ownsItsUsers = AuthMode.IsLocal(
            configuration.GetSection(AuthModeOptions.SectionName).Get<AuthModeOptions>()?.Mode);
        var ssoOptions = configuration.GetSection(SsoOptions.SectionName).Get<SsoOptions>() ?? new SsoOptions();

        // The one DI-resolvable answer to the same question, for everything downstream
        // of service registration.
        services.AddSingleton<IAuthModeProvider>(new ConfigurationAuthModeProvider(ownsItsUsers));

        // The sign-out fan-out's key: required under sso, optional in local mode (an unset key
        // refuses every call). The validator asks the mode provider registered just above.
        services.AddSingleton<IValidateOptions<BackchannelLogoutOptions>, BackchannelLogoutOptionsValidator>();
        services.AddOptions<BackchannelLogoutOptions>()
            .Bind(configuration.GetSection(BackchannelLogoutOptions.SectionName))
            .ValidateOnStart();

        // The signer's settings; the composition root reads the same class for its validators.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateOnStart();

        // Session lifetimes: access-token length and the absolute maximum age of a renewed session.
        services.AddSingleton<IValidateOptions<SessionOptions>, SessionOptionsValidator>();
        services.AddOptions<SessionOptions>()
            .Bind(configuration.GetSection(SessionOptions.SectionName))
            .ValidateOnStart();
        services.TryAddSingleton(TimeProvider.System);

        // AppName is a bare top-level key, not a section; unset keeps the class default.
        var appName = configuration[LocalTwoFactorOptions.ConfigurationKey];
        services.AddOptions<LocalTwoFactorOptions>()
            .Configure(o =>
            {
                if (!string.IsNullOrWhiteSpace(appName))
                {
                    o.Issuer = appName;
                }
            })
            .ValidateOnStart();

        // The local token signer, registered in both modes on purpose: the admin SPA signs in
        // with a local JWT whatever owns the accounts, so the port must resolve even where an
        // the sign-on provider issues the client portal's tokens. Singleton: it holds no per-request state.
        services.AddSingleton<IJwtService, JwtTokenService>();

        AddKeyRing(services, configuration);

        if (ownsItsUsers)
        {
            // ASP.NET Core Identity: use AddIdentityCore to avoid overriding the JWT Bearer
            // authentication scheme that is configured in Program.cs.
            // AddIdentity would reset the default auth scheme to cookie-based Identity,
            // causing API endpoints to redirect to /Account/Login instead of returning 401.
            services.AddIdentityCore<AppUser>(opts =>
                {
                    opts.Password.RequiredLength = 8;
                    opts.Password.RequireDigit = false;
                    opts.Password.RequireNonAlphanumeric = false;
                    opts.User.RequireUniqueEmail = true;
                })
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<AppDbContext>()
                .AddDefaultTokenProviders();

            // Wrong passwords lock the account for a while. The count lives on the account row
            // (AccessFailedCount, LockoutEnd), so it holds across instances and restarts.
            // The development seed's passwords. Validated when the seeder asks for them, not on start:
            // only appsettings.Development.json names them, and no other tier runs the seeder.
            services.AddOptions<DevDataSeederOptions>()
                .Bind(configuration.GetSection(DevDataSeederOptions.SectionName))
                .ValidateDataAnnotations();

            services.AddOptions<SignInLockoutOptions>()
                .Bind(configuration.GetSection(SignInLockoutOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();
            services.AddOptions<IdentityOptions>()
                .Configure<IOptions<SignInLockoutOptions>>((identity, lockout) =>
                {
                    identity.Lockout.AllowedForNewUsers = true;
                    identity.Lockout.MaxFailedAccessAttempts = lockout.Value.MaxFailedAttempts;
                    identity.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(lockout.Value.LockoutMinutes);
                });

            // The pending token between the password step and the one-time code: signed, encrypted
            // with the Data Protection key ring (registered above for every mode), short-lived,
            // spendable once, attempt-limited. Local mode only, because that is the only mode that
            // signs anyone in with a password.
            services.AddOptions<TwoFactorChallengeOptions>()
                .Bind(configuration.GetSection(TwoFactorChallengeOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();
            services.AddSingleton<ITwoFactorChallengeService, TwoFactorChallengeService>();
            services.AddOptions<TwoFactorCodeGuardOptions>()
                .Bind(configuration.GetSection(TwoFactorCodeGuardOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();
            services.AddSingleton<ITwoFactorCodeGuard, TwoFactorCodeGuard>();
        }
        else
        {
            // No local password step and no local code exist in this mode, but the local sign-in
            // handlers still do, and their code is generated at image build time in the image's mode
            // with service location refused. These stand-ins open and accept nothing, so the container
            // is complete in every mode without registering Identity or its key ring.
            services.AddSingleton<ITwoFactorChallengeService, SsoTwoFactorChallengeService>();
            services.AddSingleton<ITwoFactorCodeGuard, SsoTwoFactorCodeGuard>();
        }

        // Auth services
        // Roles live in this product's own database in both modes, keyed by whatever the
        // configured identity provider calls a person. Registered outside the Identity
        // block above because it does not depend on Identity being registered at all:
        // which is the point, since single sign-on mode will stop registering it.
        services.AddScoped<ISubjectRoleStore, SubjectRoleStore>();
        // Registered in both modes: the sign-in handlers that write it are built in both.
        services.AddScoped<ISignOnHistory, SignOnHistory>();
        services.AddScoped<IActivityReadStore, ActivityReadStore>();

        // The client portal keeps its sign-in sessions in Redis; a back-channel logout ends them too.
        // In both modes, beside the mode's own revoker: the handler asks every registered one. With
        // no Redis configured the portal keeps its sessions in its own memory and there is nothing to add.
        services.AddOptions<PortalSessionOptions>()
            .Bind(configuration.GetSection(PortalSessionOptions.SectionName))
            .ValidateOnStart();
        if (!string.IsNullOrWhiteSpace(configuration[$"{PortalSessionOptions.SectionName}:{nameof(PortalSessionOptions.RedisConnection)}"]))
        {
            services.AddSingleton<ISessionRevoker, PortalSessionRevoker>();
            // The portal caches the guest catalogue in the same Redis; a saved change moves its version on.
            services.AddSingleton<ICatalogVersionStamp, PortalCatalogVersion>();
        }

        // One provider, never both. In single sign-on mode ASP.NET Identity is not registered at all,
        // so there is no code path that could write a person row even by accident, which
        // is what let a second, drifting copy of every user exist before.
        if (ownsItsUsers)
        {
            services.AddScoped<IIdentityProvider, LocalIdentityProvider>();
            services.AddScoped<IUserProvisioning, LocalUserProvisioning>();
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<IExternalSignInAccounts, ExternalSignInAccounts>();
            services.AddScoped<ITwoFactorService, LocalTwoFactorService>();
            services.AddScoped<ISessionRevoker, LocalSessionRevoker>();
        }
        else
        {
            services.AddScoped<IIdentityProvider, SsoIdentityProvider>();
            services.AddScoped<IUserProvisioning, SsoModeUserProvisioning>();
            services.AddScoped<ITwoFactorService, SsoTwoFactorService>();

            // An account store with no accounts in it, for the local sign-in and registration
            // handlers whose routes answer 404 here (LocalModeOnlyFilter); see SsoUserService.
            services.AddScoped<IUserService, SsoUserService>();
            services.AddScoped<IExternalSignInAccounts, SsoExternalSignInAccounts>();
            // Browser sessions are rows in this product's own database (generic OpenID Connect), so revoking deletes them.
            services.AddScoped<ISessionRevoker, OidcSessionRevoker>();

            // The sign-on provider's service API, addressed by the same authority the token validation
            // uses. The service key is this product's own credential, not a user's.
            services.AddHttpClient<SsoServiceClient>(client =>
            {
                var authority = ssoOptions.Authority
                    ?? throw new InvalidOperationException(
                        "Sso:Authority must be set when Auth:Mode is not 'local', "
                        + "it is where this product reads its people from.");
                client.BaseAddress = new Uri(authority.TrimEnd('/') + "/");
                client.DefaultRequestHeaders.Add("X-Service-Key", ssoOptions.ServiceKey ?? string.Empty);
            })
            // Every operation on this client is a GET that reads a person, so all of them are
            // safe to repeat. The breaker's shape, and the fact that an open one means nobody
            // is looked up, is argued on HttpResilienceOptions.SsoRead.
            .AddReadOnlyResilience(o => o.SsoRead);

            // The sign-on provider's TOTP endpoints, addressed the same way, but unlike SsoServiceClient
            // above, no X-Service-Key: two-factor acts as the calling person, not as the
            // platform, so each call carries the caller's own bearer token instead (see
            // SsoTwoFactorService).
            services.AddHttpClient<SsoTwoFactorClient>(client =>
            {
                var authority = ssoOptions.Authority
                    ?? throw new InvalidOperationException(
                        "Sso:Authority must be set when Auth:Mode is not 'local', "
                        + "it is where this product reads its people from.");
                client.BaseAddress = new Uri(authority.TrimEnd('/') + "/");
            })
            // No retry stage. All three TOTP operations are POSTs that change a person's second
            // factor: enable issues a fresh secret, so a repeat hands back a different QR code
            // from the one already on screen, and verify and disable each spend a one-time code.
            .AddNoRetryResilience(o => o.SsoTwoFactor);
        }

        // Domain ownership rule for the client-facing routes. The client-facing My* handlers
        // call it themselves, so the check travels with the message: every command behind
        // those endpoints is also dispatched by the admin DomainsController, and
        // RenewDomainCommand by the auto-renew job as well.
        services.AddScoped<IDomainOwnership, DomainOwnership>();

        // The same rule for support tickets and for invoices, in the same shape.
        services.AddScoped<ITicketOwnership, TicketOwnership>();
        services.AddScoped<IInvoiceOwnership, InvoiceOwnership>();

        // The same rule for client services. The client-facing service handlers call it themselves.
        services.AddScoped<IServiceOwnership, ServiceOwnership>();
        services.AddScoped<IPluginSlotContextReader, PluginSlotContextReader>();

        // The budgets of plugin host access, per plugin and client or gateway order, over the plugin limiters: the ssh-keys tier
        // for SSH keys (#758), the hosting-resources tier for websites and databases (#1294) and the plugin-order-read tier for
        // a payment callback's order read (#1356).
        services.AddScoped<IPluginHostAccessLimiter, PluginHostAccessLimiter>();
        services.AddScoped<IPluginHostFactsReader, PluginHostFactsReader>();

        // What the signed-in user may do on a client account. The portal's permission filter decides
        // with it and the account endpoint reports it; both read it per request and neither trusts
        // anything the request says about it.
        services.AddScoped<IClientAccess, ClientAccess>();
        services.AddScoped<ICallerClientResolver, CallerClientResolver>();

        // Provisioning behaviour switches. Left unset everywhere but development, where
        // appsettings.Development.json turns UseFakeProvider on so the setup flow can complete
        // without a live control panel to call.
        services.AddProvisioningOptions(configuration);

        // Provisioning provider factory: creates per-server providers through the panel plugin that serves the module
        services.AddScoped<IProvisioningProviderFactory, ProvisioningProviderFactory>();
        // The same for a virtual server platform: the virtual server plugin that serves the server's module, activated per call.
        services.AddScoped<IVirtualServerGatewayFactory, VirtualServerGatewayFactory>();
        // The same for a certificate authority account: the certificate plugin that serves the server's module, activated per call.
        services.AddScoped<ICertificateGatewayFactory, CertificateGatewayFactory>();
        // And for a licence vendor's reseller account: the licence provider plugin that serves the server's module.
        services.AddScoped<ILicenceGatewayFactory, LicenceGatewayFactory>();
        // The username rules staff-facing handlers ask, so a name a panel would refuse fails when it is saved.
        services.AddScoped<IPanelAccountRules, PanelAccountRules>();

        // SSH key management: per-server providers resolved from Server.Module plus the server's
        // own ServerSshSettings row. Nothing here names a server; every value is per row.
        services.AddSingleton<SshAgentTransport>();
        services.AddScoped<ISshKeyProviderFactory, SshKeyProviderFactory>();
        services.AddScoped<IHostingResourceProviderFactory, HostingResourceProviderFactory>();
        services.AddScoped<ISshServiceContextResolver, SshServiceContextResolver>();
        services.AddScoped<IPluginServiceConnectionReader, PluginServiceConnectionReader>();
        services.AddScoped<IHostedAccountOperations, HostedAccountOperations>();
        services.AddScoped<ISshKeyRevoker, SshKeyRevoker>();

        // Connecting a server: the key pair HostPanel signs agent calls with, the host key pinned on
        // first contact, and the agent files the admin panel hands out for installation.
        services.AddSingleton<ISshIdentityGenerator, SshIdentityGenerator>();
        services.AddSingleton<ISshHostKeyScanner, SshHostKeyScanner>();
        services.AddSingleton<ISshAgentBundles, SshAgentBundles>();

        // Billing services
        services.AddScoped<IPayerCurrencyResolver, PayerCurrencyResolver>();

        // Exchange rates come from the bank the operator chose in billing.exchange_rates.provider: the
        // Central Bank of Armenia's bulletin or the European Central Bank's reference rates. Each URL and
        // shape is argued on its source class. The handler reads the choice and names it in the lookup;
        // ConfiguredExchangeRateSource only picks the adapter, so another bank is another class and one
        // more arm there.
        services.AddExchangeRateHttpClients();
        services.AddScoped<IExchangeRateSource, ConfiguredExchangeRateSource>();

        // VAT number checks: one port, one adapter per register. The EU register needs no credentials; the UK one is
        // asked with the credentials of an application registered with its authority, left unset by a deployment that
        // serves no UK clients (its numbers then answer unavailable). Both are idempotent lookups, so both are registered
        // read-only with retries (HttpResilienceOptions.Vat). The UK base address is the API root and ends in a slash so a
        // relative path extends it.
        services.AddOptions<HmrcVatOptions>()
            .Bind(configuration.GetSection(HmrcVatOptions.SectionName))
            .Validate(
                o => Uri.TryCreate(o.BaseUrl, UriKind.Absolute, out _) && o.BaseUrl.EndsWith('/'),
                $"{HmrcVatOptions.SectionName}:{nameof(HmrcVatOptions.BaseUrl)} must be an absolute URL ending in a slash.")
            .Validate(
                o => o.IsUsable,
                $"{HmrcVatOptions.SectionName} is partly configured: ClientId and ClientSecret must either both be set or the whole section left unset.")
            .ValidateOnStart();
        services.AddHttpClient<ViesVatClient>(client =>
        {
            client.BaseAddress = new Uri(ViesVatClient.BaseAddress);
            client.Timeout = HttpBackstopTimeouts.VatRegister;
        })
            .AddReadOnlyResilience(o => o.Vat);
        services.AddHttpClient<HmrcVatClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<IOptions<HmrcVatOptions>>().Value.BaseUrl);
            client.Timeout = HttpBackstopTimeouts.VatRegister;
        })
            .AddReadOnlyResilience(o => o.Vat);
        services.AddScoped<IVatNumberChecker, VatNumberChecker>();
        services.AddSingleton<IPhoneNumberNormalizer, PhoneNumberNormalizer>();

        // Payment plugins (hosted-gateway providers)
        services.AddHttpClient();

        // The factory's unnamed client: what CreateClient() with no argument hands back. It is
        // used by any plugin that asks for a client without naming one, so nobody knows what it
        // calls: a plugin's POST may well be a charge. Unknown means unrepeatable, and no breaker,
        // since every caller addresses a different host. AddHttpClient() above only registers the factory; the empty name is
        // what configures the default client itself.
        services.AddHttpClient(string.Empty)
            .AddNoRedirects()
            .AddNoRetryResilience(o => o.Default);

        services.AddScoped<IPaymentPluginResolver, PaymentPluginResolver>();
        services.AddScoped<IStoredCredentialPluginResolver, StoredCredentialPluginResolver>();

        // GitHub Releases: daily release-update check. User-Agent is required by GitHub's API
        // policy; read-only resilience (retries + circuit breaker) is applied via the standard
        // profile because this is a GET with no side effects. The base address comes from
        // ReleaseOptions so a fork or an air-gapped deployment can point at its own feed.
        services.AddSingleton<IInstalledVersionProvider, InstalledVersionProvider>();
        services.AddSingleton<IHostSdkVersionProvider, HostSdkVersionProvider>();
        services.AddHttpClient<IReleaseFeed, GitHubReleasesClient>((sp, client) =>
        {
            var releaseOptions = sp.GetRequiredService<IOptions<ReleaseOptions>>().Value;
            client.BaseAddress = new Uri(releaseOptions.GitHubApiBaseUrl);
            client.DefaultRequestHeaders.Add("User-Agent", "Hostpanel-ReleaseCheck");
            client.DefaultRequestHeaders.Add("Accept", "application/vnd.github+json");
        })
            .AddReadOnlyResilience(o => o.Default);

        // Reports
        services.AddScoped<ISslMonitoringService, SslMonitoringService>();
        services.AddScoped<IHostingProbe, HostingProbe>();
        services.AddScoped<IDiskUsageService, DiskUsageService>();

        // Status page monitoring: one GET per component to an address an admin entered. It dials through the shared
        // OutboundConnector (the one table of refused ranges), follows no redirect, and has no retry stage: the check
        // is the measurement, and a retry would hide the failure the consecutive-failure threshold counts.
        services.AddHttpClient<IStatusProbe, HttpStatusProbe>(client =>
        {
            client.Timeout = HttpBackstopTimeouts.StatusProbe;
        })
            .AddOutboundAddressGuard(followRedirects: false)
            .AddNoRetryResilience(o => o.StatusProbe);

        // Notifications
        // The Smtp section as a whole is deliberately not checked for completeness here, unlike
        // the integration options above. A deployment may fill it from several configuration
        // sources, none of them complete on its own, and may leave the Notifications section out
        // entirely. Refusing a partly filled section would refuse to start such a deployment, so a
        // missing host or port surfaces where the mail is actually sent instead.
        //
        // Encryption is the one value that cannot wait for that, which is why this registration
        // now validates at all. It replaced a UseSsl bool that was allowed to be absent only
        // because the port silently decided in its place; with the guess gone, an unset enum
        // would take its zero value, None, and hand the relay's password to the network in
        // the clear on a host that looks healthy. Absent is refused here, by name. A value that
        // is not tls/ssl/none never reaches this check: the binder fails on it first, and
        // ValidateOnStart is what drags that failure forward from the first mail send to boot.
        services.AddOptions<SmtpOptions>()
            .Bind(configuration.GetSection(SmtpOptions.SectionName))
            .Validate(
                o => o.HasEncryption,
                $"{SmtpOptions.SectionName}:{nameof(SmtpOptions.Encryption)} is required and must "
                    + "be one of tls (STARTTLS, conventionally port 587), ssl (implicit TLS, "
                    + "conventionally port 465) or none (a local mail catcher). Set "
                    + "SMTP_ENCRYPTION in this deployment's .env.")
            .ValidateOnStart();
        services.AddOptions<NotificationOptions>()
            .Bind(configuration.GetSection(NotificationOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(NotificationAddressRules.IsValid, NotificationAddressRules.FailureMessage)
            .ValidateOnStart();
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        services.AddScoped<IContactNotifier, ChannelContactNotifier>();
        services.AddScoped<TemplateRenderer>();
        // The brand every mail is rendered with, read from the portal.* settings on each render
        // so an operator's change in the admin panel reaches the next mail without a restart.
        services.AddScoped<IEmailBrandingProvider, SettingsEmailBrandingProvider>();

        // Outbound address guard. Every client below that dials a host an admin typed (a
        // provisioning server, a registrar API, an SSH key agent) connects through OutboundConnector,
        // which resolves the name itself and never dials loopback, link-local or a metadata endpoint.
        // Private ranges are allowed by default (OutboundNetwork:AllowPrivateNetworks), because
        // panels and their servers usually share a private network with this one.
        services.AddOptions<OutboundNetworkOptions>()
            .Bind(configuration.GetSection(OutboundNetworkOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Private routes to panels whose API port is closed to the internet (a VPN address per
        // host name); OutboundConnector dials a listed host at its route, see PanelNetworkOptions.
        services.AddOptions<PanelNetworkOptions>()
            .Bind(configuration.GetSection(PanelNetworkOptions.SectionName))
            .Validate(
                o => o.IsValid,
                $"{PanelNetworkOptions.SectionName}:{nameof(PanelNetworkOptions.HostAddresses)} must be comma-separated "
                    + "hostname=address pairs, e.g. srv4.example.com=10.77.0.1.")
            .ValidateOnStart();
        services.AddSingleton<OutboundConnector>();

        // Servers: connection testing and placement of new accounts.
        services.AddScoped<IServerConnectionTester, ServerConnectionTester>();
        services.AddScoped<IServerSelector, ServerSelector>();

        // The transport every panel, virtual server and registrar plugin reaches its servers through: the guarded named
        // client with no redirect and no retry, and the per server choice to trust a self signed certificate.
        services.AddPanelTransport();

        // Migration
        services.AddScoped<MigrationPullWorker>();
        services.AddScoped<MigrationPullQueue>();
        services.AddScoped<MigrationRecordPager>();
        services.AddScoped<MigrationClientResolver>();
        services.AddScoped<MigrationRecordRunner>();
        services.AddScoped<MigrationProductLookup>();
        services.AddScoped<IMigrationEntityImporter, ClientsImporter>();
        services.AddScoped<IMigrationEntityImporter, ProductsImporter>();
        services.AddScoped<IMigrationEntityImporter, InvoicesImporter>();
        services.AddScoped<IMigrationEntityImporter, ServicesImporter>();
        services.AddScoped<IMigrationEntityImporter, DomainsImporter>();
        services.AddScoped<IMigrationEntityImporter, TicketsImporter>();
        services.AddScoped<IMigrationEntityImporter, OrdersImporter>();
        services.AddScoped<IMigrationEntityImporter, TransactionsImporter>();
        services.AddScoped<IMigrationEntityImporter, QuotesImporter>();
        services.AddScoped<IMigrationEntityImporter, KnowledgebaseImporter>();
        services.AddScoped<IMigrationEntityImporter, ContactsImporter>();
        services.AddScoped<IMigrationEntityImporter, TicketRepliesImporter>();
        services.AddScoped<IMigrationEntityImporter, AnnouncementsImporter>();
        services.AddScoped<IMigrationEntityImporter, DownloadsImporter>();
        services.AddScoped<IMigrationEntityImporter, NetworkIssuesImporter>();
        services.AddScoped<IMigrationSource, MigrationSourceClient>();
        services.AddSingleton<IMigrationPluginArchive, MigrationPluginArchive>();
        // The folder may be missing on a deployment that does not ship the plugin; the download then
        // answers MIGRATION_PLUGIN_NOT_FOUND. Only a blank path is a configuration error.
        services.AddOptions<MigrationPluginOptions>()
            .Bind(configuration.GetSection(MigrationPluginOptions.SectionName))
            .Validate(
                o => !string.IsNullOrWhiteSpace(o.Path),
                $"{MigrationPluginOptions.SectionName}:{nameof(MigrationPluginOptions.Path)} must not be blank "
                    + $"(set {MigrationPluginOptions.SectionName}__{nameof(MigrationPluginOptions.Path)}).")
            .ValidateOnStart();
        // The one client where the POST is misleading in the safe direction: the pull protocol
        // posts a signed payload and answers with data, so ping, totals and a page of records all
        // read and nothing on the far side is created or spent. Retrying everything is therefore
        // correct here. No breaker: the source URL is a per-job argument, so one bad install
        // would fail jobs against every other.
        //
        // The source URL is admin input this server calls: the primary handler dials through the shared
        // OutboundConnector (the one table of refused ranges), with this source's own, stricter private
        // network setting (off unless MigrationSource:AllowPrivateNetworks), follows no redirect, and every body is
        // capped at MaxResponseBytes (MigrationSourceClient reads it into a buffer of that size).
        services.AddOptions<MigrationSourceOptions>()
            .Bind(configuration.GetSection(MigrationSourceOptions.SectionName))
            .Validate(o => o.MaxResponseBytes > 0, "MigrationSource:MaxResponseBytes must be positive.")
            .ValidateOnStart();
        services.AddHttpClient(HttpClientNames.Migration, (sp, client) =>
        {
            client.Timeout = HttpBackstopTimeouts.Migration;
            client.MaxResponseContentBufferSize = sp.GetRequiredService<IOptions<MigrationSourceOptions>>().Value.MaxResponseBytes;
        })
            .ConfigurePrimaryHttpMessageHandler(sp =>
            {
                // A migration source is not a control panel, so the panel routes do not apply to it.
                var connector = new OutboundConnector(
                    Options.Create(new OutboundNetworkOptions
                    {
                        AllowPrivateNetworks = sp.GetRequiredService<IOptions<MigrationSourceOptions>>().Value.AllowPrivateNetworks,
                        ConnectTimeoutSeconds = sp.GetRequiredService<IOptions<OutboundNetworkOptions>>().Value.ConnectTimeoutSeconds,
                    }),
                    Options.Create(new PanelNetworkOptions()));
                return new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    ConnectTimeout = connector.ConnectTimeout,
                    ConnectCallback = connector.ConnectAsync,
                };
            })
            .AddReadOnlyResilience(o => o.Migration);

        // Domains
        services.AddScoped<RegistrarProviderResolver>();
        services.AddScoped<RegistrantContactReader>();
        services.AddScoped<DomainFieldReader>();
        services.AddScoped<DomainFieldsValidation>();
        services.AddScoped<RenewalSettingsReader>();

        // Plugins: the build's own folder first (its plugins cannot be removed or shadowed), then
        // the upload folder. The options are read here as well as bound, because the loader runs
        // while the container is still being built.
        services.AddSingleton<IValidateOptions<PluginOptions>, PluginOptionsValidator>();
        services.AddOptions<PluginOptions>()
            .Bind(configuration.GetSection(PluginOptions.SectionName))
            .ValidateOnStart();
        services.AddScoped<IPluginPackageStore, PluginPackageStore>();
        var pluginOptions = configuration.GetSection(PluginOptions.SectionName).Get<PluginOptions>() ?? new PluginOptions();

        // Uploaded plugins must prove who made them: a signature by one of the trusted keys (the maintainers' shipped
        // ones plus the operator's own), unless the host is Development or the admin allows unsigned plugins. Plugins
        // shipped inside the image are the host's own files and are not checked; see PluginSignatureVerifier. The
        // setting lives in the database, which the container does not exist to read yet, so the loader is handed it here.
        services.AddSingleton<IValidateOptions<PluginSigningOptions>, PluginSigningOptionsValidator>();
        services.AddOptions<PluginSigningOptions>()
            .Bind(configuration.GetSection(PluginSigningOptions.SectionName))
            .ValidateOnStart();
        var signingOptions = configuration.GetSection(PluginSigningOptions.SectionName).Get<PluginSigningOptions>() ?? new PluginSigningOptions();

        // The http origins a preview may frame exist only on a developer machine; the validator refuses them anywhere else.
        services.AddSingleton<IValidateOptions<PluginPreviewOptions>, PluginPreviewOptionsValidator>();
        services.AddOptions<PluginPreviewOptions>()
            .Bind(configuration.GetSection(PluginPreviewOptions.SectionName))
            .ValidateOnStart();

        // The plugin registry: off until an operator sets an https address. Its client follows redirects itself, only inside
        // the registry's origin, so the handler's own redirect handling is switched off; the time limit is the client's own
        // (a download included), so the HttpClient default of 100 seconds must not cut it short. The connect callback
        // refuses loopback, link-local and metadata addresses, so a registry name cannot aim the call at the host itself.
        services.AddSingleton<IValidateOptions<PluginRegistryOptions>, PluginRegistryOptionsValidator>();
        services.AddOptions<PluginRegistryOptions>()
            .Bind(configuration.GetSection(PluginRegistryOptions.SectionName))
            .ValidateOnStart();
        services.AddHttpClient<IPluginRegistryClient, PluginRegistryClient>(client =>
        {
            client.Timeout = Timeout.InfiniteTimeSpan;
        })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                ConnectCallback = PluginRegistryConnector.ConnectAsync,
            });

        // This installation's identity towards the registry: the two unsigned registration calls (same network rules as the
        // client above), the Ed25519 keys, and the signer that adds the signature headers to a restricted plugin's calls.
        services.AddHttpClient<IRegistryInstanceApi, RegistryInstanceApi>(client =>
        {
            client.Timeout = Timeout.InfiniteTimeSpan;
        })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                ConnectCallback = PluginRegistryConnector.ConnectAsync,
            });
        services.AddSingleton<IRegistryInstanceKeys, Ed25519RegistryInstanceKeys>();
        services.AddScoped<IRegistryRequestSigner, RegistryRequestSigner>();
        services.AddScoped<IPluginPackageInspector, PluginPackageInspector>();
        var signatureVerifier = PluginSignatureVerifier.Create(signingOptions, environment);
        services.AddSingleton(signatureVerifier);

        // Read straight from the database, because it is asked while the container is still being built (the loader at startup)
        // and by a reload long after, which must see the setting as it is then.
        var allowUnsignedReader = () => signatureVerifier.Enforced
            && AllowUnsignedSettingReader.Read(configuration.GetConnectionString("DefaultConnection"), loggerFactory.CreateLogger(nameof(PluginLoader)));
        var allowUnsigned = allowUnsignedReader();
        // A staged upgrade is swapped in before any plugin folder is scanned, so no assembly of the old version is loaded.
        PluginUpgradeApplier.Apply(pluginOptions.InstallRoot, loggerFactory.CreateLogger(nameof(PluginUpgradeApplier)));
        PluginLoader.DiscoverAndRegister(
            services,
            [new PluginRoot(PluginOptions.BuiltInRoot, PluginOrigin.BuiltIn), new PluginRoot(pluginOptions.InstallRoot, PluginOrigin.Uploaded)],
            signatureVerifier,
            allowUnsigned,
            pluginOptions.MaxViewBytes,
            loggerFactory);

        // A plugin version is loaded in a collectible context of its own, so a staged upgrade or a removal is applied inside the
        // running process: the reloader drains the calls of the old version, unloads it and loads the new one. A change it cannot
        // apply waits for the restart, which drains the running requests within Plugins:DrainSeconds and exits for the restart policy.
        services.AddScoped<PluginUsageLeases>();
        services.AddSingleton<IPluginHotReloader>(provider => new PluginHotReloader(
            provider.GetRequiredService<PluginRegistry>(),
            provider.GetRequiredService<IPluginIntegrationRegistry>(),
            provider.GetRequiredService<PluginFolderLoader>(),
            provider.GetRequiredService<PluginChangeStore>(),
            provider.GetRequiredService<IPluginMigrationRetry>(),
            provider.GetRequiredService<IPluginAvailabilityInvalidator>(),
            pluginOptions.InstallRoot,
            TimeSpan.FromSeconds(pluginOptions.DrainSeconds),
            allowUnsignedReader,
            provider.GetRequiredService<ILogger<PluginHotReloader>>()));
        services.AddSingleton<IHostRestarter, HostRestarter>();
        services.AddHostDrain();

        // Every plugin is turned into an instance by the one activator (its settings gate and configuration),
        // whichever resolver or runner asks for it. Scoped: it reads the settings through the request's context.
        services.AddScoped<PluginActivator>();

        // A hosting panel plugin is reached through the host's own provisioning port: the resolver maps a server's module id to
        // the plugin that serves it, the caller activates and runs it, the reader gives it the server's stored password, and the
        // catalog lists the modules an administrator can pick. The adapters built on them are the provisioning factory, the
        // connection tester and the disk usage service.
        services.AddScoped<IServerModulePluginResolver, ServerModulePluginResolver>();
        services.AddScoped<IServerPluginSettingsSchema, ServerPluginSettingsSchema>();
        services.AddScoped<IServerModuleCatalog, ServerModuleCatalog>();
        services.AddScoped<IServerPanelPluginReader, ServerPanelPluginReader>();
        services.AddScoped<IProductResellerSupport, ProductResellerSupport>();
        services.AddScoped<PanelPluginCaller>();
        services.AddScoped<PanelConnectionReader>();
        services.AddScoped<PanelPluginAccountReader>();
        services.AddScoped<IFulfilmentPluginResolver, FulfilmentPluginResolver>();
        services.AddScoped<IPluginOfferGate, PluginOfferGate>();
        services.AddScoped<IAccountingSyncPluginResolver, AccountingSyncPluginResolver>();
        services.AddScoped<IIdentityPluginResolver, IdentityPluginResolver>();
        services.AddScoped<INotificationChannelResolver, NotificationChannelResolver>();
        services.AddScoped<ISignInPluginResolver, SignInPluginResolver>();

        // The fraud check's external score comes from the plugins that declare the fraud scoring capability; the host has no
        // scoring service of its own, and the provider fails open, so without such a plugin the local signals decide alone.
        services.AddScoped<IFraudScoringProvider, PluginFraudScoringProvider>();

        // The door to the plugin API routes and the panels' plugin pages: the serving plugin of a route or page, the opaque
        // references it sees (a keyed hash under a key derived from the encryption key, so nothing is stored) and the
        // call-bound services: the host facts of the call's client and the plugin's own store. Scoped, so a call can use
        // them for as long as its request runs.
        services.AddScoped<IPluginEndpointResolver, PluginEndpointResolver>();
        services.AddScoped<IPluginUiSource, PluginUiSource>();

        // A plugin's IPluginStatus, through the same activation gates, bounded by PluginApi:StatusTimeoutSeconds.
        services.AddScoped<IPluginStatusProbe, PluginStatusProbe>();

        // Registrars are plugins: the factory turns a module (a plugin id) into the one adapter that calls the plugin, and the
        // catalogue answers from the manifests which registrars are installed and what each offers.
        services.AddScoped<IRegistrarProviderFactory, PluginRegistrarProviderFactory>();
        services.AddScoped<IRegistrarModuleCatalogue, RegistrarModuleCatalogue>();
        services.AddScoped<IRegistrarDomainFieldCatalogue, RegistrarDomainFieldCatalogue>();

        // The panels' plugin availability, computed for every plugin in one pass and remembered for a few seconds, so an
        // index request is not one settings read per plugin and a page lookup costs the same for any id. Singletons: one
        // remembered set per process, dropped through the invalidator by every use case that writes plugin settings.
        services.AddSingleton<PluginAvailabilityCache>();
        services.AddSingleton<IPluginAvailabilityInvalidator, PluginAvailabilityInvalidator>();
        services.AddSingleton<IPluginReferences>(new PluginReferences(encryptionKey));

        // The keyed fingerprint a notification channel consent keeps of the address it was given for.
        services.AddSingleton<INotificationAddressFingerprints>(new NotificationAddressFingerprints(encryptionKey));
        services.AddScoped<IPluginCallServices, HostPluginCallServices>();

        // A streamed call owns a scope of its own, opened from the root container and disposed once its stream is over,
        // because the use case's scope ends before the response reads the stream (#851). Singleton: it holds only the
        // container's scope factory.
        services.AddSingleton<IPluginCallScopeFactory, PluginCallScopeFactory>();

        // Hosted plugins start once the host is up and stop as it begins to stop, each failure kept to its plugin.
        // Registered in every environment: with no hosted plugin loaded it opens nothing and reads nothing.
        services.AddHostedService<HostedPluginRunner>();

        // The migration hook of a plugin whose upgrade was swapped in runs once while the host is starting, before the
        // web server accepts a request. Registered in every environment: with no pending upgrade it does nothing.
        // The same instance is the retry the settings save calls when an operator switches an upgraded plugin on.
        services.AddSingleton<PluginMigrationRunner>();
        services.AddHostedService(provider => provider.GetRequiredService<PluginMigrationRunner>());
        services.AddSingleton<IPluginMigrationRetry>(provider => provider.GetRequiredService<PluginMigrationRunner>());

        // The outcome of the plugin changes a restart applied is written to the activity log once the host is up.
        services.AddHostedService<PluginChangeReporter>();

        // Public demo. Last on purpose: when Demo:Enabled is true this swaps the outward ports
        // registered above (payment, registrar, provisioning, rates, monitoring) for offline fakes,
        // and a Replace can only replace what is already there. Email is not among them: it stays
        // on the configured relay so a demo can show real mail in a catcher.
        var demo = configuration.GetSection(DemoOptions.SectionName).Get<DemoOptions>() ?? new DemoOptions();
        services.AddDemoMode(demo, ownsItsUsers);

        return services;
    }

    /// <summary>
    /// Binds the <c>HttpResilience</c> section and validates it on start, so a bad profile stops the
    /// host from starting instead of surfacing on the first call to the affected client.
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="configuration">Application configuration holding the section.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    internal static IServiceCollection AddHttpResilienceOptions(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<HttpResilienceOptions>()
            .Bind(configuration.GetSection(HttpResilienceOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<HttpResilienceOptions>, HttpResilienceOptionsValidator>();

        return services;
    }

    /// <summary>
    /// Binds the <c>Provisioning</c> section. The tests build the container through this same call.
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="configuration">Application configuration holding the section.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    internal static IServiceCollection AddProvisioningOptions(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ProvisioningOptions>()
            .Bind(configuration.GetSection(ProvisioningOptions.SectionName));

        return services;
    }

    /// <summary>
    /// Registers the Data Protection key ring in every auth mode. It protects the sign-on session cookie, the OpenID
    /// Connect correlation and nonce cookies, and in local mode the two-factor challenge and Identity's confirmation and
    /// reset tokens. The ring lives in the database (<c>DataProtectionKeys</c>), not in the container: a ring kept on
    /// the container's disk is lost on every redeploy and differs per instance, which signed everyone out on each deploy
    /// and made anything protected before it unreadable. One application name on every instance makes them derive the
    /// same keys from that ring. With <c>DataProtection:Certificate</c> set, each key is encrypted with that certificate
    /// before it is stored; without it the key XML is stored as the framework writes it, guarded by the database's
    /// access control.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="configuration">Application configuration.</param>
    /// <exception cref="InvalidOperationException">The configured certificate is not a readable PKCS#12 archive.</exception>
    private static void AddKeyRing(IServiceCollection services, IConfiguration configuration)
    {
        var keyRing = configuration.GetSection(KeyRingOptions.SectionName).Get<KeyRingOptions>() ?? new KeyRingOptions();
        var builder = services.AddDataProtection()
            .SetApplicationName(DataProtectionApplicationName)
            .PersistKeysToDbContext<AppDbContext>();

        if (string.IsNullOrWhiteSpace(keyRing.Certificate))
        {
            return;
        }

        X509Certificate2 certificate;
        try
        {
            certificate = X509CertificateLoader.LoadPkcs12(
                Convert.FromBase64String(keyRing.Certificate.Trim()),
                string.IsNullOrEmpty(keyRing.CertificatePassword) ? null : keyRing.CertificatePassword);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            // Refused at startup: running on with an unreadable certificate would store new keys unencrypted, or
            // fail later on the first key it cannot decrypt.
            throw new InvalidOperationException(
                "DataProtection:Certificate must be a base64 PKCS#12 archive that DataProtection:CertificatePassword opens.", ex);
        }

        if (!certificate.HasPrivateKey)
        {
            throw new InvalidOperationException(
                "DataProtection:Certificate must hold its private key: without it the stored keys cannot be decrypted.");
        }

        builder.ProtectKeysWithCertificate(certificate);
    }

    /// <summary>Reads the password out of a PostgreSQL connection string.</summary>
    /// <param name="connectionString">The configured connection string; may be unset.</param>
    /// <returns>The password, or null when the string is unset, malformed (the database registration reports that) or holds none.</returns>
    private static string? DatabasePasswordOf(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return null;
        }

        try
        {
            return new NpgsqlConnectionStringBuilder(connectionString).Password;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
