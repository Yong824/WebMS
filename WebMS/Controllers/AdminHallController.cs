using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Runtime.InteropServices;
using System.Security.Claims;
using WebMS.Models.Entities.Places;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels.Admin;
using WebMS.Services;
using X.PagedList.Extensions;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

namespace WebMS.Controllers;

public class AdminHallController(DB db) : Controller
{
    private Guid GetAdminId() => Guid.Parse(User.FindFirstValue("UserId")!);

    [Authorize(Roles = "Admin")]
    public IActionResult Index(string? search, Guid? cinemaId, string? sort, string? dir, int page = 1)
    {
        var now = DateTime.Now;

        // Filter state
        ViewBag.Search = search = search?.Trim() ?? "";
        ViewBag.CinemaId = cinemaId?.ToString() ?? "";
        ViewBag.Sort = sort;
        ViewBag.Dir = dir;

        ViewBag.Cinemas = new SelectList(db.Cinemas.OrderBy(c => c.Name).ToList(), "Id", "Name", cinemaId);

        var searched = db.Halls.Include(h => h.Cinema).Include(h => h.SeatLayout).Include(c => c.CreatedByUser).Where(s => s.Name.Contains(search));

        if (cinemaId.HasValue)
            searched = searched.Where(h => h.CinemaId == cinemaId.Value);

        Func<Hall, object> fn = sort switch
        {
            "Id" => h => h.Id,
            "Name" => h => h.Name,
            "CreatedAt" => h => h.CreatedAt,
            "CreatedBy" => h => h.CreatedByUser == null ? "" : h.CreatedByUser.Name,
            "Cinema" => h => h.Cinema.Name,
            "SeatLayout" => h => h.SeatLayout == null ? "" : h.SeatLayout.Name,
            "Schedules" => h => h.Schedules.Count(s => s.EndTime > now),
            _ => h => h.Name,
        };

        var sorted = dir == "des" ?
                     searched.OrderByDescending(fn) :
                     searched.OrderBy(fn);

        // Paging
        if (page < 1)
        {
            return RedirectToAction(null, new { search, sort, dir, page = 1 });
        }

        var m = sorted.Select(h => new HallVM
        {
            Id = h.Id,
            Name = h.Name,
            CreatedAt = h.CreatedAt,
            CreatedByUser = h.CreatedByUser?.Name,
            Cinema = h.Cinema.Name,
            SeatLayout = h.SeatLayout == null ? null : new HallSeatLayoutVM
            {
                Id = h.SeatLayout.Id,
                Name = h.SeatLayout.Name,
            },
            PendingSchedules = h.Schedules.Count(s => s.EndTime > now),
        })
        .ToPagedList(page, 10);

        if (page > m.PageCount && m.PageCount > 0)
        {
            return RedirectToAction(null, new { search, cinemaId, sort, dir, page = m.PageCount });
        }

        if (Request.IsAjax())
        {
            return PartialView("_HallTable", m);
        }

        return View(m);
    }

