using System.ComponentModel.DataAnnotations;

namespace GhoghnoosAcc.Models;

/// <summary>
/// Tenant-scoped editable SMS message templates. Keys are stable identifiers used by sending workflows.
/// </summary>
public sealed class SmsTemplate
{
    public int Id { get; set; }

    public Guid TenantId { get; set; }

    [Required, StringLength(80)]
    public string Key { get; set; } = "";

    [Required, StringLength(160)]
    public string Name { get; set; } = "";

    [Required, StringLength(4000)]
    public string Body { get; set; } = "";

    public bool IsActive { get; set; } = true;

    public bool IsSystem { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
