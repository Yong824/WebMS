using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WebMS.Models.Entities.Movies;
using WebMS.Models.Entities.Places;
using WebMS.Models.Entities.Schedules;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels.Admin;
using WebMS.Services;

namespace WebMS.Controllers;

public class AdminScheduleController (DB db, ScheduleService scheduleService) : Controller
{
    private const int PreShowMinutes = 15;
    private const int CleaningMinutes = 15;
    private const int DayStartHour = 6;
    private const int DayEndHour = 27;      // 03:00 next day


    public async Task<IActionResult> Index(Guid? cinemaId, DateTime? date)
    {
        var day = (date ?? DateTime.Today).Date;
        var dayStart = day.AddHours(DayStartHour);
        var dayEnd = day.AddHours(DayEndHour);
        var totalBoardMinutes = (dayEnd - dayStart).TotalMinutes;
        var boardNowMinute = (int)Math.Clamp(
            (DateTime.Now - dayStart).TotalMinutes,
            0,
            totalBoardMinutes);

        var cinemas = await db.Cinemas.OrderBy(c => c.Name).ToListAsync();

        var hallsQ = db.Halls.Include(h => h.Cinema).AsQueryable();
        if (cinemaId.HasValue) hallsQ = hallsQ.Where(h => h.CinemaId == cinemaId);
        var halls = await hallsQ.OrderBy(h => h.Cinema!.Name).ThenBy(h => h.Name).ToListAsync();
        var hallIds = halls.Select(h => h.Id).ToList();

        var schedules = await db.Schedules
            .Include(s => s.Movie)
            .Where(s => hallIds.Contains(s.HallId)
                     && s.Showtime < dayEnd.AddMinutes(PreShowMinutes)
                     && s.EndTime > dayStart.AddMinutes(-CleaningMinutes))
            .ToListAsync();

        var movies = await db.Movies.OrderBy(m => m.Name).ToListAsync();

        var vm = new ScheduleBoardVM
        {
            CinemaId = cinemaId,
            SelectedDate = day,
            BoardNowMinute = boardNowMinute,
            Cinemas = cinemas,
            Halls = halls.Select(h => new HallBoardVM
            {
                Id = h.Id,
                Name = h.Name,
                CinemaName = h.Cinema?.Name ?? "",
                Schedules = schedules
                    .Where(s => s.HallId == h.Id)
                    .OrderBy(s => s.Showtime)
                    .Select(s => new ScheduleBlockVM
                    {
                        Id = s.Id,
                        MovieName = s.Movie.Name,
                        Showtime = s.Showtime,
                        EndTime = s.EndTime,
                        Duration = s.Movie.Duration,
                        Format = s.Format.ToDisplay(),
                        Tier = s.ShowtimeTier
                    }).ToList()
            }).ToList(),
            Movies = movies.Select(m => new MoviePaletteVM
            {
                Id = m.Id,
                Name = m.Name,
                Duration = m.Duration
            }).ToList()
        };

        return View(vm);
    }

