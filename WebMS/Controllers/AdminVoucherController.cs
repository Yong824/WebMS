using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebMS.Models.Entities.Commerce;
using WebMS.Models.ViewModels.Admin;
using WebMS.Models.Enums;

namespace WebMS.Controllers;

public class AdminVoucherController(DB db) : Controller
{
	[Authorize(Roles = "Admin")]
    public async Task<IActionResult> Index(string? status = null, string? q = null)
    {
        var query = VoucherStore.Catalog.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            if (status.Equals("Active", StringComparison.OrdinalIgnoreCase))
                query = query.Where(v => v.IsActive);
            else if (status.Equals("Inactive", StringComparison.OrdinalIgnoreCase))
                query = query.Where(v => !v.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = q.Trim().ToLowerInvariant();
            query = query.Where(v =>
                v.Name.ToLowerInvariant().Contains(kw) ||
                v.Description.ToLowerInvariant().Contains(kw) ||
                v.Code.ToLowerInvariant().Contains(kw));
        }

        var list = query.ToList();
        var vm = new AdminVoucherIndexVM
        {
            Vouchers = list,
            TotalCount = VoucherStore.Catalog.Count,
            StatusFilter = status ?? "All",
            SearchQuery = q ?? string.Empty
        };

        return View(vm);
    }

    [HttpPost]
	[Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdminVoucherInputVM input)
    {

        var name = (input.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Error"] = "Voucher name is required.";
            return RedirectToAction(nameof(Index));
        }

        var code = string.IsNullOrWhiteSpace(input.Code)
            ? "VCH" + Random.Shared.Next(1000, 9999)
            : input.Code.Trim().ToUpperInvariant();

        VoucherStore.Catalog.Insert(0, new VoucherCatalogEntry
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = name,
            Description = (input.Description ?? string.Empty).Trim(),
            DiscountPercent = input.DiscountPercent,
            MinSpend = input.MinSpend,
            MaxDiscount = input.MaxDiscount,
            PointsCost = input.PointsCost,
            Stock = input.Stock,
            RedeemedCount = 0,
            IsActive = true
        });

        TempData["Success"] = "Voucher created successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
	[Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AdminVoucherInputVM input)
    {

        var voucher = VoucherStore.Catalog.FirstOrDefault(v => v.Id == input.Id);
        if (voucher == null)
        {
            TempData["Error"] = "Voucher not found.";
            return RedirectToAction(nameof(Index));
        }

        voucher.Name = (input.Name ?? voucher.Name).Trim();
        voucher.Description = (input.Description ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(input.Code))
        {
            voucher.Code = input.Code.Trim().ToUpperInvariant();
        }
        voucher.DiscountPercent = input.DiscountPercent;
        voucher.MinSpend = input.MinSpend;
        voucher.MaxDiscount = input.MaxDiscount;
        voucher.PointsCost = input.PointsCost;
        voucher.Stock = input.Stock;

        TempData["Success"] = "Voucher updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
	[Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(Guid id)
    {

        var voucher = VoucherStore.Catalog.FirstOrDefault(v => v.Id == id);
        if (voucher != null)
        {
            voucher.IsActive = !voucher.IsActive;
            TempData["Success"] = $"Voucher status changed to {(voucher.IsActive ? "Active" : "Inactive")}.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
	[Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {

        var voucher = VoucherStore.Catalog.FirstOrDefault(v => v.Id == id);
        if (voucher != null)
        {
            VoucherStore.Catalog.Remove(voucher);
            TempData["Success"] = "Voucher deleted.";
        }

        return RedirectToAction(nameof(Index));
    }
}
