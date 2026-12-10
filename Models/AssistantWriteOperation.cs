using System.ComponentModel.DataAnnotations;

namespace GhoghnoosAcc.Models;

/// <summary>
/// Durable idempotency record for assistant-originated write requests.
/// A record and its resulting invoice must be committed in the same database transaction.
/// </summary>
public sealed class AssistantWriteOperation
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;

    [Required, StringLength(450)]
    public string UserId { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string IdempotencyKey { get; set; } = string.Empty;

    [Required, StringLength(64)]
    public string PayloadSha256 { get; set; } = string.Empty;

    [StringLength(40)]
    public string OperationType { get; set; } = "InvoiceDraft";

    public int? InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }

    [Required, StringLength(20)]
    public string Status { get; set; } = "Started";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    // Set only when this user retrieves the persisted draft for explicit read-back.
    public DateTime? ReadBackAtUtc { get; set; }

    // Only a one-way hash is persisted; the raw confirmation token is returned once.
    [StringLength(64)]
    public string? ConfirmationTokenSha256 { get; set; }

    public DateTime? ConfirmationExpiresAtUtc { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }

    [StringLength(100)]
    public string? ConfirmationIdempotencyKey { get; set; }
}

public sealed record AssistantDraftConfirmationRequest(string? ConfirmationToken);
