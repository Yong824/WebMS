using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using WebMS.Models.Entities.Commerce;

namespace WebMS.Models.ViewModels.Admin;

#nullable disable warnings

public class AdminVoucherIndexVM
{
    public List<VoucherCatalogEntry> Vouchers { get; set; } = [];
    public int TotalCount { get; set; }
    public string StatusFilter { get; set; } = "All";
    public string SearchQuery { get; set; } = string.Empty;
}

public class AdminVoucherInputVM
{
    public Guid Id { get; set; }
    public string? Code { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal DiscountPercent { get; set; } = 10;
    public decimal MinSpend { get; set; } = 20;
    public decimal MaxDiscount { get; set; } = 10;
    public int PointsCost { get; set; } = 100;
    public int Stock { get; set; } = 50;
}