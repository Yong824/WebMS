using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebMS.Models.Entities.Places;
using WebMS.Models.Entities.Seating;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels.Admin;
using WebMS.Services;
using X.PagedList.Extensions;
using System.Security.Claims;

namespace WebMS.Controllers;

public class AdminSeatLayoutController (DB db, SeatLayoutService seatLayoutService) : Controller
{

    [Authorize(Roles = "Admin")]
    public IActionResult Index(string? search, string? sort, string? dir, int page = 1)
    {
        // Search
        ViewBag.Search = search = search?.Trim() ?? "";
        var searched = db.SeatLayouts.Include(l => l.Sections).Include(l => l.Seats).Where(l => l.Name.Contains(search) && l.IsTemplate);

        // Sort
        ViewBag.Sort = sort;
        ViewBag.Dir = dir;

        Func<SeatLayout, object> fn = sort switch
        {
            "Id" => l => l.Id,
            "Name" => l => l.Name,
            _ => l => l.Name,
        };

        var sorted = dir == "des" ?
                     searched.OrderByDescending(fn) :
                     searched.OrderBy(fn);

        // Paging
        if (page < 1)
        {
            return RedirectToAction(null, new { search, sort, dir, page = 1 });
        }

        var m = sorted.Select(l => new SeatLayoutVM
        {
            Id = l.Id,
            Name = l.Name,
            TotalRow = l.TotalRow,
            TotalColumn = l.TotalColumn,
            IsTemplate = l.IsTemplate,
            Sections = l.Sections,
            Seats = l.Seats,
        })
        .ToPagedList(page, 10);

        if (page > m.PageCount && m.PageCount > 0)
        {
            return RedirectToAction(null, new { search, sort, dir, page = m.PageCount });
        }

        if (Request.IsAjax())
        {
            return PartialView("_SeatLayoutTable", m);
        }

        return View(m);
    }

    [Authorize(Roles = "Admin")]
    public IActionResult CreateTemplate(Guid? hallId, string returnUrl = "/AdminSeatLayout")
    {
        var vm = seatLayoutService.CreateNewLayout(true, hallId, returnUrl);
        return View("SeatLayoutEditor", vm);
    }

    [Authorize(Roles = "Admin")]
    public IActionResult CreateHallLayout(Guid hallId, string returnUrl = "/AdminSeatLayout")
    {
        var vm = seatLayoutService.CreateNewLayout(false, hallId, returnUrl);
        return View("SeatLayoutEditor", vm);
    }

    [Authorize(Roles = "Admin")]
    public IActionResult CloneHallLayout(Guid id, Guid hallId, string returnUrl = "/AdminSeatLayout")
    {
        var l = db.SeatLayouts
                        .Include(l => l.Sections)
                        .Include(l => l.Seats)
                        .ThenInclude(s => s.Section)
                        .FirstOrDefault(l => l.Id == id);

        var vm = seatLayoutService.CloneTemplate(l, hallId, returnUrl);
        if (vm == null)
        {
            Console.WriteLine("No layout is found");
            return NotFound();
        }
        return View("SeatLayoutEditor", vm);
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(Guid id, string returnUrl = "/AdminSeatLayout")
    {
        var l = await db.SeatLayouts
            .Include(l => l.Sections)
            .Include(l => l.Seats)
            .ThenInclude(s => s.Section)
            .FirstOrDefaultAsync(l => l.Id == id);

        var vm = await seatLayoutService.EditCurrLayout(l, returnUrl);
        if (vm == null)
        {
            Console.WriteLine("vm is null, no layout is found");
            return NotFound();
        }
        return View("SeatLayoutEditor", vm);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Save([FromBody] LayoutFormVM vm)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        if (vm.HallId.HasValue)
        {
            var hallExists = await db.Halls.AnyAsync(h => h.Id == vm.HallId.Value);

            if (!hallExists)
                return BadRequest(new { message = "Hall not found." });

            var hasActiveSchedule = await db.Schedules
                .AnyAsync(s =>
                    s.HallId == vm.HallId.Value &&
                    s.EndTime > DateTime.Now);

            if (hasActiveSchedule)
            {
                return BadRequest(new
                {
                    message = "Cannot modify the seat layout because the hall has ongoing or upcoming schedules."
                });
            }
        }

        try
        {
            var layoutId = await seatLayoutService.SaveLayout(vm);
            return Json(new { success = true, layoutId });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    [Authorize(Roles = "Admin")]
    public IActionResult Delete(Guid id, string? search, string? sort, string? dir, int page = 1)
    {
        var l = db.SeatLayouts.Find(id);

        if (l == null)
            return NotFound(new { message = $"Seat layout not found, id: {id}" });

        var vm = new SeatLayoutDeleteVM
        {
            Id = l.Id,
            Name = l.Name,
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };

        return PartialView("_DeleteSeatLayout", vm);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(SeatLayoutDeleteVM vm)
    {
        var l = db.SeatLayouts.Find(vm.Id);

        if (l == null)
            return NotFound(new { message = $"Seat layout not found, id: {vm.Id}" });

        var hall = db.Halls.Where(h => h.SeatLayoutId == vm.Id).FirstOrDefault();
        if (hall != null)
        {
            var hasActiveSchedule = await db.Schedules.AnyAsync(s => s.HallId == hall.Id && s.EndTime > DateTime.Now);

            if (hasActiveSchedule)
            {
                return BadRequest(new
                {
                    message = "Cannot delete the seat layout because the hall has ongoing or upcoming schedules."
                });
            }
        }

        if (ModelState.IsValid)
        {
            db.SeatLayouts.Remove(l);

            try
            {
                await db.SaveChangesAsync();

            }
            catch (Exception)
            {
                return NotFound(new { message = "Failed to delete seat layout. Please try again." });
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

    [Authorize(Roles = "Admin")]
    public bool CheckSection(string? s)
    {
        return string.IsNullOrEmpty(s) || Enum.GetNames<SeatSectionLevel>().Contains(s, StringComparer.Ordinal);
    }

    [Authorize(Roles = "Admin")]
    public bool CheckType(string s)
    {
        return string.IsNullOrEmpty(s) || Enum.GetNames<SeatType>().Contains(s, StringComparer.Ordinal);
    }

    [Authorize(Roles = "Admin")]
    public bool CheckCategory(string? s)
    {
        return string.IsNullOrEmpty(s) || Enum.GetNames<SeatCategory>().Contains(s, StringComparer.Ordinal);
    }
}