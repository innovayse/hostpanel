using Innovayse.Hostpanel.Application.Admin.Queries.GetDashboardCharts;
using Innovayse.Hostpanel.Application.Admin.Queries.GetDashboardStats;
using Innovayse.Hostpanel.Application.Admin.Queries.GetRecentActivity;
using Innovayse.Hostpanel.Application.Admin.Queries.GetServiceUsageReport;
using Innovayse.Hostpanel.Application.Campaigns.Common;
using Innovayse.Hostpanel.Application.Clients.Commands.ExportClientData;
using Innovayse.Hostpanel.Application.Clients.Queries.GetClientSummary;
using Innovayse.Hostpanel.Application.Clients.Queries.GetMyPortalSummary;
using Innovayse.Hostpanel.Application.Notifications.Channels;
using Innovayse.Hostpanel.Application.Notifications.Channels.Events;
using Innovayse.Hostpanel.Application.Reports.Extensions;
using Innovayse.Hostpanel.Architecture.Tests.Enums;

namespace Innovayse.Hostpanel.Architecture.Tests;

/// <summary>
/// The allow-list for <see cref="ModuleTableOwnershipTests"/>: the read models that genuinely span
/// module tables (rules/architecture.md, "A module owns its tables"), and the few documented writers
/// marked <see cref="CrossModuleAccess.Writer"/>. Keep it small; an ordinary feature write or query
/// never belongs here, it goes through the owning module's command, query or a port. A writer is
/// listed only on an owner decision, with its reason here and at the point of exception.
/// </summary>
internal static class CrossModuleReadModels
{
    /// <summary>Every documented exception, each with its one-line reason.</summary>
    public static readonly IReadOnlyList<CrossModuleReadModel> All =
    [
        new("Innovayse.Hostpanel.Application.Reports.Queries", "Reports are read-only projections across billing, clients, services, domains and support by definition."),
        new(typeof(GetDashboardStatsHandler).FullName!, "The admin dashboard counts rows of every module on one screen."),
        new(typeof(GetDashboardChartsHandler).FullName!, "The admin dashboard charts read income, orders, clients, invoices and tickets of one period on one screen."),
        new(typeof(GetRecentActivityHandler).FullName!, "The admin activity feed merges recent rows of several modules into one timeline."),
        new(typeof(GetServiceUsageReportHandler).FullName!, "A usage report is a read-only projection of services per product for the admin dashboard."),
        new(typeof(ExportClientDataHandler).FullName!, "A personal data export must gather every row a client owns, whichever module stores it."),
        new(typeof(GetClientSummaryHandler).FullName!, "The client overview shows totals from billing, services, domains, support and email in one read."),
        new(typeof(GetMyPortalSummaryHandler).FullName!, "The portal's bell and side menu show counts of invoices, services, domains and tickets on every page in one cheap read."),
        new(typeof(CampaignAudience).FullName!, "A campaign audience is a read-only projection of the opted-in clients and their services, the one place the count an admin sees and the recipients sending fixes are decided."),
        new(typeof(ServerRevenueExtensions).FullName!, "The revenue of the active services on each server is one read-only projection of services and clients, shared by the Server Revenue Forecasts report and the admin Servers list so both show the same figure."),
        new(typeof(NotifyChannelsHandler).FullName!, "A channel message names the record its event is about (order number, ticket subject), read once when the message is written."),
        new(typeof(MyNotificationConsentReader).FullName!, "The portal's consent switches show whether the profile holds a usable phone, read-only."),
        new(
            "Innovayse.Hostpanel.Application.Migration.Importers",
            "Bulk import of legacy data across modules; runs as one job with its own log.",
            CrossModuleAccess.Writer),
    ];
}
