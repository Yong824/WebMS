using System.ComponentModel.DataAnnotations;
using WebMS.Models.Entities.Places;
using WebMS.Models.Enums;
using Microsoft.AspNetCore.Mvc;

namespace WebMS.Models.ViewModels.Admin;

#nullable disable warnings

public class ScheduleBoardVM
{
    public Guid? CinemaId { get; set; }
    public DateTime SelectedDate { get; set; } = DateTime.Today;

    public int DayStartHour { get; set; } = 6;   // 6:00
    public int DayEndHour { get; set; } = 27;   // 03:00 next day
    public int BoardNowMinute { get; set; }

    public List<Cinema> Cinemas { get; set; } = [];
    public List<HallBoardVM> Halls { get; set; } = [];
    public List<MoviePaletteVM> Movies { get; set; } = [];

    public DateTime PrevDate => SelectedDate.AddDays(-1);
    public DateTime NextDate => SelectedDate.AddDays(1);
}

public class HallBoardVM
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string CinemaName { get; set; } = "";
    public List<ScheduleBlockVM> Schedules { get; set; } = [];
}

public class ScheduleBlockVM
{
    public Guid Id { get; set; }
    public DateTime Showtime { get; set; }
    public DateTime EndTime { get; set; }
    public int Duration { get; set; }
    public string MovieName { get; set; } = "";
    public string Format { get; set; } = "";
    public ShowtimeTier Tier { get; set; }

    public DateTime PreShowStart => Showtime.AddMinutes(-15);
    public DateTime CleaningEnd => EndTime.AddMinutes(15);
    public int TotalBlockMinutes => Duration + 30;
}

public class MoviePaletteVM
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public int Duration { get; set; }
    public int TotalBlockMinutes => Duration + 30;  // 15 Ad + 15 cleaning
}

public class CreateScheduleDto
{
    public Guid? Id { get; set; }
    public bool IsEdit => Id.HasValue && Id.Value != Guid.Empty;

    [Remote("CheckHall", "AdminSchedule", ErrorMessage = "Invalid {0}.")]
    public Guid HallId { get; set; }

    [Required(ErrorMessage = "Please select a movie.")]
    public Guid MovieId { get; set; }

    public DateTime Showtime { get; set; }

    public ShowtimeTier ShowtimeTier { get; set; } = ShowtimeTier.Regular;
    public MovieFormat Format { get; set; } = MovieFormat.Format2D;

    [Range(0.1, 5.0, ErrorMessage = "Multiplier must be between 0.10 and 5.00.")]
    public decimal? TimeMultiplier { get; set; }

    // Display-only (round-tripped)
    public string? MovieName { get; set; }
    public string? HallName { get; set; }
    public string? CinemaName { get; set; }
    public int MovieDuration { get; set; }
}
