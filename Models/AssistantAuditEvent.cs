using System.ComponentModel.DataAnnotations;

namespace GhoghnoosAcc.Models;

/// <summary>
/// Append-only operational audit metadata for assistant actions. Do not store prompts,
/// voice transcripts, invoice line details, credentials, or confirmation tokens here.
/// </summary>
public sealed class AssistantAuditEvent
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    [Required, StringLength(450)] public string UserId { get; set; } = string.Empty;
    [Required, StringLength(60)] public string Operation { get; set; } = string.Empty;
    [Required, StringLength(40)] public string ObjectType { get; set; } = string.Empty;
    public int? ObjectId { get; set; }
    [StringLength(100)] public string? IdempotencyKey { get; set; }
    [Required, StringLength(20)] public string Outcome { get; set; } = "Succeeded";
    [StringLength(100)] public string? CorrelationId { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}
