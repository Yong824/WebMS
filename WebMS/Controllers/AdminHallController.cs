using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WebMS.Models.Entities.Places;
using WebMS.Models.ViewModels.Admin;
using WebMS.Services;
using X.PagedList.Extensions;

namespace WebMS.Controllers;

public class AdminHallController(DB db, HallService hallService) : Controller
{

    public IActionResult Index(string? name, string? sort, string? dir, int page = 1)
    {
        var now = DateTime.Now;

        // Search
        ViewBag.Name = name = name?.Trim() ?? "";
        var searched = db.Halls.Include(h => h.Cinema).Include(h => h.SeatLayout).Where(s => s.Name.Contains(name));

        // Sort
        ViewBag.Sort = sort;
        ViewBag.Dir = dir;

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
            return RedirectToAction(null, new { name, sort, dir, page = 1 });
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
            return RedirectToAction(null, new { name, sort, dir, page = m.PageCount });
        }

        if (Request.IsAjax())
        {
            return PartialView("_HallTable", m);
        }

        return View(m);
    }

    public async Task<IActionResult> Create()
    {
        var vm = new CreateHallVM();
        await PopulateDropdowns(vm);
        return View("CreateHall", vm);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateHallVM model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateDropdowns(model);
            return View("CreateHall", model);
        }

        try
        {
            var hall = await hallService.CreateHallAsync(model.Name, model.CinemaId, model.TemplateId);
            string? redirectUrl = hall.SeatLayoutId.HasValue
                ? $"/AdminSeatLayout/Edit/{hall.SeatLayoutId}?returnUrl=/AdminHall"
                : "/AdminHall";

            return Json(new { success = true, redirectUrl });
        }
        catch (Exception ex)
        {
            ModelState.AddModelError("", ex.Message);
            await PopulateDropdowns(model);
            return View("CreateHall", model);
        }
    }

    // AJAX endpoint to render the mini preview of the layout
    public async Task<IActionResult> GetPreview(Guid templateId)
    {
        var layout = await db.SeatLayouts
            .Include(l => l.Seats)
            .FirstOrDefaultAsync(l => l.Id == templateId);

        if (layout == null) return NotFound();

        return PartialView("_LayoutPreview", layout);
    }

    private async Task PopulateDropdowns(CreateHallVM vm)
    {
        ViewBag.Cinemas = new SelectList(await db.Cinemas.ToListAsync(), "Id", "Name", vm.CinemaId);
        ViewBag.Templates = new SelectList(
            await db.SeatLayouts.Where(l => l.IsTemplate).OrderBy(l => l.Name).ToListAsync(),
            "Id", "Name", vm.TemplateId
        );
    }
}