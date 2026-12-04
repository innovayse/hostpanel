using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Innovayse.Hostpanel.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Innovayse.Hostpanel.Integration.Tests.Persistence;

/// <summary>
/// <c>AddTrialLifecycle</c>: the <c>TrialReminders</c> table, its index and the <c>TrialPaymentDueAt</c> column appear on up
/// and go on down, a trial stored before the migration keeps its values, and a trial of a service already terminated is
/// marked terminated.
/// </summary>
public sealed class AddTrialLifecycleMigrationTests
{
    /// <summary>The migration before the one under test.</summary>
    private const string PreviousMigration = "20261202090000_AddOidcSessions";

    /// <summary>The migration under test.</summary>
    private const string TargetMigration = "20261202150743_AddTrialLifecycle";

    /// <summary>Up creates the table, the index and the column.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Up_CreatesTheTableTheIndexAndTheColumnAsync()
    {
        var databaseName = $"it_{Guid.NewGuid():N}";
        var connectionString = await SharedPostgresServer.CreateDatabaseAsync(databaseName);
        try
        {
            await MigrateAsync(connectionString, TargetMigration);

            (await ScalarAsync(connectionString, """SELECT count(*) FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'TrialReminders'""")).Should().Be(4);
            (await ScalarAsync(connectionString, """SELECT count(*) FROM pg_indexes WHERE tablename = 'TrialReminders' AND indexname = 'IX_TrialReminders_ServiceId_DaysBefore'""")).Should().Be(1);
            (await ScalarAsync(connectionString, """SELECT count(*) FROM information_schema.columns WHERE table_name = 'ClientServices' AND column_name = 'TrialPaymentDueAt'""")).Should().Be(1);
        }
        finally
        {
            await SharedPostgresServer.DropDatabaseAsync(databaseName);
        }
    }

    /// <summary>Down removes the table and the column.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Down_RemovesTheTableAndTheColumnAsync()
    {
        var databaseName = $"it_{Guid.NewGuid():N}";
        var connectionString = await SharedPostgresServer.CreateDatabaseAsync(databaseName);
        try
        {
            await MigrateAsync(connectionString, TargetMigration);
            await MigrateAsync(connectionString, PreviousMigration);

            (await ScalarAsync(connectionString, """SELECT count(*) FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'TrialReminders'""")).Should().Be(0);
            (await ScalarAsync(connectionString, """SELECT count(*) FROM information_schema.columns WHERE table_name = 'ClientServices' AND column_name = 'TrialPaymentDueAt'""")).Should().Be(0);
        }
        finally
        {
            await SharedPostgresServer.DropDatabaseAsync(databaseName);
        }
    }

    /// <summary>A trial stored before the migration keeps its values, with no payment due date.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Up_OnAnExistingTrial_KeepsItsValuesAsync()
    {
        var databaseName = $"it_{Guid.NewGuid():N}";
        var connectionString = await SharedPostgresServer.CreateDatabaseAsync(databaseName);
        try
        {
            await MigrateAsync(connectionString, PreviousMigration);
            var serviceId = await SeedTrialAsync(connectionString);
            await MigrateAsync(connectionString, TargetMigration);

            // Read by SQL, not through the current model: later migrations add columns the schema at this point lacks.
            var row = await RowAsync(
                connectionString,
                $"""SELECT "TrialStatus", "TrialEndsAt", "TrialAutoConvert", "TrialGracePeriodDays", "TrialPaymentDueAt" FROM "ClientServices" WHERE "Id" = {serviceId}""");

            row[0].Should().Be(nameof(TrialStatus.Active));
            ((DateTime)row[1]!).Should().Be(TestMoments.Seeded.AddDays(14).UtcDateTime);
            row[2].Should().Be(true);
            row[3].Should().Be(5);
            row[4].Should().BeNull();
        }
        finally
        {
            await SharedPostgresServer.DropDatabaseAsync(databaseName);
        }
    }

    /// <summary>
    /// A trial whose service was terminated before the trial state was tracked (service Terminated, trial still Active) is
    /// marked Terminated, so the daily job no longer picks it up; a running trial of a live service is left Active. Down
    /// puts the terminated one back to Active, the only state the earlier schema knows.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Up_OnATerminatedServiceWithAnActiveTrial_MarksTheTrialTerminatedAsync()
    {
        var databaseName = $"it_{Guid.NewGuid():N}";
        var connectionString = await SharedPostgresServer.CreateDatabaseAsync(databaseName);
        try
        {
            await MigrateAsync(connectionString, PreviousMigration);
            var terminatedId = await SeedTrialAsync(connectionString, serviceStatus: "Terminated");
            var liveId = await SeedTrialAsync(connectionString);
            await MigrateAsync(connectionString, TargetMigration);

            (await TrialStatusAsync(connectionString, terminatedId)).Should().Be(nameof(TrialStatus.Terminated));
            (await TrialStatusAsync(connectionString, liveId)).Should().Be(nameof(TrialStatus.Active));

            await MigrateAsync(connectionString, PreviousMigration);
            (await ScalarAsync(connectionString, $"""SELECT count(*) FROM "ClientServices" WHERE "Id" = {terminatedId} AND "TrialStatus" = 'Active'"""))
                .Should().Be(1, "the earlier schema stores only the Active trial state");
        }
        finally
        {
            await SharedPostgresServer.DropDatabaseAsync(databaseName);
        }
    }

