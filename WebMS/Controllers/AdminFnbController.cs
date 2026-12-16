using Microsoft.AspNetCore.Mvc;
using WebMS.Models.Entities;
using WebMS.Models.Entities.Fnbs;
using WebMS.Models.ViewModels.Admin;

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

    [HttpGet]
    public IActionResult Index(string? search, string? category, string sortBy = "name", string sortDir = "asc", int page = 1)
    {
        const int pageSize = 5;
        if (page < 1) page = 1;

        var query = db.FnbProducts.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(p =>
                p.Name.ToLower().Contains(term) ||
                (p.Category != null && p.Category.ToLower().Contains(term)) ||
                (p.Description != null && p.Description.ToLower().Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            if (category == "Uncategorized")
            {
                query = query.Where(p => string.IsNullOrEmpty(p.Category));
            }
            else
            {
                query = query.Where(p => p.Category == category);
            }
        }

        var isDesc = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase);
        query = sortBy.ToLower() switch
        {
            "price" => isDesc ? query.OrderByDescending(p => p.Price) : query.OrderBy(p => p.Price),
            "stock" => isDesc ? query.OrderByDescending(p => p.Stock) : query.OrderBy(p => p.Stock),
            "category" => isDesc
                ? query.OrderByDescending(p => p.Category).ThenBy(p => p.Name)
                : query.OrderBy(p => p.Category).ThenBy(p => p.Name),
            _ => isDesc ? query.OrderByDescending(p => p.Name) : query.OrderBy(p => p.Name)
        };

        var totalCount = query.Count();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        if (page > totalPages) page = totalPages;

        var items = query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        var existingCategories = db.FnbProducts
            .Where(p => !string.IsNullOrEmpty(p.Category))
            .Select(p => p.Category!)
            .Distinct()
            .ToList();

        var categories = DefaultCategories
            .Union(existingCategories)
            .OrderBy(c => c)
            .ToList();

        var vm = new FnbIndexVM
        {
            Items = items,
            Categories = categories,
            Search = search ?? "",
            SelectedCategory = category ?? "",
            SortBy = sortBy.ToLower(),
            SortDir = isDesc ? "desc" : "asc",
            CurrentPage = page,
            TotalPages = totalPages,
            TotalCount = totalCount
        };

        return View(vm);
    }

    [HttpPost]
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