    public async Task<IActionResult> GetCreateForm(Guid hallId, Guid? movieId, DateTime showtime)
    {
        var hall = await db.Halls.Include(h => h.Cinema).FirstOrDefaultAsync(h => h.Id == hallId);
        if (hall == null) return NotFound();

        var movies = await db.Movies.OrderBy(m => m.Name).ToListAsync();
        var movie = movies.FirstOrDefault(m => m.Id == movieId);

        var dto = new CreateScheduleDto
        {
            HallId = hallId,
            MovieId = movieId ?? Guid.Empty,
            Showtime = showtime,
            ShowtimeTier = ShowtimeTierExtensions.FromDateTime(showtime),
            Format = MovieFormat.Format2D,
            MovieDuration = movie?.Duration ?? 0
        };

        PopulateFormBags(hall, movies, dto);
        return PartialView("_CreateScheduleForm", dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateScheduleDto dto)
    {
        var hall = await db.Halls.Include(h => h.Cinema).FirstOrDefaultAsync(h => h.Id == dto.HallId);
        var movie = await db.Movies.FirstOrDefaultAsync(m => m.Id == dto.MovieId);

        if (hall == null) ModelState.AddModelError("", "Hall not found.");
        if (movie == null) ModelState.AddModelError("", "Movie not found.");

        if (dto.Showtime < DateTime.Now)
            ModelState.AddModelError(nameof(dto.Showtime), "Showtime cannot be in the past.");

        if (ModelState.IsValid)
        {
            var endTime = dto.Showtime.AddMinutes(movie!.Duration);

            var existing = await db.Schedules
                .Where(s => s.HallId == dto.HallId)
                .Select(s => new { s.Showtime, s.EndTime })
                .ToListAsync();

            bool conflict = existing.Any(s =>
                dto.Showtime.AddMinutes(-PreShowMinutes) < s.EndTime.AddMinutes(CleaningMinutes) &&
                endTime.AddMinutes(CleaningMinutes) > s.Showtime.AddMinutes(-PreShowMinutes));

            if (conflict)
                ModelState.AddModelError("",
                    $"This slot conflicts with an existing schedule in {hall!.Name}. " +
                    $"Remember every movie needs {PreShowMinutes} min MC before and {CleaningMinutes} min cleaning after.");

            if (ModelState.IsValid)
            {
                db.Schedules.Add(new Schedule
                {
                    HallId = dto.HallId,
                    MovieId = dto.MovieId,
                    Showtime = dto.Showtime,
                    EndTime = endTime,
                    ShowtimeTier = dto.ShowtimeTier,
                    Format = dto.Format,
                    TimeMultiplier = dto.TimeMultiplier ?? dto.ShowtimeTier.GetDefaultMultiplier()
                });
                await db.SaveChangesAsync();
                return Json(new { success = true });
            }
        }

        var movies = await db.Movies.OrderBy(m => m.Name).ToListAsync();
        PopulateFormBags(hall, movies, dto);
        return PartialView("_CreateScheduleForm", dto);   // 200 OK w/ HTML so AJAX can swap it in
    }

    // ---------- GUARD ----------
    private async Task<bool> ScheduleHasBookingsAsync(Guid scheduleId)
    {
        // Reject when a ticket is sold OR any seat left the "Available" state
        // (Reserved / Held / Sold / Attended …).
        return await db.SeatSchedules.AnyAsync(ss =>
            ss.ScheduleId == scheduleId &&
            (ss.MovieTicketId != null || ss.Status != SeatScheduleStatus.Available));
    }

    // ---------- MOVE ----------
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Move(Guid id, Guid hallId, DateTime showtime)
    {
        var schedule = await db.Schedules
            .Include(s => s.Movie)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (schedule == null)
            return Json(new { success = false, message = "Schedule not found." });

        if (await ScheduleHasBookingsAsync(id))
            return Json(new
            {
                success = false,
                message = "This schedule already has seats / tickets assigned and cannot be moved."
            });

        if (showtime < DateTime.Now)
            return Json(new { success = false, message = "Cannot move to a past time." });

        var endTime = showtime.AddMinutes(schedule.Movie.Duration);

        // Conflict check in the target hall (excluding itself)
        var conflicts = await db.Schedules
            .Where(s => s.HallId == hallId && s.Id != id)
            .Select(s => new { s.Showtime, s.EndTime })
            .ToListAsync();

        bool overlap = conflicts.Any(s =>
            showtime.AddMinutes(-15) < s.EndTime.AddMinutes(15) &&
            endTime.AddMinutes(15) > s.Showtime.AddMinutes(-15));

        if (overlap)
            return Json(new
            {
                success = false,
                message = "That slot conflicts with another schedule in the target hall."
            });

        schedule.HallId = hallId;
        schedule.Showtime = showtime;
        schedule.EndTime = endTime;
        schedule.ShowtimeTier = ShowtimeTierExtensions.FromDateTime(showtime);
        // TimeMultiplier intentionally left alone — adjust here if you want it auto-refreshed.

        await db.SaveChangesAsync();
        return Json(new { success = true });
    }

    // ---------- DELETE ----------
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        var schedule = await db.Schedules.FindAsync(id);
        if (schedule == null)
            return Json(new { success = false, message = "Schedule not found." });

        if (await ScheduleHasBookingsAsync(id))
            return Json(new
            {
                success = false,
                message = "This schedule already has seats / tickets assigned and cannot be deleted."
            });

        db.Schedules.Remove(schedule);
        await db.SaveChangesAsync();
        return Json(new { success = true });
    }

