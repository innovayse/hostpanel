using System.Reflection;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Innovayse.Hostpanel.Architecture.Tests;

/// <summary>
/// Every migration is one EF Core will run. A migration class without its <see cref="MigrationAttribute"/> (the attribute
/// a migration's <c>.Designer.cs</c> carries) is skipped without a word, so its tables never exist; one bound to another
/// context, or two sharing an id, break the order the database is built in.
/// </summary>
public sealed class MigrationDeclarationTests
{
    /// <summary>Every concrete migration class in the infrastructure assembly.</summary>
    private static readonly IReadOnlyList<Type> Migrations = Layers.TypesOf(Layers.Infrastructure)
        .Where(type => type is { IsClass: true, IsAbstract: false } && type.IsSubclassOf(typeof(Migration)))
        .ToList();

    /// <summary>The scan finds the migrations; a rule over none would pass for the wrong reason.</summary>
    [Fact]
    public void Scan_FindsTheMigrations()
    {
        Migrations.Should().NotBeEmpty();
    }

    /// <summary>Each migration declares its id and the application's context, so EF Core runs it.</summary>
    [Fact]
    public void EveryMigration_DeclaresItsIdAndContext()
    {
        var offenders = Migrations
            .Where(type => type.GetCustomAttribute<MigrationAttribute>() is null
                || type.GetCustomAttribute<DbContextAttribute>()?.ContextType != typeof(AppDbContext))
            .Select(type => type.Name)
            .Order(StringComparer.Ordinal)
            .ToList();

        offenders.Should().BeEmpty("a migration without its designer attributes is silently skipped by EF Core");
    }

    /// <summary>Each id is a 14 digit timestamp, an underscore and the class name, and no two migrations share one.</summary>
    [Fact]
    public void EveryMigrationId_IsATimestampAndTheClassName_AndUnique()
    {
        var ids = Migrations
            .Select(type => (type.Name, Id: type.GetCustomAttribute<MigrationAttribute>()?.Id ?? string.Empty))
            .ToList();

        ids.Where(m => m.Id.Length < 16
                || !m.Id[..14].All(char.IsAsciiDigit)
                || m.Id[14] != '_'
                || !string.Equals(m.Id[15..], m.Name, StringComparison.Ordinal))
            .Select(m => m.Name)
            .Should().BeEmpty();
        ids.Select(m => m.Id).Should().OnlyHaveUniqueItems();
    }
}
