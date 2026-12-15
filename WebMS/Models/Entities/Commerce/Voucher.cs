using System.ComponentModel.DataAnnotations;
using WebMS.Models.Enums;

namespace WebMS.Models.Entities.Commerce;

#nullable disable warnings

public class VoucherCatalogEntry
{
    [Key]
    public Guid Id { get; set; }

    [MaxLength(20)]
    public string Code { get; set; }

    [MaxLength(255)]
    public string Name { get; set; }

    [MaxLength(1000)]
    public string Description { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal MinSpend { get; set; }
    public decimal MaxDiscount { get; set; }
    public int PointsCost { get; set; }
    public int Stock { get; set; }
    public int RedeemedCount { get; set; }
    public bool IsActive { get; set; }
}

public class RedeemedVoucherRecord
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid VoucherId { get; set; }
    public string Title { get; set; }
    public string DiscountLabel { get; set; }
    public string VoucherCode { get; set; }
    public decimal MinSpend { get; set; }
    public decimal MaxDiscount { get; set; }
    public DateTime RedeemedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public VoucherRecordStatus Status { get; set; } = VoucherRecordStatus.Available;
}