    private void PopulateFormBags(Hall? hall, List<Movie> movies, CreateScheduleDto dto)
    {
        ViewBag.HallName = hall?.Name;
        ViewBag.CinemaName = hall?.Cinema?.Name;
        ViewBag.MoviesList = movies;
        ViewBag.TierOptions = Enum.GetValues<ShowtimeTier>()
            .Select(t => new SelectListItem
            {
                Value = ((int)t).ToString(),
                Text = t.GetDisplayName(),
                Selected = t == dto.ShowtimeTier
            }).ToList();
        ViewBag.FormatOptions = Enum.GetValues<MovieFormat>()
            .Select(f => new SelectListItem
            {
                Value = ((int)f).ToString(),
                Text = f.ToDisplay(),
                Selected = f == dto.Format
            }).ToList();
    }


    /*
    public async Task<IActionResult> Index(int weekOffset = 0, Guid? cinemaId = null)
    {
        // 1. Calculate the start of the week (Monday)
        var today = DateTime.Today;
        int diff = (7 + (today.DayOfWeek - DayOfWeek.Monday)) % 7;
        var startOfWeek = today.AddDays(-1 * diff).AddDays(weekOffset * 7);
        var endOfWeek = startOfWeek.AddDays(7);

        // 2. Fetch Halls (Filter by cinema if selected)
        var hallsQuery = db.Halls.Include(h => h.Cinema).AsQueryable();
        if (cinemaId.HasValue)
            hallsQuery = hallsQuery.Where(h => h.CinemaId == cinemaId.Value);

        var halls = await hallsQuery.OrderBy(h => h.Name).ToListAsync();

        // 3. Fetch Schedules for the week
        var schedules = await db.Schedules
            .Include(s => s.Movie)
            .Where(s => s.Showtime >= startOfWeek && s.Showtime < endOfWeek)
            .ToListAsync();

        // 4. Build the ViewModel
        var vm = new WeeklyScheduleVM
        {
            StartOfWeek = startOfWeek,
            WeekOffset = weekOffset,
            CinemaId = cinemaId,
            Halls = halls,
            Schedules = schedules,
            Cinemas = await db.Cinemas.ToListAsync(),
            Movies = await db.Movies.ToListAsync()
        };

        return View(vm);
    }

    public async Task<IActionResult> Create(Guid hallId, DateTime date)
    {
        var hall = await db.Halls.Include(h => h.Cinema).FirstOrDefaultAsync(h => h.Id == hallId);
        if (hall == null) return NotFound();

        // Pre-fill the time for the admin (e.g., 12:00 PM on the selected date)
        var suggestedTime = date.Date.AddHours(12);

        var dto = new CreateScheduleDto
        {
            HallId = hallId,
            Showtime = suggestedTime
        };

        ViewBag.HallName = hall.Name;
        ViewBag.CinemaName = hall.Cinema.Name;

        // Populate Movie dropdown
        var movies = await db.Movies.OrderBy(m => m.Name).ToListAsync();
        ViewBag.Movies = new SelectList(movies, "Id", "Name");

        return PartialView("_CreateSchedule", dto);
    }

    // POST: /AdminSchedule/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateScheduleDto dto)
    {
        if (!ModelState.IsValid)
        {
            // Re-populate dropdowns if validation fails
            var movies = await db.Movies.OrderBy(m => m.Name).ToListAsync();
            ViewBag.Movies = new SelectList(movies, "Id", "Name");
            return PartialView("_CreateSchedule", dto);
        }

        try
        {
            await scheduleService.CreateScheduleAsync(dto);
            return Json(new { success = true });
        }
        catch (Exception ex)
        {
            // This catches the "Cleaning Buffer" exception from the Service
            ModelState.AddModelError("", ex.Message);

            var movies = await db.Movies.OrderBy(m => m.Name).ToListAsync();
            ViewBag.Movies = new SelectList(movies, "Id", "Name");
            return PartialView("_CreateSchedule", dto);
        }
    }
    */
}