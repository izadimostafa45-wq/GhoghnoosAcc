using System.Text.Json;
using GhoghnoosAcc.Models;

namespace GhoghnoosAcc.Services;

/// <summary>Checks that a correction draft still targets the current posted invoice baseline.</summary>
public static class InvoiceCorrectionBaselineComparer
{
    public static bool Matches(
        InvoiceCorrection correction,
        IReadOnlyList<CorrectionSnapshotLine> currentLines,
        decimal currentSubtotal,
        decimal currentTaxTotal,
        decimal currentTotal)
    {
        if (correction.OriginalSubtotal != currentSubtotal ||
            correction.OriginalTaxTotal != currentTaxTotal ||
            correction.OriginalTotal != currentTotal)
            return false;

        try
        {
            var originalLines = JsonSerializer.Deserialize<List<CorrectionSnapshotLine>>(correction.OriginalSnapshotJson);
            return originalLines is not null && originalLines.SequenceEqual(currentLines);
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
