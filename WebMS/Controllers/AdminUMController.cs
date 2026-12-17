using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net.Mail;
using System.Text.RegularExpressions;
using WebMS.Models.Entities.Users;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels.Admin;
using WebMS.Services;

namespace WebMS.Controllers;

[Authorize(Roles = "Admin")]
public class AdminUMController(DB db, AccountService acs) : Controller
{
    public IActionResult Index()
    {
        return View();
    }

    public IActionResult UserList(
        string? name,
        string? role,
        string? status,
        string sortBy = "createdAt",
        string sortDir = "desc",
        int page = 1)
    {
        const int pageSize = 5;
        name = name?.Trim() ?? "";

        var totalUsers = db.Users.Count();
        var totalPoints = db.Users.Sum(u => (int?)u.LoyaltyPoints) ?? 0;

        var paidTransactions = db.Transactions.Where(t => t.PaidAt != null);
        var totalBookings = paidTransactions.Count();
        var totalRevenue = paidTransactions.Sum(t => (decimal?)t.TotalAmount) ?? 0m;

        var query = db.Users.Select(u => new
        {
            u.Id,
            u.Name,
            u.Email,
            u.PhoneNumber,
            u.Role,
            u.Status,
            u.LoyaltyPoints,
            u.CreatedAt,
            BookingCount = u.Transactions.Count(t => t.PaidAt != null),
            TotalSpent = u.Transactions
                .Where(t => t.PaidAt != null)
                .Sum(t => (decimal?)t.TotalAmount) ?? 0m
        });

        if (!string.IsNullOrEmpty(name))
        {
            query = query.Where(u =>
                u.Name.Contains(name) ||
                u.Email.Contains(name) ||
                u.PhoneNumber.Contains(name));
        }

        if (Enum.TryParse<UserRole>(role, out var parsedRole))
        {
            query = query.Where(u => u.Role == parsedRole);
        }

        if (Enum.TryParse<UserStatus>(status, out var parsedStatus))
        {
            query = query.Where(u => u.Status == parsedStatus);
        }

        bool isAsc = sortDir.Equals("asc", StringComparison.OrdinalIgnoreCase);
        query = sortBy.ToLower() switch
        {
            "name" => isAsc ? query.OrderBy(u => u.Name) : query.OrderByDescending(u => u.Name),
            "email" => isAsc ? query.OrderBy(u => u.Email) : query.OrderByDescending(u => u.Email),
            "role" => isAsc ? query.OrderBy(u => u.Role) : query.OrderByDescending(u => u.Role),
            "points" => isAsc ? query.OrderBy(u => u.LoyaltyPoints) : query.OrderByDescending(u => u.LoyaltyPoints),
            "bookings" => isAsc
                ? query.OrderBy(u => u.BookingCount).ThenBy(u => u.TotalSpent)
                : query.OrderByDescending(u => u.BookingCount).ThenByDescending(u => u.TotalSpent),
            _ => isAsc ? query.OrderBy(u => u.CreatedAt) : query.OrderByDescending(u => u.CreatedAt)
        };

        if (page < 1) page = 1;
        int totalCount = query.Count();
        int pageCount = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize);
        if (page > pageCount) page = pageCount;

