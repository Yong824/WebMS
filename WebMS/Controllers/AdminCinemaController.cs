using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using System.Text.RegularExpressions;
using WebMS.Models.Entities.Places;
using WebMS.Models.ViewModels.Admin;
using X.PagedList.Extensions;
using static System.Net.Mime.MediaTypeNames;
using static System.Net.WebRequestMethods;

namespace WebMS.Controllers;

public class AdminCinemaController(DB db, Helper hp) : Controller
{
    //TODO: [Authorize]
    public IActionResult Index(string? search, string? sort, string? dir, int page = 1)
    {
        // Search
        ViewBag.Search = search = search?.Trim() ?? "";
        var searched = db.Cinemas.Include(c => c.Images).Include(c => c.Halls).Where(s => s.Name.Contains(search));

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
            return RedirectToAction(null, new { search, sort, dir, page = 1 });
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
            return RedirectToAction(null, new { search, sort, dir, page = m.PageCount });
        }

        if (Request.IsAjax())
        {
            return PartialView("_CinemaTable", m);
        }

        return View(m);
    }

    //TODO: [Authorize]
    public IActionResult Create(string? search, string? sort, string? dir, int page = 1)
    {
        var vm = new CinemaFormVM
        {
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };
        return PartialView("_CinemaForm", vm);
    }

    //TODO: [Authorize]
    [HttpPost]
    public async Task<IActionResult> Create(CinemaFormVM vm)
    {
        vm.Id = Guid.NewGuid();
        vm.Name = vm.Name.Trim();
        vm.Address = vm.Address.Trim();
        vm.Email = hp.GetMail(vm.Email);                // validation
        vm.PhoneNumber = hp.GetPhone(vm.PhoneNumber);   // validation

        if (string.IsNullOrEmpty(vm.Email))
        {
            ModelState.AddModelError("Email", "Invalid email address.");
        }

        if (string.IsNullOrEmpty(vm.PhoneNumber))
        {
            ModelState.AddModelError("PhoneNumber", "Invalid phone number.");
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
                CreatedAt = DateTime.Now
                // TODO: created by
            });

            var saved = new List<string>();
            try
            {
                int nextOrder = vm.MainImageIndex == 0 ? 1 : 0;

                for (int i = 0; i < vm.Images?.Count; i++)
                {
                    if (i > 20) break;
                    var f = hp.SavePhoto(vm.Images[i], "images/cinemas");
                    saved.Add(f);

                    bool isMain = (i == vm.MainImageIndex);

                    db.CinemaImages.Add(new CinemaImage
                    {
                        CinemaId = vm.Id,
                        FilePath = $"images/cinemas/{f}",
                        Name = f,
                        IsMain = isMain,
                        SortOrder = isMain ? 0 : nextOrder++
                    });
                }

                await db.SaveChangesAsync();

                return Json(new { 
                    success = true, 
                    message = "Cinema added successfully!",
                    search = vm.TbParameter?.Search,
                    sort = vm.TbParameter?.Sort,
                    dir = vm.TbParameter?.Dir,
                    page = vm.TbParameter?.Page
                });
            }
            catch
            {
                // delete the saved file in case failed to insert to database record
                foreach (var f in saved)
                {
                    hp.DeletePhoto(f, "images/cinemas");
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

    //TODO: [Authorize]
    public IActionResult Edit(Guid id, string? search, string? sort, string? dir, int page = 1)
    {
        var cinema = db.Cinemas.Include(c => c.Images).FirstOrDefault(c => c.Id == id);

        if (cinema == null)
            return NotFound(new { message = $"Cinema not found, id: {id}" });

        var vm = new CinemaFormVM
        {
            Id = cinema.Id,
            Name = cinema.Name,
            PhoneNumber = cinema.PhoneNumber,
            Email = cinema.Email,
            Address = cinema.Address,
            ExistingImages = cinema.Images
                .OrderBy(i => i.SortOrder)
                .Select(i => new CinemaImageVM
                {
                    Id = i.Id,
                    FilePath = i.FilePath,
                    IsMain = i.IsMain,
                    SortOrder = i.SortOrder,
                })
                .ToList(),
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };

        return PartialView("_CinemaForm", vm);
    }

    //TODO: [Authorize]
    [HttpPost]
    public async Task<IActionResult> Edit(CinemaFormVM vm)
    {
        vm.Name = vm.Name.Trim();
        vm.Address = vm.Address.Trim();
        vm.Email = hp.GetMail(vm.Email);
        vm.PhoneNumber = hp.GetPhone(vm.PhoneNumber);

        if (string.IsNullOrEmpty(vm.Email))
        {
            ModelState.AddModelError("Email", "Invalid email address.");
        }

        if (string.IsNullOrEmpty(vm.PhoneNumber))
        {
            ModelState.AddModelError("PhoneNumber", "Invalid phone number.");
        }

        var cinema = db.Cinemas.Include(c => c.Images).FirstOrDefault(c => c.Id == vm.Id);
        if (cinema == null)
            return NotFound(new { message = $"Cinema not found, id: {vm.Id}" });

        // Find images belonging to this cinema only
        var removed = cinema.Images
            .Where(i => vm.RemoveImageIds.Contains(i.Id))
            .ToList();
        var remaining = cinema.Images.Except(removed).ToList();

        int totalImages = remaining.Count + (vm.Images?.Count ?? 0);

        if (totalImages > 20)
            ModelState.AddModelError("Images", "Maximum 20 images.");

        if (vm.Images is { Count: > 0 })
        {
            if (vm.MainImageIndex < -1 || vm.MainImageIndex >= totalImages)
                ModelState.AddModelError("MainImageIndex", "Invalid main image selection.");

            foreach (var f in vm.Images)
            {
                var err = hp.ValidatePhoto(f);  // only validate new image, skip old/existed image
                if (!string.IsNullOrEmpty(err))
                {
                    ModelState.AddModelError("Images", err);
                }
            }
        }

        if (ModelState.IsValid)
        {
            cinema.Name = vm.Name;
            cinema.PhoneNumber = vm.PhoneNumber;
            cinema.Email = vm.Email;
            cinema.Address = vm.Address;

            // Remove Cinema Image
            db.CinemaImages.RemoveRange(removed);

            var saved = new List<string>();

            try
            {
                int nextOrder = remaining.Count > 0
                    ? remaining.Max(i => i.SortOrder) + 1
                    : 0;

                // Update existing images
                for (int i = 0; i < remaining.Count; i++)
                    remaining[i].IsMain = i == vm.MainImageIndex;

                // Insert new images
                for (int i = 0; i < (vm.Images?.Count ?? 0); i++)
                {
                    var f = hp.SavePhoto(vm.Images![i], "images/cinemas");
                    saved.Add(f);

                    db.CinemaImages.Add(new CinemaImage
                    {
                        CinemaId = cinema.Id,
                        FilePath = $"images/cinemas/{f}",
                        Name = f,
                        IsMain = (remaining.Count + i) == vm.MainImageIndex,
                        SortOrder = nextOrder++
                    });
                }

                await db.SaveChangesAsync();

                foreach (var img in removed)
                    hp.DeletePhoto(img.Name, "images/cinemas");

                return Json(new
                {
                    success = true,
                    message = "Cinema updated successfully!",
                    search = vm.TbParameter?.Search,
                    sort = vm.TbParameter?.Sort,
                    dir = vm.TbParameter?.Dir,
                    page = vm.TbParameter?.Page
                });
            }
            catch
            {
                // delete the saved file in case failed to insert to database record
                foreach (var f in saved)
                {
                    hp.DeletePhoto(f, "images/cinemas");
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

    //TODO: [Authorize]
    public IActionResult Delete(Guid id, string? search, string? sort, string? dir, int page = 1)
    {
        var cinema = db.Cinemas.Find(id);

        if (cinema == null)
            return NotFound(new { message = $"Cinema not found, id: {id}" });

        var vm = new CinemaDeleteVM
        {
            Id = cinema.Id,
            Name = cinema.Name,
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };

        return PartialView("_DeleteCinema", vm);
    }

    //TODO: [Authorize]
    [HttpPost]
    public async Task<IActionResult> Delete(CinemaDeleteVM vm)
    {
        var c = db.Cinemas.Include(x => x.Images).FirstOrDefault(x => x.Id == vm.Id);
        if (c == null) 
            return NotFound(new { message = $"Cinema not found, id: {vm.Id}" });

        var files = c.Images.Select(x => x.Name).ToList();

        if (ModelState.IsValid)
        {
            db.Cinemas.Remove(c);

            try
            {
                await db.SaveChangesAsync();

                foreach (var f in files)
                {
                    hp.DeletePhoto(f, "images/cinemas");
                }
            }
            catch (Exception)
            {
                return NotFound(new { message = "Failed to delete cinema. Please try again." });
            }
        }

        return RedirectToAction(nameof(Index), new
        {
            name = vm.TbParameter?.Search,
            sort = vm.TbParameter?.Sort,
            dir = vm.TbParameter?.Dir,
            page = vm.TbParameter?.Page
        });
    }


    // TODO: move to helper
    //private string ValidateMail(string email)
    //{
    //    email = email.Trim();

    //    if (string.IsNullOrWhiteSpace(email) || email.Length > 255)
    //        return "";

    //    try
    //    {
    //        var address = new MailAddress(email);
    //        if (address.Address.Equals(email, StringComparison.OrdinalIgnoreCase))
    //            return email;
    //        else
    //            return "";
    //    }
    //    catch (FormatException)
    //    {
    //        return "";
    //    }
    //}

    //private string ValidatePhone(string phone)
    //{
    //    phone = phone.Replace(" ", "");
    //    if (!string.IsNullOrWhiteSpace(phone) && Regex.IsMatch(phone, @"03-\d{8}|01\d-\d{7,8}"))
    //        return phone;
    //    else
    //        return "";
    //}

}