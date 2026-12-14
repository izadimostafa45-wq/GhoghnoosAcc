using System.Text.Json;
using GhoghnoosAcc.Models;
using GhoghnoosAcc.Services;
using Xunit;

namespace GhoghnoosAcc.Tests;

public sealed class InvoiceCorrectionBaselineComparerTests
{
    private static CorrectionSnapshotLine[] Lines(decimal quantity = 2m) =>
    [
        new(1, 7, "نمونه کالا", quantity, 50m, 0m, 10m, quantity * 50m,
            decimal.Round(quantity * 50m * 0.10m, 2), quantity * 55m)
    ];

    private static InvoiceCorrection Correction(CorrectionSnapshotLine[] lines) => new()
    {
        OriginalSubtotal = 100m,
        OriginalTaxTotal = 10m,
        OriginalTotal = 110m,
        OriginalSnapshotJson = JsonSerializer.Serialize(lines)
    };

    [Fact]
    public void Matches_ReturnsTrue_WhenAmountsAndSnapshotMatch()
    {
        var lines = Lines();

        Assert.True(InvoiceCorrectionBaselineComparer.Matches(Correction(lines), lines, 100m, 10m, 110m));
    }

    [Fact]
    public void Matches_ReturnsFalse_WhenFinancialBaselineChanged()
    {
        var lines = Lines();

        Assert.False(InvoiceCorrectionBaselineComparer.Matches(Correction(lines), lines, 120m, 12m, 132m));
    }

    [Fact]
    public void Matches_ReturnsFalse_WhenLineSnapshotChanged()
    {
        var original = Lines();
        var current = Lines(3m);

        Assert.False(InvoiceCorrectionBaselineComparer.Matches(Correction(original), current, 100m, 10m, 110m));
    }

    [Fact]
    public void Matches_ReturnsFalse_WhenOriginalSnapshotIsInvalid()
    {
        var correction = Correction(Lines());
        correction.OriginalSnapshotJson = "{ invalid json";
        
        Assert.False(InvoiceCorrectionBaselineComparer.Matches(correction, Lines(), 100m, 10m, 110m));
    }
}
