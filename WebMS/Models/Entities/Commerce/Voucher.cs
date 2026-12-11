using System.Collections.Concurrent;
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

// TODO: Maybe delete this block, hardcoded data
public static class VoucherStore
{
    public static List<VoucherCatalogEntry> Catalog { get; } =
    [
        new VoucherCatalogEntry
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111101"),
            Code = "VCH10",
            Name = "10% Off Weekend",
            Description = "Get 10% off your next booking",
            DiscountPercent = 10.00m,
            MinSpend = 20.00m,
            MaxDiscount = 5.00m,
            PointsCost = 100,
            Stock = 43,
            RedeemedCount = 2,
            IsActive = true
        },
        new VoucherCatalogEntry
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111102"),
            Code = "VCH20",
            Name = "20% Off Premium",
            Description = "Get 20% off premium tickets",
            DiscountPercent = 20.00m,
            MinSpend = 50.00m,
            MaxDiscount = 10.00m,
            PointsCost = 200,
            Stock = 27,
            RedeemedCount = 1,
            IsActive = true
        },
        new VoucherCatalogEntry
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111103"),
            Code = "VCH50",
            Name = "50% Off VIP",
            Description = "VIP exclusive 50% discount",
            DiscountPercent = 50.00m,
            MinSpend = 100.00m,
            MaxDiscount = 25.00m,
            PointsCost = 500,
            Stock = 5,
            RedeemedCount = 4,
            IsActive = true
        }
    ];

    public static ConcurrentDictionary<Guid, List<RedeemedVoucherRecord>> UserVouchers { get; } = new();

    public static List<RedeemedVoucherRecord> GetUserVoucherList(Guid userId)
    {
        return UserVouchers.GetOrAdd(userId, _ =>
        [
            new RedeemedVoucherRecord
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                VoucherId = Guid.Parse("11111111-1111-1111-1111-111111111102"),
                Title = "20% Off Premium",
                DiscountLabel = "20.00%",
                VoucherCode = "KG8NXWGQ",
                MinSpend = 50.00m,
                MaxDiscount = 10.00m,
                RedeemedAt = new DateTime(2025, 12, 22, 0, 0, 0, DateTimeKind.Utc),
                ExpiresAt = new DateTime(2026, 1, 21, 0, 0, 0, DateTimeKind.Utc),
                Status = VoucherRecordStatus.Available
            },
            new RedeemedVoucherRecord
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                VoucherId = Guid.Parse("11111111-1111-1111-1111-111111111103"),
                Title = "50% Off VIP",
                DiscountLabel = "50.00%",
                VoucherCode = "125T0K9Y",
                MinSpend = 100.00m,
                MaxDiscount = 25.00m,
                RedeemedAt = new DateTime(2025, 12, 22, 0, 0, 0, DateTimeKind.Utc),
                ExpiresAt = new DateTime(2026, 1, 21, 0, 0, 0, DateTimeKind.Utc),
                Status = VoucherRecordStatus.Available
            },
            new RedeemedVoucherRecord
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                VoucherId = Guid.Parse("11111111-1111-1111-1111-111111111101"),
                Title = "10% Off Weekend",
                DiscountLabel = "10.00%",
                VoucherCode = "KVBNOGWC",
                MinSpend = 20.00m,
                MaxDiscount = 5.00m,
                RedeemedAt = new DateTime(2025, 12, 17, 0, 0, 0, DateTimeKind.Utc),
                ExpiresAt = new DateTime(2026, 1, 16, 0, 0, 0, DateTimeKind.Utc),
                Status = VoucherRecordStatus.Available
            }
        ]);
    }
}