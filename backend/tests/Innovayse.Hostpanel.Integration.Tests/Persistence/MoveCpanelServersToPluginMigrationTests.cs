using Innovayse.Hostpanel.Infrastructure.Persistence;
using Innovayse.Hostpanel.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Innovayse.Hostpanel.Integration.Tests.Persistence;

/// <summary>
/// <c>MoveCpanelServersToPlugin</c> on a database whose servers were served by the host's own cPanel provider: the servers are
/// named for the module the plugin declares, the plugin is switched on, and the stored credentials are untouched.
/// </summary>
public sealed class MoveCpanelServersToPluginMigrationTests
{
    /// <summary>The migration before the one under test.</summary>
    private const string PreviousMigration = "20261202121000_AddGatewayChargeQuotes";

    /// <summary>The migration under test.</summary>
    private const string TargetMigration = "20261202130000_MoveCpanelServersToPlugin";

    /// <summary>The key of the plugin's switch.</summary>
    private const string SwitchKey = "integration:cpanel:is_enabled";

    /// <summary>A legacy panel server takes the plugin's module id, the plugin is switched on, and other servers and credentials stay.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Up_OnLegacyPanelServers_NamesThePluginModuleAndSwitchesItOnAsync()
    {
        var databaseName = $"it_{Guid.NewGuid():N}";
        var connectionString = await SharedPostgresServer.CreateDatabaseAsync(databaseName);
        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
            await MigrateToAsync(options, PreviousMigration);

            var legacy = await SeedServerAsync(connectionString, "CPanel", "hash-legacy");
            var current = await SeedServerAsync(connectionString, "cpanel", "hash-current");
            var other = await SeedServerAsync(connectionString, "Cwp7", "hash-other");

            await MigrateToAsync(options, TargetMigration);

            (await ModuleOfAsync(connectionString, legacy)).Should().Be("cpanel", "the built in module is the panel the plugin serves");
            (await ModuleOfAsync(connectionString, current)).Should().Be("cpanel");
            (await ModuleOfAsync(connectionString, other)).Should().Be("Cwp7", "a server of another module is not touched");
            (await HashOfAsync(connectionString, legacy)).Should().Be("hash-legacy", "the plugin reads the stored credentials where they already are");
            (await SwitchOfAsync(connectionString)).Should().Be("true");
        }
        finally
        {
            await SharedPostgresServer.DropDatabaseAsync(databaseName);
        }
    }

    /// <summary>An operator's own choice for the switch is kept, and a run on the migrated data changes nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Up_OnExistingSwitchAndRerun_KeepsTheStoredValueAsync()
    {
        var databaseName = $"it_{Guid.NewGuid():N}";
        var connectionString = await SharedPostgresServer.CreateDatabaseAsync(databaseName);
        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
            await MigrateToAsync(options, PreviousMigration);

            await SeedServerAsync(connectionString, "CPanel", "hash-legacy");
            await ExecuteAsync(connectionString, $"""INSERT INTO "Settings" ("Key", "Value") VALUES ('{SwitchKey}', 'false')""");

            await MigrateToAsync(options, TargetMigration);
            await MigrateToAsync(options, PreviousMigration);
            await MigrateToAsync(options, TargetMigration);

            (await SwitchOfAsync(connectionString)).Should().Be("false", "the operator switched the plugin off, the migration does not overrule it");
            (await CountAsync(connectionString, "Servers")).Should().Be(1);
        }
        finally
        {
            await SharedPostgresServer.DropDatabaseAsync(databaseName);
        }
    }

    /// <summary>A deployment with no legacy panel server gets no switch row.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Up_WithoutPanelServers_LeavesThePluginSwitchAbsentAsync()
    {
        var databaseName = $"it_{Guid.NewGuid():N}";
        var connectionString = await SharedPostgresServer.CreateDatabaseAsync(databaseName);
        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
            await MigrateToAsync(options, PreviousMigration);

            await SeedServerAsync(connectionString, "Linux", "hash-other");

            await MigrateToAsync(options, TargetMigration);

            (await SwitchOfAsync(connectionString)).Should().BeNull("nothing on this deployment is served by the plugin");
        }
        finally
        {
            await SharedPostgresServer.DropDatabaseAsync(databaseName);
        }
    }

    /// <summary>
    /// The old built-in integration's settings: port and username move to the plugin's keys, host is removed, and the API
    /// token stays as stored under the key the plugin already reads.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Up_OnLegacyIntegrationSettings_MapsThemToThePluginKeysAsync()
    {
        var databaseName = $"it_{Guid.NewGuid():N}";
        var connectionString = await SharedPostgresServer.CreateDatabaseAsync(databaseName);
        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
            await MigrateToAsync(options, PreviousMigration);

            await InsertSettingAsync(connectionString, "integration:cpanel:host", "whm.example.test");
            await InsertSettingAsync(connectionString, "integration:cpanel:port", " 2087 ");
            await InsertSettingAsync(connectionString, "integration:cpanel:username", "reseller");
            await InsertSettingAsync(connectionString, "integration:cpanel:api_token", "enc:v1:protected-token");

            await MigrateToAsync(options, TargetMigration);

            (await SettingAsync(connectionString, "integration:cpanel:whm_port")).Should().Be("2087");
            (await SettingAsync(connectionString, "integration:cpanel:api_username")).Should().Be("reseller");
            (await SettingAsync(connectionString, "integration:cpanel:api_token")).Should().Be(
                "enc:v1:protected-token", "the protected token is already under the plugin's key and is kept as stored");
            (await SettingAsync(connectionString, "integration:cpanel:host")).Should().BeNull("the plugin has no such setting");
            (await SettingAsync(connectionString, "integration:cpanel:port")).Should().BeNull();
            (await SettingAsync(connectionString, "integration:cpanel:username")).Should().BeNull();
        }
        finally
        {
            await SharedPostgresServer.DropDatabaseAsync(databaseName);
        }
    }

    /// <summary>A value the operator already saved for the plugin wins, and a port the plugin would refuse is not carried over.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Up_OnLegacySettingsWithPluginValues_KeepsThePluginValuesAsync()
    {
        var databaseName = $"it_{Guid.NewGuid():N}";
        var connectionString = await SharedPostgresServer.CreateDatabaseAsync(databaseName);
        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
            await MigrateToAsync(options, PreviousMigration);

            await InsertSettingAsync(connectionString, "integration:cpanel:port", "70000");
            await InsertSettingAsync(connectionString, "integration:cpanel:username", "old-user");
            await InsertSettingAsync(connectionString, "integration:cpanel:api_username", "plugin-user");

            await MigrateToAsync(options, TargetMigration);

            (await SettingAsync(connectionString, "integration:cpanel:whm_port")).Should().BeNull("70000 is not a port the plugin accepts");
            (await SettingAsync(connectionString, "integration:cpanel:api_username")).Should().Be("plugin-user");
            (await SettingAsync(connectionString, "integration:cpanel:port")).Should().BeNull();
            (await SettingAsync(connectionString, "integration:cpanel:username")).Should().BeNull();
        }
        finally
        {
            await SharedPostgresServer.DropDatabaseAsync(databaseName);
        }
    }

    /// <summary>Inserts one settings row.</summary>
    /// <param name="connectionString">The connection string of the database.</param>
    /// <param name="key">The setting key.</param>
    /// <param name="value">The stored value.</param>
    /// <returns>A task that completes when the row is stored.</returns>
    private static async Task InsertSettingAsync(string connectionString, string key, string value) =>
        await ScalarAsync(
            connectionString,
            """INSERT INTO "Settings" ("Key", "Value") VALUES (@key, @value)""",
            ("key", key),
            ("value", value));

    /// <summary>Reads one setting.</summary>
    /// <param name="connectionString">The connection string of the database.</param>
    /// <param name="key">The setting key.</param>
    /// <returns>The stored value, or <see langword="null"/> when the row is absent.</returns>
    private static async Task<string?> SettingAsync(string connectionString, string key) =>
        (string?)await ScalarAsync(connectionString, """SELECT "Value" FROM "Settings" WHERE "Key" = @key""", ("key", key));

    /// <summary>Migrates the database to the given migration, up or down.</summary>
    /// <param name="options">The context options naming the database.</param>
    /// <param name="migration">The migration to end on.</param>
    /// <returns>A task that completes when the database is at that migration.</returns>
    private static async Task MigrateToAsync(DbContextOptions<AppDbContext> options, string migration)
    {
        await using var context = new AppDbContext(options, new ModelOnlyEncryptionService());
        await context.GetService<IMigrator>().MigrateAsync(migration);
    }

    /// <summary>Inserts a server, naming only columns the schema before the migration has.</summary>
    /// <param name="connectionString">The connection string of the database.</param>
    /// <param name="module">The stored module text.</param>
    /// <param name="accessHash">The stored API key.</param>
    /// <returns>The new server's id.</returns>
    private static async Task<int> SeedServerAsync(string connectionString, string module, string accessHash)
    {
        return (int)(await ScalarAsync(
            connectionString,
            """
            INSERT INTO "Servers" ("Name", "Hostname", "Module", "Username", "AccessHash", "UseSSL", "IsDefault", "IsDisabled",
                "AcceptsSelfSignedCertificate", "MonthlyCost", "CreatedAt")
            VALUES (@name, 'panel.example.test', @module, 'root', @hash, true, false, false, false, 0, @now) RETURNING "Id"
            """,
            ("name", $"server-{Guid.NewGuid():N}"),
            ("module", module),
            ("hash", accessHash),
            ("now", TestMoments.Seeded)))!;
    }

    /// <summary>Reads a server's stored module.</summary>
    /// <param name="connectionString">The connection string of the database.</param>
    /// <param name="id">The server's id.</param>
    /// <returns>The module text.</returns>
    private static async Task<string?> ModuleOfAsync(string connectionString, int id) =>
        (string?)await ScalarAsync(connectionString, """SELECT "Module" FROM "Servers" WHERE "Id" = @id""", ("id", id));

    /// <summary>Reads a server's stored API key.</summary>
    /// <param name="connectionString">The connection string of the database.</param>
    /// <param name="id">The server's id.</param>
    /// <returns>The stored API key.</returns>
    private static async Task<string?> HashOfAsync(string connectionString, int id) =>
        (string?)await ScalarAsync(connectionString, """SELECT "AccessHash" FROM "Servers" WHERE "Id" = @id""", ("id", id));

    /// <summary>Reads the plugin's switch.</summary>
    /// <param name="connectionString">The connection string of the database.</param>
    /// <returns>The stored value, or <see langword="null"/> when the row is absent.</returns>
    private static async Task<string?> SwitchOfAsync(string connectionString) =>
        (string?)await ScalarAsync(connectionString, """SELECT "Value" FROM "Settings" WHERE "Key" = @key""", ("key", SwitchKey));

    /// <summary>Counts the rows of a table.</summary>
    /// <param name="connectionString">The connection string of the database.</param>
    /// <param name="table">The table name, a constant of this test.</param>
    /// <returns>The number of rows.</returns>
    private static async Task<long> CountAsync(string connectionString, string table) =>
        (long)(await ScalarAsync(connectionString, $"""SELECT count(*) FROM "{table}" """))!;

    /// <summary>Runs one statement that returns nothing.</summary>
    /// <param name="connectionString">The connection string of the database.</param>
    /// <param name="sql">The statement.</param>
    /// <returns>A task that completes when the statement has run.</returns>
    private static async Task ExecuteAsync(string connectionString, string sql) => await ScalarAsync(connectionString, sql);

    /// <summary>Runs one statement and returns its first value.</summary>
    /// <param name="connectionString">The connection string of the database.</param>
    /// <param name="sql">The statement.</param>
    /// <param name="parameters">The statement's parameters.</param>
    /// <returns>The first value, or <see langword="null"/> when there is none.</returns>
    private static async Task<object?> ScalarAsync(string connectionString, string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        var result = await command.ExecuteScalarAsync();
        return result is DBNull ? null : result;
    }
}
