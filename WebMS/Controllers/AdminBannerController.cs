using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WebMS.Models.Entities.Commerce;

namespace WebMS.Controllers;

[Authorize(Roles = "Admin")]
public class AdminBannerController(DB db, IWebHostEnvironment env) : Controller
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp"
    };

    public async Task<IActionResult> Index()
    {
        PopulateMovieDropdown();
        ViewBag.MovieTrailers = await db.Movies
            .Where(m => !string.IsNullOrEmpty(m.TrailerPath))
            .ToDictionaryAsync(m => m.Id.ToString(), m => m.TrailerPath!);

        var banners = await db.Banners
            .Include(b => b.Movie)
            .OrderBy(b => b.SortOrder)
            .ToListAsync();

        return View(banners);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBanner(Banner model, IFormFile? bannerFile, string? trailerUrl)
    {
        ModelState.Remove(nameof(Banner.Id));
        ModelState.Remove(nameof(Banner.Title));
        ModelState.Remove(nameof(Banner.FilePath));

        bool isEdit = model.Id != Guid.Empty;

        if (model.MovieId == null || model.MovieId == Guid.Empty)
        {
            TempData["Error"] = "Please select a movie.";
            return RedirectToAction(nameof(Index));
        }

        if (model.SortOrder < 1)
        {
            TempData["Error"] = "Sort order must be at least 1.";
            return RedirectToAction(nameof(Index));
        }

        if (model.StartDate.HasValue && model.EndDate.HasValue && model.EndDate < model.StartDate)
        {
            TempData["Error"] = "End date cannot be earlier than start date.";
            return RedirectToAction(nameof(Index));
        }

        if (!isEdit && (bannerFile == null || bannerFile.Length == 0))
        {
            TempData["Error"] = "Please upload a banner image.";
            return RedirectToAction(nameof(Index));
        }

        if (bannerFile != null && bannerFile.Length > 0)
        {
            var ext = Path.GetExtension(bannerFile.FileName);
            if (!AllowedExtensions.Contains(ext))
            {
                TempData["Error"] = "Invalid image format. Allowed: jpg, jpeg, png, gif, webp.";
                return RedirectToAction(nameof(Index));
            }
            if (bannerFile.Length > 5 * 1024 * 1024)
            {
                TempData["Error"] = "Image size must not exceed 5 MB.";
                return RedirectToAction(nameof(Index));
            }
        }

        var movie = await db.Movies.FindAsync(model.MovieId);
        if (movie == null)
        {
            TempData["Error"] = "Selected movie does not exist.";
            return RedirectToAction(nameof(Index));
        }

        movie.TrailerPath = string.IsNullOrWhiteSpace(trailerUrl) ? null : trailerUrl.Trim();

        string? uploadedPath = null;
        if (bannerFile != null && bannerFile.Length > 0)
        {
            var relativeDir = Path.Combine("images", "banners");
            var absoluteDir = Path.Combine(env.WebRootPath, relativeDir);
            Directory.CreateDirectory(absoluteDir);

            var fileExt = Path.GetExtension(bannerFile.FileName).ToLowerInvariant();
            var uniqueName = $"{Guid.NewGuid()}{fileExt}";
            var absolutePath = Path.Combine(absoluteDir, uniqueName);

            using (var stream = System.IO.File.Create(absolutePath))
            {
                await bannerFile.CopyToAsync(stream);
            }

            uploadedPath = $"/images/banners/{uniqueName}";
        }

        if (isEdit)
        {
            var existing = await db.Banners.FindAsync(model.Id);
            if (existing == null)
            {
                TempData["Error"] = "Banner not found.";
                return RedirectToAction(nameof(Index));
            }

            if (uploadedPath != null)
            {
                DeletePhysicalFile(existing.FilePath);
                existing.FilePath = uploadedPath;
            }

            existing.MovieId = movie.Id;
            existing.Title = movie.Name;
            existing.SortOrder = model.SortOrder;
            existing.IsActive = model.IsActive;
            existing.StartDate = model.StartDate;
            existing.EndDate = model.EndDate;
        }
        else
        {
            db.Banners.Add(new Banner
            {
                Id = Guid.NewGuid(),
                MovieId = movie.Id,
                Title = movie.Name,
                FilePath = uploadedPath!,
                LinkUrl = string.IsNullOrWhiteSpace(model.LinkUrl) ? null : model.LinkUrl.Trim(),
                SortOrder = model.SortOrder,
                IsActive = model.IsActive,
                StartDate = model.StartDate,
                EndDate = model.EndDate
            });
        }

        await db.SaveChangesAsync();

        TempData["Success"] = isEdit ? "Home banner updated successfully." : "Home banner added successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleBannerStatus(Guid id)
    {
        var banner = await db.Banners.FindAsync(id);
        if (banner != null)
        {
            banner.IsActive = !banner.IsActive;
            await db.SaveChangesAsync();
            TempData["Success"] = "Banner status updated.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteBanner(Guid id)
    {
        var banner = await db.Banners.FindAsync(id);
        if (banner != null)
        {
            DeletePhysicalFile(banner.FilePath);
            db.Banners.Remove(banner);
            await db.SaveChangesAsync();
            TempData["Success"] = "Banner deleted.";
        }
        return RedirectToAction(nameof(Index));
    }

    private void DeletePhysicalFile(string? relativePath)
    {
        if (string.IsNullOrEmpty(relativePath)) return;

        var physicalPath = Path.Combine(env.WebRootPath, relativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (System.IO.File.Exists(physicalPath))
        {
            System.IO.File.Delete(physicalPath);
        }
    }

    private void PopulateMovieDropdown()
    {
        ViewBag.Movies = new SelectList(
            db.Movies.OrderBy(m => m.Name).ToList(),
            "Id", "Name");
    }
}