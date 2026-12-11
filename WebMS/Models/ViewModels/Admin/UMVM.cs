using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace WebMS.Models.ViewModels.Admin;

#nullable disable warnings

public class CreateAdminVM
{
    [DisplayName("Full Name")]
    [StringLength(100)]
    public string Name { get; set; }

    [DisplayName("Email Address")]
    [StringLength(255)]
    public string Email { get; set; }

    [DisplayName("Phone Number")]
    [StringLength(20)]
    public string PhoneNumber { get; set; }

    [DisplayName("Birthday")]
    public DateOnly Birthday { get; set; } = new DateOnly(2000, 1, 1);

    [DisplayName("Password")]
    [StringLength(100, MinimumLength = 6)]
    public string Password { get; set; }

    [DisplayName("Confirm Password")]
    public string ConfirmPassword { get; set; }
}