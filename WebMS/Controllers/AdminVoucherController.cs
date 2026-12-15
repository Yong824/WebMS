using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebMS.Models.Entities.Commerce;
using WebMS.Models.ViewModels.Admin;
using X.PagedList.Extensions;

namespace WebMS.Controllers;

public class AdminVoucherController(DB db) : Controller
{
    [Authorize(Roles = "Admin")]
    public IActionResult Index(string? search, string? sort, string? dir, string? status, int page = 1)
    {
        ViewBag.Search = search = search?.Trim() ?? "";
        ViewBag.Status = status = status?.Trim() ?? "All";
        ViewBag.Sort = sort;
        ViewBag.Dir = dir;

        var query = db.VoucherCatalogEntrys.AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            bool activeFlag = status.Equals("Active", StringComparison.OrdinalIgnoreCase);
            query = query.Where(v => v.IsActive == activeFlag);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(v =>
                v.Name.Contains(search) ||
                v.Code.Contains(search) ||
                (v.Description != null && v.Description.Contains(search)));
        }

        Func<VoucherCatalogEntry, object> fn = sort switch
        {
            "Code" => v => v.Code,
            "Name" => v => v.Name,
            "Discount" => v => v.DiscountPercent,
            "PointsCost" => v => v.PointsCost,
            "Stock" => v => v.Stock,
            "Redeemed" => v => v.RedeemedCount,
            "Status" => v => v.IsActive,
            _ => v => v.Name
        };

        var sorted = dir == "des"
            ? query.AsEnumerable().OrderByDescending(fn)
            : query.AsEnumerable().OrderBy(fn);

        if (page < 1)
        {
            return RedirectToAction(null, new { search, sort, dir, status, page = 1 });
        }

        var m = sorted.Select(v => new VoucherVM
        {
            Id = v.Id,
            Code = v.Code,
            Name = v.Name,
            Description = v.Description,
            DiscountPercent = v.DiscountPercent,
            MinSpend = v.MinSpend,
            MaxDiscount = v.MaxDiscount,
            PointsCost = v.PointsCost,
            Stock = v.Stock,
            RedeemedCount = v.RedeemedCount,
            IsActive = v.IsActive
        }).ToPagedList(page, 10);

        if (page > m.PageCount && m.PageCount > 0)
        {
            return RedirectToAction(null, new { search, sort, dir, status, page = m.PageCount });
        }

        if (Request.IsAjax())
        {
            return PartialView("_VoucherTable", m);
        }

