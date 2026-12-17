using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using System.Security.Claims;
using System.Text.RegularExpressions;
using WebMS.Models.Entities.Users;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels.Admin;
using WebMS.Services;

namespace WebMS.Controllers;

public class AdminController(DB db, Helper hp, AccountService acs) : Controller
{
    /* ----------------- Dashboard ------------------------------------------------*/
    [Authorize(Roles = "Admin")]
    public IActionResult Index()
    {
        var now = DateTime.Now;
        var today = now.Date;
        var tomorrow = today.AddDays(1);

        var vm = new AdminDashboardVM();

        // ─── KPI totals ───
        vm.TotalCinemas = db.Cinemas.Count();
        vm.TotalHalls = db.Halls.Count();
        vm.TotalMovies = db.Movies.Count();
        vm.TotalSchedules = db.Schedules.Count();
        vm.UpcomingSchedules = db.Schedules.Count(s => s.Showtime >= now);
        vm.TotalTransactions = db.Transactions.Count();
        vm.PaidTransactions = db.Transactions.Count(t => t.Status == TransactionStatus.Success);
        vm.TicketsSold = db.MovieTickets.Count(t => t.Status != MovieTicketStatus.Revoked);

        vm.TotalRevenue = db.Transactions
            .Where(t => t.Status == TransactionStatus.Success)
            .Sum(t => (decimal?)t.TotalAmount) ?? 0m;

        vm.RevenueToday = db.Transactions
            .Where(t => t.Status == TransactionStatus.Success
                        && (t.PaidAt ?? t.CreatedAt) >= today
                        && (t.PaidAt ?? t.CreatedAt) < tomorrow)
            .Sum(t => (decimal?)t.TotalAmount) ?? 0m;

        // ─── Today's schedules ───
        // Capacity = total real seats in the hall's seat layout.
        // Seats sold = number of SeatSchedules attached to the schedule.
        const int totalLimit = 10;
        const int endedLimit = 2;
        const int activeLimit = totalLimit - endedLimit;

        // Ongoing + upcoming 
        var active = db.Schedules
            .Where(s => s.Showtime >= today && s.Showtime < tomorrow
                     && s.EndTime >= now)
            .OrderBy(s => s.Showtime)
            .Select(s => new ScheduleRowVM
            {
                Id = s.Id,
                MovieTitle = s.Movie.Name,
                CinemaName = s.Hall.Cinema.Name,
                HallName = s.Hall.Name,
                Showtime = s.Showtime,
                EndTime = s.EndTime,
                Tier = s.ShowtimeTier,
                Format = s.Format,
                SeatsSold = s.SeatSchedules.Count,
                Capacity = s.Hall.SeatLayout != null
                                 ? s.Hall.SeatLayout.Seats.Count
                                 : 0,
                IsOngoing = s.Showtime <= now && s.EndTime >= now,
                IsFinished = false,
            })
            .Take(activeLimit)
            .ToList();

        // 2 most recently ended
        var ended = db.Schedules
            .Where(s => s.Showtime >= today && s.Showtime < tomorrow
                     && s.EndTime < now)
            .OrderByDescending(s => s.EndTime)
            .Select(s => new ScheduleRowVM
            {
                Id = s.Id,
                MovieTitle = s.Movie.Name,
                CinemaName = s.Hall.Cinema.Name,
                HallName = s.Hall.Name,
                Showtime = s.Showtime,
                EndTime = s.EndTime,
                Tier = s.ShowtimeTier,
                Format = s.Format,
                SeatsSold = s.SeatSchedules.Count,
                Capacity = s.Hall.SeatLayout != null
                                 ? s.Hall.SeatLayout.Seats.Count
                                 : 0,
                IsOngoing = false,
                IsFinished = true,
            })
            .Take(endedLimit)
            .ToList();

        vm.TodaysSchedules = active.Concat(ended).Reverse().ToList();

        // ─── Recent transactions ───
        vm.RecentTransactions = db.Transactions
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new TransactionRowVM
            {
                Id = t.Id,
                OrderNumber = t.OrderNumber,
                CustomerName = t.User != null ? t.User.Name : "Guest",
                CinemaName = t.Cinema != null ? t.Cinema.Name : t.CinemaNameSnapshot,
                TotalAmount = t.TotalAmount,
                CreatedAt = t.CreatedAt,
                Status = t.Status,
            })
            .Take(10)
            .ToList();