    /// <summary>The awaiting-payment status is stored as its name.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task AwaitingPayment_IsStoredAsItsNameAsync()
    {
        var databaseName = $"it_{Guid.NewGuid():N}";
        var connectionString = await SharedPostgresServer.CreateDatabaseAsync(databaseName);
        try
        {
            await MigrateAsync(connectionString, PreviousMigration);
            var serviceId = await SeedTrialAsync(connectionString);
            await MigrateAsync(connectionString, TargetMigration);
            await using (var connection = new NpgsqlConnection(connectionString))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = """UPDATE "ClientServices" SET "TrialStatus" = 'AwaitingPayment' WHERE "Id" = @id""";
                command.Parameters.AddWithValue("id", serviceId);
                await command.ExecuteNonQueryAsync();
            }

            (await TrialStatusAsync(connectionString, serviceId)).Should().Be(nameof(TrialStatus.AwaitingPayment));
        }
        finally
        {
            await SharedPostgresServer.DropDatabaseAsync(databaseName);
        }
    }

    /// <summary>Opens a context over the database.</summary>
    /// <param name="connectionString">The connection string.</param>
    /// <returns>A new context.</returns>
    private static AppDbContext NewContext(string connectionString) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options, new ModelOnlyEncryptionService());

    /// <summary>Migrates the database up or down to a migration.</summary>
    /// <param name="connectionString">The connection string.</param>
    /// <param name="target">The migration to reach.</param>
    /// <returns>A task that completes when the database is there.</returns>
    private static async Task MigrateAsync(string connectionString, string target)
    {
        await using var context = NewContext(connectionString);
        await context.GetService<IMigrator>().MigrateAsync(target);
    }

    /// <summary>Runs a count query.</summary>
    /// <param name="connectionString">The connection string.</param>
    /// <param name="sql">The query.</param>
    /// <returns>The count.</returns>
    private static async Task<long> ScalarAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (long)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>Reads the stored trial status of a service, as text.</summary>
    /// <param name="connectionString">The connection string.</param>
    /// <param name="serviceId">The service.</param>
    /// <returns>The stored status.</returns>
    private static async Task<object?> TrialStatusAsync(string connectionString, int serviceId) =>
        (await RowAsync(connectionString, $"""SELECT "TrialStatus" FROM "ClientServices" WHERE "Id" = {serviceId}"""))[0];

    /// <summary>Reads the one row a query answers, with database nulls as <see langword="null"/>.</summary>
    /// <param name="connectionString">The connection string.</param>
    /// <param name="sql">The query.</param>
    /// <returns>The row's values, in column order.</returns>
    private static async Task<object?[]> RowAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync();
        (await reader.ReadAsync()).Should().BeTrue("the row was seeded");
        var values = new object?[reader.FieldCount];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = await reader.IsDBNullAsync(i) ? null : reader.GetValue(i);
        }

        return values;
    }

    /// <summary>Inserts an active trial row with foreign keys not enforced.</summary>
    /// <param name="connectionString">The connection string.</param>
    /// <param name="serviceStatus">The status of the service, as stored.</param>
    /// <returns>The new service's id.</returns>
    private static async Task<int> SeedTrialAsync(string connectionString, string serviceStatus = "Active")
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SET session_replication_role = replica;
            INSERT INTO "ClientServices" ("ClientId", "ProductId", "BillingCycle", "Status", "FirstPaymentAmount", "RecurringAmount",
                "CreatedAt", "AutoRenew", "AutoTerminateEndOfCycle", "HostingResourceRevision", "OverrideAutoSuspend", "Quantity", "SshKeyRevision",
                "TrialStatus", "TrialEndsAt", "TrialAutoConvert", "TrialGracePeriodDays")
            VALUES (1, 1, 'Monthly', @status, 0, 1, @now, true, false, 0, false, 1, 0, 'Active', @ends, true, 5) RETURNING "Id"
            """;
        command.Parameters.AddWithValue("status", serviceStatus);
        command.Parameters.AddWithValue("now", TestMoments.Seeded);
        command.Parameters.AddWithValue("ends", TestMoments.Seeded.AddDays(14));
        return (int)(await command.ExecuteScalarAsync())!;
    }
}
