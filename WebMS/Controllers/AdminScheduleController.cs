using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WebMS.Models.Entities.Movies;
using WebMS.Models.Entities.Places;
using WebMS.Models.Entities.Schedules;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels.Admin;
using WebMS.Services;
using System.Security.Claims;

namespace WebMS.Controllers;

public class AdminScheduleController (DB db) : Controller
{
    private Guid GetAdminId() => Guid.Parse(User.FindFirstValue("UserId")!);

    private const int PreShowMinutes = 15;
    private const int CleaningMinutes = 15;
    private const int DayStartHour = 6;
    private const int DayEndHour = 27;      // 03:00 next day


    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Index(Guid? cinemaId, DateTime? date, bool isPartial = false)
    {
        var day = (date ?? DateTime.Today).Date;
        var dayStart = day.AddHours(DayStartHour);
        var dayEnd = day.AddHours(DayEndHour);
        var totalBoardMinutes = (dayEnd - dayStart).TotalMinutes;
        var boardNowMinute = (int)Math.Clamp((DateTime.Now - dayStart).TotalMinutes, 0, totalBoardMinutes);

        var cinemas = await db.Cinemas.OrderBy(c => c.Name).ToListAsync();

        var hallsQ = db.Halls.Include(h => h.Cinema).AsQueryable();
        if (cinemaId.HasValue) hallsQ = hallsQ.Where(h => h.CinemaId == cinemaId);
        var halls = await hallsQ.Where(h => h.SeatLayout != null).OrderBy(h => h.Cinema!.Name).ThenBy(h => h.Name).ToListAsync();
        var hallIds = halls.Select(h => h.Id).ToList();

        var schedules = await db.Schedules
            .Include(s => s.Movie)
            .Include(c => c.CreatedByUser)
            .Where(s => hallIds.Contains(s.HallId)
                     && s.Showtime < dayEnd.AddMinutes(PreShowMinutes)
                     && s.EndTime > dayStart.AddMinutes(-CleaningMinutes))
            .ToListAsync();

        var movies = await db.Movies.OrderBy(m => m.Name).ToListAsync();

        var vm = new ScheduleBoardVM
        {
            CinemaId = cinemaId,
            SelectedDate = day,
            DayStartHour = DayStartHour,
            DayEndHour = DayEndHour,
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
            Movies = movies
                    .Where(m => m.Status != MovieStatus.Archived && m.Status != MovieStatus.ComingSoon)
                    .OrderBy(m => m.CreatedAt)
                    .Select(m => new MoviePaletteVM
                    {
                        Id = m.Id,
                        Name = m.Name,
                        Duration = m.Duration
                    }).ToList()
        };

        if (isPartial)
        {
            return PartialView("_Timeline", vm);
        }
        else
        {
            return View(vm);
        }
    }

