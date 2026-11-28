using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using WebMS.Models.Entities.Places;
using WebMS.Models.ViewModels.Admin;
using X.PagedList.Extensions;

namespace WebMS.Controllers;

public class AdminCinemaController(DB db, Helper hp) : Controller
{

    public IActionResult Index(string? name, string? sort, string? dir, int page = 1)
    {
        // Search
        ViewBag.Name = name = name?.Trim() ?? "";
        var searched = db.Cinemas.Where(s => s.Name.Contains(name));

        // Sort
        ViewBag.Sort = sort;
        ViewBag.Dir = dir;

        Func<Cinema, object> fn = sort switch
        {
            "Id" => c => c.Id,
            "Name" => c => c.Name,
            "PhoneNumber" => c => c.PhoneNumber,
            "Email" => c => c.Email,
            "Address" => c => c.Address,
            "Merchant" => c => c.Merchant == null ? "" : c.Merchant.Name,
            "CreatedAt" => c => c.CreatedAt,
            "CreatedBy" => c => c.CreatedByUser == null ? "" : c.CreatedByUser.Name,
            "Hall" => c => c.Halls?.Count ?? 0,
            _ => c => c.Name,
        };

        var sorted = dir == "des" ?
                     searched.OrderByDescending(fn) :
                     searched.OrderBy(fn);

        // Paging
        if (page < 1)
        {
            return RedirectToAction(null, new { name, sort, dir, page = 1 });
        }

        var m = sorted.Select(c => new CinemaVM
                {
                    Id = c.Id,
                    Name = c.Name,
                    PhoneNumber = c.PhoneNumber,
                    Email = c.Email,
                    Address = c.Address,
                    MerchantName = c.Merchant?.Name,
                    CreatedAt = c.CreatedAt,
                    CreatedByUser = c.CreatedByUser?.Name,
                    Halls = c.Halls,
                    Images = c.Images,
                })
        .ToPagedList(page, 10);

        if (page > m.PageCount && m.PageCount > 0)
        {
            return RedirectToAction(null, new { name, sort, dir, page = m.PageCount });
        }

        if (Request.IsAjax())
        {
            return PartialView("_CinemaTable", m);
        }

        return View(m);
    }

    public IActionResult Create()
    {
        return PartialView("_CinemaForm", new CinemaFormVM());
    }

    [HttpPost]
    public async Task<IActionResult> Create(CinemaFormVM vm)
    {
        vm.Id = Guid.NewGuid();

        if (!IsValidEmail(vm.Email))
        {
            ModelState.AddModelError("Email", "Invalid email address.");
        }

        if (!IsValidPn(vm.PhoneNumber))
        {
            ModelState.AddModelError("PhoneNumber", "Invalid phone number.");
        }

        if (string.IsNullOrEmpty(vm.Address) || vm.Address.Length > 255)
        {
            ModelState.AddModelError("Address", "Invalid Address.");
        }

        if (vm.Images is { Count: > 0 })
        {
            if (vm.MainImageIndex < -1 || vm.MainImageIndex >= vm.Images.Count)
                ModelState.AddModelError("MainImageIndex", "Invalid main image selection.");

            foreach (var f in vm.Images)
            {
                var err = hp.ValidatePhoto(f);
                if (!string.IsNullOrEmpty(err))
                {
                    ModelState.AddModelError("Images", err);
                }
            }
        }

        if (ModelState.IsValid)
        {
            db.Cinemas.Add(new()
            {
                Id = vm.Id,
                Name = vm.Name,
                PhoneNumber = vm.PhoneNumber,
                Email = vm.Email,
                Address = vm.Address,
                CreatedAt = DateTime.UtcNow
                // TODO: created by
            });

            var saved = new List<string>();
            try
            {
                int nextOrder = vm.MainImageIndex == 0 ? 1 : 0;

                for (int i = 0; i < vm.Images?.Count; i++)
                {
                    if (i > 20) break;
                    var f = hp.SavePhoto(vm.Images[i], "cinemas");
                    saved.Add(f);

                    bool isMain = (i == vm.MainImageIndex);

                    db.CinemaImages.Add(new CinemaImage
                    {
                        CinemaId = vm.Id,
                        FilePath = $"/cinemas/{f}",
                        Name = f,
                        IsMain = isMain,
                        SortOrder = isMain ? 0 : nextOrder++
                    });
                }

                await db.SaveChangesAsync();

                return Json(new { success = true, message = "Cinema added successfully!" });
            }
            catch
            {
                // delete the saved file in case failed to insert to database record
                foreach (var f in saved)
                {
                    hp.DeletePhoto(f, "cinemas");
                }

                throw;
            }

        }
        else
        {
            var errors = ModelState
                .Where(x => x.Value!.Errors.Count > 0)
                .ToDictionary(
                    x => x.Key,
                    x => x.Value!.Errors
                        .Select(e => e.ErrorMessage)
                        .ToArray()
                );

            return BadRequest(new
            {
                success = false,
                errors
            });
        }

    }

    // Helper
    public bool CheckId(Guid id)
    {
        return !db.Cinemas.Any(s => s.Id == id);
    }


    // TODO: move to helper
    private bool IsValidEmail(string email)
    {
        return !string.IsNullOrWhiteSpace(email) && new EmailAddressAttribute().IsValid(email);
    }

    private bool IsValidPn(string phone)
    {
        return !string.IsNullOrWhiteSpace(phone) && Regex.IsMatch(phone, @"03-\d{8}|01\d-\d{7,8}");
    }
}