        return View(m);
    }

    public IActionResult Details(Guid id)
    {
        var v = db.VoucherCatalogEntrys.Find(id);
        if (v == null)
            return NotFound(new { message = $"Voucher not found, id: {id}" });

        var vm = new VoucherVM
        {
            Id = v.Id,
            Code = v.Code,
            Name = v.Name,
            Description = v.Description,
            DiscountPercent = v.DiscountPercent,
            MinSpend = v.MinSpend,
            MaxDiscount = v.MaxDiscount,
            PointsCost = v.PointsCost,
            Stock = v.Stock,
            RedeemedCount = v.RedeemedCount,
            IsActive = v.IsActive
        };

        return PartialView("_VoucherDetails", vm);
    }

    public IActionResult Create(string? search, string? sort, string? dir, int page = 1)
    {
        var vm = new VoucherFormVM
        {
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };
        return PartialView("_VoucherForm", vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VoucherFormVM vm)
    {
        vm.Name = (vm.Name ?? "").Trim();
        vm.Description = (vm.Description ?? "").Trim();
        vm.Code = string.IsNullOrWhiteSpace(vm.Code)
            ? "VCH" + Random.Shared.Next(1000, 9999)
            : vm.Code.Trim().ToUpperInvariant();

        if (await db.VoucherCatalogEntrys.AnyAsync(v => v.Code == vm.Code))
        {
            ModelState.AddModelError(nameof(vm.Code), "This voucher code already exists.");
        }

        if (!ModelState.IsValid)
        {
            var errors = ModelState
                .Where(x => x.Value!.Errors.Count > 0)
                .ToDictionary(
                    x => x.Key,
                    x => x.Value!.Errors.Select(e => e.ErrorMessage).ToArray()
                );

            return BadRequest(new { success = false, errors });
        }

        db.VoucherCatalogEntrys.Add(new VoucherCatalogEntry
        {
            Id = Guid.NewGuid(),
            Code = vm.Code,
            Name = vm.Name,
            Description = vm.Description,
            DiscountPercent = vm.DiscountPercent,
            MinSpend = vm.MinSpend,
            MaxDiscount = vm.MaxDiscount,
            PointsCost = vm.PointsCost,
            Stock = vm.Stock,
            RedeemedCount = 0,
            IsActive = true
        });

        await db.SaveChangesAsync();

        return Json(new
        {
            success = true,
            message = "Voucher created successfully!",
            search = vm.TbParameter?.Search,
            sort = vm.TbParameter?.Sort,
            dir = vm.TbParameter?.Dir,
            page = vm.TbParameter?.Page
        });
    }

    public IActionResult Edit(Guid id, string? search, string? sort, string? dir, int page = 1)
    {
        var v = db.VoucherCatalogEntrys.Find(id);
        if (v == null)
            return NotFound(new { message = $"Voucher not found, id: {id}" });

        var vm = new VoucherFormVM
        {
            Id = v.Id,
            Code = v.Code,
            Name = v.Name,
            Description = v.Description,
            DiscountPercent = v.DiscountPercent,
            MinSpend = v.MinSpend,
            MaxDiscount = v.MaxDiscount,
            PointsCost = v.PointsCost,
            Stock = v.Stock,
            IsActive = v.IsActive,
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };

        return PartialView("_VoucherForm", vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(VoucherFormVM vm)
    {
        var voucher = await db.VoucherCatalogEntrys.FindAsync(vm.Id);
        if (voucher == null)
            return NotFound(new { message = $"Voucher not found, id: {vm.Id}" });

        vm.Name = (vm.Name ?? "").Trim();
        vm.Description = (vm.Description ?? "").Trim();
        var cleanCode = string.IsNullOrWhiteSpace(vm.Code)
            ? voucher.Code
            : vm.Code.Trim().ToUpperInvariant();

        if (await db.VoucherCatalogEntrys.AnyAsync(v => v.Code == cleanCode && v.Id != vm.Id))
        {
            ModelState.AddModelError(nameof(vm.Code), "This voucher code is already used by another voucher.");
        }

        if (!ModelState.IsValid)
        {
            var errors = ModelState
                .Where(x => x.Value!.Errors.Count > 0)
                .ToDictionary(
                    x => x.Key,
                    x => x.Value!.Errors.Select(e => e.ErrorMessage).ToArray()
                );

            return BadRequest(new { success = false, errors });
        }

        voucher.Code = cleanCode;
        voucher.Name = vm.Name;
        voucher.Description = vm.Description;
        voucher.DiscountPercent = vm.DiscountPercent;
        voucher.MinSpend = vm.MinSpend;
        voucher.MaxDiscount = vm.MaxDiscount;
        voucher.PointsCost = vm.PointsCost;
        voucher.Stock = vm.Stock;

        await db.SaveChangesAsync();

        return Json(new
        {
            success = true,
            message = "Voucher updated successfully!",
            search = vm.TbParameter?.Search,
            sort = vm.TbParameter?.Sort,
            dir = vm.TbParameter?.Dir,
            page = vm.TbParameter?.Page
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(Guid id, string? search, string? sort, string? dir, string? status, int page = 1)
    {
        var voucher = await db.VoucherCatalogEntrys.FindAsync(id);
        if (voucher == null)
            return NotFound(new { message = "Voucher not found." });

        voucher.IsActive = !voucher.IsActive;
        await db.SaveChangesAsync();

        return RedirectToAction(nameof(Index), new { search, sort, dir, status, page });
    }

    public IActionResult Delete(Guid id, string? search, string? sort, string? dir, int page = 1)
    {
        var voucher = db.VoucherCatalogEntrys.Find(id);
        if (voucher == null)
            return NotFound(new { message = $"Voucher not found, id: {id}" });

        var vm = new VoucherDeleteVM
        {
            Id = voucher.Id,
            Name = voucher.Name,
            Code = voucher.Code,
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };

        return PartialView("_DeleteVoucher", vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(VoucherDeleteVM vm)
    {
        var voucher = await db.VoucherCatalogEntrys.FindAsync(vm.Id);
        if (voucher == null)
            return NotFound(new { message = $"Voucher not found, id: {vm.Id}" });

        db.VoucherCatalogEntrys.Remove(voucher);
        await db.SaveChangesAsync();

        return RedirectToAction(nameof(Index), new
        {
            search = vm.TbParameter?.Search,
            sort = vm.TbParameter?.Sort,
            dir = vm.TbParameter?.Dir,
            page = vm.TbParameter?.Page
        });
    }
}