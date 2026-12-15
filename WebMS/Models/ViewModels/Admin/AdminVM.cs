using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using WebMS.Models.Enums;

namespace WebMS.Models.ViewModels.Admin;

#nullable disable warnings

/* ----------------- Dashboard ------------------------------------------------*/
public class AdminDashboardVM
{
    // KPI cards
    public int TotalCinemas { get; set; }
    public int TotalHalls { get; set; }
    public int TotalMovies { get; set; }
    public int TotalSchedules { get; set; }
    public int UpcomingSchedules { get; set; }
    public int TotalTransactions { get; set; }
    public int PaidTransactions { get; set; }
    public int TicketsSold { get; set; }
    public decimal TotalRevenue { get; set; }
    public decimal RevenueToday { get; set; }

    public List<ScheduleRowVM> TodaysSchedules { get; set; } = new();
    public List<TransactionRowVM> RecentTransactions { get; set; } = new();
    public List<DailyRevenueVM> RevenueLast7Days { get; set; } = new();
}

public class ScheduleRowVM
{
    public Guid Id { get; set; }
    public string MovieTitle { get; set; } = "";
    public string CinemaName { get; set; } = "";
    public string HallName { get; set; } = "";
    public DateTime Showtime { get; set; }
    public DateTime EndTime { get; set; }
    public ShowtimeTier Tier { get; set; }
    public MovieFormat Format { get; set; }
    public int SeatsSold { get; set; }
    public int Capacity { get; set; }
    public bool IsOngoing { get; set; }
    public bool IsFinished { get; set; }
}

public class TransactionRowVM
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string CinemaName { get; set; } = "";
    public decimal TotalAmount { get; set; }
    public DateTime CreatedAt { get; set; }
    public TransactionStatus Status { get; set; }
}

public class DailyRevenueVM
{
    public DateTime Date { get; set; }
    public decimal Revenue { get; set; }
    public int Count { get; set; }
}

/* ----------------- Profile ------------------------------------------------*/
public class AdminProfilePageVM
{
    public Guid Id { get; set; }
    public string ShortId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PhoneNumber { get; set; } = "";
    public DateOnly Birthday { get; set; }
    public string RoleName { get; set; } = "Admin";
    public string StatusLabel { get; set; } = "Active";
    public bool IsActive { get; set; } = true;
    public string AvatarUrl { get; set; } = "";
    public string AvatarLetter { get; set; } = "A";
    public int TotalUsers { get; set; }
    public int TotalBookings { get; set; }
    public int TotalMovies { get; set; }
    public string? OpenModal { get; set; }
    public AdminProfileEditVM EditForm { get; set; } = new();
    public AdminChangePasswordVM PasswordForm { get; set; } = new();
}

public class AdminProfileEditVM
{
    [DisplayName("Full Name")]
    [Required]
    [StringLength(100)]
    public string Name { get; set; } = "";

    [DisplayName("Email Address")]
    [Required]
    [EmailAddress]
    [StringLength(255)]
    public string Email { get; set; } = "";

    [DisplayName("Phone Number")]
    [StringLength(20)]
    public string PhoneNumber { get; set; } = "";

    [DisplayName("Birthday")]
    [DataType(DataType.Date)]
    public DateOnly Birthday { get; set; } = new DateOnly(2000, 1, 1);

    [DisplayName("Profile Avatar")]
    public IFormFile? AvatarFile { get; set; }
}

public class AdminChangePasswordVM
{
    [DisplayName("Current Password")]
    [Required]
    [DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = "";

    [DisplayName("New Password")]
    [Required]
    [StringLength(100, MinimumLength = 6)]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } = "";

    [DisplayName("Confirm Password")]
    [Required]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}
