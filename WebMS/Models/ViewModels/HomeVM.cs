using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using WebMS.Models.Entities.Commerce;

namespace WebMS.Models.ViewModels;

#nullable disable warnings

public class CustomerProfilePageVM
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PhoneNumber { get; set; } = "";
    public DateOnly Birthday { get; set; }
    public string RoleName { get; set; } = "Customer";
    public int LoyaltyPoints { get; set; }
    public int TotalBookings { get; set; }
    public int MoviesWatched { get; set; }
    public string AvatarUrl { get; set; } = "";
    public string AvatarLetter { get; set; } = "U";
    public List<RecentBookingItemVM> RecentBookings { get; set; } = [];
    public string? OpenModal { get; set; }
    public CustomerProfileEditVM EditForm { get; set; } = new();
    public CustomerChangePasswordVM PasswordForm { get; set; } = new();
}

public class RecentBookingItemVM
{
    public string MovieTitle { get; set; } = "";
    public string ShowDateTimeText { get; set; } = "";
    public int SeatCount { get; set; }
    public decimal TotalAmount { get; set; }
    public string OrderNumber { get; set; } = "";
}

public class CustomerProfileEditVM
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

public class CustomerChangePasswordVM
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

public class CustomerVoucherPageVM
{
    public int LoyaltyPoints { get; set; }
    public string ActiveTab { get; set; } = "wallet";
    public string ActiveStatus { get; set; } = "available";
    public int AvailableCount { get; set; }
    public int UsedCount { get; set; }
    public int ExpiredCount { get; set; }
    public List<RedeemedVoucherRecord> UserVouchers { get; set; } = [];
    public List<VoucherCatalogEntry> ShopItems { get; set; } = [];
}