    [Authorize(Roles = "Admin")]
    public IActionResult Create(string? search, string? sort, string? dir, int page = 1)
    {
        var vm = new HallFormVM
        {
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };
        GetLayoutList(vm);
        return PartialView("_HallForm", vm);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(HallFormVM vm)
    {
        // db.Users.Any(u => u.Email == vm.Email) for check name, unique name of hall under one cinema
        vm.Name = vm.Name.ToTitle();

        if (!db.Cinemas.Any(c => c.Id == vm.CinemaId))
        {
            ModelState.AddModelError("CinemaId", "Invalid cinema chosen.");
        }

        if (db.Halls.Any(h => h.Name == vm.Name && h.CinemaId == vm.CinemaId))
        {
            ModelState.AddModelError("Name", "A hall with this name already exists under the selected cinema.");
        }

        if (!ModelState.IsValid)
        {
            GetLayoutList(vm);
            vm.Id = Guid.Empty; // reset id
            return PartialView("_HallForm", vm);
        }

        try
        {
            string returnTo = Url.Action("Index", "AdminHall",
                new
                {
                    search = vm.TbParameter?.Search,
                    sort = vm.TbParameter?.Sort,
                    dir = vm.TbParameter?.Dir,
                    page = vm.TbParameter?.Page ?? 1
                })!;

            string directTo = null!;

            var h = new Hall
            {
                Id = Guid.NewGuid(),
                Name = vm.Name,
                CinemaId = vm.CinemaId,
                CreatedAt = DateTime.Now,
                CreatedByUserId = GetAdminId(),
            };

            db.Halls.Add(h);
            await db.SaveChangesAsync();

            switch (vm.LayoutAction)
            {
                case HallLayoutAction.None:
                    break;

                case HallLayoutAction.CreateNew:

                    directTo = Url.Action("CreateHallLayout", "AdminSeatLayout", new { hallId = h.Id, returnUrl = returnTo })!;
                    break;

                case HallLayoutAction.UseTemplate:
                    directTo = Url.Action("CloneHallLayout", "AdminSeatLayout", new { id = vm.LayoutId, hallId = h.Id, returnUrl = returnTo })!;
                    break;
            }

            return Json(new
            {
                success = true,
                message = "Hall created successfully!",
                redirectUrl = directTo,
                search = vm.TbParameter?.Search,
                sort = vm.TbParameter?.Sort,
                dir = vm.TbParameter?.Dir,
                page = vm.TbParameter?.Page
            });

        }
        catch (Exception ex)
        {
            ModelState.AddModelError("", ex.Message);
            GetLayoutList(vm);
            vm.Id = Guid.Empty; // reset id
            return PartialView("_HallForm", vm);
        }
    }

    [Authorize(Roles = "Admin")]
    public IActionResult Edit(Guid id, string? search, string? sort, string? dir, int page = 1)
    {
        var h = db.Halls.Include(h => h.SeatLayout).FirstOrDefault(h => h.Id == id);

        if (h == null)
            return NotFound(new { message = $"Hall not found, id: {id}" });

        var vm = new HallFormVM
        {
            Id = h.Id,
            Name = h.Name,
            CinemaId = h.CinemaId,
            LayoutId = h.SeatLayoutId ?? null,
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };

        GetLayoutList(vm);

        return PartialView("_HallForm", vm);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(HallFormVM vm)
    {
        vm.Name = vm.Name.ToTitle();

        if (db.Halls.Any(h => h.Id != vm.Id && h.Name == vm.Name && h.CinemaId == vm.CinemaId))
        {
            ModelState.AddModelError("CinemaId", "Duplicated hall name under same cinema.");
        }

        var h = db.Halls.Find(vm.Id);
        if (h == null)
            return NotFound(new { message = $"Hall not found, id: {vm.Id}" });

        if (ModelState.IsValid)
        {
            h.Name = vm.Name;
            h.CinemaId = vm.CinemaId;

            string returnTo = Url.Action("Index", "AdminHall",
                new
                {
                    search = vm.TbParameter?.Search,
                    sort = vm.TbParameter?.Sort,
                    dir = vm.TbParameter?.Dir,
                    page = vm.TbParameter?.Page ?? 1
                })!;

            string directTo = null!;

            await db.SaveChangesAsync();

            switch (vm.LayoutAction)
            {
                case HallLayoutAction.None:
                    break;

                case HallLayoutAction.CreateNew:
                    directTo = Url.Action("CreateHallLayout", "AdminSeatLayout", new { hallId = h.Id, returnUrl = returnTo })!;
                    break;

                case HallLayoutAction.UseTemplate:
                    directTo = Url.Action("CloneHallLayout", "AdminSeatLayout", new { id = vm.LayoutId, hallId = h.Id, returnUrl = returnTo })!;
                    break;
            }

            return Json(new
            {
                success = true,
                message = "Hall updated successfully!",
                redirectUrl = directTo,
                search = vm.TbParameter?.Search,
                sort = vm.TbParameter?.Sort,
                dir = vm.TbParameter?.Dir,
                page = vm.TbParameter?.Page
            });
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

    [Authorize(Roles = "Admin")]
    public IActionResult Delete(Guid id, string? search, string? sort, string? dir, int page = 1)
    {
        var h = db.Halls.Find(id);

        if (h == null)
            return NotFound(new { message = $"Hall not found, id: {id}" });

        var vm = new HallDeleteVM
        {
            Id = h.Id,
            Name = h.Name,
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };

        return PartialView("_DeleteHall", vm);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(HallDeleteVM vm)
    {
        var h = db.Halls.Find(vm.Id);

        if (h == null)
            return NotFound(new { message = $"Hall not found, id: {vm.Id}" });

        if (ModelState.IsValid)
        {
            db.Halls.Remove(h);

            try
            {
                await db.SaveChangesAsync();

            }
            catch (Exception)
            {
                return NotFound(new { message = "Failed to delete hall. Please try again." });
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

    // ─── Helper ────────────────────────────────────────────────────────
    // AJAX endpoint to render the mini preview of the layout
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetPreview(Guid layoutId)
    {
        var layout = await db.SeatLayouts
            .Include(l => l.Seats)
            .FirstOrDefaultAsync(l => l.Id == layoutId);

        if (layout == null) return NotFound();

        ViewBag.cellSize = "15px";

        return PartialView("_LayoutPreview", layout);
    }
    
    private void GetLayoutList(HallFormVM vm)
    {
        ViewBag.Cinemas = new SelectList(db.Cinemas.ToList(), "Id", "Name", vm.CinemaId);
        ViewBag.Layouts = new SelectList(
            db.SeatLayouts.Where(l => l.IsTemplate).OrderBy(l => l.Name).ToList(),
            "Id", "Name", vm.LayoutId
        );
    }

}