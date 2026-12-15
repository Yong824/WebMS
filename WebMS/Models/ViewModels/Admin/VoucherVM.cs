using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace WebMS.Models.ViewModels.Admin;

#nullable disable warnings

public class VoucherVM
{
    public Guid Id { get; set; }
    public string DisplayId => $"{Id.ToString("N")[..3]}...{Id.ToString("N")[^3..]}";
    public string Code { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal MinSpend { get; set; }
    public decimal MaxDiscount { get; set; }
    public int PointsCost { get; set; }
    public int Stock { get; set; }
    public int RedeemedCount { get; set; }
    public bool IsActive { get; set; }
}

public class VoucherFormVM
{
    public Guid Id { get; set; }

    public bool IsEdit => Id != Guid.Empty;

    [StringLength(20)]
    public string? Code { get; set; }

    [Required(ErrorMessage = "Voucher name is required.")]
    [StringLength(255)]
    public string Name { get; set; }

    [StringLength(1000)]
    public string? Description { get; set; }

    [DisplayName("Discount (%)")]
    [Range(0.01, 100, ErrorMessage = "{0} must be between {1} and {2}.")]
    public decimal DiscountPercent { get; set; } = 10;

    [DisplayName("Min Spend (RM)")]
    [Range(0, 10000, ErrorMessage = "{0} must be at least {1}.")]
    public decimal MinSpend { get; set; } = 20;

    [DisplayName("Max Discount (RM)")]
    [Range(0, 10000, ErrorMessage = "{0} must be at least {1}.")]
    public decimal MaxDiscount { get; set; } = 10;

    [DisplayName("Points Cost")]
    [Range(1, 100000, ErrorMessage = "{0} must be at least {1}.")]
    public int PointsCost { get; set; } = 100;

    [Range(0, 100000, ErrorMessage = "{0} cannot be negative.")]
    public int Stock { get; set; } = 50;

    public bool IsActive { get; set; } = true;

    public TableParameterVM? TbParameter { get; set; }
}

public class VoucherDeleteVM
{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public string? Code { get; set; }

    public TableParameterVM? TbParameter { get; set; }
}