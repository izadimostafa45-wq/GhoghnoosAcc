using System.ComponentModel.DataAnnotations;

namespace GhoghnoosAcc.Models;

public sealed class CompanyProfileUpdateRequest
{
    [Required, StringLength(160)]
    public string Name { get; set; } = string.Empty;

    public bool IsOfficialInvoices { get; set; }

    [StringLength(30)]
    public string? EconomicCode { get; set; }

    [StringLength(20)]
    public string? NationalId { get; set; }

    [StringLength(300)]
    public string? Address { get; set; }

    [StringLength(2_800_000)]
    public string? LogoDataUrl { get; set; }
}
