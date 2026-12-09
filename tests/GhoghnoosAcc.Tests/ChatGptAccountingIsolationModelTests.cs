using GhoghnoosAcc.Data;
using GhoghnoosAcc.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GhoghnoosAcc.Tests;

/// <summary>
/// Metadata-only regression tests for tenant-aware relational constraints.
/// These tests build the EF model but never open a database connection or modify data.
/// </summary>
public sealed class ChatGptAccountingIsolationModelTests
{
    private static AppDbContext CreateMetadataOnlyContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=metadata_only;Username=unused;Password=unused")
            .Options;

        return new AppDbContext(options);
    }

    [Fact]
    public void InvoiceNumberIsUniqueWithinTenant()
    {
        using var db = CreateMetadataOnlyContext();
        var invoice = db.Model.FindEntityType(typeof(Invoice))!;

        Assert.Contains(invoice.GetIndexes(), index =>
            index.IsUnique &&
            index.Properties.Select(property => property.Name)
                .SequenceEqual(new[] { nameof(Invoice.TenantId), nameof(Invoice.Number) }));
    }

    [Fact]
    public void InvoicePartyRelationshipIncludesTenantIdOnBothSides()
    {
        using var db = CreateMetadataOnlyContext();
        var invoice = db.Model.FindEntityType(typeof(Invoice))!;
        var relationship = Assert.Single(invoice.GetForeignKeys(), foreignKey =>
            foreignKey.DependentToPrincipal?.Name == nameof(Invoice.Party));

        Assert.Equal(
            new[] { nameof(Invoice.TenantId), nameof(Invoice.PartyId) },
            relationship.Properties.Select(property => property.Name));
        Assert.Equal(
            new[] { nameof(Party.TenantId), nameof(Party.Id) },
            relationship.PrincipalKey.Properties.Select(property => property.Name));
    }

    [Fact]
    public void InvoiceLineRelationshipsCannotCrossTenantBoundaries()
    {
        using var db = CreateMetadataOnlyContext();
        var line = db.Model.FindEntityType(typeof(InvoiceLine))!;

        var invoiceRelationship = Assert.Single(line.GetForeignKeys(), foreignKey =>
            foreignKey.DependentToPrincipal?.Name == nameof(InvoiceLine.Invoice));
        Assert.Equal(
            new[] { nameof(InvoiceLine.TenantId), nameof(InvoiceLine.InvoiceId) },
            invoiceRelationship.Properties.Select(property => property.Name));
        Assert.Equal(
            new[] { nameof(Invoice.TenantId), nameof(Invoice.Id) },
            invoiceRelationship.PrincipalKey.Properties.Select(property => property.Name));

        var stockRelationship = Assert.Single(line.GetForeignKeys(), foreignKey =>
            foreignKey.DependentToPrincipal?.Name == nameof(InvoiceLine.StockItem));
        Assert.Equal(
            new[] { nameof(InvoiceLine.TenantId), nameof(InvoiceLine.StockItemId) },
            stockRelationship.Properties.Select(property => property.Name));
        Assert.Equal(
            new[] { nameof(StockItem.TenantId), nameof(StockItem.Id) },
            stockRelationship.PrincipalKey.Properties.Select(property => property.Name));
    }
}
