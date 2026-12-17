using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebMS.Models.Entities.Fnbs;
using X.PagedList.Extensions;

namespace WebMS.Controllers;

public class AdminFnbController(DB db, IWebHostEnvironment env) : Controller
{
    private static readonly string[] DefaultCategories =
    [
        "Beverages",
        "Snacks",
        "Hot Food",
        "Candy",
        "Ice Cream",
        "Combos"
    ];

    [Authorize(Roles = "Admin")]
    public IActionResult Index(string? search, string? category, string? sort, string? dir, int page = 1)
    {
        // Search & Filter
        ViewBag.Search = search = search?.Trim() ?? "";
        ViewBag.Category = category = category?.Trim() ?? "";

        var query = db.FnbProducts.AsQueryable();

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(p => p.Name.Contains(search));
        }

        if (!string.IsNullOrEmpty(category))
        {
            query = category == "Uncategorized"
                ? query.Where(p => string.IsNullOrEmpty(p.Category))
                : query.Where(p => p.Category == category);
        }

        // Sort
        ViewBag.Sort = sort;
        ViewBag.Dir = dir;

        Func<FnbProduct, object> fn = sort switch
        {
            "Name" => p => p.Name,
            "Price" => p => p.Price,
            "Category" => p => p.Category ?? "",
            "Stock" => p => p.Stock,
            _ => p => p.Name,
        };

        var sorted = dir == "des"
            ? query.OrderByDescending(fn)
            : query.OrderBy(fn);

        // Categories for dropdown
        var existingCategories = db.FnbProducts
            .Where(p => !string.IsNullOrEmpty(p.Category))
            .Select(p => p.Category!)
            .Distinct()
            .ToList();

        ViewBag.Categories = DefaultCategories
            .Union(existingCategories)
            .OrderBy(c => c)
            .ToList();

        // Paging
        if (page < 1)
        {
            return RedirectToAction(null, new { search, category, sort, dir, page = 1 });
        }

        var m = sorted.ToPagedList(page, 5);

        if (page > m.PageCount && m.PageCount > 0)
        {
            return RedirectToAction(null, new { search, category, sort, dir, page = m.PageCount });
        }

        if (Request.IsAjax())
        {
            return PartialView("_FnbTable", m);
        }

        return View(m);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(string name, string category, decimal price, int stock, string? description, IFormFile? imageFile)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(category))
        {
            TempData["Error"] = "Please enter both item name and category.";
            return RedirectToAction(nameof(Index));
        }

        if (price <= 0 || price > 99.99m)
        {
            TempData["Error"] = "Price must be between RM 0.01 and RM 99.99.";
            return RedirectToAction(nameof(Index));
        }

        if (stock < 0)
        {
            TempData["Error"] = "Stock cannot be negative.";
            return RedirectToAction(nameof(Index));
        }

        var cleanName = name.Trim();
        if (db.FnbProducts.Any(p => p.Name.ToLower() == cleanName.ToLower()))
        {
            TempData["Error"] = $"An F&B item named \"{cleanName}\" already exists.";
            return RedirectToAction(nameof(Index));
        }

        var imagePath = await SaveImageAsync(imageFile);
        if (imageFile != null && imageFile.Length > 0 && imagePath == null)
        {
            TempData["Error"] = "Invalid image file. Use JPG, PNG, WEBP, or GIF under 5MB.";
            return RedirectToAction(nameof(Index));
        }

        var item = new FnbProduct
        {
            Id = Guid.NewGuid(),
            Name = cleanName,
            Category = category.Trim(),
            Price = Math.Round(price, 2),
            Stock = stock,
            IsActive = stock > 0,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            ImagePath = imagePath
        };

        db.FnbProducts.Add(item);
        await db.SaveChangesAsync();

        TempData["Success"] = $"\"{item.Name}\" added successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(Guid id, string name, string category, decimal price, int stock, string? description, IFormFile? imageFile)
    {
        var item = await db.FnbProducts.FindAsync(id);
        if (item == null)
        {
            TempData["Error"] = "F&B item not found.";
            return RedirectToAction(nameof(Index));
        }

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(category))
        {
            TempData["Error"] = "Please enter both item name and category.";
            return RedirectToAction(nameof(Index));
        }

        if (price <= 0 || price > 99.99m)
        {
            TempData["Error"] = "Price must be between RM 0.01 and RM 99.99.";
            return RedirectToAction(nameof(Index));
        }

        if (stock < 0)
        {
            TempData["Error"] = "Stock cannot be negative.";
            return RedirectToAction(nameof(Index));
        }

        var cleanName = name.Trim();
        if (db.FnbProducts.Any(p => p.Id != id && p.Name.ToLower() == cleanName.ToLower()))
        {
            TempData["Error"] = $"Another item named \"{cleanName}\" already exists.";
            return RedirectToAction(nameof(Index));
        }

        if (imageFile != null && imageFile.Length > 0)
        {
            var newImagePath = await SaveImageAsync(imageFile);
            if (newImagePath == null)
            {
                TempData["Error"] = "Invalid image file. Use JPG, PNG, WEBP, or GIF under 5MB.";
                return RedirectToAction(nameof(Index));
            }

            DeleteImageFile(item.ImagePath);
            item.ImagePath = newImagePath;
        }

        item.Name = cleanName;
        item.Category = category.Trim();
        item.Price = Math.Round(price, 2);
        item.Stock = stock;
        item.IsActive = stock > 0;
        item.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

        await db.SaveChangesAsync();

        TempData["Success"] = $"\"{item.Name}\" updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var item = await db.FnbProducts.FindAsync(id);
        if (item == null)
        {
            TempData["Error"] = "F&B item not found.";
            return RedirectToAction(nameof(Index));
        }

        if (db.FnbOrderItems.Any(o => o.FnbProductId == id))
        {
            TempData["Error"] = $"Cannot delete \"{item.Name}\" because it is linked to existing orders.";
            return RedirectToAction(nameof(Index));
        }

        var cartItems = db.CartItems.Where(c => c.FnbProductId == id).ToList();
        if (cartItems.Count > 0)
        {
            db.CartItems.RemoveRange(cartItems);
        }

        DeleteImageFile(item.ImagePath);
        db.FnbProducts.Remove(item);
        await db.SaveChangesAsync();

        TempData["Success"] = $"\"{item.Name}\" deleted.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<string?> SaveImageAsync(IFormFile? file)
    {
        if (file == null || file.Length == 0) return null;

        var allowedExts = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowedExts.Contains(ext) || file.Length > 5 * 1024 * 1024)
        {
            return null;
        }

        var folder = Path.Combine(env.WebRootPath, "images", "fnb");
        Directory.CreateDirectory(folder);

        var fileName = $"{Guid.NewGuid()}{ext}";
        var fullPath = Path.Combine(folder, fileName);

        using var stream = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(stream);

        return $"/images/fnb/{fileName}";
    }

    private void DeleteImageFile(string? relativePath)
    {
        if (string.IsNullOrEmpty(relativePath) || !relativePath.StartsWith("/images/fnb/"))
            return;

        var fullPath = Path.Combine(env.WebRootPath, relativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (System.IO.File.Exists(fullPath))
        {
            System.IO.File.Delete(fullPath);
        }
    }
}