using System.ComponentModel.DataAnnotations;

namespace GhoghnoosAcc.Models;

public class Party : ITenantOwned
{
    public int Id { get; set; }

    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;

    [Required, StringLength(200)] public string Name { get; set; } = "";
    [StringLength(30)] public string? Phone { get; set; }
    [StringLength(300)] public string? Address { get; set; }

    // Shared profile fields for customers, suppliers, and other counterparties.
    [StringLength(100)] public string? PartyGroup { get; set; }
    [StringLength(20)] public string? NationalId { get; set; }
    [StringLength(30)] public string? EconomicCode { get; set; }
    [StringLength(30)] public string? RegistrationNumber { get; set; }
    public bool WantsOfficialInvoice { get; set; }
    [StringLength(100)] public string? ManagerFirstName { get; set; }
    [StringLength(100)] public string? ManagerLastName { get; set; }
    [StringLength(30)] public string? ManagerMobile { get; set; }
    [StringLength(256)] public string? ManagerEmail { get; set; }
    [StringLength(20)] public string? PostalCode { get; set; }
    [StringLength(30)] public string? Fax { get; set; }
    [StringLength(200)] public string? Website { get; set; }
    [StringLength(256)] public string? Email { get; set; }
    [StringLength(2000)] public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}