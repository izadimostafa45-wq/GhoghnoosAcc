using System.ComponentModel.DataAnnotations;

namespace GhoghnoosAcc.Models;

/// <summary>
/// Server-side mapping for a short, anonymous, read-only invoice link.
/// The code is unguessable and expires no later than 30 days after creation.
/// </summary>
public sealed class PublicInvoiceLink
{
    public int Id { get; set; }

    [Required, StringLength(12)]
    public string Code { get; set; } = "";

    public Guid TenantId { get; set; }
    public int InvoiceId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}