        var pageItems = query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return Json(new
        {
            totalUsers,
            totalBookings,
            totalPoints,
            totalRevenue,
            page,
            pageCount,
            count = pageItems.Count,
            totalCount,
            items = pageItems.Select(u => new
            {
                id = u.Id,
                name = u.Name,
                email = u.Email,
                phoneNumber = u.PhoneNumber,
                role = u.Role.ToString(),
                status = u.Status.ToString(),
                loyaltyPoints = u.LoyaltyPoints,
                bookingCount = u.BookingCount,
                totalSpent = u.TotalSpent,
                createdAt = u.CreatedAt.ToLocalTime().ToString("dd MMM yyyy, hh:mm tt")
            })
        });
    }

    public IActionResult UserDetails(Guid id)
    {
        var user = db.Users
            .Where(u => u.Id == id)
            .Select(u => new
            {
                u.Id,
                u.Name,
                u.Email,
                u.PhoneNumber,
                Birthday = u.Birthday.ToString("dd MMM yyyy"),
                Role = u.Role.ToString(),
                Status = u.Status.ToString(),
                u.LoyaltyPoints,
                CreatedAt = u.CreatedAt.ToLocalTime().ToString("dd MMM yyyy, hh:mm tt"),
                LastLoginAt = u.LastLoginAt.HasValue
                    ? u.LastLoginAt.Value.ToLocalTime().ToString("dd MMM yyyy, hh:mm tt")
                    : "Never",
                Transactions = u.Transactions
                    .Where(t => t.PaidAt != null)
                    .OrderByDescending(t => t.CreatedAt)
                    .Select(t => new
                    {
                        t.OrderNumber,
                        Cinema = t.CinemaNameSnapshot ?? "BELLO Cinema",
                        t.TotalAmount,
                        TicketCount = t.MovieTickets.Count,
                        Date = t.CreatedAt.ToLocalTime().ToString("dd MMM yyyy, hh:mm tt")
                    })
                    .ToList()
            })
            .FirstOrDefault();

        if (user == null)
        {
            return NotFound(new { success = false, message = "User not found." });
        }

        var totalSpent = user.Transactions.Sum(t => t.TotalAmount);

        return Json(new
        {
            success = true,
            user.Id,
            user.Name,
            user.Email,
            user.PhoneNumber,
            user.Birthday,
            user.Role,
            user.Status,
            user.CreatedAt,
            user.LastLoginAt,
            bookingCount = user.Transactions.Count,
            totalSpent,
            loyaltyPoints = user.LoyaltyPoints,
            recentBookings = user.Transactions.Take(5)
        });
    }

    [HttpPost]
    public async Task<IActionResult> CreateAdmin(CreateAdminVM vm)
    {
        if (string.IsNullOrWhiteSpace(vm.Name) || vm.Name.Trim().Length > 100)
        {
            ModelState.AddModelError("Name", "Name is required (max 100 characters).");
        }

        if (string.IsNullOrWhiteSpace(vm.Email) || !IsValidEmail(vm.Email))
        {
            ModelState.AddModelError("Email", "Invalid email address.");
        }
        else if (db.Users.Any(u => u.Email == vm.Email.Trim()))
        {
            ModelState.AddModelError("Email", "This email is already registered.");
        }

        if (string.IsNullOrWhiteSpace(vm.PhoneNumber) || !IsValidPn(vm.PhoneNumber))
        {
            ModelState.AddModelError("PhoneNumber", "Invalid phone number (e.g. 012-3456789).");
        }

        if (string.IsNullOrWhiteSpace(vm.Password) || vm.Password.Length < 6)
        {
            ModelState.AddModelError("Password", "Password must be at least 6 characters.");
        }

        if (vm.Password != vm.ConfirmPassword)
        {
            ModelState.AddModelError("ConfirmPassword", "Passwords do not match.");
        }

        if (!ModelState.IsValid)
        {
            var errors = ModelState
                .Where(x => x.Value!.Errors.Count > 0)
                .ToDictionary(
                    x => x.Key,
                    x => x.Value!.Errors.Select(e => e.ErrorMessage).ToArray()
                );

            return BadRequest(new { success = false, errors });
        }

        db.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            Name = vm.Name.Trim(),
            Email = vm.Email.Trim(),
            PhoneNumber = vm.PhoneNumber.Trim(),
            Birthday = vm.Birthday,
            PasswordHash = acs.HashPassword(vm.Password),
            Role = UserRole.Admin,
            Status = UserStatus.Normal,
            LoyaltyPoints = 0,
            EmailConfirmed = true,
            CreatedAt = DateTime.Now
        });

        await db.SaveChangesAsync();

        return Json(new { success = true, message = "Admin account created successfully!" });
    }

    [HttpPost]
    public async Task<IActionResult> ToggleBlock(Guid id)
    {
        var user = db.Users.Find(id);
        if (user == null)
        {
            return NotFound(new { success = false, message = "User not found." });
        }

        if (user.Role == UserRole.Admin)
        {
            return BadRequest(new { success = false, message = "Admin accounts cannot be blocked." });
        }

        string message;
        if (user.Status == UserStatus.Blocked || user.Status == UserStatus.Frozen)
        {
            user.Status = UserStatus.Normal;
            user.FailedLoginAttempts = 0;
            user.FrozenAt = null;
            user.FrozenUntil = null;
            message = $"Customer {user.Name} has been unblocked.";
        }
        else
        {
            user.Status = UserStatus.Blocked;
            message = $"Customer {user.Name} has been blocked.";
        }

        user.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();

        return Json(new { success = true, message });
    }

    private bool IsValidEmail(string email)
    {
        email = email.Trim();
        if (string.IsNullOrWhiteSpace(email) || email.Length > 255)
            return false;

        try
        {
            var address = new MailAddress(email);
            return address.Address.Equals(email, StringComparison.OrdinalIgnoreCase);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private bool IsValidPn(string phone)
    {
        phone = phone.Replace(" ", "");
        return !string.IsNullOrWhiteSpace(phone) && Regex.IsMatch(phone, @"^(03-\d{8}|01\d-\d{7,8})$");
    }
}