    [Authorize(Roles = "Admin")]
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
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateScheduleDto dto)
    {
        var hall = await db.Halls.Include(h => h.Cinema).FirstOrDefaultAsync(h => h.Id == dto.HallId);
        var movie = await db.Movies.FirstOrDefaultAsync(m => m.Id == dto.MovieId);

        if (hall == null) ModelState.AddModelError("", "Hall not found.");

        if (movie != null)
        {
            var boundsError = ValidateBoardBounds(dto.Showtime, movie.Duration);
            if (boundsError != null) 
                ModelState.AddModelError("", boundsError);
        }
        else
        {
            ModelState.AddModelError("", "Movie not found.");
        }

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

    // ---------- EDIT ----------
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(Guid id)
    {
        var schedule = await db.Schedules
                               .Include(s => s.Movie)
                               .Include(s => s.Hall).ThenInclude(h => h.Cinema)
                               .FirstOrDefaultAsync(s => s.Id == id);

        if (schedule == null) return NotFound();

        var movies = await db.Movies.OrderBy(m => m.Name).ToListAsync();

        var dto = new CreateScheduleDto
        {
            Id = schedule.Id,
            HallId = schedule.HallId,
            MovieId = schedule.MovieId,
            Showtime = schedule.Showtime,
            ShowtimeTier = schedule.ShowtimeTier,
            Format = schedule.Format,
            TimeMultiplier = schedule.TimeMultiplier,
            MovieName = schedule.Movie.Name,
            HallName = schedule.Hall.Name,
            CinemaName = schedule.Hall.Cinema?.Name,
            MovieDuration = schedule.Movie.Duration
        };

        PopulateFormBags(schedule.Hall, movies, dto);
        return PartialView("_CreateScheduleForm", dto);
    }

    // ---------- SAVE EDIT ----------
    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(CreateScheduleDto dto)
    {
        if (!dto.Id.HasValue)
            return Json(new { success = false, message = "Missing schedule id." });

        var schedule = await db.Schedules
            .Include(s => s.Movie)
            .FirstOrDefaultAsync(s => s.Id == dto.Id.Value);

        if (schedule == null)
            return Json(new { success = false, message = "Schedule not found." });

        if (schedule.Showtime < DateTime.Now)
            return Json(new { success = false, message = "Schedule has already started and cannot be modified." });

        // Guard: cannot edit a schedule that already has bookings
        if (await ScheduleHasBookingsAsync(schedule.Id))
            return Json(new
            {
                success = false,
                message = "This schedule already has seats / tickets assigned and cannot be edited."
            });

        if (dto.Showtime < DateTime.Now)
            ModelState.AddModelError(nameof(dto.Showtime), "Showtime cannot be in the past.");

        var movie = await db.Movies.FirstOrDefaultAsync(m => m.Id == dto.MovieId);
        if (movie == null)
        {
            ModelState.AddModelError(nameof(dto.MovieId), "Movie not found.");
        }
        else
        {
            var boundsError = ValidateBoardBounds(dto.Showtime, movie.Duration);
            if (boundsError != null) ModelState.AddModelError("", boundsError);
        }

        // Conflict check (exclude self)
        if (ModelState.IsValid && movie != null)
        {
            var endTime = dto.Showtime.AddMinutes(movie.Duration);
            var conflicts = await db.Schedules
                .Where(s => s.HallId == dto.HallId && s.Id != schedule.Id)
                .Select(s => new { s.Showtime, s.EndTime })
                .ToListAsync();

            bool overlap = conflicts.Any(s =>
                dto.Showtime.AddMinutes(-PreShowMinutes) < s.EndTime.AddMinutes(CleaningMinutes) &&
                endTime.AddMinutes(CleaningMinutes) > s.Showtime.AddMinutes(-PreShowMinutes));

            if (overlap)
                ModelState.AddModelError("", "That slot conflicts with another schedule in this hall.");
        }

        if (ModelState.IsValid && movie != null)
        {
            schedule.MovieId = dto.MovieId;
            schedule.Showtime = dto.Showtime;
            schedule.EndTime = dto.Showtime.AddMinutes(movie.Duration);
            schedule.Format = dto.Format;
            schedule.ShowtimeTier = dto.ShowtimeTier;
            schedule.TimeMultiplier = dto.TimeMultiplier ?? dto.ShowtimeTier.GetDefaultMultiplier();

            await db.SaveChangesAsync();
            return Json(new { success = true });
        }

        // Re-render with errors — keeps the user's input
        var hall = await db.Halls.Include(h => h.Cinema).FirstOrDefaultAsync(h => h.Id == dto.HallId);
        var movies = await db.Movies.OrderBy(m => m.Name).ToListAsync();
        PopulateFormBags(hall, movies, dto);

        return PartialView("_CreateScheduleForm", dto);
    }

    // ---------- MOVE ----------
    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Move(Guid id, Guid hallId, DateTime showtime)
    {
        var schedule = await db.Schedules
            .Include(s => s.Movie)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (schedule == null)
            return Json(new { success = false, message = "Schedule not found." });

        if (schedule.Showtime < DateTime.Now)
            return Json(new { success = false, message = "Schedule has already started and cannot be modified." });

        if (await ScheduleHasBookingsAsync(id))
            return Json(new
            {
                success = false,
                message = "This schedule already has seats / tickets assigned and cannot be moved."
            });

        if (showtime < DateTime.Now)
            return Json(new { success = false, message = "Cannot move to a past time." });

        var boundsError = ValidateBoardBounds(showtime, schedule.Movie.Duration);
        if (boundsError != null)
            return Json(new { success = false, message = boundsError });

        var endTime = showtime.AddMinutes(schedule.Movie.Duration);

        // Conflict check in the target hall (excluding itself)
        var conflicts = await db.Schedules
            .Where(s => s.HallId == hallId && s.Id != id)
            .Select(s => new { s.Showtime, s.EndTime })
            .ToListAsync();

        bool overlap = conflicts.Any(s =>
            showtime.AddMinutes(-15) < s.EndTime.AddMinutes(+15) &&
            endTime.AddMinutes(+15) > s.Showtime.AddMinutes(-15));

        if (overlap)
            return Json(new
            {
                success = false,
                message = "That slot conflicts with another schedule in the target hall."
            });

        schedule.HallId = hallId;
        schedule.Showtime = showtime;
        schedule.EndTime = endTime;

        await db.SaveChangesAsync();
        return Json(new { success = true });
    }

    // ---------- DELETE ----------
    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        var schedule = await db.Schedules.FindAsync(id);
        if (schedule == null)
            return Json(new { success = false, message = "Schedule not found." });

        // delete no need to validate to check ongoing schedule, ongoing also allowed to delete as long as no cust booked it. 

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

    // ---------- VALIDATION ----------
    [Authorize(Roles = "Admin")]
    public bool CheckHall(Guid id)
    {
        return db.Halls.Any(h => h.Id == id);
    }

    private async Task<bool> ScheduleHasBookingsAsync(Guid scheduleId)
    {
        // Reject when a ticket is sold OR any seat left the "Available" state
        return await db.SeatSchedules.AnyAsync(ss =>
            ss.ScheduleId == scheduleId &&
            (ss.MovieTicketId != null || ss.Status != SeatScheduleStatus.Available));
    }

    private static string? ValidateBoardBounds(DateTime showtime, int duration)
    {
        var boardDay = TryGetBoardDay(showtime);
        if (boardDay == null)
            return "Showtime falls in the 03:00–06:00 gap between boards and cannot be scheduled.";

        var boardStart = boardDay.Value.AddHours(DayStartHour);
        var boardEnd = boardDay.Value.AddHours(DayEndHour);
        var blockStart = showtime.AddMinutes(-PreShowMinutes);
        var blockEnd = showtime.AddMinutes(duration + CleaningMinutes);

        if (blockStart < boardStart)
            return $"Pre-Show (15mins) cannot start before {boardStart:HH:mm}.";

        if (blockEnd > boardEnd)
        {
            var latest = boardEnd.AddMinutes(-duration - CleaningMinutes);
            return $"This {duration} mins movie plus 15 mins cleaning would run past {boardEnd:HH:mm}AM. " +
                   $"Latest showtime is {latest:HH:mm}.";
        }

        return null;
    }

    // ---------- HELPER ----------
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

    private static DateTime? TryGetBoardDay(DateTime showtime)
    {
        var h = showtime.Hour;
        if (h < DayEndHour - 24) return showtime.Date.AddDays(-1);  // past midnight → previous day's board
        if (h < DayStartHour) return null;                          // gap (3 ~ 6AM)
        return showtime.Date;
    }

}