        // ─── Revenue last 7 days (paid only) ───
        var from = today.AddDays(-6);

        var grouped = db.Transactions
            .Where(t => t.Status == TransactionStatus.Success
                        && (t.PaidAt ?? t.CreatedAt) >= from)
            .GroupBy(t => (t.PaidAt ?? t.CreatedAt).Date)
            .Select(g => new
            {
                Date = g.Key,
                Revenue = g.Sum(x => x.TotalAmount),
                Count = g.Count(),
            })
            .ToList();

        vm.RevenueLast7Days = Enumerable.Range(0, 7)
            .Select(i => from.AddDays(i))
            .Select(d =>
            {
                var r = grouped.FirstOrDefault(x => x.Date == d);
                return new DailyRevenueVM
                {
                    Date = d,
                    Revenue = r?.Revenue ?? 0m,
                    Count = r?.Count ?? 0,
                };
            })
            .ToList();

        return View(vm);
    }

    /* ----------------- Profile ------------------------------------------------*/

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Profile()
    {
        var email = User.Identity?.Name;
        var admin = acs.GetUser(email);
        if (admin == null)
        {
            return Redirect("/Account/Login");
        }

        var vm = await BuildAdminProfileVMAsync(admin);
        return View(vm);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditProfile(AdminProfileEditVM input)
    {
        var email = User.Identity?.Name;
        var admin = acs.GetUser(email);
        if (admin == null)
        {
            return Redirect("/Account/Login");
        }

        var cleanName = (input.Name ?? "").Trim();
        var cleanEmail = (input.Email ?? "").Trim();
        var cleanPhone = (input.PhoneNumber ?? "").Trim();

        if (string.IsNullOrWhiteSpace(cleanName) || cleanName.Length > 100)
        {
            ModelState.AddModelError(nameof(input.Name), "Full name is required (max 100 characters).");
        }

        if (string.IsNullOrWhiteSpace(cleanEmail) || !IsValidEmail(cleanEmail))
        {
            ModelState.AddModelError(nameof(input.Email), "Please enter a valid email address.");
        }
        else if (await db.Users.AnyAsync(u => u.Email == cleanEmail && u.Id != admin.Id))
        {
            ModelState.AddModelError(nameof(input.Email), "This email is already in use.");
        }

        if (!string.IsNullOrWhiteSpace(cleanPhone) && !IsValidPhone(cleanPhone))
        {
            ModelState.AddModelError(nameof(input.PhoneNumber), "Invalid phone number format.");
        }

        if (input.AvatarFile != null && input.AvatarFile.Length > 0)
        {
            var photoErr = hp.ValidatePhoto(input.AvatarFile);
            if (!string.IsNullOrEmpty(photoErr))
            {
                ModelState.AddModelError(nameof(input.AvatarFile), photoErr);
            }
        }

        if (!ModelState.IsValid)
        {
            var vm = await BuildAdminProfileVMAsync(admin, input, null, "editProfileModal");
            TempData["Error"] = "Please check your profile details.";
            return View("Profile", vm);
        }

        string? savedFile = null;
        string? oldFile = admin.ProfileImage;

        if (input.AvatarFile != null && input.AvatarFile.Length > 0)
        {
            var uploadDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "profiles");
            Directory.CreateDirectory(uploadDir);

            savedFile = hp.SavePhoto(input.AvatarFile, "images/profiles");
            admin.ProfileImage = $"images/profiles/{savedFile}";
        }

        admin.Name = cleanName;
        admin.Email = cleanEmail;
        admin.PhoneNumber = cleanPhone;
        admin.Birthday = input.Birthday;
        admin.UpdatedAt = DateTime.Now;

        await db.SaveChangesAsync();

        if (!string.IsNullOrEmpty(savedFile) && !string.IsNullOrEmpty(oldFile))
        {
            hp.DeletePhoto(Path.GetFileName(oldFile), "images/profiles");
        }

        await acs.RefreshClaims(admin.Id.ToString(), admin.Email, admin.Role.ToString(), admin.Name, admin.ProfileImage);
        TempData["Success"] = "Admin profile updated successfully.";
        return RedirectToAction(nameof(Profile));
    }
    
    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(AdminChangePasswordVM input)
    {
        var admin = await GetCurrentAdminAsync();
        if (admin == null)
        {
            return Redirect("/Account/Login");
        }

        if (string.IsNullOrWhiteSpace(input.CurrentPassword))
        {
            ModelState.AddModelError(nameof(input.CurrentPassword), "Current password is required.");
        }
        else if (!acs.VerifyPassword(admin.PasswordHash, input.CurrentPassword))
        {
            ModelState.AddModelError(nameof(input.CurrentPassword), "Current password is incorrect.");
        }

        if (string.IsNullOrWhiteSpace(input.NewPassword) || input.NewPassword.Length < 6)
        {
            ModelState.AddModelError(nameof(input.NewPassword), "New password must be at least 6 characters.");
        }

        if (input.NewPassword != input.ConfirmPassword)
        {
            ModelState.AddModelError(nameof(input.ConfirmPassword), "Passwords do not match.");
        }

        if (!ModelState.IsValid)
        {
            var vm = await BuildAdminProfileVMAsync(admin, null, input, "changePasswordModal");
            TempData["Error"] = "Failed to change password. Please check the form.";
            return View("Profile", vm);
        }

        admin.PasswordHash = acs.HashPassword(input.NewPassword);
        admin.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();

        TempData["Success"] = "Password changed successfully.";
        return RedirectToAction(nameof(Profile));
    }

    private async Task<User?> GetCurrentAdminAsync()
    {
        var userIdStr = User.FindFirstValue("UserId");
        if (!Guid.TryParse(userIdStr, out var userId))
        {
            return null;
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null || user.Role != UserRole.Admin)
        {
            return null;
        }

        return user;
    }

    private async Task<AdminProfilePageVM> BuildAdminProfileVMAsync(
        User admin,
        AdminProfileEditVM? editOverride = null,
        AdminChangePasswordVM? pwdOverride = null,
        string? openModal = null)
    {
        var totalUsers = await db.Users.CountAsync();
        var totalBookings = await db.Transactions.CountAsync(t => t.PaidAt != null);
        var totalMovies = await db.Movies.CountAsync();

        var avatarUrl = !string.IsNullOrWhiteSpace(admin.ProfileImage)
            ? "/" + admin.ProfileImage.TrimStart('/')
            : "";

        var shortId = "#" + admin.Id.ToString("N")[..6].ToUpper();
        var statusLabel = admin.IsActive ? "Active" : admin.Status.ToString();

        return new AdminProfilePageVM
        {
            Id = admin.Id,
            ShortId = shortId,
            Name = admin.Name,
            Email = admin.Email,
            PhoneNumber = admin.PhoneNumber,
            Birthday = admin.Birthday,
            RoleName = admin.Role.ToString(),
            StatusLabel = statusLabel,
            IsActive = admin.IsActive,
            AvatarUrl = avatarUrl,
            AvatarLetter = string.IsNullOrWhiteSpace(admin.Name) ? "A" : admin.Name[..1].ToUpper(),
            TotalUsers = totalUsers,
            TotalBookings = totalBookings,
            TotalMovies = totalMovies,
            OpenModal = openModal,
            EditForm = editOverride ?? new AdminProfileEditVM
            {
                Name = admin.Name,
                Email = admin.Email,
                PhoneNumber = admin.PhoneNumber,
                Birthday = admin.Birthday
            },
            PasswordForm = pwdOverride ?? new AdminChangePasswordVM()
        };
    }

    private static bool IsValidEmail(string email)
    {
        try
        {
            var addr = new MailAddress(email);
            return addr.Address.Equals(email, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsValidPhone(string phone)
    {
        var clean = phone.Replace(" ", "");
        return Regex.IsMatch(clean, @"^(03-\d{8}|01\d-\d{7,8})$");
    }
}
