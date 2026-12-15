using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GhoghnoosAcc.Models;

/// <summary>Immutable audit record for a proposed correction to a finalized invoice.</summary>
/// <remarks>The original invoice, invoice lines, journal and stock movements are never rewritten.</remarks>
public sealed class InvoiceCorrection : ITenantOwned
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public int InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;
    [Required, StringLength(50)] public string Number { get; set; } = string.Empty;
    [Required, StringLength(400)] public string Reason { get; set; } = string.Empty;
    public DateTime CorrectionDate { get; set; } = DateTime.UtcNow.Date;
    [Required, StringLength(20)] public string Status { get; set; } = InvoiceCorrectionStatuses.Draft;
    [Column(TypeName = "numeric(18,2)")] public decimal OriginalSubtotal { get; set; }
    [Column(TypeName = "numeric(18,2)")] public decimal OriginalTaxTotal { get; set; }
    [Column(TypeName = "numeric(18,2)")] public decimal OriginalTotal { get; set; }
    [Column(TypeName = "numeric(18,2)")] public decimal CorrectedSubtotal { get; set; }
    [Column(TypeName = "numeric(18,2)")] public decimal CorrectedTaxTotal { get; set; }
    [Column(TypeName = "numeric(18,2)")] public decimal CorrectedTotal { get; set; }
    [Required] public string OriginalSnapshotJson { get; set; } = "{}";
    [Required] public string ProposedSnapshotJson { get; set; } = "{}";
    public int? JournalEntryId { get; set; }
    public JournalEntry? JournalEntry { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    [StringLength(256)] public string? CreatedByUserId { get; set; }
    public DateTime? PostedAtUtc { get; set; }
}

public static class InvoiceCorrectionStatuses
{
    public const string Draft = "Draft";
    public const string Posted = "Posted";
    public const string Cancelled = "Cancelled";
}
